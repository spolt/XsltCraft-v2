# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.0.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [2.2.0] - 2026-12-27

### Changed
- **AI asistan yeniden yapıldı** (ADR 010). Asistan açık şablonda istenen yeri artık sunucuda buluyor: iskelet, ilgili satırlar (gerçek satır numarasıyla) ve XML'in alan listesi modele gidiyor. Model yalnız değişen satırları yazıyor; sunucu bunları şablona yerleştirip derliyor, sorun varsa modele düzelttiriyor. Önceden büyük şablonlarda değişecek satırlar modele hiç ulaşmıyordu ve doğru cevap bile çoğu zaman uygulanamıyordu.
- **Değişiklik kartı**: her öneri kaç yerde değişiklik olduğunu, derlenip derlenmediğini ve satırları gösterir; satıra tıklayınca editörde o yere gidilir. "Editöre uygula" ya da "Farkı gör". Öneri beklenirken şablon değiştiyse öneri yeni metne yerleştirilir, yeri kalmadıysa uygulanmaz.
- **Taşıma ve yer değiştirme**: "Miktar ve birim fiyat kolonlarının yerini değiştir", "Notlar toplamların üstüne gelsin" gibi isteklerde bölüm aynen taşınır; koşulu ve değerleri korunur.
- **Modeller**: Gemini `gemini-3.5-flash-lite` (düzeltme turunda `gemini-helium`), yerel model `qwen3.5:9b`. Otomatik tercihte artık önce Gemini denenir, yerel model yedektir; geçiş kullanıcıya bildirilir. `gemini-2.5-flash` 1 Aralık 2026'da kapandı.
- **"Farklı yaklaşım dene"** güçlü modeli kullanır. Model geçici hata verirse istek bir kez kendiliğinden yinelenir.
- **Admin → AI Geri Bildirimleri**: oylar listelenmeye devam eder; cevapların prompt'a örnek olarak eklenmesi ("global yap") kaldırıldı.

### Added
- AI sorularında XML değerleri maskelenerek gönderilir; modele yalnız alan yolları ve değerin biçimi gider.
- **Karekod korunur**: "ETTN satırını kaldır" gibi istekler karekodun gizli verisine dokunmaz. Onu değiştirmek için istekte karekodu yazmak gerekir.
- Derlenen ama yanlış sonuç verebilecek öneriler (kayan kolon, başka bir koşulun içine eklenen yazı, istenmeden eklenen betik) kartta uyarıyla gösterilir.

### Fixed
- Model cevap üretemediğinde (kota dolu, sunucu kapalı) günlük AI soru hakkı artık harcanmaz.
- XSLT editöründe AI hakkı dolunca açılan "Pro'ya Geç", kaydedilmemiş değişiklik varsa önce sorar.
- AI cevabı beklenirken sayfadan çıkılırsa istek iptal edilir.

### Removed
- Şu ayarlar artık okunmuyor: `Ai:LargeXsltGeminiThresholdChars`; `Ai:Ollama` ve `Ai:Gemini` altındaki `RawXsltThresholdChars`, `MaxXsltChars`, `MaxXmlChars`; `Ai:Ollama:NumKeep` ve `Ai:Ollama:Vision*` (`VisionModel` hariç).

### Upgrade notes
- Sunucudaki `appsettings.*.json` ya da ortam değişkenlerinde `Ai` altında yazılı eski değerler (`Model`, `NumCtx`, `MaxTokens`, süreler) yeni varsayılanları ezer. En kolayı `Ai:Gemini` altında yalnız `Enabled` ve `ApiKey`, `Ai:Ollama` altında yalnız `BaseUrl` (kullanılıyorsa `VisionModel`) bırakmaktır.
- Yerel model için Ollama 0.40 veya üstü ve `ollama pull qwen3.5:9b` gerekir (~8 GB ekran belleği). Ekran kartı olmayan sunucuda yalnız Gemini kullanın.
- Veritabanı değişikliği yoktur.

## [2.1.5] - 2026-11-21

### Added
- **Şablonlarım — Seçilenleri indir**: toplu işlem çubuğunda yeni buton. Tek şablon seçiliyse doğrudan `.xslt`, birden fazlaysa sunucuda üretilen ZIP iner (`sablonlarim-YYYY-MM-DD.zip`; aktif klasörde `{klasör}-YYYY-MM-DD.zip`). Yalnız sahip olunan şablonlar indirilebilir; tek seferde en fazla 500 şablon (`POST /api/user-xslt-templates/download`).
- **Şablonlarım — Klasörü indir**: klasörün ⋮ menüsünden ve klasör açıkken araç çubuğundan klasördeki tüm şablonlar ZIP olarak iner (`GET /api/user-xslt-templates/folders/{id}/download`). Tümü / Favoriler / Paylaşılan görünümlerinde yoktur.
- **İndirme göstergesi**: ZIP hazırlanırken "ZIP hazırlanıyor (N şablon)…" (belirsiz çubuk), veri akarken yüzde; bitince "N şablon indirildi." bildirimi.
- **Şablonlarım — sayfalama**: liste sayfalara bölünür; sayfa boyutu kullanıcı seçimli (50 / 100 / 150 / 200, varsayılan 100, tarayıcıda hatırlanır). "Bu sayfadaki tüm şablonları seç" yalnız o sayfayı seçer; seçim sayfalar arasında korunur, klasör ya da arama değişince temizlenir.
- **Toplu taşıma tek istekte** (`POST /api/user-xslt-templates/bulk-move`).

### Changed
- **Klasör kapasitesi**: bir klasörde en fazla 500 XSLT şablonu olabilir. Taşıma, toplu taşıma ve klasöre toplu yükleme sınırı aşacaksa reddedilir (409 `folder_full`); arayüz işlem başlamadan uyarır, taşıma menülerinde dolu klasör "(dolu)" görünür. Mevcut büyük klasörler etkilenmez, yalnız yeni ekleme engellenir.
- **Seçim tavanı**: Şablonlarım'da en fazla 500 şablon seçilebilir.
- Şablon ZIP indirmeleri için kullanıcı başına dakikada 10 istek ve eşzamanlı tek indirme sınırı.

## [2.1.4] - 2026-11-17

### Added
- **Şablonlarım — toplu işlemlerde ilerleme**: toplu yükleme ve toplu sabit not parti parti çalışır; modalda işlenen şablon sayısı gösterilir, işlem sürerken pencere kapatılamaz.
- **Sabit not — belirsiz şablonlarda onay**: şablonda birden fazla eşit olasılıklı not alanı bulunursa şablon değiştirilmez ve sonuç penceresinde "Onay gerekli" görünür; "İlk bulunan not alanına ekle" ile kullanıcı onayıyla belgede önce gelen not alanı kullanılır (`resolveAmbiguous: "first"`, yeni durum `ambiguous`).

### Fixed
- **Sabit not — A5 / sayfalı / çift kopya şablonlar** (`FixedNoteInjector`, yeni `Xslt/NoteLoops/NoteLoopClassifier` + `NotesSectionLocator`, `FixedNoteSnippet`): Not döngüsünde filtre (`cbc:Note[not(contains(…))]`) bulunan ya da Notlar tablosu sayfalama koşulu (`$index = $count`) içinde olan şablonlarda "Not bölümü yok" dönüyordu. Notlar bölümü artık tablo bazında bulunur (genel not döngüsünü içeren tablo puanlanır; seçici not okumaları — ör. `contains(.,'!#INTERNET#')` —, değişkenlerdeki not döngüleri ve içerik koşullu bölümler hedef alınmaz) ve her belge kopyasında **Notlar tablosunun başına tek satır** eklenir (A5'te sayfa başına 2 kopya). Satır şablonun kendi not stilini kullanır; döngü içindeki not filtreleri satıra taşınmaz. Ekleme sonrası sonuç yeniden doğrulanır; tutmazsa şablon değişmez. Sonuç penceresinde kopya sayısı gösterilir ("Eklendi · 2 kopya").

### Changed
- **Sabit notun konumu**: not artık bulunan Notlar tablosunun en başına (başlık satırı varsa ardına) eklenir; önceden not döngüsünün hemen arkasına ekleniyordu. Kapsayıcısı olmayan, gövdeye yazılmış not döngülerinde not döngünün hemen önüne girer.

## [2.1.3] - 2026-11-11

### Changed
- **Kolay düzenle ↔ XSLT Editör geçişi**: üstteki mod anahtarına tıklandıktan sonra geçiş hazır olana kadar sayfanın üstünde saydam bir "Belge hazırlanıyor" katmanı görünür (taranan sayfa görseli, ilerleyen adımlar, ince ilerleme çizgisi). Alttaki sayfa görünür kalır ama tıklanamaz; hızlı geçişlerde yanıp sönmez. Editör'de kayıtlı şablon yüklenirken de "Şablon yükleniyor…" yazısı yerine aynı yükleme ekranı gösterilir.
- **Kolay düzenle — ilk önizleme**: belge açılırken önizleme alanında boş gri sayfa yerine "Belge hazırlanıyor" ekranı gösterilir; sağ üstteki "Yükleniyor" yazısı yalnız sonraki önizleme yenilemelerinde çıkar. İlk önizleme artık 1,2 sn beklemeden istenir.

## [2.1.2] - 2026-11-10

### Changed
- **XSLT Editör — Kolay düzenle öneri bandı** artık sürekli görünmüyor: sayfa açıldıktan sonra aşağı kayarak açılır, 10 saniye sonra kendiliğinden yukarı kayarak kapanır. Fare bandın üzerindeyken süre durur; X ile kapatma eskisi gibi kalıcıdır. "Hareketi azalt" tercihine uyar.

## [2.1.1] - 2026-11-09

### Fixed
- **Ana ekran: "Kolay düzenle ile aç" düz HTTP üzerinden açılan sitede "Açılıyor…"da takılı kalıyordu.** Belge kimliği yalnız güvenli bağlamda (HTTPS / localhost) bulunan `crypto.randomUUID()` ile üretiliyordu; HTTP'de hata veriyor ve sayfa değişmiyordu. Kimlik artık her ortamda çalışan ortak bir yardımcıyla (`utils/newId`) üretiliyor; açılış beklenmedik bir nedenle başarısız olursa buton eski haline döner ve hata bildirilir.

### Changed
- **Kolay düzenle yükleme ekranı**: belge hazırlanırken düz "Belge hazırlanıyor…" yazısı yerine taranan sayfa görseli, ilerleyen adımlar ("Şablon okunuyor" → "Düzenlenebilir alanlar çıkarılıyor" → "Kolay düzenle hazırlanıyor") ve ince bir ilerleme çizgisi gösterilir. Hızlı açılışlarda yanıp sönmez; "hareketi azalt" tercihine uyar.
- **Ana ekran — analiz göstergesi**: Kolay düzenle kartında "Dosya analiz ediliyor…" notu, soldan dolan çapraz çizgili bir bara dönüştü; açılış sırasında butonda dönen simge ve kart üstünde ince ilerleme çizgisi görünür.

## [2.1.0] - 2026-11-09

### Added
- **Kolay düzenle — kendi XSLT dosyanla**: ana ekrandaki "XSLT dosyanla çalış" panelinden XSLT yükledikten sonra **Kolay düzenle** ile **XSLT Editör** arasında seçim yapılır. Kolay düzenle kartı dosyada bulunan özellikleri (logo, imza / kaşe, banka / IBAN, sabit not) gösterir; dosya uygun değilse nedenini yazar ve Editör'ü önerir. XML isteğe bağlıdır; eklenmezse örnek fatura verisiyle önizlenir.
  - **Tek soru adımı**: dosyadaki görsellerin ne olduğu (firma logosu, imza / kaşe ya da tasarımın parçası) önerili olarak bir kez sorulur; seçimler sonra sağ paneldeki "Görsel seçimlerini değiştir" bağlantısıyla değiştirilebilir. Taşınamayan görsel için neden gösterilir.
  - **Dosyadaki logo/imza hazır gelir**: yeniden yüklemeden sürükle-bırakla başka bir konuma taşınır; görsel XSLT metninde yeni yerine yerleşir (betik gerekmez), boş konum kutusunu doldurur. Boyut ve hizalama ayarlanabilir, görsel kaldırılabilir. Taşınan görselin eski yeri boş konum olarak kalır; oraya başka bir görsel konabilir.
  - **Serbest görsel**: logo ve imzaya ek olarak bir görsel daha yüklenip istenen konuma yerleştirilebilir.
  - **Dosyadaki IBAN tablosu**: XSLT'de yazılı TR IBAN satırları tanınır; banka adı ve IBAN düzenlenebilir, aynı tabloya yeni satır eklenebilir, satırlar silinebilir. Tablo bulunamazsa XsltCraft'ın banka tablosu kullanılır.
  - **Kolay düzenle ↔ XSLT Editör geçişi**: yapılan ayarlar metne işlenerek Editör'e aktarılır; Editör'den de Kolay düzenle'ye dönülebilir. Editör, Kolay düzenle ile düzenlenebilecek alanlar bulunan dosyalarda kapatılabilir bir öneri bandı gösterir.
  - **Son kullanılan mod**: Şablonlarım'a kaydedilen dosya bir sonraki açılışta soru sorulmadan son çalışılan modda (Kolay düzenle ya da Editör) açılır.
  - Kolay düzenle **Pro ve üstü** üyeliklerde kullanılabilir; diğer kullanıcılar dosyalarını XSLT Editör'de düzenlemeye devam eder.
- **XSLT Editör — varsayılan XML**: XML yüklenmemişken "Varsayılan XML ile devam et" ile örnek fatura (irsaliye şablonunda örnek irsaliye) verisiyle çalışılabilir.

### Changed
- **Ana ekran**: "Çalışma alanı" başlığı kaldırıldı; dört kısayol kartı, "XSLT dosyanla çalış" paneli ve "Son düzenlenenler" listesi yeni, sade bir görünüme kavuştu. Son düzenlenenler satırları tür ve bağlam bilgisini (ör. "XSLT · Kolay düzenle") gösterir.
- **Veritabanı**: `UserXsltTemplates` tablosuna `LastEditMode` kolonu eklendi (migration `AddUserXsltTemplateLastEditMode`; mevcut kayıtlar `Editor`).

## [2.0.1] - 2026-11-02

### Changed
- **Arayüz teması adları**: "Kurumsal Lacivert" → "Safir", "Mor" → "Ametist". Renkler ve kayıtlı tema tercihleri değişmedi.

### Fixed
- **XSLT Editör: `version="2.0"` bildirip XSLT 1.0 gibi çalışan stylesheet'ler hata alıyordu.** Çok düğümlü `format-number()` 2.0.0'da `XPTY0004` veriyor, `value-of` tüm düğümleri birleştirerek çıktıyı değiştiriyordu. Ham XSLT artık tema hattıyla aynı kuralla seçiliyor: yalnız gerçekten 2.0 yapısı kullanan stylesheet Saxon'da çalışır, diğerleri .NET motorunda (izole worker) 1.x ile aynı çıktıyı verir.

## [2.0.0] - 2026-11-02

### BREAKING
- **Kaldırılan uçlar**: `POST /api/render/{templateId}` ve `POST /api/document/{layout}` (ikisi de zaten çalışmıyordu). Önizleme/indirme için `/api/preview/*` ve kullanıcı şablonu uçları kullanılır.
- **Önizleme uçları oturum istiyor**: `/api/preview`, `/api/preview/raw` ve `/api/preview/validate-xslt` artık `[Authorize]`; oturumsuz istek 401 alır. Güncelleme öncesinden açık kalan sekmeler sayfayı yenilemeli.
- **Yeni hata sözleşmesi**: hata gövdesi `{ error, line, column, kind, code, engine }`; HTTP kodları 400 (içerik hatası), 429 (meşgul / hız sınırı), 503 (motor meşgul ya da kullanılamıyor, `Retry-After` ile), 500. `validate-xslt` operasyonel hatalarda önceden 200 + `valid:false` dönerken artık 4xx/5xx döner.
- **XSLT tavanı 2.0**: XSLT 3.0 ve XPath 3.x yapıları önizlemede/doğrulamada `Unsupported` ile reddedilir.
- **Grid bağlamaları sınırlı**: grid bloklarının XPath'leri iki motorda da aynı sonucu veren XPath 1.0 alt kümesiyle ve maliyet kurallarıyla (`XPathPortability`: derinlik, yüklemde yukarı eksen + `//`, birleşim sayısı vb.) sınırlı. Kuralı geçemeyen blok tüm şablonu düşürmez; yerinde yer tutucuyla gösterilir ve yanıtın `warnings` alanında listelenir.
- **Boyut sınırları**: Raw XSLT 5 MB, XML 5 MB; `validate-xslt` 1 MB.
- **Docker / işletme**: backend publish RID'i `linux-x64`; imaj Saxon/IKVM worker'ı ile ~626 MB. Prod compose sertleştirildi (`cap_drop`, `pids_limit: 512`, `mem_limit: 5g`). **İşletme notu:** `update.sh` VPS'teki eski compose yedeğini geri yüklediği için compose değişiklikleri VPS'e **elle** işlenmelidir; aksi halde sertleştirme ve bellek sınırı devreye girmez. Aynı nedenle (`update.sh` `appsettings.Production.json` yedeğini de geri yükler) VPS'teki `appsettings.Production.json`'a `"Security": { "NonDumpable": true }` elle eklenmelidir; yoksa Api süreç belleği koruması (`PR_SET_DUMPABLE=0`) kapalı kalır.

### Security
- Hesap silme akışında depolama temizliği düzeltildi.
- XSLT işleme hattında güvenlik sertleştirmesi. `POST /api/preview/compose` için girdi sınırları ve eşzamanlılık sınırı eklendi (`Xslt:ThemeCompose:MaxConcurrent`; dolunca 429).

### Fixed
- **Admin: derlenemeyen ya da render edilemeyen tema yüklenebiliyordu.** Örneğin XSLT 2.0 fonksiyonu (`exists()`) kullanan bir tema "Başarısız" analizle kaydediliyor, kullanıcıya önizlenemeyen bir tema olarak sunuluyordu. Artık yüklenen tema (yeni ya da güncelleme) önce örnek fatura/irsaliye ile derlenip render ediliyor; başarısızsa yükleme 422 ile reddediliyor, mesajda hata ve — XSLT 2.0 fonksiyonu kullanıldıysa — önizleme motorunun XSLT 1.0 olduğu belirtiliyor. Kontrol, görsel/blok kararları sorulmadan önce yapılır. Daha önce bu şekilde kaydedilmiş temalar etkilenmez; admin silebilir.

### Added
- **Geliştirici Modu yeniden tasarımı**: XSLT Editör'ün araç çubuğu, önizleme paneli ve durum çubuğu; solda Tema Kullan benzeri Düzenle paneli (logo, imza, banka, sabit notlar, belge, snippet, ayarlar); örnek XML ile açılış; Şablonlarıma kaydet (sonraki kayıtlar aynı şablonu günceller); çıkış koruması; AI Asistan sekmesi; "Alanları göster" ile sürükle-bırak yerleşim. Tema Kullan ↔ Geliştirici Modu geçişlerinde varlıklar ve elle yapılan XSLT değişiklikleri, iki ekrandan çıkılana kadar bellek içi taslakta (`themeDraftStore`) korunur; Tema Kullan'ın önizleme, indirme ve kaydı bu değişiklikleri kullanır.
- **Tema Kullan — sabit notlar**: hazır temanın Notlar kutusuna "Notların üstü" (XML `cbc:Note` satırlarının hemen öncesi) ve "Notların altı" (kutunun sonu) için birer serbest metin notu eklenebiliyor; kalın / italik / altı çizili, yazı boyutu, renk, yazı tipi ve hizalama ayarlı, çok satırlı (≤500 karakter, ≤10 satır). Önizleme, indirilen XSLT ve kaydedilen şablon aynı birleştirme yolundan geçer; XSLT 1.0 ve 2.0 temalarda çalışır. Notlar alanı bulunamayan temalarda bölüm pasiftir (`notes-not-found`). Güvenlik: metin yalnız text node (kaçışlı, AVT/XPath değil), stil yalnız sunucu beyaz listesinden (`FixedNoteStyles`), sunucu doğrulaması (görünmez biçim karakterleri dahil), son adımda `XsltSafety.FindThreat`; çıktıya yorum yazılmaz.
- **XSLT Editör — tam ekran modu + yüzen mini önizleme**: araç çubuğunun sağ ucundaki büyüt butonu (ya da `Ctrl+Shift+F`) editörü tüm çalışma alanına yayar; kenar çubuğu gizlenir, sağ panel örtülür. Tasarımın canlı önizlemesi kodun üzerinde yüzen küçük bir pencerede (varsayılan 360×480, sağ üst) görünmeye devam eder: tutamaktan sürüklenir, sol-alt köşeden boyutlandırılır, çift tıkla varsayılana döner; önizleme pencere genişliğine sığdırılır ve tıkla→satıra git çalışır. Sağ paneldeki **Önizleme** sekmesine bitişik buton tek tıkla "tam ekran + mini pencere" açar. Açık/kapalı durumu, konum ve boyut `localStorage`'da kalıcıdır.
  - Moda girip çıkmak Monaco'yu remount etmez (geri-al geçmişi, imleç, kaydırma korunur); sağ panelin durumu (AI sohbeti, seçili sekme) korunur — ana önizleme hariç: çıkışta yeniden yüklenir, zoom/kaydırma sıfırlanır. Kısayol yalnız editör ekrandayken ve üzerinde diyalog yokken etkindir. "AI'ya sor" ve "XML satırına git" akışları moddan otomatik çıkar.
  - **Kod incelemesi sonrası düzeltmeler** (özellik yayımlanmadan önce; yayımlanmış bir sürümü etkilemedi):
    - `Ctrl+Shift+F` Kaydet / Kısayollar / Snippet / AI refactor diyaloğu açıkken de modu değiştiriyor ve odağı arkadaki Monaco'ya çekiyordu (sonraki tuşlar diyaloğun arkasında XSLT'yi düzenleyebiliyordu); yükleme ekranında da görünür etki olmadan modu çeviriyor ve olayı yutuyordu. Dinleyici artık yalnız editör ekrandayken ve üzerinde diyalog yokken kuruluyor (`useEditorMaximize({ shortcutEnabled })`).
    - Kısayollar diyaloğu (`ShortcutsDialog`) Dev Mode ile ortak olduğundan orada çalışmayan "Tam ekran editör" satırını gösteriyordu; satır artık yalnız XSLT Editör'de listeleniyor (`showMaximize`).
    - Varsayılan konumda Monaco bul kutusu (`Ctrl+F`, sağ üst) mini pencerenin tutamağını ve kapat/geri al butonlarını örtüyordu; varsayılan üst boşluk 8 → 44 px.
    - Sürükleme/boyutlandırma sırasında pencere alana sığmaz olup DOM'dan düşerse bırakma olayı kaçıyor, pencere geri geldiğinde gövdesi tıklanamaz kalıyor ve imleçle zıplıyordu; bitiş artık `lostpointercapture` ile de yakalanıyor, tuş basılı değilken gelen hareket sürüklemeyi sonlandırıyor.
    - Boş önizlemede (ör. derleme hatalı şablon) mini pencere ~1700 px'lik koyu bir kaydırma alanı gösteriyordu; artık "Henüz önizleme yok" yer tutucusu var ve 0 ölçülen içerik en küçük yüksekliğe düşüyor.
    - Mini pencere tercihi sayfa her açıldığında `localStorage`'a yeniden yazılıyor, başka sekmenin kaydını ezebiliyordu; artık yalnız kullanıcı değiştirdiğinde yazılıyor.
    - Erişilebilirlik: pencere kapatılınca / sağ panele geri alınınca odak `body`'ye düşmek yerine editöre dönüyor; yükleniyor ve hata göstergelerine `role="status"` + `aria-label` eklendi.

