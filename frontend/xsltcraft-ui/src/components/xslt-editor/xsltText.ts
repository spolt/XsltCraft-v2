import xmlFormatter from 'xml-formatter'
import type { AiQuestion } from '../ai/AiAssistantPanel'
import type { ProblemItem } from './ProblemsPanel'

/** Kaydedilmemiş XSLT varken sayfadan ayrılma sorusu. */
export const LEAVE_CONFIRM = 'Kaydedilmemiş değişiklikler var. Sayfadan ayrılmak istediğinize emin misiniz?'

/** Tema taslağı kaydında 409. Yenileme önerilmez: yenilemek taslağı siler, indirilen dosya bu ekranda geri yüklenemez. */
export const SAVE_CONFLICT_MESSAGE = 'Şablon siz düzenlerken değiştirildi. Çalışmanızı kaybetmemek için XSLT\'yi indirin; ardından Şablonlarım\'dan şablonu açıp değişiklikleri uygulayın.'

/** DOMParser parsererror çıktısından satır/kolon çıkarır. */
export function extractXmlParseErrors(xml: string): XmlParseError[] {
  return xmlParseErrorsOf(new DOMParser().parseFromString(xml, 'text/xml'))
}

export interface XmlParseError { message: string; line: number | null; column: number | null }

/** Ayrıştırılmış belgedeki hata (varsa); `extractXmlParseErrors`'ın belge alan hâli. */
export function xmlParseErrorsOf(doc: Document): XmlParseError[] {
  const err = doc.querySelector('parsererror')
  if (!err) return []
  const raw = (err.textContent ?? 'XML ayrıştırma hatası').replace(/\s+/g, ' ').trim()
  const lineMatch = /line\s*(?:number)?\s*[:\s]\s*(\d+)/i.exec(raw)
  const colMatch = /column\s*(\d+)/i.exec(raw)
  return [{
    message: raw,
    line: lineMatch ? Number(lineMatch[1]) : null,
    column: colMatch ? Number(colMatch[1]) : null,
  }]
}

// İlk satırda XML bildirimi (`<?xml version="1.0" encoding="UTF-8"?>`) var mı?
// Eksikse problem panelinde gösterilecek hata öğesini döndürür.
export const XML_DECL_FIX = '<?xml version="1.0" encoding="UTF-8"?>'

// UBL faturaları genelde tek satıra minify edilmiş gelir; Monaco bunu tek dev satır
// olarak sarmalayınca okunamaz hâle gelir. "Minify edilmiş" sayılma ölçütü: kayda değer
// boyutta olup ya birkaç satırdan ibaret ya da satır başına ortalama çok uzun olması.
export function looksMinified(xml: string): boolean {
  if (xml.length < 2_000) return false
  const lineCount = xml.split('\n').length
  return lineCount <= 3 || xml.length / lineCount > 400
}

// Görüntüleme için pretty-print eder. HAM `xmlContent`'e DOKUNMAZ: ham metin dönüşümün
// (ve XAdES imza sindirimlerinin) tek doğru kaynağıdır — girinti eklemek boşluk metin
// düğümleri yaratıp önizleme çıktısını değiştirebilirdi. Geçersiz XML'de ham metne düşer.
export function formatXmlForDisplay(xml: string): string {
  try {
    return xmlFormatter(xml, {
      indentation: '  ',
      collapseContent: true,
      lineSeparator: '\n',
    })
  } catch {
    return xml
  }
}

/** Hata konumunun iki yanından alınan XML miktarı (karakter). */
const XML_BEFORE = 1_200
const XML_AFTER = 800

function xmlAround(xml: string, line: number, column: number | null): string {
  const at = xml.split('\n', line - 1).reduce((sum, l) => sum + l.length + 1, (column ?? 1) - 1)
  return xml.slice(Math.max(0, at - XML_BEFORE), at + XML_AFTER)
}

/** Kural mesajındaki gerçek belge değerleri (VKN, fatura no, tutar) soruya yazılmaz; elle yazılan soru gibi maskelenmeden giderdi. */
function withoutValues(message: string): string {
  return message.replace(/'[^']*\d[^']*'/g, "'…'").replace(/\d[\d.,]{3,}/g, '…')
}

