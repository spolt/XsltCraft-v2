import { useEffect, useRef, useState } from 'react'
import {
  streamAi, submitAiFeedback, updateAiFeedback,
  type AiChunk, type AiContextLines, type AiEdit, type AiEditCheck, type AssistantMessage,
} from '../services/aiAssistantService'
import { useAiStore } from '../store/aiStore'
import { useEntitlementStore } from '../store/entitlementStore'
import { toast } from '../store/toastStore'
import { openUpgradeModal } from '../store/upgradeModalStore'
import type { PreparedImage } from '../utils/imageAttachment'
import { withoutAttachments } from '../utils/xmlUtils'
import { applyEdits, placeEdits, trackLine } from '../utils/xsltEdits'

type ChatStatus = 'streaming' | 'done' | 'cancelled' | 'error'

/** Asistanın önerdiği, henüz uygulanmamış ya da uygulanmış değişiklik. */
export interface EditProposal {
  /** Önerinin hazırlandığı şablon metni; editör bu arada değiştiyse yerler güncel metne taşınır. */
  base: string
  edits: AiEdit[]
  verified: AiEditCheck
  warnings: string[]
  /** Değişikliğin satırları ve ait oldukları metin (uygulanınca yeni metne göre güncellenir). */
  at: { doc: string; lines: number[] }
}

export interface AnswerMeta { provider?: string; model?: string; ms?: number }

export interface ChatMessage {
  id: number
  role: 'user' | 'assistant'
  content: string
  /** Balonun yaşam döngüsü. Kullanıcı mesajları daima 'done'. */
  status: ChatStatus
  /** Akış sürerken yapılan iş ("Değişiklik denetleniyor…"). */
  progress?: string
  /** Kalıcı kısa bilgiler (yedek modele geçiş, yarım kalan cevap). */
  notices?: string[]
  /** Cevabın dayandığı satırlar ve ait oldukları metin. */
  looked?: { doc: string; lines: AiContextLines[] }
  proposal?: EditProposal
  /** Hata metni — içeriğe gömülmez, kısmi yanıt korunur. */
  errorMessage?: string
  meta?: AnswerMeta
  /** Geri bildirim durumu (per-mesaj). */
  feedback?: 'up' | 'down'
  feedbackId?: string
  applied?: boolean
  /** Kullanıcı mesajına eklenen ekran görüntüleri (yalnız o turda modele gider). */
  images?: PreparedImage[]
  /** Aynı soru "Farklı yaklaşım dene" ile yeniden soruldu. */
  retry?: boolean
}

interface Options {
  xslt: string
  xml: string | null
  xmlSelection?: string
  xsltSelection?: string
  xsltCursorLine?: number
  onApplyXslt?: (xslt: string) => void
  onRevealLine?: (line: number) => void
  /** Yükseltme modalındaki "Pro'ya Geç" sayfadan çıkarır; kaydedilmemiş iş varsa çağıran sorar. */
  confirmLeave?: () => boolean
}

interface SendOptions {
  images?: PreparedImage[]
  retry?: boolean
  /** Sürmekte olan cevap iptal edilip bu soru sorulur (Problemler panelinden "AI'ya sor"). */
  interrupt?: boolean
  /** Editördeki XML seçimi yerine gönderilecek parça. */
  xmlSelection?: string
}

/** Görselli sorunun geri bildirim kaydına eklenen işaret; boş metinli soruda yer tutucudur. */
const IMAGE_MARKER = '[ekran görüntüsü ekli]'
const MOVED = 'Şablonun bu bölümü öneriden sonra değişti; öneri uygulanmadı. Soruyu yeniden sorun.'
const ALREADY_APPLIED = 'Bu değişiklik zaten uygulanmış ya da ilgili satırlar sonradan değişmiş.'
/** Geri bildirim kaydında düzenleme başına saklanan metin. */
const FEEDBACK_EDIT_CHARS = 600

let messageIds = 0

/**
 * Modele yalnız TAMAMLANMIŞ ve dolu turlar gider. Hata/iptal/boş balonlar ve cevabı hataya düşmüş "öksüz" kullanıcı
 * soruları dışlanır — aksi hâlde hem bağlam kirlenir hem de arka arkaya iki `user` turu bazı sağlayıcılarda 400 üretir.
 */
