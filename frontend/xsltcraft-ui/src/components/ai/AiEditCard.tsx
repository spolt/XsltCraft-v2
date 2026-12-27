import { useState } from 'react'
import { AlertTriangle, Check, GitCompare, Wand2 } from 'lucide-react'
import type { EditProposal } from '../../hooks/useAiChat'
import type { AiEdit, AiEditCheck } from '../../services/aiAssistantService'

interface Props {
  proposal: EditProposal
  applied: boolean
  onApply: () => void
  onShowDiff: () => void
  /** Satırı editörde gösterir. */
  onReveal: (line: number) => void
}

const VISIBLE_EDITS = 4
const VISIBLE_LINES = 4
/** Kartta kesilmeden görünen yaklaşık satır uzunluğu ve değişen yerin önünde bırakılan metin. */
const LINE_CHARS = 48
const KEEP_BEFORE_CHANGE = 16

const CHECK: Record<AiEditCheck, { label: string; tone: string; Icon: typeof Check }> = {
  compiled: { label: 'Derlendi, hata yok', tone: 'text-fn-green-ink', Icon: Check },
  failed: { label: 'Şablon derlenmiyor', tone: 'text-fn-orange-ink', Icon: AlertTriangle },
  skipped: { label: 'Derleme denenemedi', tone: 'text-tx-muted', Icon: AlertTriangle },
}

const primaryCls =
  'xc-focus flex h-[28px] items-center gap-1.5 rounded-md bg-ui-accent px-3 text-[12px] font-semibold text-ui-accent-fg transition-[filter] hover:brightness-110'
const secondaryCls =
  'xc-focus flex h-[28px] items-center gap-1.5 rounded-md border border-field-line bg-ui-card px-2.5 text-[12px] text-tx-2 transition-colors hover:bg-ui-hover'

/** Asistanın önerdiği değişiklikler: satırı, eskisi/yenisi, derleme sonucu ve uygulama düğmeleri. */
export default function AiEditCard({ proposal, applied, onApply, onShowDiff, onReveal }: Props) {
  const [expanded, setExpanded] = useState(false)
  const { edits, at, verified, warnings } = proposal
  const check = CHECK[verified]
  const failed = verified === 'failed'
  const shown = expanded ? edits : edits.slice(0, VISIBLE_EDITS)

  const diffButton = (
    <button type="button" onClick={onShowDiff} className={failed ? primaryCls : secondaryCls}>
      <GitCompare size={13} aria-hidden="true" /> Farkı gör
    </button>
  )

  return (
    <section aria-label="Önerilen değişiklik" className="w-full overflow-hidden rounded-lg border border-ui-line bg-ui-card">
      <div className="flex flex-wrap items-center gap-x-2 border-b border-ui-line bg-ui-side px-2.5 py-1.5 text-[11.5px]">
        <span className="font-semibold text-tx">{edits.length} değişiklik</span>
        <span className={`ml-auto flex items-center gap-1 ${check.tone}`}>
          <check.Icon size={12} aria-hidden="true" /> {check.label}
        </span>
      </div>

      <ul className="m-0 list-none divide-y divide-ui-line p-0">
        {shown.map((edit, i) => (
          <li key={edit.start}>
            <button
              type="button"
              onClick={() => onReveal(at.lines[i])}
              title="Editörde göster"
              className="xc-focus block w-full px-2.5 py-1.5 text-left transition-colors hover:bg-ui-hover"
            >
              <span className="block text-[11px] text-tx-muted">satır {at.lines[i]}</span>
              <EditLines edit={edit} />
            </button>
          </li>
        ))}
      </ul>
      {edits.length > VISIBLE_EDITS && (
        <button
          type="button"
          onClick={() => setExpanded((e) => !e)}
          aria-expanded={expanded}
          className="xc-focus w-full border-t border-ui-line px-2.5 py-1.5 text-left text-[11.5px] text-ui-ink hover:bg-ui-hover"
        >
          {expanded ? 'Daha az göster' : `${edits.length - VISIBLE_EDITS} değişiklik daha`}
        </button>
      )}

      {warnings.map((warning) => (
        <p key={warning} className="m-0 flex items-start gap-1.5 border-t border-fn-orange-line bg-fn-orange-tint px-2.5 py-1.5 text-[11.5px] text-fn-orange-ink">
          <AlertTriangle size={12} className="mt-0.5 flex-none" aria-hidden="true" />
          <span className="min-w-0 break-words">{warning}</span>
        </p>
      ))}

      <div className="flex flex-wrap items-center gap-1.5 border-t border-ui-line p-2">
        {/* Derlenmeyen değişiklik tek tıkla uygulanmaz; farkı gören kullanıcı oradan uygulayabilir. */}
        {!failed && (
          <button type="button" onClick={onApply} className={primaryCls}>
            <Wand2 size={13} aria-hidden="true" /> {applied ? 'Tekrar uygula' : 'Editöre uygula'}
          </button>
        )}
        {diffButton}
        {applied && <span className="ml-1 flex items-center gap-1 text-[11.5px] text-fn-green-ink"><Check size={12} aria-hidden="true" /> Uygulandı</span>}
      </div>
    </section>
  )
}