/**
 * Problem için AI'ya sorulacak soru. Şablondaki yeri asistan satır numarasından bulur; XML sorununda hatanın çevresi
 * seçim olarak eklenir (değerleri sunucu maskeler) ve satır yazılmaz: asistan satırı şablonda arardı.
 */
export function aiQuestionForProblem(problem: ProblemItem, xml: string | null): AiQuestion {
  if (problem.ruleId === 'XML_DECL_MISSING') return { text: `Şablonun ilk satırına \`${XML_DECL_FIX}\` bildirimini ekle.` }
  const message = `${problem.ruleName ?? 'Hata'}: ${problem.message}`
  if (problem.source === 'xslt') {
    const at = problem.line == null ? '' : ` (satır ${problem.line}${problem.column ? `:${problem.column}` : ''})`
    return { text: `${message}${at}\n\nŞablondaki bu hatayı düzelt.` }
  }
  return {
    text: `Belgenin XML'inde şu sorun var: ${withoutValues(message)}\n\nNe anlama geliyor ve nasıl giderilir?`,
    xmlSelection: xml && problem.line != null ? xmlAround(xml, problem.line, problem.column ?? null) : undefined,
  }
}

/**
 * Refactor sonucunu seçimin yerine yazar; satırın seçilmemiş kısmına dokunmaz. Seçim konumunda değilse (diyalog açıkken
 * compose metni kaydırdıysa) metinde tek geçiyorsa oraya yazar, bulunamaz ya da belirsizse null döner.
 */
export function replaceSelectionText(
  xslt: string,
  selection: string,
  position: { startLine: number; startColumn: number },
  replacement: string,
): string | null {
  const eol = xslt.includes('\r\n') ? '\r\n' : '\n'
  const doc = xslt.replace(/\r\n?/g, '\n')
  const selected = selection.replace(/\r\n?/g, '\n')
  const lineStart = doc.split('\n', position.startLine - 1).reduce((sum, line) => sum + line.length + 1, 0)
  let at = lineStart + position.startColumn - 1
  if (!doc.startsWith(selected, at)) {
    at = doc.indexOf(selected)
    if (at < 0 || at !== doc.lastIndexOf(selected)) return null
  }
  return (doc.slice(0, at) + replacement.replace(/\r\n?/g, '\n') + doc.slice(at + selected.length)).replace(/\n/g, eol)
}

export function xmlDeclarationProblem(xslt: string): ProblemItem | null {
  if (!xslt.trim()) return null
  const noBom = xslt.charCodeAt(0) === 0xfeff ? xslt.slice(1) : xslt
  const firstLine = noBom.split('\n', 1)[0]
  const hasDecl = /^\s*<\?xml\s+version\s*=\s*["'][^"']*["']/i.test(firstLine)
  if (hasDecl) return null
  return {
    source: 'xslt',
    ruleId: 'XML_DECL_MISSING',
    severity: 'error',
    ruleName: 'XML Bildirimi Eksik',
    message: `XSLT dosyasının ilk satırında XML bildirimi bulunmuyor. İlk satıra \`${XML_DECL_FIX}\` eklenmelidir.`,
    line: 1,
    column: 1,
  }
}

/** xsl:stylesheet / xsl:transform kök öğesinin version özniteliği (başlık çipi için). */
export function stylesheetVersion(xslt: string): string | null {
  const m = /<xsl:(?:stylesheet|transform)\b[^>]*?\bversion\s*=\s*["']([^"']+)["']/.exec(xslt.slice(0, 20_000))
  return m ? m[1] : null
}

export function formatSize(text: string): string {
  const bytes = new Blob([text]).size
  return bytes < 1024 ? `${bytes} B` : `${Math.round(bytes / 1024)} KB`
}

// Snippet gövdesindeki Monaco yer tutucularını (${1:ad}, $1, $0) düz metne indirger.
export function snippetPlainText(body: string): string {
  return body.replace(/\$\{\d+:([^}]*)\}/g, '$1').replace(/\$\{\d+\}|\$\d+/g, '')
}