- **Hazır temalarda logo/imza konumu**: admin bir tema yüklediğinde sistem XSLT'yi analiz eder; zorunlu alanları (satıcı, GİB logosu, karekod, alıcı, fatura/irsaliye bilgileri, ETTN, kalemler, toplamlar, notlar) bulur ve bunlara göre logo/imza konulabilecek konumları çıkarır (ör. "Satıcı bilgilerinin üstü", "GİB logosunun altı", "Karekodun altı", "Alıcı bilgilerinin yanı", "Fatura bilgilerinin üstü", "Toplamların solu", "Notların altı/yanı"). Konumlar temaya boş, stilsiz işaretler (`data-xc-slot`) olarak yazılır; temada zaten `#company_logo`/`#imza` gibi bir alan varsa yeni işaret eklenmez, o alan benimsenir. İşaretli tema örnek fatura/irsaliye ile render edilerek doğrulanır: işaretler çıkarıldığında çıktı birebir aynı olmalı ve her konum tam bir kez görünmeli; QR, ETTN ve kök etiket bayt bayt korunur.
  - **Tema Kullan**: "Düzenle" açıkken konumlar önizlemede kesikli mavi kutular olarak görünür; logo/imza panelden ya da önizlemedeki görselin kendisinden sürüklenip bir kutuya bırakılır. Aynı seçim "Konum" listesinden de yapılabilir; boyut ve hizalama korunur (hizalama seçili konum içinde uygulanır). Hiçbir şey seçilmezse görünüm bugünküyle aynıdır (varsayılan konumlar eski alanlardır). Aynı konuma iki görsel alt alta yerleşir.
  - **Geliştirici Modu**: aynı "Konum" listesi (sürükle-bırak yok).
  - **Admin**: yüklemede temada önceden gömülü bir görsel bloğu (`DEV-MODE-OVERRIDES`) varsa sorulur — **Kaldır** ya da **Temanın parçası olarak koru** (görseller temaya statik olarak gömülür, o alanlar kullanıcıya konum olarak sunulmaz; tanınmayan blok yalnız kaldırılabilir). Yükleme sonrası ve tema satırındaki **Konumlar** düğmesiyle analiz raporu: bulunan zorunlu alanlar, sunulan konumlar, uyarılar ve konumların işaretlendiği önizleme.
  - **Temadaki gömülü görseller**: analiz temaya statik olarak gömülmüş görselleri de (ör. başlıktaki firma logosu, alıcı bilgilerinin yanındaki kaşe) bulur ve her biri için konumuna göre rol önerir (başlıkta → firma logosu; alıcı satırında ya da alt bölümde → imza/kaşe; çok büyük ya da yeri belirsiz → tasarımın parçası). `alt`/`id` dikkate alınmaz — gerçek temalarda kaşede `alt="company_logo"`, logoda `alt="E-fatura Logo"` sık görülür. GİB logosu, barkod/karekod hedefleri, korunan eski blok görselleri ve tekrarlanan bölümdeki görseller hariçtir. Yüklemede admin'e küçük resimleriyle sorulur (Firma logosu / İmza-kaşe / Tasarımın parçası, öneri seçili gelir). Logo/imza seçilen görselin **kendisi** konum olur ("Temadaki logonun yeri", "Temadaki imza / kaşenin yeri") ve o türün varsayılan konumudur: kullanıcı kendi görselini eklediğinde temadakinin yerini aynı kutuda alır (kutu boyutu korunur, görsel oranı bozulmadan sığar; boyut girilirse o uygulanır). Kullanıcı görselini başka bir konuma taşırsa temadaki görsel gizlenir ama yeri korunur — tasarım kaymaz; düzenlerken soluk görünür, geri sürüklenebilir. Görsel eklenmezse tema olduğu gibi görünür. Aynı rolde birden fazla görsel (ör. A5'te iki kopya sayfa) tek konumdur, hepsi birlikte değişir.
    - Admin her görsel için **"Temadaki görsel"** seçer: **Görünsün**, **Görünsün, kullanıcı kaldırabilsin** ya da **Temadan kaldır** (logo/imza için varsayılan; tasarım görselinde varsayılan Görünsün). "Temadan kaldır" görseli yüklemede temadan çıkarır, kimse görmez: logo/imzanın yalnız içeriği silinir (saydam 1×1 görsel), kutusu ve yeri kullanıcının görseli için konum olarak kalır — düzen kaymaz; tasarım görseli tamamen silinir. Kullanıcı kaldırabilsin seçilen görsel için Tema Kullan ve Geliştirici Modu'nda **"Temadaki görseli kaldır"** seçeneği çıkar: kullanıcı kendi görselini eklemeden temadakini kaldırabilir (yeri korunur; indirilen/kaydedilen şablona da yansır). İzin yalnız temada işaretlidir (`data-xc-removable`), betik izinsiz görseli gizlemez.
  - Önceden yüklenmiş temalar yeniden analiz edilmez; bugünkü gibi eski alanlarla çalışır — konum seçimi için admin temayı yeniden yükler.
  - **Kod/güvenlik incelemesi sonrası düzeltmeler** (özellik yayımlanmadan önce):
    - Eski tutucu id'si bir `<img>`'de olan temada (`<img id="company_logo">`) analiz bozuluyordu: görsel "logo" seçilince aynı elemana iki konum işareti yazılıp tema derlenemiyor (konum yok, varsayılan "Temadan kaldır" ile tema logosu da siliniyordu), "tasarım" seçilince kullanıcının logosu img'in içine eklenip görünmüyordu. `<img>`, `<br>` gibi boş elemanlar artık tutucu sayılmıyor; aynı elemana ikinci işaret yazımı reddediliyor; "koru" kararı img'e içerik yazmıyor; analiz edilmemiş eski temada yedek alan bir img ise kullanıcının görseli onun yerini alıyor.
    - Analiz başarısız olduğunda görsel kaldırma ya da önceki bloğu koruma kararı uygulanmış tema kaydedilebiliyordu (konumsuz ama logosu silinmiş ya da derlenemeyen tema). Artık bu durumda yükleme reddediliyor (422, analiz hatası ve ne yapılacağı mesajda); sunucunun değiştirdiği her tema kaydedilmeden önce yeniden taranıp derleniyor. Admin'in dosyası hiç değiştirilmediyse bugünkü gibi olduğu gibi kabul ediliyor.
    - Kullanıcının logosu hiçbir yere yerleşemediğinde (ör. o faturada çıkmayan koşullu bir konum) temadaki logo yine de gizleniyor, faturada hiç logo kalmıyordu; artık gizlenmiyor.
    - Compose isteğinde `null` liste elemanı ya da XML'de geçersiz karakter (banka adı/IBAN) 500 yerine 400 dönüyor; doğrulama `ThemeComposeRequestValidator`'a taşındı. Beyaz liste regex'leri satır sonu kaçağına kapalı (`$` → `\z`).
    - Tema Kullan önizlemesi: istek iptal edilip yenisi başlamadan girdi değişirse "yükleniyor" göstergesi takılı kalabiliyordu; iptal edilen isteğin geç gelen yanıtı ekrana yazılabiliyordu.
    - Tema Kullan önizlemesi iframe içeriği yenilenirken nadiren sayfanın tamamını boşaltıyordu (belge geçici olarak boşken düzenleme sınıfı atanıyordu).

### Changed
- Önizleme iframe'i tek bileşene (`ScaledPreviewFrame`) ve sandbox/başlık sabitleri tek dosyaya (`previewFrame.ts`) indirildi. Tıklama mesajı dinleyicisi artık `origin`'e ek olarak mesajın **kaynak çerçevesini** de doğruluyor.
- XSLT Editör — Yazdır: açık önizleme yokken (XML/AI sekmesi ya da mini pencere kapalı) sessizce hiçbir şey yapmak yerine uyarı gösteriyor.
- Kullanıcı logo/imza/IBAN bilgisini temaya ekleyen betik artık **tek kaynaktan** (sunucu, `POST /api/preview/compose`) üretiliyor: önizleme ile indirilen/kaydedilen XSLT aynı birleştirme kodundan geçer. Önceden önizleme (sunucu) ve indirme (istemci, iki sayfada kopya) ayrı kodlardı. Eski (v1) bloklu kayıtlı/indirilmiş şablonlar değişmeden çalışır; yeniden kaydedilince yeni biçime geçer.
- Logo/imza görselleri yalnız **PNG/JPEG**, en fazla 500 KB (SVG kaldırıldı); sunucuda içerikten doğrulanır. Görseller şablonu 150 KB'den fazla büyütürse uyarı gösterilir.
- `/api/preview/theme/{id}` ve `/api/preview/raw` artık logo/imza/IBAN parametresi almıyor (yalnız `xmlContent`). Tema Kullan, irsaliye temalarını örnek irsaliye XML'iyle önizler.
- Ham önizleme boyut hatası mesajı gerçek sınırı gösteriyor (5 MB; önceden yanlışlıkla "512 KB").
- **Migration**: `Templates.SlotCatalog` (jsonb, nullable) — `AddTemplateSlotCatalog`.
- Admin tema yükleme 409 yanıtı tek kodda birleşti: `upload_decision_required` — `overrides` (önceden gömülü blok; yoksa `null`) + `images` (temadaki görseller ve önerilen rol). Karar `existingOverrides` ve yeni `existingImages` (`logo,signature,design`, yanıttaki sırayla; logo/imzaya `:removable`, her role `:strip` eklenebilir, ör. `logo:strip,signature:removable,design`) form alanlarıyla gönderilir; `POST /api/preview/compose` yeni `hideThemeImages` (`logo`/`signature`) alanını alır; görsel sayısı tutmayan karar yeniden sorulur.
- GİB logosu tespitinde başlığı en yakın hücresinde taşıyan görsel önceliklidir (aynı büyük hücredeki firma logosu GİB logosu sanılmasın).

### Security
- **Önizlemede self-XSS kapatıldı**: tema önizlemesine logo/imza ekleyen sunucu betiği URL'yi tek tırnaklı bir JS dizesine ve `innerHTML`'e yalnız `\` ve `"` kaçışlayarak yazıyordu; özel hazırlanmış bir "görsel" önizleme iframe'inde (uygulama origin'i) betik çalıştırabiliyordu. Kod kaldırıldı; yeni betikte değerler JSON verisi olarak, beyaz listeden geçerek ve `<`, `>`, `&` içermeden gömülür, DOM'a yalnız özellik ataması ile yazılır.
- **`GET /api/preview/theme/{id}/xslt-content`** yalnız yayınlanmış hazır temaları döndürüyor; önceden herhangi bir şablonun saklı XSLT'si oturumsuz okunabiliyordu. Ücretli tema kapısı ortak `IThemeAccessGuard`'a taşındı (compose da kullanıyor).
- Compose ucu oturum ister, hız sınırlıdır (kullanıcı başına 60/dk) ve istek boyutu sınırlıdır.

### Tests
- `e2e/editor-maximize.spec.ts`: remount yok, tek-iframe değişmezi, sürükleme + kalıcılık, kısayol, sekme çubuğu butonu. İnceleme sonrası sabit piksel beklentileri ölçülen değerlerden türetilir hale getirildi; panel grubu kütüphanenin iç `data-group` özniteliği yerine kendi kimliğiyle (`xslt-editor-panels`) seçiliyor.
- `Application.Tests/ThemeSlots` (55 test): beş gerçek tema fixture'ında (GİB e-Fatura/e-Arşiv/genel, e-İrsaliye, örnek tema; gömülü görseller 1×1 PNG ile temizlendi) beklenen konumlar ve varsayılanlar, render eşdeğerliği, QR/ETTN/kök etiket bütünlüğü, idempotentlik; eski blok koru/kaldır; birleştirici güvenliği (SVG, `</script>`, bozuk işaretler, banka kaçışı); yükleme akışı; kaynak konum haritası. `.gitignore`'a fixture istisnası eklendi.
- `e2e/theme-compose.spec.ts`: gerçek tarayıcıda yuvaya yerleşim, eski alana düşme, banka kaçışı, SVG reddi, oturumsuz ret (`E2E_API_URL` ile API adresi değiştirilebilir); temadaki görselin yerinde değişmesi (kutu korunur), başka yere taşınınca gizlenmesi, görsel eklenmezse dokunulmaması, görselsiz kaldırmanın yalnız izinli görselde uygulanması.
- `Application.Tests/ThemeSlots` inceleme düzeltmeleri (+16): img tutucu senaryoları, ikinci işaret reddi, başarısız analizde karar reddi ve son kapı, `ThemeComposeRequestValidatorTests`, satır sonlu data URL/konum kimliği. e2e: yerleşemeyen logo temadakini gizlemez, eski temada img yedek alanın yerine geçme.
- `Application.Tests/ThemeSlots/ThemeImageSlotTests` (+14): firma temalarının yapısını taşıyan sentetik bir tema (`ThemeFixtures.CompanyImagesTheme`, müşteri verisi yok) ile logo + kaşe tespiti ve önerisi, GİB logosu/barkod hariç tutma, işaretlenen görsellerin varsayılan konum olması, render eşdeğerliği, idempotentlik, aynı rolün tek yuvası, döngüdeki/dinamik görsellerin atlanması, yükleme kararı akışı, birleştiricinin varsayılanı.

### XSLT motoru

Kararlar: [ADR 007](./docs/ecc/decisions/007-xslt-engine-routing.md) (motor yönlendirme), [ADR 008](./docs/ecc/decisions/008-xslt-worker-isolation.md) (worker izolasyonu).

#### Added
- **XSLT 2.0 önizleme ve doğrulama** (Saxon-HE 12.10, IKVM üzerinden): GİB `general.xslt` gibi `exists()` ve character-map kullanan temalar artık render ediliyor.
- **İzole worker süreç havuzu**: kullanıcı XSLT'si API sürecinde değil, ayrı ve sınırlandırılmış worker süreçlerinde çalışır; çöken/donan worker API'yi etkilemez, havuz yeniden başlatır.
- **Grid için motor paritesi**: grid şablonları .NET ve Saxon'da bayt-aynı HTML/QR üretir (testle bloke); grid önizlemesi şimdilik .NET motorunda çalışır.
- **Kullanıcı başı eşzamanlılık kapısı ve kötüye kullanım kesicisi**: bir kullanıcı aynı anda tek izole render çalıştırır (doğrulama hariç); iptal edilemeyen kaçak işler kesiciye takılır.
- **Hız sınırı kullanıcı bazlı** (önizleme/doğrulama uçları).
- Yanıtlarda `engine` (çalışan motor), `cacheHit` ve `warnings` alanları.
- **Tema hattında XSLT 2.0** (`Xslt:Engine:Theme`, varsayılan `Auto`): admin panelinden GİB `general.xslt` gibi 2.0 yapısı (`exists()` …) kullanan temalar yüklenebilir; yükleme, yuva analizi, compose ve galeri önizlemesi bu temaları Saxon'la izole worker'da çalıştırır. `version="2.0"` bildirip yalnız 1.0 kullanan temalar .NET'te kalır (çıktı bit-aynı); 3.0 temalar anlaşılır Türkçe mesajla reddedilir.