function toHistory(messages: ChatMessage[], xslt: string): AssistantMessage[] {
  const out: AssistantMessage[] = []
  for (let i = 0; i < messages.length; i++) {
    const q = messages[i]
    const a = messages[i + 1]
    if (q.role !== 'user' || a?.role !== 'assistant' || a.status !== 'done' || !a.content.trim()) continue
    const at = a.proposal?.at
    const lines = at?.lines.map((line) => trackLine(at.doc, xslt, line)).filter((line) => line !== null)
    out.push({ role: 'user', content: q.content, imageCount: q.images?.length || undefined })
    out.push({ role: 'assistant', content: a.content, lines: lines?.length ? lines : undefined, applied: a.applied || undefined })
    i++
  }
  return out
}

/** Mesajlara devredilmiş görsel URL'lerini serbest bırakır ("Tekrar ekle" kopyaları aynı URL'i paylaşır). */
function revokeImages(messages: ChatMessage[]) {
  const urls = new Set(messages.flatMap((m) => m.images?.map((i) => i.previewUrl) ?? []))
  urls.forEach((url) => URL.revokeObjectURL(url))
}

function answerForFeedback(m: ChatMessage): string {
  const clip = (s: string) => (s.length <= FEEDBACK_EDIT_CHARS ? s : `${s.slice(0, FEEDBACK_EDIT_CHARS)}…`)
  const edits = m.proposal?.edits.map((e) => `satır ${e.startLine}\n- ${clip(e.oldText.trim())}\n+ ${clip(e.newText.trim())}`) ?? []
  return [m.content, ...edits].join('\n\n')
}

