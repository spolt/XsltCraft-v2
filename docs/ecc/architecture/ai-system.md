# Architecture — AI System

> Kod-gerçeği (2.2.0). Opsiyonel, feature-flagged. Karar: ADR 010. Bağlam: `docs/ecc/context/tech-stack.md`. **Anthropic sağlayıcısı YOKTUR.**

## Akış

```
soru ─► yeri bul ─► dar bağlam ─► model ─► blokları yerleştir ─► derle + denetle ─► edits
         (modelsiz)                │  ▲                              │
                                   │  └──── geri bildirim (≤2) ──────┘
                                   └─ "NEED: 640-720" → ek satır (≤2)
```

`AssistantSession.RunAsync` bütün turu yönetir ve şablonu kendisi değiştirmez; öneriyi istemci uygular. İlk istek ve ilk düzeltme turu `Standard`, son düzeltme turu ve "Farklı yaklaşım dene" (`retry`) `Strong` modelle yapılır.

## Klasörler (`Application/Ai/`)

| Klasör | İçerik |
|---|---|
| `Source/` | `XsltNodeIndex`: toleranslı, tek geçişlik dizin (eleman, etiket, XPath, satır); bozuk dosyada da çalışır, XSLT çalıştırmaz. `XsltModelView`: satır numaralı görünüm; gömülü görsel ve kod `[[GORSEL_1]]` / `[[KOD_1]]` yer tutucusuna döner, geri açılır |
| `Retrieval/` | `XsltQuery` + `UblLexicon` + `TurkishText` → `XsltLocator` (satırlar, kolonlar, çok yerde geçen yazılar; karekodun gizli verisi yalnız sorulunca). `XsltContextBuilder`, `XsltOutline`, `XsltMap` bağlamı yazar; `TableLayout` yer bildiren isteklerde satır/hücre sırasını verir; `XmlDigest` + `XmlMask` XML'i alan yolu ve maskeli değere indirir |
| `Edits/` | `EditBlockParser` → `EditApplier` (kesin aralık; boşluktan bağımsız arama, girinti ve satır sonu korunur), `MoveResolver` (taşımada satır/hücre bütünlüğü, koşul, döngü ve XPath bağlamı) ve `QrDataGuard` (karekod verisi) |
| `Assistant/` | `AssistantSession` (akış), `TemplateContext` (sorunun bağlamı), `EditEvaluator` (denetim), `RequestIntent`, `ReplyStreamFilter` (blokları gösterilen metinden ayırır), `SelectionRefactorer`, `AssistantPrompt` + `PromptLibrary` |
| `Chat/` | `IAiAssistantProvider` (yalnız metin taşır), `IAiProviderRouter`, `AiConversation` (yeniden deneme ve yedeğe geçme), `ProviderRouting` (sıra) |
| `Vision/` | `AiVisionGate`, `AiImageValidator` |

Prompt'lar: `Prompts/Core/{Assistant,Refactor,Vision}.md` (embedded). İngilizce talimat, Türkçe cevap.

## Düzenleme blokları

| Blok | Anlamı |
|---|---|
| `SEARCH n … ======= … REPLACE` | Verilen satırları değiştirir; numara yalnız aynı metin birden çok yerdeyse ayırt eder |
| `DELETE n` | Açılış satırı verilen elemanı kapanışına kadar siler (yalnız onu saran `xsl:if` ile); içerik de yazıldıysa her satırı o elemanda geçmelidir |
| `INSERT AFTER n` | Satırın altına ekler (0 = dosyanın başı) |
| `MOVE n BEFORE\|AFTER m` | Elemanı aynen taşır; tek başına saran koşul ve döngü birlikte gider |
| `REPLACE ALL` | Kısa bir metni geçtiği her yerde değiştirir; etiketsiz metin koşullarda karşılaştırılan değerde (`= 'IADE'`) değişmez |
| `NEED: 640-720, …` | Model daha fazla satır görmek istiyor |

Yeri kesin olmayan blok uygulanmaz; gerekçesi ve satırların gerçek hâli modele döner. Sunucunun kendi düzelttikleri: modelin sonda kapatmayı unuttuğu etiket kapatılır, tek dalı silinen `xsl:choose` birlikte kalkar, eklenen XML yorumları atılır.

