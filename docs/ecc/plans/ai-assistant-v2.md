# Plan — AI Asistan V2 (şablonu gerçekten okuyan, değişikliği yerine koyan asistan)

> Durum: **uygulandı** · Tarih: 2026-12-27 · Sürüm: 2.2.0
> İlgili: ADR 010 (karar), `docs/ecc/architecture/ai-system.md` (güncel yapı), ADR 007/008

## Amaç

Kullanıcı şablonunu açıp düz Türkçe bir istek yazdığında ("KDV oranı kolonunu kaldır", "iskonto neden
görünmüyor?") asistan **o şablonda** doğru yeri bulsun, değişikliği üretsin, derleyip denetlesin ve
kullanıcı tek tıkla editöre uygulasın.

Kapsam dışı: görsel tasarım değişikliği (panelin görünümü korunur), ghost-text, editörsüz ekranlar.

---

## 0. Neden çalışmıyordu? (2.1.5)

| # | Bulgu | Sonuç |
|---|---|---|
| N1 | Ollama yolunda `XsltSummarizer` gerçek GİB şablonunda (110–392 KB, tek dev `match="/"`) hedef satırları modele göndermiyor. 236 denemenin 12'sinde hedef satır prompt'a girdi. | Model değişecek yeri göremiyor; hangi model olursa olsun uyduruyor. |
| N2 | Gemini yolu dosyanın tamamını yolluyor: soru başına ~96.000 token. Ücretsiz katmanın sınırı dakikada 250.000. | Uygulama genelinde dakikada 2 soru. Aşınca istek Ollama'ya düşüyor, o da N1'e takılıyor. |
| N3 | `gemini-2.5-flash` 1 Aralık 2026'da kapandı; istekler Google tarafında `gemini-3.5-flash-lite`'a yönleniyor. | Ayardaki model adı artık gerçek değil. |
| N4 | Model bütün bloğu yeniden yazıyor, istemci bloğu imzasından (`match`/`select`/`test`) arıyor. Tablo satırlarının ve hücrelerin çoğunda imza yok. | Doğru cevap bile "Otomatik uygulanamadı" ile bitiyor. |
| N5 | `TextFold` büyük `İ` harfini katlamıyor; XML yalnız imleç çevresinden kırpılıyor. | "İskonto", "İrsaliye" gibi sözcükler eşleşmiyor; sorulan alan XML kesitinde olmayabiliyor. |
| N6 | Ollama yanıt başlıklarını ilk token'la gönderiyor; 3–10 sn'lik bağlantı süresi modelin yüklenmesini ve uzun bağlamın okunmasını kapsamıyor. | Yerel istek daha cevap başlamadan "sunucuya ulaşılamadı" diye kesiliyor. |

**Sonuç:** asıl sorun yapı. Model tek başına değiştirilirse N1, N2 ve N4 aynen kalır.

---

## 1. Yeni akış

```
istek ─► sunucu yeri bulur ─► model yalnız değişen satırları yazar ─► sunucu uygular + derler
              │ (10–45 ms)            │ (~9.000 token)                        │
              │                       └─ "NEED: 640-720" → ek satır verilir   ├─ hata → modele geri (en çok 2)
              └─ bulunamazsa şablon haritası gider                            └─ tamam → değişiklik kartı
```

1. **Yer bulma (modelsiz).** Şablon tek geçişte indekslenir. İstekteki sözcükler Türkçe kök, UBL-TR sözlüğü,
   ekrandaki etiket ve XPath üzerinden satırlara eşlenir. Tablo kolonunda başlık ve değer hücresi birlikte bulunur.
2. **Dar bağlam.** Modele şablonun iskeleti, ilgili satırlar (gerçek satır numarasıyla) ve XML'in alan listesi gider.
   Gömülü görsel ve script'ler yer tutucuya döner.
3. **Kısa düzenleme blokları.** `SEARCH/REPLACE`, `DELETE`, `INSERT AFTER`, `MOVE`, `REPLACE ALL`. Model blok kopyalamaz.
4. **Uygula ve denetle.** Sunucu blokları yerine koyar (girinti ve satır sonu korunur, belirsiz blok uygulanmaz),
   `IXsltExecutionService` ile derler. Hata varsa modele geri verir. Derlemenin göremediği durumlar (kayan kolon,
   yarım yer değiştirme, yeni bir koşula bağlanan ya da değeri boşalan bölüm) ayrıca denetlenir.
5. **Onay kullanıcıda.** Panel "3 yerde değişiklik · derlendi" kartını gösterir; fark penceresi ve "Editöre uygula" kalır.

Aynı akış Gemini ve Ollama için ortaktır; sağlayıcı yalnız metin taşır.

---

## 2. Ölçümler

**Hedef satır modele ulaşıyor mu?** (e-Fatura ve e-İrsaliye GİB şablonları, 236 deneme)

| Yapı | Ayar soruları | Ayrı tutulan sorular |
|---|---|---|
| 2.1.5 (Ollama yolu, 64K bütçe) | 7 / 123 | 5 / 113 |
| 2.2.0 | 123 / 123 | 110 / 113 (ilk ölçüm 102; kalan 3'ü "tutarlardaki TL'yi ₺ yap" isteğinin farklı yazımları) |

2.1.5'in Gemini yolu dosyanın tamamını yolladığı için hedefi görüyor, ama N2 ve N4'e takılıyordu.

**Uçtan uca** (iste → uygula → derle → faturayı bas → sonucu denetle), `gemini-3.5-flash-lite`:

| Görev grubu | Sonuç | Not |
|---|---|---|
| Düzenleme (43) | 43 / 43 | Cevaplar son koda yeniden oynatıldı. Araç 42 saydı; E02'nin denetimi yanlıştı, çıktı ayrıca basılıp doğrulandı |
| Soru (9) | 9 / 9 | Cevaplar son koda yeniden oynatıldı |
| Sonradan yazılan istekler (14) | 12 / 14 | İlk koşuda 11. "Banka bilgilerimizi ekle" yazıyı başka bir alanın koşuluna koyuyordu; denetim eklendi, yeniden koşuda geçti. Kalanlar aşağıda |
| Taşıma ve yer değiştirme (6) | 6 / 6 | Tek koşu; cevaplar son koda yeniden oynatıldı |

**Geçmeyen iki istek:** "Miktar ve birim fiyat kolonlarının yerini değiştir" (aralarında başka kolon var; model yalnız birini taşıyor, kolonlar kaymıyor
ama tam yer değişmiyor) ve "Toplamlara KDV Matrahı satırı ekle" (model satırın şablonda koşullu olarak zaten bulunduğunu söylüyor).

Kural eklendikçe kayıtlı model cevapları yeni koda yeniden oynatıldı: önce doğru olan hiçbir görev bozulmadı.

Soru başına ortalama ~6.600 token girdi (2.1.5'te ~96.000), 1,04 tur. Tek istek 1–3 sn; ücretli katmanda soru başına ~0,002 $.

### 2.1 Yerel model

GTX 1080 (8 GB) üzerinde `qwen3.5:9b`, 72 görevin tamamı: 48 doğru (düzenleme 26 / 43, soru 8 / 9, sonradan yazılanlar 9 / 14, taşıma 5 / 6);
cevap süresi ortanca 17 sn, ortalama 25 sn. Denenen diğer yerel modeller (`gemma4:e4b`, `mimo-v2.6:9b`, `qwen3.5:4b`) ilk karşılaştırmada bunu geçmedi.
24 yanlışın 7'si derlenmiyor (kart "Şablon derlenmiyor" der, tek tıkla uygulanmaz), 4'ünde öneri yok; kalan 13'ü derlenen ama istenen sonucu vermeyen
cevap. Yerel model yedek olarak iş görür, sonucu önizlemeden kontrol edilmelidir; asıl sonuç Gemini iledir.

---

## 3. Kararlar

| # | Konu | Öneri | Durum |
|---|---|---|---|
| K1 | Gemini modeli | Birincil `gemini-3.5-flash-lite`; son düzeltme turunda ya da kullanıcı "Farklı yaklaşım dene" derse `gemini-helium` | kabul |
| K2 | Sağlayıcı sırası (`auto`) | Gemini → Ollama. Boyut eşiği (`LargeXsltGeminiThresholdChars`) kalkar | kabul |
| K3 | Ollama modeli | `qwen3.5:9b` (Ollama ≥ 0.40, ~8 GB ekran belleği) | kabul |
| K4 | XML'den modele giden veri | Yalnız alan yolu + maskeli değer (ad, VKN, tutar, adres gitmez) | kabul |
| K5 | Geçmiş örnek enjeksiyonu | Kapatılır (eski blok biçimini öğretir); geri bildirim toplamaya devam eder | kabul |
| K6 | Günlük kota hesabı | Kullanıcının gördüğü metin + düzenleme metni; düzeltme turları sayılmaz | kabul |
| K7 | Yedeğe düşme | Kullanıcıya görünür ("Gemini kotası doldu, yerel modelle yanıtlandı") | kabul |

---

## 4. Tasarım

Uygulanan yapı `docs/ecc/architecture/ai-system.md` içinde anlatılıyor; burada tekrarlanmaz.

---

## 5. Dalgalar

| Dalga | İş | Bitti sayılması için |
|---|---|---|
| 1 | Çekirdek: `Source`, `Retrieval`, `Edits` + testler | Yer bulma testi ≥ 230 / 236; uygulayıcı ve maskeleme testleri yeşil |
| 2 | Oturum, sağlayıcılar, uç, ayarlar | Sahte sağlayıcıyla onarım / ek satır / yedeğe düşme testleri; uçtan uca ölçüm ≥ 36 / 39 |
| 3 | Panel, kart, fark penceresi | Tarayıcıda: sor → kart → uygula → önizleme; şablon değişince uygulamıyor |
| 4 | Eski yapının silinmesi, dokümanlar, ADR 010, sürüm 2.2.0 | Tüm testler + `dotnet format` + lint/build yeşil |

Her dalga sonunda `reviewer`; 1, 2 ve 3'te ayrıca `security-reviewer`.

**Test kapsamı (yalnız kritik):** uygulayıcı (şablonu bozma), maskeleme (veri sızması), yer bulma regresyonu, oturum onarım turu.

---

## 6. Bilinen sınırlar

- Aynı yazı farklı koşullar altında birkaç kez geçiyorsa model bazen yalnız birini değiştirir; kart hangi satırların değiştiğini gösterir.
- "Baştan yeni bir tasarım yap" gibi bütün şablonu ilgilendiren istekler bu akışın hedefi değil.
- Yerel modelin hızı donanıma bağlı; ekran kartı olmayan sunucuda dakikalar sürebilir (§2.1).

## 7. Geri dönüş

Değişiklik veritabanı şemasına dokunmaz. Sorun olursa `/admin/ai`'dan asistan kapatılır ya da 2.1.x sürümüne dönülür.