/** AI sohbetinin durumu: soru-cevap akışı, önerilen değişikliklerin uygulanması ve geri bildirim. */
export function useAiChat({
  xslt, xml, xmlSelection, xsltSelection, xsltCursorLine, onApplyXslt, onRevealLine, confirmLeave,
}: Options) {
  const [messages, setMessages] = useState<ChatMessage[]>([])
  const [streaming, setStreaming] = useState(false)
  const [lastMeta, setLastMeta] = useState<AnswerMeta | null>(null)

  const abortRef = useRef<AbortController | null>(null)
  /**
   * `streaming` state'i async closure'da bayat kalır; aynı tick'te iki istek gelirse ikisi de `false` görüp paralel
   * akış başlatırdı. Bu ref senkron kilittir.
   */
  const streamingRef = useRef(false)
  /** İptali `finally`'ye bildirir (status orada tek yerden yazılır). */
  const cancelledRef = useRef(false)
  // Mesajlara devredilen görsel URL'leri — yeni sohbette/unmount'ta revoke edilir.
  const messagesRef = useRef<ChatMessage[]>([])
  messagesRef.current = messages
  // Akış başladıktan sonra metin kirlenmiş olabilir: modal son durumu sorar.
  const confirmLeaveRef = useRef(confirmLeave)
  confirmLeaveRef.current = confirmLeave

  useEffect(() => () => {
    revokeImages(messagesRef.current)
    abortRef.current?.abort()
  }, [])

  function patch(id: number, change: Partial<ChatMessage> | ((m: ChatMessage) => Partial<ChatMessage>)) {
    setMessages((prev) => prev.map((m) => (m.id === id ? { ...m, ...(typeof change === 'function' ? change(m) : change) } : m)))
  }

  // ── Soru-cevap ──────────────────────────────────────────────────────────────

  function reportError(chunk: AiChunk, message: string) {
    const guardedLeave = () => confirmLeaveRef.current?.() ?? true
    if (chunk.code === 'http_402') {
      // Free: mesaj başına 1 ekran görüntüsü / günde 1 soru → Pro'ya yönlendir.
      const title = chunk.reason === 'image_count' ? 'Ekran görüntüsü limiti' : 'AI soru hakkınız doldu'
      openUpgradeModal({ title, message, confirmLeave: guardedLeave })
    } else if (chunk.code === 'http_429') {
      toast.warning(message, { title: chunk.reason === 'vision_rate_limited' ? 'Ekran görüntüsü' : 'Günlük AI limiti' })
    } else if (chunk.reason?.startsWith('image_') || chunk.reason === 'vision_unavailable') {
      toast.error(message, { title: 'Ekran görüntüsü gönderilemedi' })
      // Admin kapattıysa ataç butonu da kapansın.
      if (chunk.reason === 'vision_unavailable') void useAiStore.getState().refresh()
    } else if (chunk.code === 'provider_unavailable' || chunk.code?.startsWith('ollama_') || chunk.code?.startsWith('gemini_')) {
      toast.error(message, { title: 'AI asistan kullanılamıyor' })
    }
  }

  function receive(id: number, base: string, chunk: AiChunk) {
    switch (chunk.type) {
      case 'delta':
        patch(id, (m) => ({ content: m.content + (chunk.text ?? '') }))
        break
      case 'text':
        patch(id, { content: chunk.text ?? '' })
        break
      case 'status':
        patch(id, { progress: chunk.text })
        break
      case 'notice':
        patch(id, (m) => ({ notices: [...(m.notices ?? []), chunk.text ?? ''] }))
        break
      case 'context':
        patch(id, (m) => ({ looked: { doc: base, lines: [...(m.looked?.lines ?? []), ...(chunk.lines ?? [])] } }))
        break
      case 'edits': {
        const edits = chunk.edits ?? []
        patch(id, {
          proposal: {
            base, edits,
            verified: chunk.verified ?? 'skipped',
            warnings: chunk.warnings ?? [],
            at: { doc: base, lines: edits.map((e) => e.startLine) },
          },
        })
        break
      }
      case 'done': {
        const meta = { provider: chunk.provider, model: chunk.model, ms: chunk.ms }
        setLastMeta(meta)
        patch(id, { meta, status: 'done' })
        break
      }
      case 'error': {
        // `content`e dokunulmaz: o ana kadar akan kısmi yanıt korunur.
        const message = chunk.message ?? 'Bilinmeyen hata.'
        patch(id, { status: 'error', errorMessage: message })
        reportError(chunk, message)
        break
      }
    }
  }

  async function send(question: string, options: SendOptions = {}) {
    const images = options.images?.length ? options.images : undefined
    if (!question.trim() && !images) return
    if (streamingRef.current) {
      if (!options.interrupt) return
      // "AI'ya sor" kasıtlı bir kullanıcı eylemi: iptal edilen yanıt 'cancelled' olarak ekranda kalır.
      cancel()
    }
    streamingRef.current = true
    setStreaming(true)

    const answerId = messageIds + 2
    const history = toHistory(messages, xslt)
    setMessages((prev) => [
      ...prev,
      { id: answerId - 1, role: 'user', content: question, status: 'done', images, retry: options.retry },
      { id: answerId, role: 'assistant', content: '', status: 'streaming' },
    ])
    messageIds = answerId

    const ac = new AbortController()
    abortRef.current = ac
    try {
      await streamAi(
        'assistant',
        {
          xslt,
          xml: xml && withoutAttachments(xml),
          xmlSelection: (options.xmlSelection ?? xmlSelection)?.trim() || undefined,
          xsltSelection: xsltSelection?.trim() || undefined,
          xsltCursorLine,
          history,
          message: question,
          images: images?.map((i) => ({ mimeType: i.mimeType, data: i.base64 })),
          retry: options.retry,
        },
        (chunk) => receive(answerId, xslt, chunk),
        ac.signal,
      )
    } catch (e) {
      // AbortError: status'ü aşağıdaki emniyet ağı 'cancelled' yapar.
      if ((e as { name?: string }).name !== 'AbortError')
        patch(answerId, { status: 'error', errorMessage: (e as Error).message ?? 'AI isteği başarısız.' })
    } finally {
      const cancelled = cancelledRef.current
      // YARIŞ KORUMASI: `cancel()` ile yeni bir akış başlatıldığında bu `finally` asenkron çalışır ve yeni akışın
      // setStreaming(true)'sunu ezebilirdi. Temizlik yalnız hâlâ AKTİF akış bizsek yapılır.
      if (abortRef.current === ac) {
        abortRef.current = null
        streamingRef.current = false
        cancelledRef.current = false
        setStreaming(false)
      }
      // Emniyet ağı: kullanıcı iptalini, ağ kopmasını ve sunucunun `done` göndermeden akışı kapatmasını kapsar.
      patch(answerId, (m) => {
        if (m.status !== 'streaming') return {}
        if (cancelled) return { status: 'cancelled' }
        return m.content ? { status: 'done' } : { status: 'error', errorMessage: 'Yanıt alınamadı.' }
      })
      // AI kotası (Free 1 soru/gün, Pro token) güncel kalsın.
      void useEntitlementStore.getState().refresh()
    }
  }

  function cancel() {
    // Aktif akış yoksa bayrak kirletilmez: takılı kalan bayrak, `done` göndermeden biten bir sonraki yanıtı
    // yanlışlıkla "iptal edildi" damgalardı.
    if (!abortRef.current) return
    cancelledRef.current = true
    abortRef.current.abort()
  }

  function reset() {
    cancel()
    revokeImages(messages)
    setMessages([])
    setLastMeta(null)
  }

  /** Bir asistan mesajının hemen öncesindeki kullanıcı sorusu. */
  function questionOf(answerId: number): ChatMessage | undefined {
    return messages.slice(0, messages.findIndex((m) => m.id === answerId)).findLast((m) => m.role === 'user')
  }

  /** Aynı soruyu güçlü modelle ve farklı yaklaşımla yeniden sorar; görseller de yeniden gider. */
  function retry(answerId: number) {
    const q = questionOf(answerId)
    if (q) void send(q.content, { images: q.images, retry: true })
  }

  // ── Önerilen değişiklik ─────────────────────────────────────────────────────

  /** Önerinin güncel metne uygulanmış hâli; yeri değiştiyse uyarır ve null döner. */
  function preview(id: number): { doc: string; lines: number[] } | null {
    const m = messages.find((x) => x.id === id)
    if (!m?.proposal) return null
    // Uygulandıktan sonra metin hiç değişmediyse yeniden uygulamak aynı yazının başka yerini bulabilirdi.
    const inPlace = m.applied && m.proposal.at.doc === xslt
    const placed = inPlace ? null : placeEdits(m.proposal.base, xslt, m.proposal.edits)
    if (!placed) toast.warning(m.applied ? ALREADY_APPLIED : MOVED, { title: 'Değişiklik uygulanamadı' })
    return placed && applyEdits(xslt, placed)
  }

  function apply(id: number) {
    const m = messages.find((x) => x.id === id)
    const next = preview(id)
    if (!m?.proposal || !next) return
    onApplyXslt?.(next.doc)
    patch(id, { applied: true, proposal: { ...m.proposal, at: next } })
    // "Uygula" örtük olumlu geri bildirimdir.
    if (m.feedback !== 'up') void sendFeedback(id, 'up', true)
    toast.success('Değişiklik editöre uygulandı. Ctrl+Z ile geri alabilirsiniz.', { durationMs: 3500 })
    // Editör yeni metni bir sonraki karede gösterir.
    requestAnimationFrame(() => onRevealLine?.(next.lines[0]))
  }

  /** Eski metindeki satırı editörde gösterir. */
  function reveal(doc: string, line: number) {
    onRevealLine?.(trackLine(doc, xslt, line) ?? line)
  }

  // ── Geri bildirim ───────────────────────────────────────────────────────────

  async function sendFeedback(id: number, feedback: 'up' | 'down', applied?: boolean) {
    const m = messages.find((x) => x.id === id)
    if (!m) return
    const nextApplied = applied ?? m.applied ?? false
    patch(id, { feedback, applied: nextApplied })
    try {
      const rating = feedback === 'up' ? 'positive' : 'negative'
      if (m.feedbackId) {
        await updateAiFeedback(m.feedbackId, { rating, applied: nextApplied })
      } else {
        const q = questionOf(id)
        const userMessage = [q?.content.trim(), q?.images?.length ? IMAGE_MARKER : ''].filter(Boolean).join(' ')
        const { id: feedbackId } = await submitAiFeedback({ rating, userMessage, assistantAnswer: answerForFeedback(m), applied: nextApplied })
        patch(id, { feedbackId })
      }
    } catch (e) {
      patch(id, { feedback: m.feedback })
      const status = (e as { response?: { status?: number } })?.response?.status
      toast.error(status === 401 ? 'Oturum gerekiyor.' : 'Geri bildirim gönderilemedi.')
    }
  }

  return { messages, streaming, lastMeta, send, cancel, reset, retry, preview, apply, reveal, sendFeedback }
}

export type AiChat = ReturnType<typeof useAiChat>