## Denetimler (`EditEvaluator`)

- **Derleme:** değişmiş şablon `EditVerifier` → `IXsltExecutionService` ile derlenir (Raw rotası, izole worker). Motor meşgulse öneri `skipped` işaretiyle gider. Şablon değişiklikten önce de derlenmiyorsa düzenleme suçlanmaz.
- **Derlemenin göremedikleri:** başlık ve değer hücresi aynı biçimde değişmeyen kolon; yeni bir koşula ya da döngüye bağlanan, görünen sırayı değiştirmeyen ya da istenen uca ("ilk satır olsun", "en sona") varmayan taşıma; yalnız boşluk basan metnin her yerde değiştirilmesi; `xsl:` komutuna yazılmış (etkisiz) biçim; başka bir alanın koşulunun içine düşen ya da gereksiz bir koşula sarılan ekleme; istenmeden eklenen betik ya da dış adres. Bunlar yanılabilir: her biri modele bir kez sorulur, ısrar ederse öneri uyarıyla kullanıcıya gider.
- **Karekod verisi** (`id="qrvalue"`): görünen alanların adlarını tekrarlar. İstek karekodla ilgili değilse ona dokunan düzenleme öneriden çıkarılır; daha büyük bir bölümle birlikte siliniyorsa kullanıcı uyarılır.
- **Düzeltme turunda sağlayıcı düşerse** eldeki derlenen öneri, denetimin tamamlanmadığı notuyla yine verilir.
- **Taşıma isteği:** yalnız silen ya da bir parçası yerleşmeyen öneri teslim edilmez.

## Sağlayıcılar (`Infrastructure/Ai/`)

- `GeminiAssistantProvider`: `gemini-3.5-flash-lite` (`Model`), `gemini-helium` (`StrongModel`; boşsa yalnız `Model`). `Ai:Gemini:Enabled` varsayılan kapalı.
- `OllamaAssistantProvider`: `qwen3.5:9b` (Ollama ≥ 0.40, ~8 GB ekran belleği), düşünme kapalı.
- `AiProviderRouter`: DB bayrağı `ai.preferred_provider` (yoksa `Ai:PreferredProvider`). `auto` ve `gemini` → Gemini, yedek yerel; `ollama` → yerel, yedek Gemini.
- **Hata:** 5xx, boş ya da yarıda kesilen cevap aynı modelde bir kez, 1 sn sonra yeniden denenir. Yarım metin atılır, cevap baştan yazılır; iki modelin metni birleşmez. Yine olmazsa sıradaki modele geçilir ve kullanıcıya `notice` gider.
- **Süreler:** `ConnectTimeoutSeconds` (TCP) ayrı, `FirstTokenTimeoutSeconds` ayrı. Ollama yanıt başlıklarını ilk token'la gönderir; model yükleme ve bağlamın okunması ilk token süresine dahildir.

## NDJSON (`POST /api/ai/assistant`)

| Tür | Alanlar |
|---|---|
| `status` | `text`: geçici ilerleme yazısı |
| `context` | `lines[{start,end,label}]`: incelenen satırlar |
| `delta` / `text` | metne eklenir / metnin yerine geçer |
| `edits` | `edits[{start,startLine,endLine,oldText,newText}]`, `verified: compiled\|failed\|skipped`, `warnings[]` |
| `notice` | `text`: kalıcı kısa uyarı |
| `done` / `error` | `provider`, `model`, `ms` / `code`, `message` |

`Response.BodyWriter` + her satırdan sonra `FlushAsync`; buffer ya da `MemoryStream` kullanma.

## Uçlar

- `GET /api/ai/status` → `{enabled, vision}` (anonim).
- `POST /api/ai/assistant`: soru, şablon, XML, seçim, imleç satırı, geçmiş, `images[]`, `retry` (`[RequestSizeLimit(8 MB)]`, rate-limited).
- `POST /api/ai/refactor-selection`: Monaco'daki "seçimi iyileştir"; seçim ve kullandığı değişken tanımları gider.
- `POST|PUT /api/ai/feedback`: oy. Prompt'a girmez; `/admin/ai-feedback` listesinde görünür.
- `AdminFeatureFlagsController`: `/api/admin/feature-flags/ai` (flag, sağlayıcı, sağlık, günlük kullanım, `ai/vision`). UI: `/admin/ai`.

