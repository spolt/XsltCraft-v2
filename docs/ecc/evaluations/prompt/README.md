# Prompt eval pack — AI asistanı

> Yer bulma, düzenleme yerleştirme ve maskeleme modelsiz olduğu için **blocking** unit/golden testlerle kilitlidir (`XsltCraft.Application.Tests/Ai`); `Category=Eval`'e (non-blocking) taşınmaz. Gerçek modelle uçtan uca ölçüm API anahtarı ve kota ister, CI'da koşmaz. Mimari: `docs/ecc/architecture/ai-system.md`.

## Mevcut koruma

| Test | Neyi kilitler |
|------|---------------|
| `Retrieval/XsltLocatorTests` | Türkçe istek → şablondaki doğru satırlar; tablo kolonunda başlık + değer hücresi |
| `Edits/EditBlockParserTests` | Modelin yazdığı blokların tanınması (eksik kapanış, kod çiti, bölünmüş işaret) |
| `Edits/EditApplierTests` | Blokların yerleştirilmesi: değişen yer dışında tek bayt oynamaz, belirsiz blok uygulanmaz |
| `Edits/MoveResolverTests` | Taşımada satır/hücre bütünlüğü, koşul, döngü ve XPath bağlamı |
| `Assistant/AssistantSessionTests` | Uçtan uca akış (sahte model, gerçek derleme): düzeltme turu, ek satır, yedeğe geçme, yarım öneri, karekod verisinin korunması |
| `Assistant/AssistantPromptGoldenTests` | Modele giden mesajların tamamı — Verify golden snapshot |
| `Retrieval/XmlPrivacyTests` | XML değerleri modele açık gitmez |
| `Source/HostileSourceTests` | Bozuk ya da kötü niyetli girdide dizinleme sınırları |

## Kurallar

1. Yer bulunamayan bir istek görüldüyse önce `XsltLocatorTests`'e ekle, sonra `UblLexicon` / `TurkishText` / `XsltLocator`'ı düzelt.
2. Derlenen ama yanlış sonuç veren öneri görüldüyse `EditEvaluator` ya da `MoveResolver`'a denetim + test ekle.
3. Prompt değiştiyse `AssistantPromptGoldenTests` snapshot'ını **bilinçli** güncelle (`.received` → `.verified`).
4. Model adı değişince önce birkaç gerçek istekle dene: bir yazıyı değiştir, bir satırı ve bir kolonu kaldır, iki kolonun yerini değiştir, "bu değer nereden geliyor?" diye sor. Bugünkü modellerin sonuçları `docs/ecc/plans/ai-assistant-v2.md` §2'de; onları üreten ölçüm aracı depoda değildir.
