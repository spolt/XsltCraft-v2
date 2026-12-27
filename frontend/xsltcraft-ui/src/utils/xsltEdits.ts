import type { AiEdit } from '../services/aiAssistantService'

export interface PlacedEdit { start: number; oldText: string; newText: string }

/**
 * Eski metindeki bir aralığın güncel metindeki yerini bulan işlev. İki metin arasındaki fark tek bölge sayılır:
 * öncesindeki konum aynı kalır, sonrasındaki kayar. Değişen bölgedeki aralık ancak metni iki metinde de tek geçiyorsa bulunur.
 */
function tracker(from: string, to: string): (start: number, length: number) => number | null {
  if (from === to) return (start) => start
  const shortest = Math.min(from.length, to.length)
  let prefix = 0
  while (prefix < shortest && from.charCodeAt(prefix) === to.charCodeAt(prefix)) prefix++
  let suffix = 0
  while (suffix < shortest - prefix && from.charCodeAt(from.length - 1 - suffix) === to.charCodeAt(to.length - 1 - suffix)) suffix++
  return (start, length) => {
    if (start + length <= prefix) return start
    if (start >= from.length - suffix) return start + to.length - from.length
    if (length === 0) return null
    const text = from.slice(start, start + length)
    const at = to.indexOf(text)
    const single = at >= 0 && at === to.lastIndexOf(text) && from.indexOf(text) === from.lastIndexOf(text)
    return single ? at : null
  }
}

/** Düzenlemeleri, hazırlandıkları metinden (`base`) güncel metne taşır; birinin yeri belirsizse hiçbiri verilmez. */
export function placeEdits(base: string, current: string, edits: AiEdit[]): PlacedEdit[] | null {
  const locate = tracker(base, current)
  const placed: PlacedEdit[] = []
  for (const { start, oldText, newText } of edits) {
    const at = locate(start, oldText.length)
    if (at === null || !current.startsWith(oldText, at)) return null
    // Yeni metin eskisiyle başlıyor ve orada zaten duruyorsa öneri uygulanmıştır; ikinci kez eklenmez.
    if (current !== base && newText.startsWith(oldText) && current.startsWith(newText, at)) return null
    placed.push({ start: at, oldText, newText })
  }
  placed.sort((a, b) => a.start - b.start)
  const overlaps = placed.some((p, i) => i > 0 && p.start < placed[i - 1].start + placed[i - 1].oldText.length)
  return overlaps ? null : placed
}

/** Yeni metin ve değişikliklerin ondaki satırları. */
export function applyEdits(current: string, placed: PlacedEdit[]): { doc: string; lines: number[] } {
  let doc = ''
  let cursor = 0
  const starts: number[] = []
  for (const { start, oldText, newText } of placed) {
    doc += current.slice(cursor, start)
    starts.push(doc.length + newText.length - newText.trimStart().length)
    doc += newText
    cursor = start + oldText.length
  }
  doc += current.slice(cursor)
  return { doc, lines: starts.map((at) => lineAt(doc, at)) }
}

/** Eski metindeki satırın güncel metindeki numarası; satır değiştiyse null. */
export function trackLine(from: string, to: string, line: number): number | null {
  if (from === to) return line
  let start = 0
  for (let i = 1; i < line; i++) {
    const end = from.indexOf('\n', start)
    if (end < 0) return null
    start = end + 1
  }
  const at = tracker(from, to)(start, 0)
  return at === null ? null : lineAt(to, at)
}

function lineAt(text: string, offset: number): number {
  let line = 1
  for (let at = text.indexOf('\n'); at >= 0 && at < offset; at = text.indexOf('\n', at + 1)) line++
  return line
}