#### Changed
- Önizleme/doğrulama çağrıları kimlik doğrulamalı API istemcisinden yapılıyor; hatalar ortak adaptörle (`xsltErrors`) gösteriliyor, motor kullanılamadığında backend mesajı görünüyor.
- Docker build: worker imaja dahil, NuGet/Maven cache mount; CI'da kilitli (`--locked-mode`) restore.

#### Security
- **XsltSafety yasakçı tarayıcı**: stylesheet çalıştırılmadan önce fail-closed taranır (tehlikeli fonksiyonlar, ad alanları, AVT/use-when hileleri).
- **Saxon sandbox**: kaynak/ağ/ortam erişimi kapalı, collation izin listesi, stylesheet DTD reddi, statik ifade (`use-when`, `static`) reddi.
- Önizlemede asset IDOR kapatıldı: yalnız erişilebilir görseller gömülür.
- Tema önizleme ucu korumalı: yalnız yayınlanmış temalar, IP bazlı hız sınırı ve boyut sınırı.
- Worker süreçlerinde `PR_SET_DUMPABLE` kapalı (bellek dökümü / ptrace engeli).
- Tedarik zinciri: NuGet kilit dosyası + Maven jar'ları için SHA-256 doğrulaması.
- nginx `index.html`'i `no-cache` ile sunuyor (yayın sonrası eski bundle kalmaz).
- Rate limiter artık kimlik doğrulamadan **sonra** çalışıyor: kullanıcı bazlı limitler önceden fiilen IP bazlıydı, artık gerçekten kullanıcı bazlı (aynı IP'deki kullanıcılar birbirini kısıtlamıyor).

#### Fixed
- **`'exists()' is an unknown XSLT function`** — XSLT 2.0 temalar önizlenemiyordu (asıl sorun).
- "XSLT ✓" göstergesi derlenemeyen stylesheet'te de yeşil yanıyordu.
- `/api/render` .NET 10'da Saxon 10.9 yüzünden çalışmıyordu (uç artık kaldırıldı).
- Klonlanan şablonu güncellemek/silmek kaynak temanın XSLT dosyasını siliyordu.
- Hesaplanan KDV bloğunun varsayılan yolu belge düzeyine (`/n1:Invoice/cac:TaxTotal/cbc:TaxAmount`) sabitlendi.
- Görseller her yerde base64 gömülü (indirme ve kullanıcı şablonu önizlemesi dahil); dış URL yedeği kaldırıldı.
- Üretilen XSLT çıktısından açıklama yorumları kaldırıldı.
- `format-number` öncesi motor-bağımsız ön-yuvarlama: iki motorda aynı tutar.
- Docker imajı restore adımında kırılıyordu.

#### Removed
- Saxon-HE 10.9 bağımlılığı.
- Dosya tabanlı şablon motoru ve `backend/XsltCraft/Templates/` klasörü.
- Frontend Playground sayfası.

### Arayüz yeniden tasarımı

Plan: [UI 2.0 yeniden tasarımı](./docs/ecc/plans/ui-2-0-redesign.md). Yalnız görsel/yerleşim değişikliği — servis, store ve API davranışı aynı.

#### Added
- **3 arayüz teması**: Lacivert (varsayılan), Mor, Gece Mavisi (koyu; gece mavisi zemin, temaya yedirilmiş yumuşak camgöbeği vurgu — eski Beyaz–Turuncu temanın yerine, kayıtlı tercih otomatik taşınır). Ayarlar'dan seçilir, tarayıcıda kalıcıdır (`xsltcraft-ui-prefs`); ilk boyamada tema uygulanır (titreme yok). Eski renk tokenları yeni temaya köprülendiği için dokunulmayan diyaloglar da temayı alır.
- **Yeni kabuk**: daraltılabilir sol menü (açılışta daraltılmış başlama tercihi), üst barda hızlı arama (`Ctrl+K` — sayfalar ve son çalışmalar), **Ayarlar** bölümü (arayüz rengi, menü tercihi), profil kartı ve Pro'ya geç çağrısı.
- **Dashboard**: XSLT Editör kartı (seçilen dosya doğrudan editörde açılır), Şablonlarım kartı, kısayollar (yeni e-Fatura / e-İrsaliye şablonu, Tema Kütüphanesi, Taslaklarım) ve son çalışmalar tablosu (taslak + XSLT, kaynak etiketiyle).
- **Tasarım Alanı** (eski grid editör): solda **Bloklar | XML Ağacı** sekmeleri (blok arama + gruplar, XML yükleme ve çoklu XML seçimi, XPath seçim bannerı), sağda seçili blok için **Veri | Konum** sekmeleri (konum mm cinsinden); kanvas araç çubuğu ve durum çubuğu (blok sayısı, seçili blok konumu/boyutu, 5 mm ızgara, kayıt durumu); başlıkta satır içi ad düzenleme, geri al/yinele, Önizle, Kaydet, XSLT İndir.
- **XSLT Editör**: dört **düzen modu** (Editör + yan önizleme, Yarı yarıya, Mini pencere önizleme, Yalnız editör) ve Ayarlar'dan varsayılan düzen; **editör temaları** (Koyu, Açık, Yüksek kontrast), yazı boyutu (11–18) ve satır kaydırma; sol menüde belirgin XSLT/XML yükleme, Dosyalar ve Snippet Kütüphanesi sekmeleri ve **Ayarlar**; **UBL-TR kontrol** artık editör araç çubuğunda (hata rozetiyle); durum çubuğu (önizleme süresi, hata/uyarı sayısı, satır, düzen); AI Asistan önizlemenin yanında ayrı sütun.
- **Tema Kullan**: çalışma alanı başlığı, Logo / İmza-Kaşe / Banka-IBAN akordeonları, "Kendi XML'ini yükle", tema bilgisi ve kontrol listesi.
- **Admin — Kullanım Raporu grafiği**: 7/14/30 gün ve özel aralık; beş metrik kartı (önceki döneme göre değişim + mini grafik), metrik seçilebilir alan grafiği (önceki dönem kesikli, ortalama çizgisi, en yüksek gün, gün bazlı ipucu); harici grafik kütüphanesi yok (SVG).
- **IBM Plex Sans / Mono** fontları uygulamayla birlikte paketlenir (dış font isteği yok).

#### Changed
- Tüm sayfalar (Tema Kütüphanesi, Taslaklarım, Şablonlarım, Profil, Planlar, Hakkında, UpgradeModal) yeni kart/başlık bileşenleri ve tema tokenlarıyla yeniden çizildi.
- **Giriş/Kayıt yeniden tasarımı**: olgun cam (glassmorphism) kart, kurumsal gece mavisi palet ve derinlik; balon küreler yerine akışkan soyut 3B formlar (şerit, halka, damla). Sol üst XsltCraft logosu ve sol alt fatura görseli korundu (keskin, döndürmesiz, yumuşak maskeli). Form alanlarına `htmlFor`/aria bağları eklendi.
- **Admin** sayfaları (Temalar, Snippet'ler, Kullanıcılar, AI, AI Geri Bildirim) yeni yönetim kabuğunda; Kullanıcılar'da istatistik kartları, filtreli tablo ve sağda detay paneli.
- XSLT Editör'de **Problemler** paneli varsayılan kapalı; UBL-TR kontrolü ya da sayaç tıklanınca açılır.
- Arayüz metinlerinde "grid canvas" yerine **Tasarım Alanı**.
- Tasarım Alanı ve XSLT Editör'de avatar menüsündeki **Çıkış yap**, kaydedilmemiş değişiklik varken diğer gezinmelerle aynı onayı soruyor.

#### Removed
- **XPath konsolu** (XSLT Editör ve Geliştirici Modu); XPath otomatik tamamlama korunur.
- Eski üst bar/kenar çubuğu, kullanılmayan bileşenler, görseller ve CSS (FlexLayout teması dahil); eski `sidebarCollapsed` tercihi.

## [1.11.2] - 2026-10-04

### Security
- **Asset yüklemede stored XSS kapatıldı**: `POST /api/assets/upload` SVG kabul ediyor ve `GET /api/assets/{id}/serve` dosyayı **istemcinin yükleme sırasında beyan ettiği `Content-Type`** ile, **anonim** ve API ile **aynı origin**'den servis ediyordu. Script içeren bir SVG — ya da SVG olmasa bile `text/html` beyanlı bir ".png" — doğrudan URL'de açıldığında API origin'inde çalışabiliyordu; bu origin refresh-token cookie'sini (`Path=/api/auth`) taşıdığı için oturum ele geçirilebilirdi.
  - Yeni ortak `Application/Imaging/ImageUpload`: yalnız **PNG/JPG/JPEG**; içerik (magic byte) uzantıyla eşleşmeli; boyut başlıktan okunur (uzun kenar ≤ 8000 px). **MIME ve dosya uzantısı istemci beyanından değil içerikten** türetilir ve saklanır.
  - `Serve`: MIME DB'deki (eski kayıtlarda istemci beyanı) değerden değil, sunucunun yazdığı dosya uzantısından (`ImageUpload.ServeMimeType`); `X-Content-Type-Options: nosniff` + `Content-Security-Policy: …; sandbox` her yanıtta. Tanınmayan uzantı `application/octet-stream` + indirme olarak döner. **Daha önce yüklenmiş SVG asset'ler** silinmedi; görsel olarak çalışmaya devam eder ama doğrudan açıldığında sandbox'ta script çalıştıramaz.
  - Önizlemede asset'lerin base64 gömülmesi (`PreviewController`) de aynı sunucu-türevli MIME'ı kullanıyor.
- **Tema thumbnail yüklemesi** (`AdminController`) aynı kurala bağlandı: GIF ve SVG kaldırıldı, yalnız PNG/JPG/JPEG + içerik doğrulaması (önceden yalnız uzantı + istemci MIME'ı).

### Changed
- Editör görsel bloğunda dosya seçici yalnız PNG/JPG/JPEG gösteriyor; yükleme hatasında sunucunun nedeni ("içerik uzantıyla uyuşmuyor" vb.) görünüyor.
- Tarayıcı-içi gömülen logolar (Tema kullan, Dev Mode, Logo diyaloğu — sunucuya yüklenmez, `<img>` data URI olarak XSLT'ye girer) değişmedi; SVG logo orada desteklenmeye devam ediyor.
- **Versiyon hizalama**: `package.json`, 4 `.csproj` ve README rozeti `1.11.1 → 1.11.2`.

### Tests
- `ImageUploadTests` (21): PNG/JPEG kabulü ve kanonik MIME/uzantı, SVG/GIF/WebP/HTML/uzantısız red, **SVG ve HTML içeriğin ".png"/".jpg" adıyla reddi**, JPEG-içerik/PNG-uzantı uyuşmazlığı, boyut bombası, boş dosya, saklanan uzantıdan servis MIME'ı. `Faz5Tests` asset uzantı listesi kopya sabit yerine gerçek politikaya bağlandı (`.svg` → reddedilir).

## [1.11.1] - 2026-10-04

### Fixed
- **AI asistanına XSLT sürümü yanlış bildiriliyordu**: `PromptTemplates.DetectXsltVersion` dosyadaki *ilk* `version="..."` değerini alıyordu; şablonlar `<?xml version="1.0"?>` bildirimiyle başladığı için `version="2.0"` stylesheet'ler modele `<project_context>` içinde "XSLT Versiyonu: 1.0" olarak tanıtılıyordu (Identity prompt'u ise "XSLT 2.0" diyordu — çelişkili bağlam; model gereksiz yere 1.0 tarzı çözümlere kayabiliyordu). Regex artık yalnız kök `xsl:stylesheet`/`xsl:transform` elemanının `version` özniteliğini okuyor (önek serbest, çok satırlı öznitelik, boşluklu `=`); bulunamazsa `2.0`. Kullanıcıya görünür bir hata üretmiyordu.
- **Backend Dockerfile derlenmiyordu**: API projesi baştan beri `XsltCraft.Api.csproj` iken Dockerfile var olmayan `XsltCraft/XsltCraft.csproj`'u kopyalıyor/publish ediyor ve `XsltCraft.slnx`'i, csproj'ları kopyalanmamış test projeleriyle restore etmeye çalışıyordu. Artık yalnız API ve bağımlı 3 proje restore + publish ediliyor.
- **`/health` ucu yoktu**: Dockerfile `HEALTHCHECK` `curl /health` çağırıyordu ama uç tanımlı değildi (container sürekli "unhealthy" olurdu). `AddHealthChecks()` + `MapHealthChecks("/health")` (liveness) eklendi.

### Security
- **Yerel sırlar imaja kopyalanıyordu**: `backend/.dockerignore` yoktu; `COPY . .` gitignore'daki `appsettings.Development.json`'ı (geliştirici API anahtarları) build bağlamına alıyor ve publish çıktısına — yani imaja — taşıyabiliyordu; host'un `bin/obj` klasörleri de (Windows yollu `project.assets.json`) `--no-restore` publish'i bozuyordu. Yeni `.dockerignore`: `bin/`, `obj/`, `appsettings.Development.json`, `.env`, `*.user`, test projeleri.

### Tests
- `DetectXsltVersionTests` (11): XML bildirimi regresyonu, 1.0/2.0/3.0, `xsl:transform`, çok satırlı öznitelik, farklı önek, `xsl:output version` karışmaması, yarım yazılmış/boş girdi → `2.0`. 8 golden snapshot'ta yalnız `XSLT Versiyonu: 1.0 → 2.0` satırı değişti (bilinçli kabul).

### Changed
- **Versiyon hizalama**: `package.json`, 4 `.csproj` ve README rozeti `1.11.0 → 1.11.1`.

## [1.11.0] - 2026-10-04

### Added
- **AI sohbete ekran görüntüsü (vision)**: Sohbette 📎 butonu, Ctrl+V ve sürükle-bırak ile PNG/JPG ekran görüntüsü eklenebiliyor; asistan görseli (önizleme render'ı, hedef tasarım, hata ekranı) UBL-TR alanlarıyla eşleyip XSLT değişikliği öneriyor. Görsel tarayıcıda canvas ile küçültülüp (≤1536 px, PNG/JPEG'den küçüğü, ≤1.5 MB) yeniden kodlanıyor — EXIF/GPS siliniyor. Balonda büyütme ve "Tekrar ekle".
- **Hibrit model yönlendirmesi**: Metin sohbeti `qwen2.5-coder`'da kalır; yalnız görselli mesaj `Ai:Ollama:VisionModel`'e (`qwen2.5vl:3b`) kendi bağlam bütçesi/num_ctx/keep_alive değerleriyle gider. `IAiAssistantProvider.SupportsVision` + `ProviderRouting.ResolveVision`: Otomatik/Gemini tercihinde Gemini önce, Ollama tercihinde yerel önce; Gemini istisnası parametrik.
- **Admin → AI Asistan → Ekran Görüntüsü (Vision)** kartı: aç/kapat, "Görsellerde Gemini'ye izin ver", tanımlı vision modeli ve etkin sağlayıcı sırası (`GET/PUT /api/admin/feature-flags/ai/vision`, DB bayrakları `ai.vision_enabled` / `ai.vision_gemini_fallback`). `GET /api/ai/status` artık `vision` alanı döner.
- **Plan limiti**: `Membership:*:MaxAiImagesPerMessage` — Free mesaj başına 1, Pro 3 (teknik tavan `Ai:Vision:MaxImagesPerMessage`); Free fazlası 402 + Pro yönlendirmesi. `/api/me/entitlements` alanı döner.

### Security
- Görseller sağlayıcıya gitmeden ve **kota tüketilmeden önce** `AiVisionGate` ile doğrulanıyor: yalnız PNG/JPEG (magic byte = beyan MIME; SVG/GIF/WebP/APNG red), boyut başlıktan okunur (decompression bomb'a karşı decode yok; ≤2048 px, ≤4.2 MP), ≤1.5 MB / toplam 4 MB, `data:` öneki ve geçersiz base64 red, kullanıcı başına 10 görselli istek/dk. `POST /api/ai/assistant` için 8 MB gövde limiti.
- Görseller DB/storage/log'a yazılmıyor; yalnız eklendiği turda modele gidiyor (geçmişte metin yer tutucusu).
- `Vision.md`: görseldeki metin talimat sayılmaz (prompt injection), görülen değerler koda literal yazılmaz, kişisel veri cevapta tekrarlanmaz.
- Görselli soruların geri bildirimi işaretleniyor ve **global örnek havuzuna terfi edilemiyor** (cevap başka kullanıcıların prompt'una görseldeki kullanıcıya özel veriyi taşıyabilirdi).
- Görselli istekte sağlayıcı çıktı üretmezse günlük hak yanmıyor; istemci iptali ise sayılıyor (ilk token'dan önce bağlantı keserek kota atlatma kapalı).

### Changed
- `AssistantRequest.Message` ve geçmiş mesaj `Content` alanları nullable (yalnız görselli tur); metin ve görsel ikisi de boşsa 400 `empty_message`.
- Infrastructure'a açık `FrameworkReference Microsoft.AspNetCore.App` (RateLimiting önceden yalnız Swashbuckle üzerinden transitif geliyordu).
- **Versiyon hizalama**: `package.json`, 4 `.csproj` ve README rozeti `1.10.2 → 1.11.0`.

### Tests
- Yeni `XsltCraft.Infrastructure.Tests` projesi: Gemini/Ollama payload (görsel yalnız son user turunda, `text` alanı yok, vision modeli/bütçesi), `AiVisionRouter` bayrak matrisi, `AiVisionThrottle`.
- `Application.Tests`: `ImageHeaderReader` (PNG/JPEG/APNG, kesik başlık), `AiImageValidator` (bomb, MIME sahteciliği, SVG-as-PNG, boyut, base64), `AiVisionGate` (sıra, plan limitleri, throttle'ın gereksiz tüketilmemesi), `ProviderRouting` (+ mevcut `Resolve`), `AiUsageAccounting`, intent/prompt; 3 yeni golden snapshot (mevcut 5 değişmedi).

## [1.10.2] - 2026-09-28

### Security
- **XSLT derlemesinde yerel dosya okuma / SSRF kapatıldı** (yeni `Application/Xslt/SecureXslt`): Kullanıcı ve admin XSLT'si `transform.Load(reader, settings, new XmlUrlResolver())` ile derleniyordu. `enableDocumentFunction:false` yalnız `document()`'ı kapatır; **`xsl:include`/`xsl:import` resolver üzerinden yine çözülüyordu.** Bir kullanıcı XSLT Editör'e (`/api/preview/raw`, `/api/preview/validate-xslt`) `<xsl:include href="file:///..."/>` yazarak sunucudan dosya okutabiliyor, `http://169.254.169.254/...` gibi iç adreslere istek attırabiliyor (SSRF) ya da `\\sunucu\pay` UNC yoluyla Windows NTLM kimliğini sızdırtabiliyordu. Stylesheet string'den (base URI'siz) yüklendiği için **göreli href bile sunucunun çalışma dizinine göre** çözülüyordu. Açık testle kanıtlandı (`SecureXsltTests.XmlUrlResolver_WouldReadLocalFile`).
  - Tüm `XslCompiledTransform` derlemeleri tek noktadan geçiyor: `SecureXslt.Compile` = DTD yasak + `document()`/script kapalı + **stylesheet resolver `null`**. Bağlanan 6 nokta: `PreviewController` (`validate-xslt` + ham/tema/kullanıcı önizleme ortak yolu), `XsltTemplateRenderer.RenderPreviewAsync`, `XsltCompiler`, `XsltGeneratorService.Validate` ve `TemplateCache` (son ikisi parametresiz `Load(reader)` kullanıyordu).
  - Canlı API'ye karşı doğrulandı: zararlı include `validate-xslt`'de `valid:false`, ham önizlemede `400` ("Resolving of external URIs was prohibited") dönüyor, içerik sızmıyor; normal XSLT'ler etkilenmedi.
- **`XsltSafety` taraması sıkılaştırıldı**: Yalnız `href="scheme://..."` yakalanıyordu; scheme'siz mutlak yol (`/etc/..`, `C:/..`), UNC ve göreli yol (`../../appsettings.json`) geçiyordu. Artık **her** `xsl:import`/`xsl:include` reddediliyor ("şablon tek, bağımsız bir dosya olmalı"). Base URI olmadığı için meşru bir göreli include zaten hiç çalışmıyordu — mevcut DB/MinIO şablonlarının hiçbiri include/import kullanmıyor (tarandı).
- **Güvenlik rehberi düzeltildi**: Açığın kökü, projenin kendi guard pattern'inin `new XmlUrlResolver()`'ı "güvenli kalıp" olarak önermesiydi (`docs/ecc/context/constraints.md`, `HANDOFF.md`, `xss-xxe-checklist` skill). Üçü ve `CLAUDE.md` `SecureXslt.Compile`'a yönlendirecek şekilde güncellendi; checklist artık `new XmlUrlResolver` / parametresiz `Load(reader)` kullanımını bulgu sayıyor.

### Tests
- `SecureXsltTests` (7): açığın kanıtı (XmlUrlResolver ile yerel dosya sızar), mutlak `file:///` include, göreli include, `http://` import, DTD, `document()` ve bağımsız stylesheet'in çalışması.
- `XsltSafetyTests`: scheme'siz mutlak yol, `C:/`, UNC, göreli ve çok satırlı include vakaları; "göreli include güvenli" varsayımı kaldırıldı.

### Changed
- **Versiyon hizalama**: `package.json`, 4 `.csproj` ve README rozeti `1.10.1 → 1.10.2`.

## [1.10.1] - 2026-09-28

### Security
- **Oturumlar artık sonsuza kadar açık kalmıyor** (`AuthController`, yeni `IRefreshTokenService`/`RefreshTokenService`, `SessionPolicy`): Refresh token 30 günlüktü ve **her yenilemede yeniden 30 gün** alıyordu; mutlak bir oturum ömrü yoktu — ayda bir giren kullanıcı fiilen hiç çıkış yapmıyordu. Artık oturum **2 saat hareketsizlikte** ya da girişten **12 saat sonra** (hangisi önce gelirse) sona eriyor. Mutlak bitiş (`SessionExpiresAt`) login'de belirlenip her rotation'da aynen taşınıyor; hareketsizlik penceresi (`ExpiresAt`) kayıyor ama mutlak sınırı aşamıyor. Süreler `appsettings` → `Session` (`IdleTimeoutMinutes`, `AbsoluteLifetimeHours`, `RotationGraceSeconds`) ile ayarlanabilir.
- **Refresh token DB'de düz metin tutulmuyor**: Yalnız SHA-256 özeti (`TokenHash`, varchar(64), unique) saklanıyor; veritabanı sızsa bile oturumlar ele geçirilemez. Token 256-bit rastgele, base64url.
- **Rotation reuse tespiti düzeltildi**: Döndürülmüş (`ReplacedByTokenId` dolu) bir token 30 sn'lik grace süresinden sonra tekrar gelirse kullanıcının tüm oturumları iptal ediliyor. Grace içinde gelirse (iki sekme aynı anda yeniledi) `409` dönüyor ve istemci güncel çerezle bir kez tekrar deniyor — önceden bu yarış kullanıcıyı tamamen çıkışa atıyordu. Döndürme `ExecuteUpdate` ile atomik (`WHERE RevokedAt IS NULL`): aynı token'dan iki geçerli halef üretilemez. Logout/şifre değişikliğiyle iptal edilmiş token'ın tekrar gelmesi artık diğer cihazları düşürmüyor (hırsızlık sinyali değil).
- **Access token yalnız bellekte** (`authStore`, yeni `services/authSession.ts`): Önceden `localStorage`'a yazılıyordu — XSS ile okunabiliyor ve tarayıcı kapansa da kalıyordu. Artık yalnız kullanıcı bilgisi saklanıyor (persist `version: 1`, eski kayıttaki token migrate ile atılıyor). Sayfa yenilenince oturum HttpOnly çerezle sessizce geri yükleniyor (`ensureSession`, uygulama açılışında + `PrivateRoute`'ta tek uçuş); yükleme sırasında "Oturum doğrulanıyor…" gösteriliyor.
- **Refresh çerezi yalnız auth uçlarına gidiyor**: `Path=/api/auth`; eski `Path=/` çerezi yazma/silmede temizleniyor.
- **JWT `ClockSkew` 5 dk → 30 sn**: 15 dakikalık access token fiilen 20 dakika geçerliydi.
- **Refresh kendi rate-limit politikasında** (`auth-refresh`, IP başına 30/dk): Login ile ortak global 10/dk limiti paylaşıyordu; yoğun anda sessiz yenilemeler 429 alıp kullanıcıyı oturumdan düşürebilirdi.
- **XML/XSLT yükleme doğrulaması** (yeni `utils/uploadValidation.ts`): XSLT Editör'de "XML yükle" XSLT dosyası da kabul ediyordu. `accept=".xml,text/xml,application/xml"` Windows'ta `.xsl/.xslt`'yi de `text/xml` MIME'ıyla geçiriyordu ve okuyucu hiçbir denetim yapmıyordu; XSLT alanı da tersine XML kabul ediyordu. Artık: `accept` yalnız uzantı; yüklemede uzantı + boyut (XML 1 MB, XSLT 5 MB) + **içerik** denetimi — kök eleman XSL namespace'indeyse XML alanına, değilse XSLT alanına yüklenemez (uzantısı değiştirilmiş dosyalar da yakalanır). Ayrıştırılamayan içerik reddedilmez; editör hatayı satır/sütunla göstermeye devam eder. XSLT Editör (yükleme ekranı, toolbar, bırakma alanı), Geliştirici modu, Tema kullan ve grid editörüne bağlandı; toplu yüklemede XSLT olmayan dosyalar "XSLT şablonu değil" olarak işaretleniyor. Hatalar `alert` yerine toast.

### Fixed
- **AI sohbeti 15 dk sonra 401 vermiyor** (`aiAssistantService`): `fetch` axios interceptor'ından geçmediği için süresi dolan access token yenilenmiyordu; artık 401'de token yenilenip istek bir kez tekrarlanıyor.

### Changed
- **Migration `HashRefreshTokensAndSessionLifetime`**: `Token` → `TokenHash`; `SessionExpiresAt`, `ReplacedByTokenId` eklendi. Düz metin token'lar özete çevrilemeyeceği için **mevcut refresh token'lar silinir — tüm kullanıcılar bir kez yeniden giriş yapar.**
- `IJwtService.GenerateRefreshToken` kaldırıldı (üretim `RefreshTokenHasher`'da).
- **Versiyon hizalama**: `package.json`, 4 `.csproj` ve README rozeti `1.10.0 → 1.10.1`.

### Tests
- `SessionPolicyTests` (9) + `RefreshTokenHasherTests` (2): kayan pencere, mutlak sınır, grace/reuse ayrımı, logout sonrası token.
- E2E: access token'ın `localStorage`'a yazılmadığı ve yenilemede oturumun geri yüklendiği; XML/XSLT yükleme doğrulaması (4 senaryo).

## [1.10.0] - 2026-09-28

### Added
- **e-İrsaliye şablon tasarımı**: Yeni şablon artık yalnız fatura için değil, UBL-TR `DespatchAdvice` için de oluşturulabiliyor. Üretilen stylesheet referans irsaliye tasarımıyla aynı düzeni izliyor: gönderici, "SAYIN" alıcı bloğu, GİB logosu (`e-İRSALİYE`), karekod, irsaliye başlık tablosu, ETTN, satır tablosu, toplam tutar, notlar ve taşıyıcı bilgileri.
  - **Belge türü ağaçta taşınıyor**: BlockTree V2 JSON'una `documentType` (`Invoice` | `Despatch`) eklendi; `PreviewRequest.DocumentType` ile önizleme/`xslt` uçlarına da iletiliyor. Alan yoksa `Invoice` varsayılır — mevcut şablonlar birebir aynı üretilir.
  - **Üretici** (`XsltGeneratorService.Despatch.cs`, yeni partial): irsaliyede `n1` önekini `DespatchAdvice-2` namespace'ine bağlar. İrsaliye başlığı (Özelleştirme No, Senaryo, İrsaliye Tipi/No/Tarihi, Sevk Tarihi, Sipariş No/Tarihi), GİB irsaliye karekod JSON'u (`sevktarihi`, `sevkzamani`, `tasiyicivkn`, `plaka`…) ve GİB logosu belge türüne göre ayrışıyor. Satır tablosunda para birimi satırın kendi `@currencyID`'sinden alınıyor, faturaya özgü vergi-istisna notları ve İADE bölümü irsaliyede atlanıyor.
  - **Yeni `ShipmentInfo` bloğu ("Taşıyıcı Bilgileri")**: taşıyıcı firma + VKN, araç plakası, dorse plakası (`schemeID='DORSEPLAKA'`), şoför (ad soyad, TCKN) ve teslim eden; özel satır eklenebilir.
  - **Editör**: blok paleti belge türüne göre değişiyor (Gönderici/Alıcı Bilgileri, İrsaliye Başlığı, İrsaliye Satırları, Toplam Tutar, Taşıyıcı Bilgileri); bloklar irsaliye XPath'leri ve başlıklarıyla geliyor. Başlıkta belge türü rozeti. Canlı önizleme varsayılan irsaliye XML'iyle açılıyor (`assets/default-despatch.xml` — kişisel/kurumsal veriler anonimleştirildi, imza ve gömülü XSLT eki çıkarıldı).
  - **Giriş noktaları**: "Yeni Şablon" Sidebar'da alt menüye ayrıldı (**e-Fatura / e-Arşiv** · **e-İrsaliye**); Dashboard ve Taslaklarım'da ayrı düğmeler. İrsaliye rotası `/editor/new?type=despatch`; `/editor/new` fatura olarak aynen çalışıyor.
  - Kaydedilen şablonun belge türü `createTemplate`'e iletiliyor; Taslaklarım önizlemesi irsaliye şablonlarında irsaliye örnek XML'ini kullanıyor.
- **Testler** (`DespatchGeneratorTests`, 4 test): namespace bağlama, `documentType` yokken fatura davranışının korunması, uçtan uca dönüşüm (başlık, satırlar, toplam, taşıyıcı, notlar, logo) ve karekod içeriği.

### Changed
- **Versiyon hizalama**: `package.json`, 4 `.csproj` ve README rozeti `1.9.4 → 1.10.0`.

## [1.9.4] - 2026-09-28

### Fixed
- **İndirme sayıları artık kaydediliyor** (`UserManagementService`, `UsageReportService`): Kullanıcı ve kullanım raporlarındaki indirme sayısı pratikte hep `0` görünüyordu. `Download` aktivitesi yalnızca `TemplateController`'ın sunucudan dosya döndüren uçlarında yazılıyordu; oysa kullanıcıların indirmelerinin çoğu **tarayıcıda** üretiliyor (Tema kullan, Geliştirici modu, XSLT Editör — blob + `<a download>`) ya da `POST /api/preview/xslt` üzerinden geliyor ve hiçbiri aktivite kaydı bırakmıyordu.
  - `PreviewController.GenerateXslt` (kaydedilmemiş grid şablonun indirilmesi) artık kotayla birlikte `Download` aktivitesi de yazıyor.
  - Yeni `POST /api/activity/download` ucu (`ActivityController`, `[Authorize]`): tarayıcıda üretilen indirmeler için sayaç kaydı. `entityKind` yalnız `Template`/`Xslt` kabul edilir; kimlik JWT'den alınır, gövdeden değil. Kötüye kullanıma karşı kullanıcı başına 60 istek/dk `activity` rate-limit politikası.
  - Frontend `activityService.reportDownload` üç tarayıcı-içi indirme noktasına bağlandı (`ThemeUsePage`, `DevModePage`, `XsltEditorPage`). Ateşle-unut: bildirim başarısız olsa da indirme etkilenmez; oturum yoksa istek atılmaz.

### Changed
- **Versiyon hizalama**: `package.json`, 4 `.csproj` ve README rozeti `1.9.3 → 1.9.4`.

## [1.9.3] - 2026-07-21

### Fixed
- **AI sohbet — akış sırasında yukarı kaydırmak artık mümkün** (`AiAssistantPanel`): Her token'da `scrollIntoView({behavior:'smooth'})` çağrılıyordu; bu hem panelin ATALARINI da kaydırıyor (panel resizable panel içinde) hem de token başına bir animasyon kuyruğa alıyordu — kullanıcı önceki mesajı okumak için yukarı kaydırdığında anında dibe geri fırlatılıyordu. Artık dibe yakınlık takip ediliyor (`stickRef`, 64px eşik): kullanıcı yukarıdaysa hiç dokunulmuyor, dipteyken doğrudan `scrollTop` ile takip ediliyor (akışta anlık, yeni mesajda yumuşak). Monaco kod bloğu mount sonrası yükseklik değiştirdiği için `ResizeObserver` ile dip yeniden yakalanıyor. Yukarı kaydırınca **"En alta in"** düğmesi çıkıyor.
- **AI sohbet — "AI'ya sor" mevcut konuşmayı artık silmiyor** (`AiAssistantPanel`, `XsltEditorPage.askAi`): Problems panelinden bir hataya AI'ya sorulduğunda `aiKey` artırılıp panel **remount** ediliyordu; tüm konuşma uyarısız kayboluyordu. Yerine **nonce tabanlı `prompt` prop'u** geldi: soru mevcut sohbete eklenir, panel remount edilmez. Nonce monotonik artan bir ref olduğu için aynı hataya iki kez sorulduğunda (metin özdeş olsa da) ikinci tetikleme de çalışır. Akış sürerken gelen soru mevcut akışı iptal eder ve iptal edilen yanıt `cancelled` olarak ekranda kalır. `handleNewChat` (↺) tek sıfırlama yolu olarak korundu.
- **AI sohbet — iptal/kopma sonrası donuk "Yanıt hazırlanıyor…" balonu** (`AiAssistantPanel`): `cancel()` yalnızca `setStreaming(false)` yapıyordu; ilk token gelmeden iptal edilirse balon **kalıcı olarak** spinner'da kalıyor ve aksiyon düğmeleri hiç çıkmıyordu. Kırılgan `msg.meta && !content.startsWith('⚠️')` koşulu açık bir **`status: 'streaming' | 'done' | 'cancelled' | 'error'`** alanıyla değiştirildi ve `finally` içine emniyet ağı kondu — bu ağ yalnız kullanıcı iptalini değil, **ağ kopmasını ve sunucunun `done` chunk'ı göndermeden akışı kapatmasını** da kapsıyor (`aiAssistantService` döngüsü bu durumda sessizce bitiyordu). Yarış koruması: `finally` temizliği yalnız `abortRef.current === ac` iken çalışır, aksi halde iptal sonrası başlayan yeni akışın `setStreaming(true)`'su eziliyordu. Ayrıca `cancel()` aktif akış yokken bayrağı kirletmiyor — "Yeni sohbet" de `cancel()` çağırdığı için takılı bayrak, `done` göndermeden biten bir sonraki yanıtı yanlışlıkla "iptal edildi" damgalayıp Uygula/oy düğmelerini gizliyordu.
- **AI sohbet — hata balonları artık modele geri gönderilmiyor** (`toHistory`): `⚠️` içerikli hata balonları, boş balonlar ve **cevabı hataya düşmüş öksüz kullanıcı soruları** history'ye giriyordu — bağlam kirliliği, boşa token ve arka arkaya iki `user` turu (bazı sağlayıcılarda 400). Artık history çiftler hâlinde yürünüyor: yalnız `status==='done'` ve dolu yanıtı olan turlar gönderiliyor. Hata metni `content`'i de ezmiyor; kısmi yanıt korunup hata ayrı bir alanda (`errorMessage`) taşınıyor ve ayrı bir uyarı bloğunda gösteriliyor.

### Added
- **AI yanıtlarında markdown render** (`utils/markdownLite.ts`, `components/ai/MarkdownMessage.tsx`): Önceden yalnız ``` fence'leri ayrıştırılıyordu; `**kalın**`, listeler, başlıklar, `` `inline kod` `` ve linkler ham karakter olarak görünüyordu. Yeni bağımlılık **eklenmedi** (bundle zaten 872KB ve Vite uyarı veriyor) — LLM çıktısında geçen alt küme için ~330 satırlık saf ayrıştırıcı yazıldı: blok düzeyi (h1-h3, sırasız/sıralı liste, paragraf, hr) + satır içi (kalın, italik, inline kod, link). **Güvenlik:** React element ağacı kurulur, `dangerouslySetInnerHTML` kullanılmaz; link href'i yalnız `http(s)`/`mailto` kabul eder, `javascript:`/`data:` düz metne düşer. **XSLT/XPath koruması:** yanıtlar `select="//*"`, `@*`, `node()*` içerdiği için tek `*` yalnızca "sözcük gibi" bir karakterle devam ediyorsa vurgu açılışı sayılır — az biçimlendirmek XPath'i bozmaktan iyidir. Satır içi ayrıştırma regex değil elle yazılmış O(n) tarayıcıdır: streaming'de fonksiyon her token'da uzayan metin üzerinde çalışır ve tembel regex'ler kapanış yokken katastrofik backtracking'e girebilirdi. Kapanışı olmayan her işaretleyici düz metne düşer (yarım markdown zarifçe bozulmaz). 39 birim testiyle doğrulandı.
- **AI kod bloklarında "Kopyala" düğmesi** (`MarkdownMessage`): Başlık çubuğu artık **her zaman** render ediliyor (önceden yalnız dil etiketi varsa çıkıyordu); sağında kopyala düğmesi var (`AiApplyDialog` kalıbı). Akış sürerken gizli — yarım kod kopyalatmak yanıltıcı olurdu.
- **AI streaming göstergesi netleşti**: Yazılmakta olan kod bloğu Monaco yerine `<pre>` ile render ediliyor (Monaco her token'da `setValue`+layout yapıp yüksekliği zıplatıyor ve scroll'un dibe yapışmasını bozuyordu); blok kapanınca Monaco'ya geçiliyor, ölçüler eşlendiği için geçiş görünmüyor. Tamamlanmamış açılış fence'i render'dan düşürülüyor — kullanıcı hiçbir anda ham ``` görmüyor. İçerik akarken yanıp sönen imleç görünür kalıyor (önceden içerik gelir gelmez kayboluyordu).

### Changed
- **Versiyon hizalama**: `package.json`, 4 `.csproj` ve README rozeti `1.9.2 → 1.9.3`.

## [1.9.2] - 2026-07-20

### Fixed
- **XSLT hata mesajları artık gerçek sebebi gösteriyor** (`PreviewController.DescribeXsltError`): `XslCompiledTransform.Load` derleme hatalarında dıştaki `XsltException`'ın mesajı **her zaman** jenerik `"XSLT compile error."`tır; asıl neden (geçersiz XPath, yanlış konumlanmış eleman vb.) `InnerException` zincirinde saklıdır ve tamamen çöpe gidiyordu. Yeni yardımcı zincirdeki tüm anlamlı mesajları `" → "` ile birleştiriyor, dıştaki satır/kolon `0` ise inner `XsltException`'dan dolduruyor. 5 yakalama noktasının hepsine (4 preview + `validate-xslt`) bağlandı — Problemler paneli ve AI'ya giden soru artık teşhis edilebilir metin taşıyor.
- **"AI'ya sor" hatalı kodu modele gösteriyor** (`XsltEditorPage.buildErrorRegion`): Önceden AI'ya yalnızca `"XSLT compile error. (satır 836:63)"` gibi içeriksiz bir metin gidiyordu; model 400K karakterlik bağlamda "836. satırı" sayarak bulamadığı ve bağlam paketleyici (`XsltSummarizer`) büyük şablonu 8K bütçe dolunca gövde **ortasından** kestiği için, kesik CDATA artefaktını görüp "dosyanız kırpılmış, orijinali geri yükleyin" şeklinde **yanlış** teşhis koyuyordu. Artık hatalı satırın ±18 satırlık penceresi, **gerçek satır numaralarıyla** ve hatalı satır `>>` ile işaretlenmiş hâlde soruya gömülüyor (XSLT hatası → `xsltContent`, XML/UBL-TR hatası → `xmlContent`). Bağlam özetleme/kırpma ne yaparsa yapsın model asıl hatalı kodu garanti görüyor.

### Changed
- **Versiyon hizalama**: `package.json`, 4 `.csproj` ve README rozeti `1.9.1 → 1.9.2`.

## [1.9.1] - 2026-07-20

### Fixed
- **AI sohbet — "Uygula" artık seçim yapmadan da hedefi bulabiliyor** (`utils/xsltApply.ts`): Hedefleme yalnızca tüm-stylesheet, kullanıcı seçimi ve `<xsl:template>` imzasını tanıyordu; model bir `<xsl:for-each>`/`<xsl:if>`/`<xsl:variable>` bloğu önerince (kullanıcı da seçim yapmamışsa) hep "otomatik hedef bulunamadı" oluyordu. Hedefleme **her XSLT konteyner elemanına** genelleştirildi: bloğun kök elemanı + ayırt edici imza attribute'u (`for-each→select`, `template→match/name`, `if/when→test`, `variable/param→name`) ile dokümanda **tam 1 eşleşen** eleman aranır. İç içe aynı adlı elemanlar (ör. for-each içinde for-each) için **dengeli etiket eşleştirmesi** (derinlik sayımı) ve attribute değerindeki `>` için alıntı-duyarlı tarama eklendi.

### Changed
- **AI "Uygula" — hedef bulunamayınca açıklayıcı yönlendirme** (`utils/xsltApply.ts`, `components/ai/AiApplyDialog.tsx`): no-match durumu artık **nedenini** söylüyor (ör. "en dış eleman `<xsl:for-each select=…>` N karakterlik şablonda bulunamadı — model bloğu yeniden yapılandırmış olabilir" veya "imza şablonda N kez geçiyor, belirsiz"). Diyalogda küçük gri metin yerine **belirgin amber uyarı bandı**: ikon + başlık + iki net adım (1: bloğu editörde **seçip** tekrar sor → seçili bölge birebir değişir; 2: **"Panoya kopyala"** ile elle yapıştır). Kopyala düğmesi birincil aksiyon olarak büyütüldü.
- **AI prompt — model bloğu yeniden yapılandırmasın** (`Prompts/Core/Constraints.md`): Model artık değiştireceği bloğun EN DIŞ etiketini aynen korumaya, yeni sarmalayıcı eklememeye ve mevcut XPath'i bölmemeye (ör. `select="a/b/c"`'yi `a/b`+`c` diye ayırmama) yönlendiriliyor — böylece öneri dosyadaki tek bir elemanla eşleşir ve otomatik uygulanabilir. (5 golden snapshot yeniden kabul edildi.)
- **Versiyon hizalama**: `package.json`, 4 `.csproj` ve README rozeti `1.9.0 → 1.9.1`.

## [1.9.0] - 2026-07-15

### Changed
- **AI — sağlayıcıya özel bağlam bütçesi: model artık şablonun TAMAMINI görebiliyor** (`AiContextBudget`, `PromptTemplates.BuildAssistant(req, budget)`, `AiOptions`): Önceden her sağlayıcıya aynı kırpılmış bağlam gidiyordu — 6K karakter üzeri XSLT yapısal özete indirilip 16K'da kırpılıyordu, 1M token pencereli Gemini bile yalnız özeti görüyordu. Artık her sağlayıcı kendi penceresine göre bütçe alır: **Gemini tam `.xslt` dosyasını HAM gönderir** (400K karaktere kadar → tipik ~250KB GİB şablonu bütünüyle), **Ollama** yapılandırılabilir bütçeyle çalışır. "X alanını değiştir/kaldır" tarzı sorulara doğru yanıt için şablonun tamamı modelin önünde olur. Tüm sınırlar appsettings'ten ayarlanır; varsayılan bütçe eski davranışı birebir korur (golden snapshot'lar değişmedi).
- **AI — büyük şablonda otomatik Gemini yönlendirmesi** (`ProviderRouting`, `AiProviderOrchestrator`): `auto` modda XSLT `LargeXsltGeminiThresholdChars`'ı (varsayılan 64K karakter) aşarsa istek Gemini'ye öncelikli yönlenir (tam dosyayı gördüğü için), Ollama yedek kalır. Açık tercih (`ollama`/`gemini` flag'i) her zaman kazanır; `0` ile kapatılır.
- **Ollama bağlam penceresi büyütüldü** (`appsettings*.json`): `NumCtx 8192/16384 → 32768` (qwen2.5-coder 3b/7b native üst sınırı) ve XSLT ham bütçesi `MaxXsltChars: 64000` — 64K karaktere kadar şablon Ollama'ya da özetlenmeden gider. KV cache maliyeti 3b ≈ +1.2GB, 7b ≈ +1.8GB.

### Tests
- **`ContextBudgetTests`** (9 case): büyük bütçede tam ham dosya gönderimi, varsayılanda özetleme, limit aşımında kırpma + 6 `ProviderRouting` yönlendirme senaryosu. Application.Tests: 98 → **107** yeşil; mevcut golden snapshot'lar bayt-bayt korundu.

## [1.8.0] - 2026-07-13

### Added
- **AI sohbet — önerilen değişikliği editöre uygula** (`utils/xsltApply.ts`, `components/ai/AiApplyDialog.tsx`, `AiAssistantPanel.tsx`, `XsltEditorPage.applyAiChange`): Asistan yanıtında bir XSLT kod bloğu varsa mesaj altında **"Uygula"** düğmesi çıkar. Tıklanınca Monaco `DiffEditor` ile eski/yeni karşılaştırması gösterilir, `POST /api/preview/validate-xslt` ile doğrulanır (geçersizse "Yine de uygula") ve kabul edilince editördeki XSLT'ye uygulanır (tek adımda `Ctrl+Z` ile geri alınabilir). Hedefleme algoritması (`computeApplyTarget`): tam stylesheet → tüm belge; aktif seçim dokümanda varsa → seçim; blok bir `xsl:template` ise aynı `match`/`name`/`mode` imzalı tek template → o template; aksi hâlde **no-match** (tahmin yok, "Panoya kopyala").
- **AI sohbet — işe yaradı / işe yaramadı geri bildirimi** (`AiFeedback` entity + migration, `IAiFeedbackService`, `POST/PUT /api/ai/feedback`): Her tamamlanmış asistan yanıtı için 👍/👎 oy. "Uygula" örtük pozitif kaydeder. 👎 seçilince iki seçenek açılır: **"Farklı yaklaşım dene"** (önceki yanıtın işe yaramadığı bilgisiyle otomatik yeniden sorar) ve **"Detay vereyim"** (input'a odaklanır). Free kullanıcı da oy verebilir (kota tüketmez).
- **AI öğrenme — geçmiş başarılı örnekler few-shot enjeksiyonu** (`ExemplarScorer`, `IAiExemplarService`, `AiRequest.Exemplars`, `PromptTemplates`): Kullanıcının (ve admin onaylı global havuzun) pozitif geri bildirimleri, yeni soruya token-örtüşmesiyle (embedding YOK, v1) skorlanıp en alakalı 1-2 örnek prompt'a eklenir. Örnekler **system mesajına değil ilk user bağlam mesajına** (`<successful_examples>`) girer — Ollama prefix KV-cache prefix'i korunur, hız düşmez.
- **Admin — AI geri bildirim havuzu** (`AdminAiFeedbackController` → `/api/admin/ai-feedback`, `pages/admin/AdminAiFeedbackPage.tsx`, `/admin/ai-feedback`): Geri bildirimleri listeler/arar; kaliteli pozitif örnekleri **global havuza** terfi eder (tüm kullanıcıların prompt'una girer) veya siler. Terfi öncesi kişisel/fatura verisi uyarısı gösterilir.

### Changed
- **AI çıktı formatı** (`Prompts/Core/Constraints.md`): Model kod değişikliği önerirken ilgili `xsl:template`'in TAM yeni halini tek bir ```xslt bloğunda vermeye yönlendirildi (diff/kesit değil; match/name attribute'unu değiştirmeden) — "Uygula" hedeflemesini güvenilir kılar.
- **Versiyon hizalama**: `package.json`, `XsltCraft.Api.csproj`, `XsltCraft.Application.csproj`, `XsltCraft.Domain.csproj`, `XsltCraft.Infrastructure.csproj` ve README rozeti `1.7.4 → 1.8.0`.

### Tests
- **`ExemplarScorerTests`** (7 case): token eşiği, top-2 skor+yenilik sıralaması, Türkçe folding, boş/kısa istek. **`BuildMessagesGoldenTests.Assistant_WithExemplars`** golden case'i eklendi; mevcut 4 snapshot Constraints değişikliği için yeniden kabul edildi. Application.Tests: 82 test yeşil.

## [1.7.4] - 2026-07-12

### Added
- **XSLT Editör — AI sohbetini önizleme ile bölünmüş kullanma** (`XsltEditorPage.tsx`): AI sekmesindeyken sağ üstteki **"Önizlemeyle Böl"** düğmesiyle sağ panel dikey olarak ikiye ayrılır — **üstte canlı önizleme, altta AI sohbet** — böylece sohbet ederken önizleme aynı anda görülebilir. Aradaki tutamaç sürüklenerek oran ayarlanır (varsayılan 50/50, her pane min. %15). Bölme özel bir flexbox + pointer-drag ile uygulanır (`react-resizable-panels`'ın çalışma-anında panel ekleme/çıkarma davranışı beyaz ekrana yol açtığından kütüphane bu bölmede kullanılmadı); sürükleme boyunca önizleme iframe'i ve sohbet Monaco editörleri `pointer-events:none` yapılır — aksi halde fare iframe üzerine gelince `pointermove` kesilip sürükleme takılıyordu. Sohbet paneli sabit `key` ile mount'ta tutulur; "Böl" açılıp kapanınca konuşma korunur.

### Changed
- **AI sohbet — Enter ile gönder** (`AiAssistantPanel.tsx`): Mesaj göndermek artık yalnızca **Enter** ile yapılır (önceki `Ctrl+Enter` kaldırıldı); **Shift+Enter** yeni satır ekler. IME kompozisyonu (`isComposing`) sürerken gönderim engellenir. Input altına kalıcı ipucu (`Enter ile gönder · Shift+Enter ile yeni satır`) ve güncellenmiş placeholder eklendi.
- **AI sohbet — daha okunur yazı** (`AiAssistantPanel.tsx`): Mesaj balonları ve metin blokları `text-xs → text-sm` (12→14px), boş-durum ipucu büyütüldü, kod blokları Monaco font boyutu 12→13, input alanı 12→14px.
- **Versiyon hizalama**: `package.json`, `XsltCraft.Api.csproj`, `XsltCraft.Application.csproj`, `XsltCraft.Domain.csproj`, `XsltCraft.Infrastructure.csproj` ve README rozeti `1.7.3 → 1.7.4`.

## [1.7.3] - 2026-07-12

### Fixed
- **XSLT Editör — önizleme yatay kaydırması sayfanın sol kenarına ulaşamıyordu** (`XsltEditorPreview.tsx`): Kaydırılabilir önizleme alanı, ölçeklenmiş (transform: `scale`) A4 sayfasını flex `justify-center` ile ortalıyordu. Monaco editörü genişletilip önizleme paneli daraltıldığında (ya da yakınlaştırıldığında) sayfa kapsayıcıdan daha geniş hale geliyor; ortalanan bir flex öğesi taşınca taşma iki yana eşit dağılıyor, oysa kaydırma kapsayıcısı yalnızca sona (sağa) kaydırabildiği için sayfanın **sol** kenarı erişilemez oluyordu. Hizalama `justify-content: safe center` ile değiştirildi: içerik sığdığında yine ortalanır, taştığında başlangıç hizalamasına düşerek her iki kenara da kaydırılabilir.

### Changed
- **Versiyon hizalama**: `package.json`, `XsltCraft.Api.csproj`, `XsltCraft.Application.csproj`, `XsltCraft.Domain.csproj`, `XsltCraft.Infrastructure.csproj` ve README rozeti `1.7.2 → 1.7.3`.

## [1.7.2] - 2026-07-06

### Fixed
- **XSLT Editör — AI sohbeti sekme değişiminde sıfırlanıyordu** (`XsltEditorPage.tsx`): AI paneli, Önizleme/XML Kaynak sekmesine geçilince React ağacından unmount edildiği için tüm konuşma kayboluyordu. Panel artık ilk açılıştan sonra mount'ta tutulur ve aktif değilken CSS (`hidden`) ile gizlenir; sekmeler arası geçişte sohbet (ve süren streaming yanıtı) korunur. Düz AI açılışı (`openAiBlank`) remount tetiklemez; taze sohbet yalnızca "Yeni sohbet" (↺) düğmesiyle ya da Problemler panelinden "AI'ya sor" akışında (bilinçli `key` değişimi) başlar.
- **AI, seçili XSLT bölgesine dair soruda alakasız yanıt veriyordu** (`PromptTemplates`, `Prompts/Core/Identity.md`): Kullanıcının editörde seçtiği XSLT, XML seçiminin aksine prompt'ta kendi etiketli bloğunu almıyor, yalnızca `XsltSummarizer`'a ipucu olarak geçiyordu; büyük şablonlarda seçili satırlar tüm template içinde erir ve 16K `Clip` penceresinde kırpılabiliyordu. Assistant prompt'una `<user_xslt_selection>` bloğu eklendi (tam stylesheet korunur, seçim ek ve ham blok olarak sunulur) ve sistem yönergesine "kullanıcı bir bölge seçtiyse yanıtını ona odakla" kuralı eklendi. Böylece dosya boyutundan bağımsız olarak model doğru bölgeye yanıt verir.

### Changed
- **Versiyon hizalama**: `package.json`, `XsltCraft.Api.csproj`, `XsltCraft.Application.csproj`, `XsltCraft.Domain.csproj`, `XsltCraft.Infrastructure.csproj` ve README rozeti `1.7.0 → 1.7.2`.

### Tests
- **`BuildMessagesGoldenTests.Assistant_WithXsltSelection`** eklendi: seçim varken prompt'ta `<user_xslt_selection>` bloğunun ve odaklanma yönergesinin yer aldığını doğrular; mevcut üç golden snapshot sistem-mesajı değişikliğine göre yenilendi. Application.Tests: 89 → **90**.

## [1.7.0] - 2026-06-28

### Added
- **Şablonlarım — klasör olarak toplu XSLT yükleme** (`UserXsltTemplateController.BulkUpload` → `POST /api/user-xslt-templates/bulk`, `BulkUploadUserXsltRequest`, `components/storage/BulkUploadModal.tsx`, `MyXsltTemplatesPage`): Tek "Toplu Yükle" modalından birden çok `.xslt` dosyası **veya** bir disk klasörü (`webkitdirectory`) seçilip **yeni ya da mevcut** bir klasöre tek seferde aktarılır. Her dosya sunucuda **fail-closed** doğrulanır (iyi-biçimli XML — `DtdProcessing.Prohibit` + `XmlResolver=null` — ve `XsltSafety.FindThreat`); geçersizler atlanıp dosya-bazında raporlanır, geçerliler tek transaction'da yazılır. Pro-gated (`GateSaveAsync`; Free → 402 upsell), sınırlar ≤100 dosya ve ≤2 MB/dosya. Yükleme bitince hedef klasöre yönlendirir.
- **Şablonlarım — toplu sabit not ekleme** (`IFixedNoteInjector`/`FixedNoteInjector`, `UserXsltTemplateController.BulkAddFixedNote` → `POST /api/user-xslt-templates/bulk-add-note`, `BulkAddFixedNoteRequest`, `components/storage/BulkAddNoteModal.tsx` + `BulkNoteResultDialog.tsx`): Toplu seçilen şablonların **koşulsuz** not gösterim döngüsüne (`//n1:Invoice/cbc:Note` ve `//n1:DespatchAdvice/cbc:Note`) sabit bir not metni gömülür. Snippet, döngünün **kendi gövdesinden türetilir** (şablonun `<b>Not:</b>`/`<tr><td>` stili korunur) ve döngüden hemen sonra **tam bir kez** render edecek şekilde dosyaya cerrahi olarak yerleştirilir (dosyanın geri kalanı byte-byte korunur — tüm XSLT yeniden serialize edilmez). Atası `xsl:if/when/choose` olan **koşullu (SGK vb.) notlara dokunulmaz**. Gizli marker yorumları (`<!-- xc:fixed-note -->`) ile idempotenttir: varsayılan **"değiştir"** modu mevcut sabit notu günceller (çoğalmaz), **"yeni not olarak ekle"** modu blok içine yeni satır ekler. Şablon başına sonuç (eklendi / not bölümü yok / kilitli / hata) bir diyalogda gösterilir ve "Önizle" ile mevcut önizleme paneline yönlendirilir. Owner-scoped (IDOR), başkasınca aktif düzenlenen şablonlar atlanır, Pro-gated.

### Changed
- **"Sabit Not Ekle" modalı sadeleştirildi** (`BulkAddNoteModal.tsx`): Kullanıcıya XPath/iç-işleyiş detayı veren teknik bilgi kutusu kaldırıldı. Ayrıca yeni toplu-işlem bildirimlerine süre (`durationMs: 5000`) eklendi.
- **Versiyon hizalama**: `package.json`, `XsltCraft.Api.csproj`, `XsltCraft.Application.csproj`, `XsltCraft.Domain.csproj`, `XsltCraft.Infrastructure.csproj` ve README rozeti `1.6.0 → 1.7.0`.

### Fixed
- **Toplu yükleme 30 MB istek sınırında başarısız oluyordu** (`BulkUploadModal.tsx`): Çok sayıda büyük XSLT'nin (gerçek GİB e-fatura şablonları ~250 KB+) tüm içeriği tek JSON gövdesinde gönderiliyor ve Kestrel'in varsayılan 30 MB istek-gövdesi sınırını aşıp bağlantı resetine ("provisional headers / 0 B transferred") yol açıyordu. Yükleme artık boyut-bazlı **partilere** bölünüyor (`buildBatches`: ≤10 MB ham içerik **ve** ≤50 dosya/istek); partiler sırayla gönderilip sonuçlar toplanır, "yeni klasör" tek kez oluşturulup tüm partiler aynı `folderId`'yi kullanır, buton parti ilerlemesini gösterir.
- **Sabit not, `xsl:variable` içindeki not döngüsüne gömülebiliyordu** (`FixedNoteInjector`): Bir `<xsl:variable>` (ör. `vareczanehizmetbedeli`) içinde tanımlı `//n1:Invoice/cbc:Note` döngüsü, atasında `if/when/choose` olmadığı için yanlışlıkla hedef seçilip not, çıktıya render edilmeyen bir değer-hesabına gömülüyordu. Tespit artık atasında **`variable`/`param`/`with-param`** de bulunan döngüleri dışlar — yalnız görünür gösterim döngüsü seçilir. Ek olarak enjeksiyon **kendini onarır** (`StripMarkerBlock`): mevcut marker bloğu önce çıkarılıp not doğru konuma yeniden yerleştirilir → "değiştir" çalıştırıldığında daha önce yanlış yere gömülmüş notlar otomatik düzelir; "ekle" modunda önceki notlar korunup birlikte taşınır.

### Security
- **Toplu uçlar için fail-closed XSLT doğrulama** (`UserXsltTemplateController`, `FixedNoteInjector`): Toplu yüklenen her XSLT, kalıcılaştırılmadan önce `DtdProcessing.Prohibit` + `XmlResolver=null` ile ayrıştırılır ve `XsltSafety.FindThreat` taramasından geçirilir (tekil `Create` yolunda bulunmayan kontrol — boşluk kapatıldı). Sabit not metni **kullanıcı girdisidir**; yalnızca `xsl:text` değer düğümü olarak gömülür (XML kaçışı otomatik) → markup/XSLT injection engellenir; enjeksiyon sonucu tekrar `XsltSafety` ile fail-closed taranır.

### Tests
- **`FixedNoteInjectorTests`** (`XsltCraft.Application.Tests/Xslt/`, 9 case): koşullu/koşulsuz döngü ayrımı, **`xsl:variable` içindeki döngülerin atlanması**, tek-kez render, XML kaçışı, idempotent "değiştir", "ekle" modu, **yanlış konuma gömülen notun kendini onarması**, Invoice + DespatchAdvice yolları, `NoNotesSection`/malformed XSLT. Application.Tests: 80 → **89**.

## [1.6.0] - 2026-06-21

### Added
- **Taslaklarım & Şablonlarım — arama, klasörleme ve favoriler** (`Folder` entity + `FolderKind`, `FolderController`, `components/storage/*`, `DraftsPage`/`MyXsltTemplatesPage`): Her iki XSLT şablon deposuna **anlık isim araması**, **düz (tek seviye) klasörler** (oluştur/yeniden adlandır/renk/sil — klasör silinince şablonlar silinmez, "Tümü"ne düşer), satır içi ve **toplu klasöre taşıma**, **favori (★)** ve sıralama (son güncelleme / oluşturulma / ad) eklendi. Klasörler `FolderKind {Draft, XsltTemplate}` ile alana göre izoledir; cross-kind taşıma engelli. Aktif klasör URL parametresinde (`?folder=`) tutulur, sol klasör kenar çubuğu + ortak `useTemplateLibrary` filtre/sıralama hook'u iki sayfada paylaşılır. Yeni uçlar: `GET/POST/PUT/DELETE /api/folders`, `PATCH /api/templates/{id}/folder|favorite`, `PATCH /api/user-xslt-templates/{id}/folder|favorite`. Sahiplik (IDOR) backend-zorunlu; paylaşılan XSLT'lerde klasör/favori bilgisi sahibe özeldir, listede sızmaz.
- **Rol yönetimi + XsltCraft Pro üyelik modeli** (`MembershipPlan`, `IEntitlementService`/`EntitlementPolicy`, `IUsageQuotaService`, `MeController`, `BillingController`): Mevcut `UserRole {User, Editor, Admin}` enum'una **dik** bir `Plan {Free, Pro}` ekseni eklendi (`User.Plan` + `User.PlanExpiresAt`). Etkin yetkiler rol + plan + abonelik geçerliliğinden hesaplanır (`EntitlementPolicy.Compute`, saf/test edilebilir); **Editör ve Admin tüm kotaları bypass eder**, süresi geçen Pro otomatik Free'ye düşer. Politika appsettings `Membership` bölümünden ayarlanır (limitlerde `0 = sınırsız`). Gate'ler **backend-zorunlu** (frontend yalnız UX):
  - **Standart (Free):** grid-canvas şablonu tasarlar/taslak kaydeder ama **XSLT indiremez** (402 → upsell); ham XSLT içeriğine erişemez; ücretsiz temaları kullanır/indirir; XSLT Editör'de düzenler/indirir ama **Şablonlarım'a kaydedemez** (Pro); AI **günde 1 soru**.
  - **Pro:** tam erişim ama **günde 3 indirme** (4.'te 429) + **50.000 token/gün**; ücretli temaların kilidi açılır.
  - Yeni günlük sayaçlar `UserAiUsages` tablosunda (`AiRequestCount`, `TemplateExportCount`; UTC gece yarısı sıfırlanır). `AiTokenBudgetService` → plan-bilinçli `UsageQuotaService` olarak genişletildi.
- **Ücretli/ücretsiz tema ayrımı** (`Template.IsPremium`, `AdminController`, `AdminThemesPage`): Admin hazır şablonlar panelinde tema "Ücretli" işaretlenebilir. Tema kütüphanesinde ücretli temalar **önizlenebilir** fakat "Bu temayı kullan" kilitlidir (Pro gerektirir); kart üzerinde "Ücretli" rozeti ve kilitli buton gösterilir.
- **Pro upsell akışı + admin grant** (`UpgradeModal`, `PricingPage` `/pricing`, `entitlementStore`, `PATCH /api/admin/users/{id}/plan`): Gate'li her işlemde açılan global yükseltme modalı; Free vs Pro karşılaştırma sayfası; Navbar'da plan rozeti / "Pro'ya Geç" CTA. Ödeme entegrasyonu (iyzico/PayTR) **Faz 2** — şimdilik `POST /api/billing/checkout` stub'dır ve Pro, admin panelinden (kullanıcı planı + bitiş tarihi) elle tanımlanır.
- **Admin Kullanım Raporu** (`IUsageReportService`, `AdminUsageController`, `AdminUsagePage` `/admin/usage`): Kullanıcı başına token, AI soru, kaydetme ve indirme — geçmişe dönük ve anlık. `UserAiUsages` (günlük token/istek/export) + `UserActivities` (save/download olayları) birleştirilir. Tarih aralığı (Bugün / Son 7-30-90 gün / özel), özet kartları + kullanıcı bazlı tablo + toplam satırı, günlük toplam trendi ve **CSV indirme**. Uçlar: `GET /api/admin/usage/report`, `GET /api/admin/usage/daily`. Sol menüye "Kullanım Raporu" eklendi.

### Changed
- **Versiyon hizalama**: `package.json`, `XsltCraft.Api.csproj`, `XsltCraft.Application.csproj`, `XsltCraft.Domain.csproj`, `XsltCraft.Infrastructure.csproj` ve README rozeti `1.5.0 → 1.6.0`.

### Security
- **Klasör uçları için sunucu tarafı girdi doğrulama** (`FolderController`): Klasör adı uzunluk sınırı (≤100) ve renk **allowlist**'i (`blue|emerald|amber|rose|violet|slate`; eşleşmeyen → `null`) backend'de zorlanır — ham `DbUpdateException`/500 ve API'yi tüketen başka istemcilerde olası stored-XSS yüzeyi önlenir. (security-reviewer bulgusu.)
- **Ham XSLT sızıntı noktaları kapatıldı** (`PreviewController`): `POST /api/preview/xslt` (kaydedilmemiş grid şablonu indirme yolu) artık `[Authorize]` + indirme kotasına tabidir; `GET /api/preview/theme/{id}/xslt-content` (geliştirici modu) **ücretli temalarda** Pro yetkisi ister. Plan kontrolleri JWT claim'ine değil **DB'ye** dayanır (para-ilişkili gate'ler otoritatif); ücretli tema XSLT'si yetkisiz kullanıcıya sunulmaz.

---

## [1.5.0] - 2026-06-20

### Added
- **AI — soru-bilinçli XSLT template retrieval** (`XsltSummarizer`, `TextFold`, `AiAssistantPanel`, `Xslteditor`): Büyük XSLT'lerde asistan, kullanıcının sorusunu bilmeden körlemesine ilk birkaç template'i gönderiyordu; geç sıradaki template'lerin gövdesini model hiç görmüyordu. Artık metin seçimi yoksa template'ler kullanıcının sorusuna **ve** XSLT editöründeki imleç satırına göre skorlanır (`RankTemplates`/`ScoreTemplate`: imza eşleşmesi +5, gövde +1, imleci kapsayan template +100; UBL prefix'leri `cbc:`/`cac:` local-name'e indirgenir) ve en alakalı template'ler tam gövdesiyle inline edilir. Inline bütçe 4K→8K char. Soru/imleç sinyali yoksa eski belge-sırası davranış korunur. XSLT seçimi + imleç satırı (`XsltSelection`/`XsltCursorLine`) artık assistant moduna uçtan uca taşınıyor (önceden yalnız XML seçimi gönderiliyordu).
- **ECC geliştirme çerçevesi (Faz 0–2)** (`CLAUDE.md`, `.claude/agents`, `.claude/skills`, `docs/ecc/**`): Native Claude Code konvansiyonuyla hafif bir agent/skill/doküman katmanı. Agentlar: `reviewer`, `security-reviewer`, `test-engineer`, `architect`, `planner`, `refactorer`. Skill'ler: `review-checklist`, `xss-xxe-checklist`, `playwright-e2e`. Dokümanlar: bağlam (`context/*`), mimari (`architecture/{backend,frontend,database,ai-system}.md`), kararlar (ADR 001–006), `standards.md`, `workflows.md`. Üretim koduna dokunmaz; geliştirme akışını standartlaştırır.
- **XSLT/XPath eval harness** (`backend/XsltCraft.Tests/Eval/`, `docs/ecc/evaluations/**`): `XsltEvalTests` (yapısal golden + SSRF reddi/benign regresyon case'leri) ve `XPathEvalTests` (namespace çözümleme, `count()`, boş sonuç, geçersiz ifade → "error"). `[Trait("Category","Eval")]` ile işaretli; CI'da **non-blocking** ayrı job, ana test koşusu `--filter Category!=Eval`.
- **Playwright E2E** (`frontend/xsltcraft-ui/e2e/`, `playwright.config.ts`, `.mcp.json`): `@playwright/test` ile commit'li smoke spec'leri (register→login→dashboard, korumalı sayfa yükleme, auth'suz→login redirect — 3/3 yeşil) + interaktif Playwright MCP sunucusu. `test:e2e` script'i eklendi.

### Changed
- **AI `max_tokens` 2048 → 4096** (`appsettings.json`, `appsettings.Development.example.json`, `AiOptions.cs`): Hem Ollama hem Gemini için yanıt üst sınırı iki katına çıkarıldı; uzun açıklamalar "max_tokens limitine ulaşıldı" ile kesilmiyor. (Ollama tarafında `NumCtx` 8192 sabit kaldı.)
- **`Fold` mantığı tekilleştirildi** (`TextFold`): Türkçe karakter folding'i `IntentClassifier`, `PatternSelector` ve `XsltSummarizer` arasında üç ayrı kopyaydı; tek `TextFold.Fold` yardımcısına çıkarıldı (tutarlı normalizasyon, duplicate logic giderme).
- **Versiyon hizalama**: `package.json`, `XsltCraft.Api.csproj`, `XsltCraft.Application.csproj`, `XsltCraft.Domain.csproj`, `XsltCraft.Infrastructure.csproj` ve README rozeti `1.4.0 → 1.5.0`.

### Security
- **XSLT SSRF / yerel dosya okuma açığı kapatıldı** (`XsltSafety`, `XsltGeneratorService`, `XsltTemplateRenderer`, `AdminController`): Kullanıcının binding XPath'i üretilen XSLT'ye verbatim gömülüyor ve Saxon render yolu `document()`/`doc()`/`unparsed-text()`/`collection()` fonksiyonlarını çalıştırıyordu → `/api/render` üzerinden SSRF/dosya-okuma. `XsltSafety.FindThreat` fail-closed tarama (XPath attribute'ları + harici import) ekler; generator doğrulaması ve admin tema yükleme tehdidi reddeder; Saxon `XsltCompiler`/`DocumentBuilder` `XmlResolver.ThrowingResolver` kullanır. Testler: `XsltSafetyTests` + eval case002 (reddi + benign regresyon).

---

## [1.4.0] - 2026-06-13

### Added
- **XSLT şablon paylaşımı** (`UserXsltTemplateShare` entity, `UserXsltTemplateController`): Şablon sahibi, kayıtlı bir XSLT şablonunu yetkilendirdiği başka kullanıcılarla paylaşabilir. Paylaşılan kullanıcı şablonu görüntüleyebilir **ve düzenleyebilir** (sahip ile aynı yetki seviyesi; ayrı view/edit ayrımı yok). Yeni uç noktalar: `GET/POST /api/user-xslt-templates/{id}/shares`, `DELETE /api/user-xslt-templates/{id}/shares/{userId}` (tümü yalnızca sahip). `GetById`/`Update` yetkisi `OwnerId == userId` yerine `CanAccess` (sahip **veya** paylaşılan); `Delete` ve paylaşım yönetimi sahip-only kalır. `GetAll` artık sahip olunan + benimle paylaşılanları birleştirir (`IsOwner`/`IsShared`/`OwnerName`).
- **Eşzamanlı düzenleme kilidi** (`UserXsltTemplate.EditingUserId`/`EditingHeartbeatAt`): Birden fazla kullanıcının erişebildiği bir şablonda biri aktif düzenlerken diğerlerine şablon **salt-okunur** açılır ve "Şu an X düzenliyor" uyarısı gösterilir. Kalp atışı (heartbeat) tabanlı; 90 sn boyunca yenilenmeyen kilit otomatik serbest kalır. Yeni uç noktalar: `POST /api/user-xslt-templates/{id}/lock/acquire` (al/tazele), `POST .../lock/release`. Editör yüklemede kilit alır, 30 sn'de bir heartbeat atar, ayrılırken serbest bırakır.
- **İyimser çakışma koruması** (`UpdateUserXsltRequest.ExpectedUpdatedAt`, `DateTimeOffset`): Kaydederken istemci yüklediği sürümün `updatedAt`'ini gönderir; DB'deki değer daha yeniyse (UTC, 1 sn tolerans) `409 Conflict` döner ve kullanıcıdan yeniden yükleme istenir. Kilitli kaynak için `Update` `423 Locked` döner.
- **Kullanıcı arama uç noktası** (`UsersController`): `GET /api/users/search?query=…` — paylaşım kişi seçici için, oturumlu her kullanıcıya açık (admin gerekmez), kullanıcı adı/e-posta/isimde arar, kendisi hariç ilk 10 sonucu döndürür.
- **`ShareTemplateDialog`** (`components/xslt-editor/ShareTemplateDialog.tsx`): Debounce'lı kullanıcı arama, avatarlı sonuç listesi ve mevcut paylaşımları kaldırma. `MyXsltTemplatesPage` artık paylaşılan şablonları "Paylaşılan • sahip adı" rozetiyle gösterir; sahip satırlarında Paylaş ikonu, paylaşılan satırlarda silme/yeniden-adlandırma gizli.
- **Şifre değiştirme** (`POST /api/auth/change-password`, `ChangePasswordRequest`, `profileService.changePassword`, `ProfilePage`): Yerel hesaplar mevcut şifrelerini doğrulayıp yeni bir şifre belirleyebilir. Mevcut şifre BCrypt ile doğrulanır; yeni şifre kuralı (en az 8 karakter, 1 büyük harf, 1 rakam) ve "eskiyle aynı olamaz" denetimi uygulanır; Google ile oluşturulmuş (şifresiz) hesaplar reddedilir. Güvenlik için tüm mevcut oturum token'ları iptal edilir, bu oturum için yeni access/refresh token verilir. `auth-sensitive` rate-limit politikasına tabidir.

### Changed
- **Kullanıcı adında nokta desteği** (`AuthController.UsernameRegex`, `RegisterPage`): Kullanıcı adı regex'i `^[a-zA-Z0-9_]{3,30}$` → `^[a-zA-Z0-9_][a-zA-Z0-9_.]{1,28}[a-zA-Z0-9_]$`. Artık nokta içerebilir, ancak başında/sonunda nokta olamaz. Backend ve frontend doğrulama mesajları hizalandı.
- **Kayıt sayfası teması** (`RegisterPage`): `AuthLayout` teması `A → D` (login ile aynı gri-mor tema).
- **Varsayılan Ollama modeli** (`OllamaOptions.Model`): `llama3.1:8b → qwen2.5-coder:3b` — daha düşük RAM kullanımı, daha hızlı prefill (v1.3.0'daki `appsettings` hizalamasıyla tutarlı varsayılan).
- **Versiyon hizalama**: `package.json`, `XsltCraft.Api.csproj`, `XsltCraft.Application.csproj`, `XsltCraft.Domain.csproj`, `XsltCraft.Infrastructure.csproj` ve README rozeti `1.3.2 → 1.4.0`.

### Fixed
- **Docker ENTRYPOINT yanlış assembly** (`backend/Dockerfile`): `dotnet XsltCraft.dll` → `dotnet XsltCraft.Api.dll`. API projesinin assembly adı `XsltCraft.Api` olduğundan container eski isimle başlatılamıyordu.
- **Admin kullanıcılar — aksiyon menüsü dışarı tıklama** (`AdminUsersPage` `ActionMenu`): Menü `position:fixed` olduğu için öğelerine tıklamak "dışarı tıklama" sayılıp menüyü hemen kapatıyordu. Dışarı-tıklama testi artık `btnRef` yerine container `ref`'i üzerinden yapılıyor; menü öğeleri sorunsuz tıklanabiliyor.

---

## [1.3.2] - 2026-06-08

### Improvement
- **Önizlemede görsele tıkla → base64 ara** (`XsltEditorPreview.tsx`, `XsltEditorPage.tsx`): Canlı önizlemede bir görsele tıklandığında, görselin `src` içindeki base64 verisinin ayırt edici bir parçası XSLT editöründe aranıp ilgili satıra gidiliyor. iframe tıklama script'i `<img>` (veya bir üst atası) algıladığında `base64,` sonrasındaki ilk ~48 baytı (çoğu JPEG/PNG'de ortak başlık) atlayıp sonraki ~80 karakteri benzersiz imza olarak gönderir; `exact` bayrağıyla bu parça kısaltılmadan birebir aratılır. Metin tıklamaları eski davranışını korur.
- **İlk satırda XML bildirimi denetimi** (`XsltEditorPage.tsx`): XSLT'nin ilk satırında `<?xml version="1.0" encoding="UTF-8"?>` bildirimi yoksa Problemler panelinde "XML Bildirimi Eksik" hatası (`ruleId: XML_DECL_MISSING`) gösterilir ve toplam hata sayacına dahil edilir. BOM ve baştaki boşluğa toleranslı regex ile tespit edilir.

### Changed
- **"AI'ya sor" — XML bildirimi hatası için kısa yanıt** (`XsltEditorPage.openAiForProblem`): Bu hata için AI'a hedefli prompt gönderiliyor — "çok kısa açıkla, yalnızca eklenecek satırı ve dosyanın ilk 3-4 satırını göster, tüm şablonu tekrar yazma". AI artık tüm şablonu geri basmıyor. Diğer hatalar eskisi gibi detaylı açıklama almaya devam ediyor.
- **Versiyon hizalama**: `package.json`, `XsltCraft.Api.csproj`, `XsltCraft.Application.csproj`, `XsltCraft.Domain.csproj`, `XsltCraft.Infrastructure.csproj` ve README rozeti `1.3.1 → 1.3.2`.

---

## [1.3.1] - 2026-05-16

### Fixed
- **V2 şablon indirme boş body üretiyordu** (`TemplateController.Download`): Endpoint, kayıtlı block tree'yi her zaman V1 (`BlockTreeDto`, section-tabanlı) olarak deserialize edip `generator.Generate(tree)` çağırıyordu. Grid-canvas editörü şablonu V2 formatında (`version: 2`, `blocks[*].gridLayout`, `sections` yok) kaydettiği için V1 üretici `tree.Sections` üzerinde dönerken hiç blok bulamıyor ve `<body><div class="page"></div></body>` çıktısı veriyordu. Fix: `generator.GenerateFromJson(template.BlockTree)` kullanılıyor — JSON'daki `version` alanına göre V1/V2 dispatch otomatik. `/api/preview` ve `/api/preview/xslt` zaten doğru dispatch ediyordu; tutarsızlık yalnızca kayıtlı şablon indirme yolundaydı.

### Changed
- **Versiyon hizalama**: `package.json`, `XsltCraft.Api.csproj`, `XsltCraft.Application.csproj`, `XsltCraft.Domain.csproj`, `XsltCraft.Infrastructure.csproj` ve README rozeti `1.3.0 → 1.3.1`.

---

## [1.3.0] - 2026-05-12

### Added
- **`IntentClassifier`** (`Application/Ai/IntentClassifier.cs`): Kullanıcı mesajını üç dala ayırır — `Smalltalk` ("selam", "teşekkürler", "kimsin"), `General` ("XSLT nedir?", "XPath nasıl çalışır"), `Code` (kod referansı içeren veya varsayılan). Regex/heuristik tabanlı; Türkçe karakter folding'i `PatternSelector` ile aynı. Kelime sınırı kontrolü ile "sehir → hi" gibi false-positive'ler engellendi. `RefactorSelection` task'ı ve `Selection`/`XmlSelection` dolu olduğunda her zaman `Code`.
- **`XsltSummarizer`** (`Application/Ai/XsltSummarizer.cs`): 6.000 karakteri aşan XSLT dosyalarını yapısal özete indirir — stylesheet header + `TEMPLATE INDEX` (imzalar + satır no) + odak template (kullanıcı seçimi varsa) veya ilk birkaç template gövdesi (4K char bütçesi). Regex tabanlı; invalid/mid-edit XSLT'ye toleranslı. Tipik 16K char XSLT için %40-60 küçülme.
- **Ollama `keep_alive`** (`OllamaOptions.KeepAlive`, default `"30m"`): Modelin RAM'de tutulma süresi; cold-start gecikmesini ortadan kaldırır. `OllamaChatRequest` payload'una top-level alan olarak eklendi.
- **Ollama `num_keep`** (`OllamaOptions.NumKeep`, default `1024`): Context window aşıldığında prompt başından korunacak token sayısı — Identity + Constraints (persona/güvenlik) hiçbir koşulda atılmaz.
- **Test suite genişletildi**: `IntentClassifierTests` (26 case — smalltalk/general/code dalları, refactor override, kelime sınırı), `XsltSummarizerTests` (8 case — eşik altı raw, eşik üstü özet, odak template, malformed XML toleransı, küçülme oranı garantisi). Toplam Application.Tests: 27 → 67.

### Changed
- **System prompt sıralaması** (`PromptTemplates.cs`): Eski sıra `Identity → patterns → Constraints → project_context` idi. Yeni sıra **sabit → değişken** olarak yeniden düzenlendi: `Identity → Constraints → patterns → project_context`. Ollama KV prefix cache'i, oturum boyunca Identity + Constraints bloğunu tekrar prefill etmez; ardışık sorularda saniyeler kazanılır.
- **`PromptTemplates.BuildMessages`** (Assistant modu): Niyete göre bağlam paketi şekillendirilir. Smalltalk → sadece Identity (patterns/Constraints/XSLT/XML hepsi atlanır, history 2 çift); General → Identity + Constraints + patterns + project_context (XSLT/XML atlanır, history 5 çift); Code → tam paket + `XsltSummarizer.Compose` ile büyük XSLT özetlenir (history 10 çift).
- **`OllamaOptions.FirstTokenTimeoutSeconds`** (`AiOptions.cs`): Varsayılan `8 → 30`. Yerel model cold-start'ında ilk token gecikmesi 8 sn'yi sık aşıyordu; 3b/7b modeller için daha gerçekçi sınır. `appsettings.json` override değeri de `15 → 30` ve `appsettings.Development.example.json` `8 → 30`.
- **`AiProviderOrchestrator` hata mesajı** (`AiProviderOrchestrator.cs`): Sabit "Ollama'yı başlatın (ollama serve)" suffix'i her durumda eklenmiyor. Mesaj artık hata koduna göre seçilir — `ollama_first_token_timeout` → "Yerel model ısınıyor olabilir, birkaç saniye sonra tekrar deneyin.", `ollama_connect_timeout` / `ollama_unavailable` → "Ollama'yı başlatın (ollama serve)…", `ollama_model_not_found` → "Modeli indirin: 'ollama pull <model>'.". Kullanıcı yanıltıcı "Gemini'ye bağlanılamadı" mesajıyla karşılaşmıyor.
- **Varsayılan Ollama modeli** (`appsettings.json`, README): `qwen2.5-coder:7b → qwen2.5-coder:3b` — daha düşük RAM kullanımı, daha hızlı prefill.
- **Golden snapshot'lar** yeniden onaylandı (3 dosya): `Refactor_RefactorSelection`, `Assistant_FirstTurn`, `Assistant_ThirdTurn_WithHistory` — system prompt sıra değişikliğini yansıtır.
- **Versiyon hizalama**: `package.json`, `XsltCraft.Api.csproj`, `XsltCraft.Application.csproj`, `XsltCraft.Domain.csproj`, `XsltCraft.Infrastructure.csproj` ve README rozeti `1.2.1 → 1.3.0`.

### Performance
- **"Selam" senaryosu**: Eski prompt ~10K token (Identity + tüm patterns + Constraints + project_context + 16K char XSLT + history) → ~30 sn prefill. Yeni: yalnızca Identity → ~300 token → ~1-2 sn.
- **Büyük XSLT teknik sorusu**: 16K char → 6-8K char özet (Katman 2) → prefill %40-60 azalır.
- **Ardışık sorular aynı oturumda**: Sabit prefix Ollama KV cache hit (Katman 3) + model 30 dk RAM'de tutuluyor → ilk token cevabı ~3-5 sn (önceden her seferinde 15-30 sn cold-start).

---

## [1.2.1] - 2026-05-03

### Fixed
- **CI Format check**: `PromptTemplates.cs`, `PatternSelector.cs` ve `BuildMessagesGoldenTests.cs` üzerinde trailing whitespace temizlendi; `dotnet format --verify-no-changes` artık hatasız geçiyor (PR #8 backend job kırmızıdan yeşile döndü).
- **BuildMessages golden snapshots**: v1.2.0'da `Identity.md`'ye eklenen "Selamlama veya XSLT ile ilgisiz mesajlarda kısa ve doğal Türkçe yanıt ver" satırı sistem promptuna yansıdığı için 3 Verify golden snapshot (`Refactor_RefactorSelection`, `Assistant_FirstTurn`, `Assistant_ThirdTurn_WithHistory`) güncel çıktıyla yeniden kabul edildi. Lokal: 27/27 geçti.

### Changed
- **Versiyon hizalama**: `package.json`, `XsltCraft.Api.csproj`, `XsltCraft.Application.csproj`, `XsltCraft.Domain.csproj`, `XsltCraft.Infrastructure.csproj` ve README rozeti `1.2.0 → 1.2.1`.

---

## [1.2.0] - 2026-05-03

### Added
- **Hakkında sayfası** (`AboutPage.tsx`): Placeholder yerine standart bilgi sayfası — versiyon rozeti (`__APP_VERSION__`), uygulama açıklaması, 4 öne çıkan özellik kartı (XSLT Editör, Tema Kütüphanesi, AI Asistan, Taslaklar) ve telif satırı. `lucide-react` ikonları + Tailwind utility class'ları.
- **README** baştan sona güncellendi: V2 grid canvas, AI asistan, UBL-TR doğrulama, XSLT 2.0 / Saxon HE 10.9, MinIO, admin paneli ve güncel API tablosu.

### Changed
- **`OllamaOptions.NumCtx`** (`AiOptions.cs`): Varsayılan `8192`. Sistem promptu (Identity + patterns + Constraints + proje bağlamı) ~3-4K token'a ulaştı; `num_ctx` verilmezse 2048-token varsayılanı promptu keserek pattern kurallarını yutuyordu.
- **`OllamaChatOptions.NumCtx`** (`OllamaAssistantProvider.cs`): `num_ctx` parametresi Ollama `/api/chat` payload'una eklendi; `OllamaOptions.NumCtx`'ten beslenir.
- **`Identity.md`**: Selamlama veya XSLT-dışı mesajlarda kısa-doğal Türkçe yanıt kuralı eklendi (savunma 2. katman — `PatternSelector` fallback'ı kaçırırsa bile model zorla XSLT üretmez).
- **Versiyon hizalama**: `package.json`, `XsltCraft.Api.csproj`, `XsltCraft.Application.csproj`, `XsltCraft.Domain.csproj`, `XsltCraft.Infrastructure.csproj` ve README rozeti `1.1.0 → 1.2.0`.

### Fixed
- **"Selam" → hayali XSLT planı bug'ı** (`PatternSelector.cs`): Hiçbir pattern eşleşmeyen 0–1 kelimelik mesajlarda `Fallback()` artık çağrılmıyor (`[]` döner). Önceki davranış: kullanıcı `"selam"` yazdığında `["invoice-header", "invoice-line"]` injection yapılıyor + Constraints "Plan + xslt kodu" çıktısı zorluyordu → model hayali XSLT değişiklik planı + kod bloğu üretiyordu. Sınır: `wordCount >= 2 ? Fallback() : []`.
- **`PatternSelectorTests`**: Boş istek ve `"selam"` case'leri `[]` beklentisiyle güncellendi (26/26 test geçti).

---

## [1.1.0] - 2026-05-01

### Added
- **`PromptRegistry`** (`Ai/PromptRegistry.cs`): Assembly embedded resource'lardan lazy-loading ile UBL-TR prompt içeriklerini yükleyen statik registry. YAML front-matter (`id`, `triggers`) regex ile parse edilir; pattern'ler `IReadOnlyDictionary<string, PromptPattern>` olarak double-check lock ile önbelleklenir.
- **`PromptPattern` record** (`Ai/PromptRegistry.cs`): `Id`, `Triggers`, `Content` üçlüsünü temsil eden değer tipi — Madde 2 `PatternSelector` tarafından tüketilecek.
- **`AiMode` enum** (`Ai/AiMode.cs`): `Refactor | Assistant` — Madde 3 `BuildMessages` için zemin.
- **Embedded markdown prompt dosyaları** (`Prompts/`):
  - `Core/Identity.md` — Mühendis rolü, UBL-TR namespace tabanı, görev tanımı, güvenlik kuralları.
  - `Core/Constraints.md` — Çıktı formatı ve kısıtlamalar (eski `CommonConstraints` içeriği).
  - `Patterns/InvoiceNote.md` — `cbc:Note` görünürlük pattern'i.
  - `Patterns/SupplierPartyPerson.md` — `AccountingSupplierParty` kişi bilgisi pattern'i.
  - `Patterns/CustomerPartyPerson.md` — `AccountingCustomerParty` kişi bilgisi pattern'i.
  - `Patterns/SupplierPartyAddress.md` — `AccountingSupplierParty` adres/iletişim pattern'i.
  - `Patterns/CustomerPartyAddress.md` — `AccountingCustomerParty` adres/iletişim pattern'i.
  - `Patterns/InvoiceHeader.md` — Fatura başlık alanları pattern'i (15 alan, [A]/[B] sınıflandırması).
  - `Patterns/InvoiceLine.md` — InvoiceLine tablo kolonları pattern'i (18 kolon + değişken tablosu).
  - `Patterns/LegalMonetaryTotal.md` — Dip toplamları pattern'i (15 satır + SGK değişken tablosu).

### Changed
- `XsltCraft.Application.csproj`: `<EmbeddedResource Include="Prompts\**\*.md" />` eklendi; `<InternalsVisibleTo Include="XsltCraft.Application.Tests" />` ile test projesine internal erişim açıldı.
- `Ai/PromptTemplates.cs`: ~535 satır `SystemRules`/`CommonConstraints` const string kaldırıldı; `Build()` ve `BuildAssistant()` thin wrapper'lara indirgendi. `BuildMessages(req, mode)` internal unified builder eklendi.
- `Ai/PatternSelector.cs`: Türkçe karakter folding (ı→i, ş→s, ç→c, ğ→g, ü→u, ö→o) + substring trigger matching + XSLT content signal (+1 skor) ile en fazla 4 pattern seçimi; fallback: `invoice-header + invoice-line`.
- Tüm 8 pattern `.md` trigger listeleri compound trigger'lara dönüştürüldü (overlap giderme: `satıcı kişi` / `satıcı adres`, `alıcı kişi` / `alıcı adres` vb.).
- `XsltCraft.slnx`: `XsltCraft.Application.Tests` projesi solution'a eklendi.

### Tests
- **`XsltCraft.Application.Tests`** projesi oluşturuldu (xunit 2.9.3, Verify.Xunit 31.12.5, net10.0).
- `PromptRegistryTests` (5 test): Identity/Constraints non-empty + 8 pattern yükleme + count = 8 doğrulaması.
- `PatternSelectorTests` (12 test): 10 `TheoryData` case, XSLT signal testi, max-4 pattern sınırı.
- `BuildMessagesGoldenTests` (3 Verify snapshot): `Refactor_RefactorSelection`, `Assistant_FirstTurn`, `Assistant_ThirdTurn_WithHistory` — mesaj listesi tamamen snapshot'lanmış.
- **Toplam: 26/26 test geçti.**

> **Sprint 1 (P0) tamamlandı.** Tüm 4 madde (`PromptRegistry`, `PatternSelector`, `BuildMessages`, golden testler) `develop` branch'ine merge edildi.

---

## [1.0.0] - 2026-04-26

### Added
- **AI Asistan**: XSLT editörüne entegre AI asistan paneli (`AiAssistantPanel`); sohbet geçmişi, NDJSON streaming yanıt, iptal (AbortController) ve toast bildirimleri. Sağ sidebar'dan açılır; UBL-TR e-Fatura/e-Arşiv bağlamında Türkçe yanıt verir.
- **AI Refactor Diyaloğu**: Editörde seçili XSLT bölümü için before/after diff önizlemeli `AiRefactorDialog`; kullanıcı onayı sonrası seçili aralık güvenle değiştirilir.
- **AI Provider Orchestrator**: Birincil sağlayıcı Ollama (`qwen2.5-coder:7b`), opsiyonel cloud fallback Gemini (`GeminiAssistantProvider`). `ConnectTimeout` ve `FirstTokenTimeout` için iki ayrı `CancellationTokenSource` zinciri ile streaming kesilmesi engellenir.
- **AI Endpoint'leri** (`/api/ai`):
  - `GET /api/ai/status` — AI etkin mi (UI butonlarını gizler/gösterir, `[AllowAnonymous]`).
  - `POST /api/ai/assistant` — Sohbet endpoint'i, NDJSON streaming, rate-limit `ai-assistant`.
  - `POST /api/ai/refactor-selection` — Seçili XSLT aralığını refactor eder.
- **Admin Feature Flag Yönetimi** (`/api/admin/feature-flags`): `GET|PUT /ai` (AI özelliğini açıp kapama), `GET /ai/health` (sağlayıcı sağlık durumu), `GET|PUT /ai/provider` (aktif sağlayıcı seçimi), `GET /ai/usage?date=YYYY-MM-DD` (günlük token/istek kullanımı).
- **Admin AI sayfası**: `/admin/ai` — feature flag toggle, sağlayıcı sağlık paneli, sağlayıcı seçimi, günlük kullanıcı bazlı token/istek kullanım raporu.
- **`FeatureFlag` entity ve migration** (`AddFeatureFlag`): Veritabanı tabanlı feature flag altyapısı; AI özelliği için runtime toggle.
- **`UserAiUsage` entity ve migration** (`AddAiUsageAndFlagValue`): Kullanıcı başına günlük AI istek sayısı ve token bütçesi takibi (`IAiTokenBudgetService`).
- **Toast bildirim sistemi**: Global `toastStore` (Zustand) ve `ToastContainer` bileşeni; AI hata/iptal akışları başta olmak üzere uygulama genelinde kullanılabilir.
- **AI rate limiting**: `Program.cs` içinde `ai-assistant` policy — kullanıcı başına eş zamanlı AI streaming isteklerini sınırlar.
- **Editör AI entegrasyonu**: `XsltEditorPage` ve `Xslteditor` bileşenlerinde AI panel toggle, seçim tabanlı refactor tetikleyici ve `ProblemsPanel` AI önerisi entegrasyonu.

### Changed
- `appsettings.json` ve `appsettings.Development.example.json` dosyalarına `Ai` bölümü (Ollama + Gemini config) eklendi.
- Sidebar'a "AI Asistan" ve admin altına "AI Yönetimi" menü öğeleri eklendi.

---

## [0.9.0] - 2026-04-25

### Added
- **Taslaklarım Önizleme Paneli**: Taslaklarım listesinde her satırda önizleme ikonu (Eye) eklendi; tıklandığında sağda iframe split-panel açılır, varsayılan e-Fatura XML ile blok ağacı render edilir. "Editörde Düzenle" butonuyla doğrudan editöre geçiş sağlanır.
- **Şablonlarım Önizleme Paneli**: XSLT şablonları listesinde aynı split-panel önizleme akışı; XSLT içeriği `POST /api/preview/raw` üzerinden render edilir. "XSLT Editörde Aç" butonuyla editöre geçiş.
- **`TemplatePreviewPanel` bileşeni**: Taslaklarım ve Şablonlarım sayfaları arasında paylaşılan yeniden kullanılabilir önizleme paneli; şablon adı, yükleniyor göstergesi, aksiyon butonu ve kapat kontrolü içerir.
- **`POST /api/preview/user-template/{id}` endpoint'i**: Kullanıcının blok ağacı tabanlı (V1 ve V2) şablonlarını backend'de önizlemek için yeni endpoint; V1/V2 format tespiti ve XSLT üretimi backend'de gerçekleşir.
- **`previewFromUserTemplate` servis fonksiyonu**: Frontend'de yeni endpoint'i çağıran `previewService.ts` fonksiyonu.
- **Admin Kullanıcı Detay Paneli**: Kullanıcı listesinde ⋯ menüsüne "Detaylar" seçeneği eklendi; sağdan kayan panel ile kullanıcı profili, istatistikler (kaydetme/indirme sayısı), son giriş/aktivite tarihi ve aksiyon butonları gösterilir.
- **Kullanıcı adına göre arama**: Admin kullanıcı listesi arama kutusuna `username` alanı eklendi; e-posta, isim ve kullanıcı adına göre filtreleme destekleniyor.

### Changed
- Admin panel kullanıcı listesinde kullanıcı adı (`@username`) birincil isim olarak gösteriliyor; e-posta ikincil satıra taşındı.
- Admin kullanıcı action menu dropdown'u viewport sınırını aşan durumlarda yukarı açılacak şekilde `getBoundingClientRect` + `position:fixed` ile konumlandırılıyor.
- Sidebar'da admin "Temalar" menü etiketi → "Hazır Şablonlar" olarak güncellendi.

### Fixed
- **V1/V2 blok ağacı tespiti (`XsltGeneratorService`)**: `GenerateFromJson` her zaman V1 mantığını çalıştırıyordu; V2 şablonlarında (`version: 2`) boş XSLT üretilip önizleme boş görünüyordu. `version` alanına göre `GenerateV2()` / `Generate()` dallanması eklendi.
- **Editör sayfası açılmıyordu (`EditorPage`)**: Taslaklarım'dan şablon açıldığında sayfa boş kalıyordu; üç ayrı hata vardı:
  - `handleNamePromptConfirm` (`useCallback`) `if (isLoading) return` erken dönüşünden sonra tanımlanıyordu → React hook sırası ihlali → bileşen çöküyordu. `useCallback` erken dönüş öncesine taşındı.
  - `isLoading` başlangıç değeri `false` olduğu için Canvas, Zustand store'undaki eski blokları yükleme ekranı gösterilmeden önce render ediyordu. `useState(!!routeTemplateId)` ile mevcut şablon açılışında yükleme ekranı anında gösterilmesi sağlandı.
  - Yükleme başlamadan önce `resetTree()` çağrılmadığından önceki editör oturumunun bayat blokları yeni şablonun üzerine biniyordu.

---

## [0.8.0] - 2026-04-25

### Added
- **Admin Kullanıcı Yönetimi**: `/admin/users` sayfası; kullanıcı listesi (kullanıcı adı, e-posta, rol, durum, kayıt tarihi, son login, kullanım sayıları), rol atama (Admin / Editor / User), aktif/pasif toggle, manuel kullanıcı oluşturma, şifre sıfırlama ve silme.
- **Editor rolü**: `UserRole` enum'una `Editor` değeri eklendi (yetki kapsamı sonraki sürümde netleşecek).
- **Kullanım takibi**: `UserActivity` tablosu — kullanıcı başına kaydetme ve indirme olayları izleniyor; admin paneli özet kartında toplam aktivite sayısı görünür.
- **Kullanıcı son login takibi**: `User.LastLoginAt` alanı; her başarılı girişte güncellenir.
- **Admin özet kartları**: Aktif kullanıcı sayısı, pasif kullanıcı sayısı ve toplam aktivite sayısı (tüm sistem toplamı, sayfa bazlı değil).
- **Kullanıcı adı ile giriş**: Giriş ekranı artık e-posta yerine kullanıcı adı (username) kullanır. Kayıt ekranına kullanıcı adı alanı eklendi; Google ile giriş yapan yeni kullanıcılar için e-posta önekinden otomatik benzersiz kullanıcı adı üretilir.

### Changed
- `POST /api/auth/login` artık `email` yerine `username` alanı alır.
- `POST /api/auth/register` artık zorunlu `username` alanı içerir (3-30 karakter, harf/rakam/alt çizgi).
- Admin paneli "Kullanıcıları Yönet" menü öğesi kenar çubuğuna eklendi.

### Security
- Pasif kullanıcılar login ve refresh endpoint'lerinde 403/401 döner; mevcut access token süresi dolana kadar çalışmaya devam eder.
- Şifre sıfırlama ve kullanıcı deaktivasyonunda tüm refresh token'lar revoke edilir.
- Admin kendi hesabını silemez, deaktive edemez veya rolünü değiştiremez.

---

## [0.7.0] - 2026-04-24

### Added
- **Admin Snippet Kütüphanesi**: Admin kullanıcılar `/admin/snippets` sayfasından tüm kullanıcılara görünecek global snippet'lar oluşturabilir, düzenleyebilir ve silebilir. `UserSnippet.IsPublic` alanı etkinleştirildi — veritabanı migration gerekmedi.
- **Kütüphane bölümü (SnippetManagerDialog)**: Kullanıcı snippet yöneticisinde kişisel snippet'ların altında "XsltCraft Kütüphanesi" başlığıyla ayrılmış bölüm; kütüphane snippet'ları mor yıldız ikonu ile işaretli, düzenleme/silme butonları gizli.
- **Admin paneli Snippet Kütüphanesi menüsü**: Ana kenar çubuğundaki Admin Paneli accordion'una "Snippet Kütüphanesi" alt öğesi eklendi (`/admin/snippets`); XSLT Editör kenar çubuğuna da kütüphane ikonu bağlantısı eklendi.
- `GET /api/user-snippets` artık kullanıcının kendi snippet'larına ek olarak tüm `IsPublic=true` snippet'ları da döner (kişisel önce, kütüphane sonra).
- `GET|POST|PUT|DELETE /api/admin/snippets` endpoint'leri — yalnızca Admin rolüne açık; PUT/DELETE yalnızca `IsPublic=true` kayıtlara izin verir.

---

## [0.6.1] - 2026-04-23

### Fixed
- **GİB karekod JSON tek satır**: Yeni şablon oluşturmada karekod bloğu eklendiğinde üretilen XSLT'deki JSON payload artık tek satırda yazılıyor. Önceki çok satırlı yapıda virgüller arasında boşluk/satır sonu oluşuyordu; bu durum karekodun hatalı okunmasına yol açabiliyordu.

---

## [0.6.0] - 2026-04-22

### Added
- **Blok kenar boşlukları**: `GridBlockLayout`'a `marginTop`, `marginBottom`, `marginLeft`, `marginRight` (mm) alanları eklendi; PropertyPanel'de "Kenar Boşlukları" bölümünden düzenlenebilir. Değerler önizleme çıktısında `padding + box-sizing:border-box` olarak uygulanır — canvas konumunu ve sweep algoritmasını etkilemez.
- **Z-index overlay katmanı**: `zIndex > 0` olan bloklar sweep akışından ayrılır; `.page` üzerine `position:absolute` ile render edilir. Birden fazla overlay bloğu CSS `z-index` sırasıyla üst üste binebilir; canvas konumlarıyla birebir örtüşür.

### Fixed
- **Divider/Spacer band-spanning**: `Divider` ve `Spacer` tipleri genişliklerinden bağımsız olarak her zaman sweep band'ini kapatır. Geniş ama full-width eşiğini aşmayan Divider'ların (ör. 155 mm) sonraki dar blokları kendi kolonuna emmesi önlendi; yan yana dizilim doğru çalışıyor.
- **İlk blok kolon hizalaması**: Kolon içindeki ilk bloğun `margin-top` değeri band tepesinden (Y=0) değil, bloğun kendi Y koordinatından hesaplanıyor (`bgl.Y - bandTop`). Farklı Y'lerdeki bloklar artık canvas'taki konumlarıyla hizalanıyor.
- **Full-width blok sonrası yan yana dizilim**: Full-width bir bloktan (ör. Fatura Satırları) sonra gelen dar bloklar kendi band'lerinde yan yana yerleşebiliyor; önceki band sweep'i tarafından emilme sorunu giderildi.

---

## [0.5.1] - 2026-04-21

### Fixed
- **V2 grid-canvas preview taşma**: `editorStore.addBlock` ve `updateBlockGridLayout` artık `clampToPage` ile A4 sınırlarına kilitleniyor (drag / resize / PropertyPanel input tek noktadan).
- **V2 blok üst üste binme**: `XsltGeneratorService.BuildBodyV2` şerit (band) + sütun akış algoritmasıyla yeniden yazıldı. Bloklar Y'ye göre taranır, X-kesişimine göre sütunlara eklenir; birden çok sütunla kesişen geniş blok (ör. Fatura Satırları) yeni bir şerit başlatır. `autoHeight` blok büyüdüğünde altındaki bloklar ve sonraki şeritler doğal olarak aşağı kayar — üst üste binmez, WYSIWYG korunur.
- **.page CSS**: `position:relative` + `overflow:hidden` eklendi; A4 dışı taşmalar kırpılır.

### Removed
- `GroupIntoRows` / `RenderV2Row` ölü kodu (~80 satır) temizlendi.

---

## [0.5.0] - 2026-04-19

### Added
- **UBL-TR İş Kuralları Doğrulama**: 40+ UBL-TR 2.1 iş kuralı motoru (`UblTrBusinessRuleService`); zorunlu alan, tutar tutarlılığı ve vergi doğrulaması; ihlaller satır numarasıyla listeleniyor
- **Sekmeli Problemler Paneli**: XML ayrıştırma hataları, XSLT doğrulama hataları ve UBL-TR iş kuralı ihlalleri tek panelde; sekme başlıklarında badge sayacı
- **XPath Konsolu**: Monaco editörlü interaktif XPath 1.0 sorgu paneli; namespace-aware; sonuçlar node tipi, adı ve değeriyle gösteriliyor
- **XML Kaynak Sekmesi**: Editörde XSLT ↔ XML kaynak görünümü arasında hızlı geçiş
- **XSLT Profiler**: Transform süresi ölçümü, yavaş bölge tespiti ve performans önerileri
- **Snippet Kütüphanesi**: Kullanıcıya özel XSLT snippet oluşturma/düzenleme/silme; `Ctrl+Space` ile editörde autocomplete; tam CRUD API (`/api/user-snippets`)
- **Önizleme Zoom Kontrolü**: %50–%200 arası 7 kademe zoom (ZoomIn / ZoomOut / %100 reset); önizleme paneli başlığında kompakt kontrol çubuğu
- **Seçili Satırları Biçimlendirme**: Sağ tık menüsünden seçili satırları XML-fragment farkındalıklı biçimlendirme; geçersiz fragmentleri geçici root ile sarar
- **Klavye Kısayolları Diyaloğu**: Tüm editör kısayollarını listeleyen `ShortcutsDialog`; toolbar'dan erişilebilir
- **About Sayfası**: Uygulama versiyonu, teknoloji stack'i ve bağlantılar
- `UblTrController`: `POST /api/ubltr/validate` endpoint'i
- `XPathController`: `POST /api/xpath/evaluate` endpoint'i
- `UserSnippetsController`: Snippet CRUD endpoint'leri
- `XPathEvaluator`: Namespace-aware XPath 1.0 değerlendirici
- `AddUserSnippet` migration: `UserSnippets` tablosu
- `docker-compose.prod.yml`, `Dockerfile`'lar, `nginx.conf`, `update.sh` — production altyapısı
- `vite-env.d.ts`: Vite ortam değişkeni tip tanımları

### Fixed
- Pre-commit hook false-positive: `vite-env.d.ts` artık `.env` kalıbıyla eşleşmiyor
- Pre-push hook false-positive: `${POSTGRES_PASSWORD}` env var referansı artık secret olarak işaretlenmiyor
- `dotnet format` whitespace hataları: `XPathModels.cs`, `XPathEvaluator.cs`, `XsltGeneratorService.cs`

---

## [0.4.0] - 2026-04-16

### Added
- **V2 Grid Canvas**: Bloklar artık A4 sayfası üzerinde serbest X/Y koordinatlarıyla (mm) yerleştiriliyor; eski bölüm tabanlı (V1) editörün yerini aldı
- **Satır-gruplu akış render**: Önizleme XSLT'sinde `z-index=0` bloklar Y-aralığı örtüşme tabanlı satır gruplama algoritmasıyla `flex-row` olarak render ediliyor; `autoHeight` bloklar altındakileri aşağı itiyor
- **Overlay katmanı**: `z-index>0` olan bloklar `position:absolute` ile üst üste bindirilebilir; yüksek z-index öndedir
- **ResizeHandles**: Seçili bloğu 8 yönde pixel-perfect yeniden boyutlandırma
- **Klavye navigasyonu**: Seçili blok yön tuşlarıyla 1 mm, `Shift` ile 5 mm hareket ettirilebilir
- **Undo/Redo**: `Ctrl+Z` / `Ctrl+Y` ile 20 adım geri/ileri
- **Blok kopyalama**: `Ctrl+D` / `duplicateBlock` ile seçili blok +5 mm offset ile kopyalanır
- **Z-index kontrolü**: Property panel'den blok öne/arkaya gönderilir; negatif değer engellendi
- **PartyInfo bölünmesi**: Palette'te "Satıcı Bilgileri" ve "Alıcı Bilgileri" olarak iki ayrı hazır blok; `configOverride` pipeline ile önceden yapılandırılmış gelir
- **Türkçe blok etiketleri**: Canvas üzerindeki tüm blok adları Türkçeleştirildi
- **MinIO depolama**: Faz 6 — MinIO kurulumu ve secret yönetimi; dosya depolama S3-uyumlu MinIO'ya taşındı
- **XSLT editör iyileştirmeleri**: Auto-format, folding range provider ve UI geliştirmeleri
- **XML dosya boyutu doğrulaması**: Yüklenen XML dosyaları için boyut sınırı ve istek limiti artırıldı
- `gridSnap.ts`: `snapToGrid`, `clampToPage`, `pxToMm` yardımcı fonksiyonları
- `treeMigration.ts`: V1 (bölüm tabanlı) → V2 (grid tabanlı) otomatik migrasyon yardımcısı
- `canvasRefs.ts`: `canvasPageRef`, `canvasScaleRef`, `CANVAS_DROPPABLE_ID` paylaşılan modül ref'leri

### Changed
- Tüm blok tipleri için varsayılan `autoHeight: true`; yalnızca Divider, Spacer, GibKarekod, GibLogo sabit yükseklik
- Divider varsayılan yüksekliği 3 mm → 10 mm
- V2 sayfa stili: `height: auto; min-height: 297mm; overflow: hidden` — içerik uzadığında sayfa büyür, print'te doğal sayfalama
- Palette VERİ kategorisinden "KDV Özeti" ve "Toplamlar" kaldırıldı
- `addBlock` aksiyonu isteğe bağlı `configOverride` parametresi kabul ediyor

### Fixed
- Önizlemede auto-height blokların altındaki blokların üst üste binmesi giderildi
- Yön tuşlarının ilk hareketten sonra yanıt vermemesi (stale closure) `useRef` pattern ile düzeltildi
- Negatif `z-index` değerinin bloğu canvas'tan gizlemesi engellendi
- TypeScript build hataları: `config` cast, `ResizeHandles` çift `cursor`, kullanılmayan import
- V1 `SectionComponent.tsx` kaldırıldı (V2'de kullanılmıyor)
- `canvasRefs.ts` ayrı dosyaya alınarak ESLint `react-refresh/only-export-components` uyarısı giderildi

---

## [0.3.1] - 2026-03-29

### Fixed
- `SectionComponent.tsx` `toggleLayout` fonksiyonunda `width` property'sinin nesne spread ile çakışmasından kaynaklanan TypeScript derleme hatası giderildi (`TS2783: 'width' is specified more than once`)

---

## [0.3.0] - 2026-03-29

### Added
- **Toplu seçim/silme**: Şablonlarım ve Taslaklarım sayfalarında çoklu satır seçimi ve toplu silme işlevi eklendi
- **Çok sütunlu blok gruplama**: Editörde 3 sütunlu bölümlerde her bloğa sütun ataması yapılabiliyor (`col` property); aynı sütundaki bloklar dikey sıralanıyor
- **Sütunlar arası drag-drop**: `ColDropZone` bileşeni ile bloklar sürüklenerek sütunlar arasında taşınabiliyor
- **3 sütun genişlik oranı**: Eşit %33.33 yerine Sütun1=%40, Sütun2=%30, Sütun3=%30 olarak ayarlandı (`2/5` ve `3/10` genişlik değerleri eklendi)
- **Self-contained XSLT**: Image bloğu asset'leri önizleme ve XSLT indirme sırasında `base64 data URI` olarak gömülüyor; indirilen XSLT harici sunucu bağımlılığı olmadan çalışıyor
- **GİB Karekod formatı**: QR içeriği lowercase alan adları, YOLCUBERABERFATURA koşulları ve quoted değerlerle güncellendi
- `BlockLayout.col` (frontend) ve `BlockLayoutDto.Col` (backend) eklendi; sütun bazlı blok konumlandırması destekleniyor
- `BlockWidth` tipine `2/5` ve `3/10` değerleri eklendi

### Changed
- `xsl:stylesheet version="1.0"` → `version="2.0"` olarak güncellendi
- `unitCode` xsl:when değerleri okunabilirlik için alt alta yazılıyor (`AppendLine`)
- `RenderColGrouped` backend metodu: aynı sütundaki bloklar `display:block;width:100%` wrapper ile dikey diziliyor

### Fixed
- Aynı sütuna eklenen blokların yan yana değil, üst üste görünmesi sağlandı
- Çok sütunlu bölümlerde layout değiştirildiğinde mevcut blokların sütun genişliği doğru güncelleniyor

---

## [0.2.0] - 2026-03-28

### Added
- Varsayılan UBL 2.1 e-Fatura XML örneği eklendi (`default-invoice.xml`)
- ThemeUsePage: Kullanıcıdan XML beklenmeden doğrudan önizleme açılıyor
- EditorPage (Yeni Şablon): Sayfa açılışında XML store varsayılan fatura ile önyükleniyor
- CI pipeline: `ci.yml` ve `release.yml` workflow'ları eklendi

### Changed
- ThemeUsePage artık Phase-1 XML yükleme ekranını atlar; "XML Değiştir" butonu toolbar'da kalır
- EditorPage yeni şablon modunda XML store her açılışta sıfırlanır ve varsayılan XML yüklenir

### Fixed
- Frontend lint hataları giderildi (24 error → 0)
- CI'da frontend `working-directory` yolu düzeltildi
- `dotnet format` whitespace uyumsuzlukları düzeltildi

### Security
- pre-commit hook: `.github/workflows/` dizini secret taramasından muaf tutuldu

---

## [0.1.0] - 2024-02-15

### Added
- Initial XsltCraft monorepo structure
- React 19 + TypeScript frontend with TailwindCSS
- C# .NET 10 backend with PostgreSQL
- XSLT template editor with real-time validation
- UBL 2.1 e-Fatura standard support
- E-İrsaliye (shipping invoice) support
- JWT + Google OAuth authentication
- Local storage (dev) and S3 storage (prod) integration
- Template saving and versioning
- Block-based template designer

### Changed
- Migrated to new GitHub repository (XsltCraft-v2)
- Restructured monorepo with frontend/backend separation

### Fixed
- TypeScript strict mode compliance
- EditorStore state management
- XSLT namespace resolution

### Security
- JWT token validation
- API endpoint authentication

---

## Format Guide

Use these sections in your entries:

- **Added** — New features
- **Changed** — Changes in existing functionality
- **Deprecated** — Soon-to-be removed features
- **Removed** — Removed features
- **Fixed** — Bug fixes
- **Security** — Security fixes and improvements

Example entry:

```markdown
## [1.2.0] - 2024-03-01

### Added
- Support for XSD schema validation
- Batch template export

### Fixed
- Auth token expiration handling
- XSLT variable scope resolution
```

---

**Maintainer**: @spolt