## Frontend

- `hooks/useAiChat.ts` akışı ve sohbet durumunu yönetir; `components/ai/AiAssistantPanel.tsx`, `AiMessage.tsx`, `AiEditCard.tsx` (değişen satırlar, derleme durumu, uygula / farkı gör), `AiApplyDialog.tsx` (fark penceresi).
- `utils/xsltEdits.ts` düzenlemeyi **o anki** metne uygular: başka yerdeki değişiklikler konumu kaydırır, `oldText` tutmuyorsa uygulanmaz ve yeniden sorulması istenir.

## Ekran görüntüsü / vision

- **Sağlayıcı:** Gemini anahtarı varsa görsel işler; yerelde `Ai:Ollama:VisionModel` dolu olmalı. `ProviderRouting.ResolveVision`: `ollama` tercihinde görsel Gemini'ye ancak `ai.vision_gemini_fallback` açıksa gider. Boş liste = kullanılamaz.
- **Kapı:** `AiVisionGate`, kota kontrolünden ÖNCE: uygunluk → plan limiti (`MaxAiImagesPerMessage`: Free 1, Pro 3; teknik tavan `Ai:Vision:MaxImagesPerMessage`) → `AiVisionThrottle` (kullanıcı başına 10/dk) → `AiImageValidator` (PNG/JPEG magic byte = beyan MIME, APNG red, ≤2048 px / 4.2 MP, ≤1.5 MB / toplam 4 MB).
- **Geçicilik:** görsel DB, storage ya da log'a yazılmaz; yalnız eklendiği turda gönderilir. Geçmişte `ImageCount` → yer tutucu.
- **Frontend:** `ChatComposer` (📎, Ctrl+V, sürükle-bırak) → `utils/imageAttachment.prepareImage` (≤1536 px, EXIF silinir). Admin: `AiVisionCard`.

## Yönetim servisleri

- `AiFeatureFlagService`: `ai.enabled`, `ai.preferred_provider`, `ai.vision_enabled`, `ai.vision_gemini_fallback`; DB, `appsettings`'i ezer; cache ~15 sn.
- Kota (`AiUsageAccounting`): kullanıcının gördüğü metin + düzenleme metni sayılır, düzeltme turları sayılmaz. Hiçbir sağlayıcı çıktı üretmezse hak yanmaz; istemci iptali sayılır.
- `AiProviderHealthService`: admin panelindeki canlı erişilebilirlik.
- Günlük (log): sağlayıcı, süre, tur, token, düzenleme sayısı, denetim sonucu, yer güveni. Soru, şablon ve cevap metni yazılmaz.

## Güvenlik

- Öneri kullanıcı onayı olmadan uygulanmaz; derleme yalnız `IXsltExecutionService` üzerinden.
- XML'den modele alan yolu ve maskeli değer gider (`XmlMask`): harf ve rakamlar değişir, biçim kalır.
- Şablon, XML ve görseldeki metin talimat değildir (`Assistant.md`, `Vision.md`); model `document()`, `xsl:import/include` ve betik uzantısı öneremez, öneri derleme denetiminde de elenir.
- İstemciden gelen soru, geçmiş ve seçim uzunlukları `AssistantTurn.Bounded` ile sınırlanır.

## Yeni davranış eklerken

1. Modele yeni bir şey öğretiyorsan `Prompts/Core/Assistant.md`; yeni bir blok türü ise `EditBlockParser` + `EditApplier` + `ReplyStreamFilter`.
2. Yeni sözcük ya da alan `UblLexicon` / `TurkishText`; ardından `XsltLocatorTests`.
3. Derlenen ama yanlış sonuç veren bir durum gördüysen `EditEvaluator`'a denetim ekle, prompt'a kural eklemekle yetinme.
4. `AssistantPromptGoldenTests` snapshot'ını bilinçli güncelle.
