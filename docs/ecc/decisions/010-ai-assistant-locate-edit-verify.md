# ADR 010 — AI asistanı: yeri sunucu bulur, model yalnız değişen satırları yazar, sonuç derlenerek denetlenir

**Durum:** Kabul edildi (2026-12-27) · İlgili: ADR 007 (motor yönlendirme), ADR 008 (worker izolasyonu) · Plan ve ölçümler: `docs/ecc/plans/ai-assistant-v2.md`

## Bağlam

Kullanıcı şablonunu açıp "KDV oranı kolonunu kaldır" yazdığında asistan çoğu zaman yeri bulamıyor, bulduğunda da önerisi uygulanamıyordu. Aynı dosyayı genel bir sohbet aracına yükleyen kullanıcı sonuç alabiliyordu. İnceleme nedenin model değil yapı olduğunu gösterdi:

- **Yerel modele giden özet hedef satırları içermiyordu.** GİB şablonları tek dev `match="/"` şablonundan oluşur (110–392 KB). Ölçümde 236 sorudan yalnız 12'sinde değişecek satır modele ulaştı.
- **Gemini yolu dosyanın tamamını yolluyordu:** soru başına yaklaşık 96.000 token. Ücretsiz katmanda dakikada iki soru sonra istek sessizce yerel modele düşüyordu.
- **Model bütün bloğu yeniden yazıyor, istemci bloğu `match`/`select`/`test` imzasından arıyordu.** Tablo satırlarının ve hücrelerinin çoğunda imza yoktur; doğru cevap bile uygulanamıyordu.
- **Denetim yoktu.** Derlenmeyen öneri kullanıcıya olduğu gibi gidiyordu.

## Karar

1. **Yer bulma modelsizdir.** Şablon tek geçişte dizinlenir (`XsltNodeIndex`; bozuk dosyada da çalışır). İstekteki sözcükler Türkçe kök, UBL-TR sözlüğü, ekrandaki etiket ve XPath üzerinden satırlara eşlenir (`XsltLocator`). Tablo kolonunda başlık ve değer hücresi birlikte bulunur.
2. **Modele dar bağlam gider:** şablonun iskeleti, ilgili satırlar gerçek numaralarıyla, XML'in alan listesi. XML değerleri maskelenir. Model başka satır isterse (`NEED: 640-720`) verilir.
3. **Model yalnız düzenleme bloğu yazar:** `SEARCH`, `DELETE`, `INSERT AFTER`, `MOVE`, `REPLACE ALL`. Yerleştirmeyi sunucu yapar (`EditApplier`, `MoveResolver`); yeri kesin olmayan blok tahminle uygulanmaz.
4. **Öneri kullanıcıya gitmeden denetlenir.** Değişmiş şablon `IXsltExecutionService` ile derlenir; kolonun kayması, taşınan bölümün bir koşula bağlanması ya da istenen yere varmaması, karekod verisinin silinmesi gibi derlemenin göremediği durumlar ayrıca aranır. Sorun varsa modele geri verilir (en çok iki tur, ikincisi güçlü modelle).
5. **Uygulama kullanıcıdadır.** İstemci konumlu düzenlemeyi (`start`, `oldText`, `newText`) o anki metne uygular; metin değişmişse uygulamaz.
6. **Akış sağlayıcıdan bağımsızdır.** `IAiAssistantProvider` yalnız metin taşır. `auto` tercihinde Gemini önce, yerel model yedektir; geçiş kullanıcıya bildirilir.
7. **Modeller:** `gemini-3.5-flash-lite`, düzeltme turunda `gemini-helium`; yerelde `qwen3.5:9b`. Üçü de ayardır.

## Sonuçlar

- **+** Hedef satır modele ulaşıyor: 236 sorunun 233'ünde. Soru başına girdi ~96.000 tokendan ~6.600 tokena indi.
- **+** Uçtan uca ölçümde (iste → uygula → derle → faturayı bas → sonucu denetle) 43 düzenlemenin 43'ü ve 9 sorunun 9'u doğru; istekler neredeyse hep tek turda bitiyor (ortalama 1,04 tur).
- **+** Model değiştirmek ayar değişikliğidir; yeni model kullanılmadan önce denenmelidir (`docs/ecc/evaluations/prompt/README.md`).
- **−** Yer bulma sözlüğü (`UblLexicon`, `TurkishText`) bakım ister: bulunamayan her istek `XsltLocatorTests`'e eklenmeli.
- **−** Her öneri bir ya da birkaç derleme demektir; bu yük worker havuzuna biner.
- **−** "Baştan yeni bir tasarım yap" gibi şablonun tamamını ilgilendiren istekler bu akışın hedefi değildir.
- **−** Yerel model ~8 GB ekran belleği ister; ekran kartı olmayan sunucuda bir cevap dakikalar sürebilir.

## Elenen alternatifler

| Alternatif | Neden elendi |
|---|---|
| Yalnız modeli değiştirmek | Hedef satır modele gitmediği ve öneri uygulanamadığı sürece hiçbir model sonuç vermez |
| Şablonun tamamını yollamak | Soru başına ~15 kat girdi; ücretsiz katmanda dakikada iki soru; yerel modelin bağlamına sığmaz |
| Vektör arama (embedding) | Ek model ve indeks yükü; satırlar arası benzerlik çok yüksek (yüzlerce benzer `tr`), etiket ve XPath eşlemesi ölçümde zaten yeterli |
| Birleşik fark (unified diff) biçimi | Küçük modeller satır sayılarını tutturamıyor |
| Modelin araç çağırarak dosyada gezinmesi | Yerel modellerde güvenilmez, tur sayısını ve süreyi artırıyor; `NEED` satırı aynı ihtiyacı karşılıyor |
| Geçmiş cevaplardan örnek göstermek | Eski blok biçimini öğretiyordu; geri bildirim toplanmaya devam eder, prompt'a girmez |
