import { useEffect, useRef, useState, type DragEvent } from 'react'
import { Sparkles, X, StopCircle, ChevronDown, RotateCcw, AlertTriangle, ImagePlus } from 'lucide-react'
import { useEntitlementStore } from '../../store/entitlementStore'
import { useAiStore } from '../../store/aiStore'
import { aiImagesPerMessage } from '../../services/entitlementService'
import { useAiChat } from '../../hooks/useAiChat'
import { useImageAttachments } from '../../hooks/useImageAttachments'
import { MAX_IMAGES_TECHNICAL, filesFrom } from '../../utils/imageAttachment'
import AiApplyDialog from './AiApplyDialog'
import AiMessage from './AiMessage'
import ChatComposer from './ChatComposer'

/** Panele dışarıdan sorulan soru (ör. Problemler panelinden "AI'ya sor"). */
export interface AiQuestion {
  text: string
  /** Sorunun ilgili olduğu XML parçası; sunucu değerleri maskeler. */
  xmlSelection?: string
}

export interface AiPrompt extends AiQuestion {
  /**
   * Monotonik artan. Aynı metin tekrar sorulsa bile nonce değiştiği için yeni istek
   * tetiklenir; metin/nesne karşılaştırması ikinci tıklamayı yutardı.
   */
  nonce: number
}

interface Props {
  xslt: string
  xml: string | null
  xmlSelection?: string
  xsltSelection?: string
  xsltCursorLine?: number
  /** Dışarıdan gelen soru. Panel REMOUNT EDİLMEZ → mevcut sohbet korunur. */
  prompt?: AiPrompt | null
  xmlDeclarationMissing?: boolean
  /** AI önerisini editördeki XSLT'ye uygular (TAM doküman). */
  onApplyXslt: (newDoc: string) => void
  /** Satırı XSLT editöründe gösterir. */
  onRevealLine: (line: number) => void
  /** Yükseltme modalındaki "Pro'ya Geç" sayfadan çıkarır; kaydedilmemiş iş varsa çağıran sorar. */
  confirmLeave?: () => boolean
  onClose: () => void
}

const PROMPT_EXPLAIN_SELECTION = 'Seçili kodu açıkla: ne yaptığını ve UBL-TR belgesindeki hangi alanlara dokunduğunu kısaca anlat.'

const chipCls =
  'xc-focus h-[26px] whitespace-nowrap rounded-full border border-field-line bg-ui-card px-2.5 text-[11.5px] text-tx-2 transition-colors enabled:hover:border-ui-soft-line enabled:hover:bg-ui-soft enabled:hover:text-ui-ink disabled:opacity-45'

/** Dibe bu mesafeden yakınsa "takip" modunda sayılır. */
const NEAR_BOTTOM_PX = 64