function EditLines({ edit }: { edit: AiEdit }) {
  const { removed, added } = changedLines(edit)
  return (
    <span className="mt-0.5 block overflow-hidden rounded font-mono text-[11px] leading-[1.5]">
      <Lines sign="−" lines={removed} tone="bg-fn-red-tint text-fn-red-ink" />
      <Lines sign="+" lines={added} tone="bg-fn-green-tint text-fn-green-ink" />
    </span>
  )
}

function Lines({ sign, lines, tone }: { sign: string; lines: string[]; tone: string }) {
  const hidden = lines.length - VISIBLE_LINES
  return (
    <>
      {lines.slice(0, VISIBLE_LINES).map((line, i) => (
        <span key={i} className={`flex gap-1.5 px-1.5 ${tone}`}>
          <span className="flex-none select-none">{sign}</span>
          <span className="min-w-0 truncate whitespace-pre">{line}</span>
        </span>
      ))}
      {hidden > 0 && <span className={`block px-1.5 ${tone}`}>{sign} … {hidden} satır daha</span>}
    </>
  )
}

/** Yalnız değişen satırlar; ortak girinti ve gömülü görsel içeriği atılır. */
function changedLines(edit: AiEdit): { removed: string[]; added: string[] } {
  const split = (text: string) => text.replace(/[A-Za-z0-9+/]{120,}={0,2}/g, '…').split(/\r?\n/).filter((line) => line.trim())
  const removed = split(edit.oldText)
  const added = split(edit.newText)
  while (removed.length > 0 && removed[0] === added[0]) { removed.shift(); added.shift() }
  while (removed.length > 0 && removed.at(-1) === added.at(-1)) { removed.pop(); added.pop() }
  const indent = Math.min(...[...removed, ...added].map((line) => line.length - line.trimStart().length))
  const trimmed = { removed: removed.map((line) => line.slice(indent)), added: added.map((line) => line.slice(indent)) }
  if (removed.length !== added.length) return trimmed
  const pairs = trimmed.removed
    .map((line, i) => focusOnChange(line, trimmed.added[i]))
    .filter(([before, after]) => before !== after)
  return { removed: pairs.map(([before]) => before), added: pairs.map(([, after]) => after) }
}

/** Uzun satırda ortak baş kısmı kısaltır; yoksa değişen yer kartın dışında kalır ve iki satır aynı görünür. */
function focusOnChange(before: string, after: string): [string, string] {
  let same = 0
  while (same < before.length && before[same] === after[same]) same++
  const from = same - KEEP_BEFORE_CHANGE
  return from > 0 && Math.max(before.length, after.length) > LINE_CHARS
    ? [`…${before.slice(from)}`, `…${after.slice(from)}`]
    : [before, after]
}
