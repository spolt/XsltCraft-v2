import { Check, Sparkles, X } from 'lucide-react'
import AiDiffView from './AiDiffView'

interface Props {
  original: string
  modified: string
  /** Sunucu değişikliği derlerken hata buldu; uygulamak yine mümkün ama düğme bunu söyler. */
  failed: boolean
  onAccept: () => void
  onClose: () => void
}

/** Önerilen değişikliğin şablondaki farkı; değişmeyen bölümler katlanır. */
export default function AiApplyDialog({ original, modified, failed, onAccept, onClose }: Props) {
  return (
    <div className="fixed inset-0 z-50 flex items-center justify-center bg-black/60" onClick={onClose}>
      <div
        role="dialog"
        aria-modal="true"
        aria-labelledby="ai-diff-title"
        className="bg-ed-bg rounded-xl border border-ed-border w-[90vw] max-w-6xl h-[80vh] flex flex-col text-ed-text shadow-2xl"
        onClick={(e) => e.stopPropagation()}
      >
        <div className="flex items-center gap-2 px-4 py-3 border-b border-ed-border">
          <Sparkles size={16} className="text-ui-accent" aria-hidden="true" />
          <h2 id="ai-diff-title" className="text-sm font-medium">Önerilen değişiklik</h2>
          <div className="flex-1" />
          <button type="button" onClick={onClose} aria-label="Kapat" className="xc-focus rounded text-ed-muted hover:text-ed-text">
            <X size={16} aria-hidden="true" />
          </button>
        </div>

        <div className="flex-1 min-h-0">
          <AiDiffView original={original} modified={modified} collapseUnchanged />
        </div>

        <div className="px-4 py-3 border-t border-ed-border flex items-center gap-2">
          <span className="text-[11px] text-ed-muted">
            {failed ? 'Bu değişiklikle şablon derlenmiyor; uygularsanız hatayı elle düzeltmeniz gerekir.' : 'Sol: mevcut · Sağ: AI önerisi.'}
          </span>
          <div className="flex-1" />
          <button type="button" onClick={onClose} className="xc-focus px-3 py-1.5 text-xs rounded bg-ed-active hover:brightness-110 text-ed-text">
            Vazgeç
          </button>
          <button
            type="button"
            onClick={onAccept}
            className={`xc-focus px-3 py-1.5 text-xs rounded hover:brightness-110 text-on-fn flex items-center gap-1 ${failed ? 'bg-fn-orange' : 'bg-fn-green'}`}
          >
            <Check size={12} aria-hidden="true" /> {failed ? 'Yine de uygula' : 'Editöre uygula'}
          </button>
        </div>
      </div>
    </div>
  )
}