export default function AiAssistantPanel({
  xslt, xml, xmlSelection,
  xsltSelection, xsltCursorLine,
  prompt,
  xmlDeclarationMissing,
  onApplyXslt,
  onRevealLine,
  confirmLeave,
  onClose,
}: Props) {
  const chat = useAiChat({ xslt, xml, xmlSelection, xsltSelection, xsltCursorLine, onApplyXslt, onRevealLine, confirmLeave })
  const { messages, streaming, lastMeta } = chat
  const [input, setInput] = useState('')
  /** Farkı gösterilen mesaj ve şablonun değişiklik uygulanmış hâli. */
  const [diff, setDiff] = useState<{ id: number; doc: string } | null>(null)
  const [showJump, setShowJump] = useState(false)
  const [dragOver, setDragOver] = useState(false)

  const visionEnabled = useAiStore(s => s.vision)
  const entitlements = useEntitlementStore(s => s.entitlements)
  const maxImages = aiImagesPerMessage(entitlements, MAX_IMAGES_TECHNICAL)
  const attach = useImageAttachments(maxImages)

  const inputRef = useRef<HTMLTextAreaElement>(null)
  const lastPromptNonceRef = useRef(0)

  // Scroll takibi
  const listRef = useRef<HTMLDivElement>(null)
  const contentRef = useRef<HTMLDivElement>(null)
  const stickRef = useRef(true)
  const prevLenRef = useRef(0)
  const dragDepthRef = useRef(0)

  // ── Scroll takibi ───────────────────────────────────────────────────────────
  // Kullanıcı dibe yakınsa takip et; yukarı kaydırdıysa DOKUNMA. Önceki sürümde her
  // token'da scrollIntoView({behavior:'smooth'}) çağrılıyordu — hem atalarını da
  // kaydırıyor (panel resizable panel içinde) hem de token başına bir animasyon
  // kuyruğa alıyordu; streaming sırasında yukarı kaydırmak imkânsızdı.
  function handleScroll() {
    const el = listRef.current
    if (!el) return
    const near = el.scrollHeight - el.scrollTop - el.clientHeight <= NEAR_BOTTOM_PX
    stickRef.current = near
    setShowJump(!near)
  }

  function scrollToBottom(smooth = false) {
    const el = listRef.current
    if (!el) return
    stickRef.current = true
    setShowJump(false)
    if (smooth) el.scrollTo({ top: el.scrollHeight, behavior: 'smooth' })
    else el.scrollTop = el.scrollHeight
  }

  useEffect(() => {
    const el = listRef.current
    if (!el || !stickRef.current) return
    const isNewMessage = messages.length !== prevLenRef.current
    prevLenRef.current = messages.length
    // Yeni mesaj: yumuşak. Akış sırasında: anlık — animasyonlar üst üste binmesin.
    if (isNewMessage && !streaming) el.scrollTo({ top: el.scrollHeight, behavior: 'smooth' })
    else el.scrollTop = el.scrollHeight
  }, [messages, streaming])

  // Monaco kod bloğu mount olduktan sonra yükseklik değiştirir (loading placeholder →
  // editör); yukarıdaki efekt o büyümeden önce çalıştığı için dip kaçardı.
  useEffect(() => {
    const content = contentRef.current
    const el = listRef.current
    if (!content || !el) return
    let raf = 0
    const ro = new ResizeObserver(() => {
      if (!stickRef.current) return
      cancelAnimationFrame(raf)
      raf = requestAnimationFrame(() => { el.scrollTop = el.scrollHeight })
    })
    ro.observe(content)
    return () => { cancelAnimationFrame(raf); ro.disconnect() }
  }, [])

  // ── Dışarıdan gelen soru (Problems panelinden "AI'ya sor") ──────────────────
  useEffect(() => {
    if (!prompt || prompt.nonce <= lastPromptNonceRef.current) return
    lastPromptNonceRef.current = prompt.nonce
    setInput('')
    void chat.send(prompt.text, { interrupt: true, xmlSelection: prompt.xmlSelection })
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [prompt])

  function handleNewChat() {
    chat.reset()
    setInput('')
    // Sıfırlama sonrası son prompt yeniden oynatılmasın.
    lastPromptNonceRef.current = prompt?.nonce ?? 0
  }

  function handleSend() {
    if (streaming) return
    setInput('')
    void chat.send(input, { images: attach.take() })
  }

  function openDiff(id: number) {
    const next = chat.preview(id)
    if (next) setDiff({ id, doc: next.doc })
  }

  // "İşe yaramadı" → detay ver: input'a ön-metin koy ve odaklan.
  function askForDetail() {
    setInput('Şu yüzden işe yaramadı: ')
    setTimeout(() => inputRef.current?.focus(), 0)
  }

  // ── Sürükle-bırak (yalnız dosya sürüklenirken overlay) ─────────────────────
  const isFileDrag = (e: DragEvent) => e.dataTransfer.types.includes('Files')

  function handleDragEnter(e: DragEvent) {
    if (!visionEnabled || !isFileDrag(e)) return
    e.preventDefault()
    dragDepthRef.current++
    setDragOver(true)
  }

  function handleDragLeave(e: DragEvent) {
    if (!visionEnabled || !isFileDrag(e)) return
    dragDepthRef.current = Math.max(0, dragDepthRef.current - 1)
    if (dragDepthRef.current === 0) setDragOver(false)
  }

  function handleDrop(e: DragEvent) {
    if (!visionEnabled || !isFileDrag(e)) return
    e.preventDefault()
    dragDepthRef.current = 0
    setDragOver(false)
    if (!streaming) void attach.add(filesFrom(e.dataTransfer.files))
  }

  return (
    <div
      className="relative h-full flex flex-col bg-ui-card text-tx"
      onDragEnter={handleDragEnter}
      onDragOver={e => { if (visionEnabled && isFileDrag(e)) e.preventDefault() }}
      onDragLeave={handleDragLeave}
      onDrop={handleDrop}
    >
      {dragOver && (
        <div className="pointer-events-none absolute inset-2 z-20 rounded-lg border-2 border-dashed border-ui-accent bg-ui-soft/90 flex flex-col items-center justify-center gap-2 text-ui-ink">
          <ImagePlus size={28} />
          <span className="text-sm font-medium">Ekran görüntüsünü buraya bırakın</span>
          <span className="text-[11px] text-tx-muted">PNG, JPG · en fazla {maxImages} görsel</span>
        </div>
      )}
      {/* Header — model adı yalnız gerçek yanıt meta verisinden (ilk yanıttan sonra) */}
      <div className="h-[36px] pl-3 pr-1.5 flex items-center gap-2 border-b border-ui-line flex-shrink-0">
        <Sparkles size={15} className="flex-none text-ui-accent" aria-hidden="true" />
        <h2 className="m-0 flex-none whitespace-nowrap text-[13px] font-semibold text-tx">AI Asistan</h2>
        {(lastMeta?.model || lastMeta?.provider) && (
          <span
            className="min-w-0 truncate font-mono text-[11px] text-tx-muted"
            title={[lastMeta.provider, lastMeta.model].filter(Boolean).join(' · ')}
          >
            {lastMeta.model || lastMeta.provider}
          </span>
        )}
        <div className="flex-1" />
        {streaming && (
          <button
            type="button"
            onClick={chat.cancel}
            className="xc-focus rounded px-1.5 h-7 text-xs text-fn-orange-ink hover:bg-fn-orange-tint flex items-center gap-1"
          >
            <StopCircle size={13} aria-hidden="true" /> İptal
          </button>
        )}
        {messages.length > 0 && !streaming && (
          <button
            type="button"
            onClick={handleNewChat}
            className="xc-focus h-7 w-7 flex items-center justify-center rounded-md text-tx-muted hover:bg-ui-hover hover:text-tx transition-colors"
            title="Yeni sohbet"
            aria-label="Yeni sohbet"
          >
            <RotateCcw size={13} aria-hidden="true" />
          </button>
        )}
        <button
          type="button"
          onClick={onClose}
          className="xc-focus h-7 w-7 flex items-center justify-center rounded-md text-tx-muted hover:bg-ui-hover hover:text-tx"
          title="Paneli kapat"
          aria-label="AI Asistanı kapat"
        >
          <X size={15} aria-hidden="true" />
        </button>
      </div>

      {/* İlk satırda XML bildirimi eksik uyarısı */}
      {xmlDeclarationMissing && (
        <div className="px-3 py-1.5 border-b border-fn-orange-line bg-fn-orange-tint flex items-start gap-1.5 text-[11px] text-fn-orange-ink flex-shrink-0">
          <AlertTriangle size={12} className="flex-shrink-0 mt-0.5" aria-hidden="true" />
          <span>
            XSLT'nin ilk satırında{' '}
            <code className="font-mono font-semibold">{'<?xml version="1.0" encoding="UTF-8"?>'}</code>{' '}
            bildirimi eksik. İlk satıra eklemeniz gerekir.
          </span>
        </div>
      )}

      {/* XML seçimi bilgi bandı */}
      {xmlSelection?.trim() && (
        <div className="px-3 py-1 border-b border-ui-line bg-ui-side flex items-center gap-1.5 text-[10.5px] text-ui-ink flex-shrink-0">
          <Sparkles size={10} aria-hidden="true" />
          XML seçimi bağlam olarak kullanılıyor ({xmlSelection.split('\n').length} satır)
        </div>
      )}

      {/* XSLT seçimi bilgi bandı */}
      {xsltSelection?.trim() && (
        <div className="px-3 py-1 border-b border-ui-line bg-ui-side flex items-center gap-1.5 text-[10.5px] text-ui-ink flex-shrink-0">
          <Sparkles size={10} aria-hidden="true" />
          XSLT seçimi bağlam olarak kullanılıyor ({xsltSelection.split('\n').length} satır)
        </div>
      )}

      {/* Mesaj listesi */}
      <div className="flex-1 relative min-h-0">
      <div ref={listRef} onScroll={handleScroll} className="h-full overflow-y-auto px-3.5 py-3.5">
        <div ref={contentRef} className="space-y-3">
        {messages.length === 0 && !streaming && (
          <div className="mt-8 text-center text-[12.5px] text-tx-muted">
            XSLT şablonunu doğal dille düzenlemek için mesaj yaz.<br />
            <span className="text-[11.5px] text-tx-subtle">Örn: "Fatura No yazısını Belge No yap" ya da "KDV oranı nereden geliyor?"</span>
            {visionEnabled && (
              <span className="mt-2 block text-[11.5px] text-tx-subtle">
                Önizlemenin ya da hedef tasarımın ekran görüntüsünü de ekleyebilirsin (ataç, Ctrl+V ya da sürükle-bırak).
              </span>
            )}
          </div>
        )}

        {messages.map((msg) => (
          <AiMessage
            key={msg.id}
            message={msg}
            chat={chat}
            onShowDiff={openDiff}
            onAskForDetail={askForDetail}
            onReattach={visionEnabled && !streaming ? m => attach.addPrepared(m.images ?? []) : undefined}
          />
        ))}

        </div>
      </div>

      {/* Kullanıcı yukarı kaydırdıysa dibe dönüş kısayolu */}
      {showJump && (
        <button
          type="button"
          onClick={() => scrollToBottom(true)}
          className="xc-focus absolute bottom-3 right-3 h-8 w-8 flex items-center justify-center rounded-full bg-ui-card border border-ui-line text-tx-2 hover:bg-ui-hover shadow-[var(--ui-shadow-lift)] transition-colors"
          title="En alta in"
          aria-label="En alta in"
        >
          <ChevronDown size={16} />
        </button>
      )}
      </div>

      {/* Input alanı (+ hazır komutlar) */}
      <ChatComposer
        above={(
          <div role="group" aria-label="Hazır komutlar" className="flex flex-wrap gap-1.5">
            <button
              type="button"
              className={chipCls}
              disabled={streaming || !xsltSelection?.trim()}
              title={xsltSelection?.trim() ? 'Seçili XSLT kodunu açıklat' : 'Önce editörde kod seçin'}
              onClick={() => void chat.send(PROMPT_EXPLAIN_SELECTION)}
            >
              Seçili kodu açıkla
            </button>
          </div>
        )}
        value={input}
        onChange={setInput}
        onSend={handleSend}
        streaming={streaming}
        inputRef={inputRef}
        visionEnabled={visionEnabled}
        maxImages={maxImages}
        attachments={attach.attachments}
        processing={attach.processing}
        onAddFiles={files => void attach.add(files)}
        onRemoveAttachment={attach.remove}
      />

      {diff && (
        <AiApplyDialog
          original={xslt}
          modified={diff.doc}
          failed={messages.find(m => m.id === diff.id)?.proposal?.verified === 'failed'}
          onAccept={() => { chat.apply(diff.id); setDiff(null) }}
          onClose={() => setDiff(null)}
        />
      )}
    </div>
  )
}
