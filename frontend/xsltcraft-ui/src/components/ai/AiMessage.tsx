import { AlertTriangle, Info, Loader2, PencilLine, RefreshCcw, StopCircle, ThumbsDown, ThumbsUp } from 'lucide-react'
import type { AiChat, ChatMessage } from '../../hooks/useAiChat'
import AiEditCard from './AiEditCard'
import ChatImageGrid from './ChatImageGrid'
import MarkdownMessage from './MarkdownMessage'

interface Props {
  message: ChatMessage
  chat: AiChat
  onShowDiff: (id: number) => void
  /** "Detay vereyim": yazma alanına ön metin koyar. */
  onAskForDetail: () => void
  /** Görselleri yeni mesaja yeniden ekler; görsel desteği kapalıysa yok. */
  onReattach?: (message: ChatMessage) => void
}

const linkButtonCls =
  'xc-focus h-7 px-2 flex items-center gap-1 rounded-md border border-field-line bg-ui-card text-tx-2 hover:bg-ui-hover text-[11px] transition-colors disabled:opacity-40'

export default function AiMessage({ message: msg, chat, onShowDiff, onAskForDetail, onReattach }: Props) {
  if (msg.role === 'user') {
    return (
      <div className="flex flex-col items-end gap-1">
        <div className="max-w-[85%] rounded-[10px_10px_2px_10px] bg-ui-soft px-3 py-2 text-[12.5px] leading-[1.55] text-tx">
          {msg.retry && <span className="block text-[11px] text-tx-muted">Farklı yaklaşımla yeniden:</span>}
          {msg.images?.length ? <ChatImageGrid images={msg.images} onReattach={onReattach && (() => onReattach(msg))} /> : null}
          {msg.content && <span className="whitespace-pre-wrap break-words">{msg.content}</span>}
        </div>
      </div>
    )
  }

  const { looked, proposal } = msg
  return (
    <div className="flex flex-col items-start gap-1.5">
      <div className="w-full max-w-full text-[12.5px] leading-[1.55] text-tx">
        <Answer msg={msg} />
        {msg.notices?.map((notice, i) => (
          <div key={i} className="mt-1.5 flex items-start gap-1.5 text-[11.5px] text-tx-muted">
            <Info size={12} className="mt-0.5 flex-none" aria-hidden="true" />
            <span className="min-w-0 break-words">{notice}</span>
          </div>
        ))}
        {/* Hata ayrı blokta; kısmi yanıt yukarıda korunur. */}
        {msg.status === 'error' && msg.errorMessage && (
          <div className="mt-1.5 flex items-start gap-1.5 rounded border border-fn-red-line bg-fn-red-tint px-2 py-1 text-[11px] text-fn-red-ink">
            <AlertTriangle size={11} className="flex-shrink-0 mt-0.5" aria-hidden="true" />
            <span className="break-words">{msg.errorMessage}</span>
          </div>
        )}
      </div>

      {proposal && msg.status === 'done' && (
        <AiEditCard
          proposal={proposal}
          applied={!!msg.applied}
          onApply={() => chat.apply(msg.id)}
          onShowDiff={() => onShowDiff(msg.id)}
          onReveal={(line) => chat.reveal(proposal.at.doc, line)}
        />
      )}

      {looked && looked.lines.length > 0 && msg.status !== 'streaming' && (
        <details className="text-[11px] text-tx-muted">
          <summary className="xc-focus cursor-pointer select-none rounded hover:text-tx-2">Şablonda {looked.lines.length} yere bakıldı</summary>
          <div className="mt-1 flex flex-wrap gap-1">
            {looked.lines.map((l, i) => (
              <button
                key={i}
                type="button"
                onClick={() => chat.reveal(looked.doc, l.start)}
                title="Editörde göster"
                className="xc-focus rounded border border-ui-line bg-ui-card px-1.5 py-0.5 text-tx-2 hover:bg-ui-hover"
              >
                {l.start}–{l.end}{l.label && ` · ${l.label}`}
              </button>
            ))}
          </div>
        </details>
      )}

      {msg.meta?.provider && (
        <span className="font-mono text-[10.5px] text-tx-subtle">
          {msg.meta.provider}{msg.meta.model ? ` · ${msg.meta.model}` : ''}{msg.meta.ms ? ` · ${msg.meta.ms}ms` : ''}
        </span>
      )}

      {/* Yalnız TAMAMLANMIŞ yanıtlarda: yarım yanıta verilen oy ölçümü kirletir. */}
      {msg.status === 'done' && msg.content.trim() !== '' && (
        <div className="flex flex-wrap items-center gap-1.5">
          <VoteButton msg={msg} vote="up" onVote={() => void chat.sendFeedback(msg.id, 'up')} />
          <VoteButton msg={msg} vote="down" onVote={() => void chat.sendFeedback(msg.id, 'down')} />
          {msg.feedback === 'down' && (
            <>
              <button
                type="button"
                onClick={() => chat.retry(msg.id)}
                disabled={chat.streaming}
                className={linkButtonCls}
                title="Aynı soruyu farklı bir yaklaşımla yeniden sor"
              >
                <RefreshCcw size={11} aria-hidden="true" /> Farklı yaklaşım dene
              </button>
              <button type="button" onClick={onAskForDetail} className={linkButtonCls} title="Neyin çalışmadığını yaz">
                <PencilLine size={11} aria-hidden="true" /> Detay vereyim
              </button>
            </>
          )}
        </div>
      )}
    </div>
  )
}

function Answer({ msg }: { msg: ChatMessage }) {
  const waiting = msg.status === 'streaming' && (
    <span className="flex items-center gap-1 text-tx-muted">
      <Loader2 size={12} className="animate-spin motion-reduce:animate-none" aria-hidden="true" /> {msg.progress ?? 'Yanıt hazırlanıyor…'}
    </span>
  )
  if (!msg.content) {
    if (msg.status === 'streaming') return waiting
    if (msg.status !== 'cancelled') return <span className="text-tx-subtle">—</span>
  }
  return (
    <>
      {msg.content && <MarkdownMessage text={msg.content} />}
      {msg.status === 'streaming' && <div className="mt-1.5 text-[11.5px]">{waiting}</div>}
      {msg.status === 'cancelled' && (
        <div className="mt-1.5 flex items-center gap-1 text-[11.5px] text-tx-muted">
          <StopCircle size={11} aria-hidden="true" /> {msg.content ? 'İptal edildi — yanıt yarım' : 'İptal edildi'}
        </div>
      )}
    </>
  )
}

function VoteButton({ msg, vote, onVote }: { msg: ChatMessage; vote: 'up' | 'down'; onVote: () => void }) {
  const on = msg.feedback === vote
  const Icon = vote === 'up' ? ThumbsUp : ThumbsDown
  const label = vote === 'up' ? 'İşe yaradı' : 'İşe yaramadı'
  const onCls = vote === 'up' ? 'border-fn-green-line bg-fn-green-tint text-fn-green-ink' : 'border-fn-red-line bg-fn-red-tint text-fn-red-ink'
  return (
    <button
      type="button"
      onClick={onVote}
      disabled={on}
      aria-pressed={on}
      title={label}
      aria-label={label}
      className={`xc-focus h-7 w-7 flex items-center justify-center rounded-md border text-[11px] transition-colors ${
        on ? onCls : 'border-field-line text-tx-muted hover:bg-ui-hover hover:text-tx'
      }`}
    >
      <Icon size={12} aria-hidden="true" />
    </button>
  )
}
