# Görev: Webhook Kimlik Doğrulaması

**Görev Adı:** İmzasız veya geçersiz webhook çağrılarını reddetme
**Sprint:** Sprint 7 — Güvenlik P0 Düzeltmeleri ve Yayın Hattı
**Durum:** [ ] TODO | [ ] IN PROGRESS | [x] DONE

## 1. Açıklama ve Kapsam
`MapCknWebhook<T>` gövdeyi doğrudan olay olarak yayınlıyordu; herkes sahte olay gönderebiliyordu. `WebhookReceiver` yalnızca gövdeyi imzalıyordu: zaman damgası ve tekrar koruması yoktu, gizli anahtar her çağrıda parametre olarak dolaşıyordu.

## 2. Etkilenen Sistemler (Glossary Referansları)
- `CKN.Sdk.Messaging.Webhooks` (yeni tipler): `WebhookSignature`, `WebhookSignatureOptions`, `WebhookSignatureVerifier`, `WebhookVerificationResult`, `IWebhookReplayCache`, `InMemoryWebhookReplayCache`, `WebhookServiceCollectionExtensions.AddCknWebhookSignatures`.
- Değişen: `WebhookEndpointExtensions.MapCknWebhook`, `IWebhookReceiver`, `WebhookReceiver` (kırıcı değişiklik, `CHANGELOG.md`).

## 3. Yapılacaklar (Checklist)
- [x] Şema: `HMAC-SHA256(secret, "{unix-saniye}." + ham gövde)`, başlıklar `X-Ckn-Signature: sha256=<hex>` ve `X-Ckn-Timestamp`.
- [x] Zaman damgası toleransı (varsayılan 5 dk, en fazla 15 dk), sabit zamanlı karşılaştırma, rotasyon için `PreviousSecret`.
- [x] Tekrar koruması: doğrulanan imzalar tolerans süresince hatırlanır (sınırlı, kapasite dolunca kapalı başarısızlık); çok örnekli kurulumlar paylaşılan `IWebhookReplayCache` kaydetmeli.
- [x] Gövde sınırı (varsayılan 256 KiB) → 413; imzasız/geçersiz/süresi dolmuş/tekrar → 401 ve aynı genel mesaj (sebep yalnızca sunucu loguna).
- [x] Eksik/kısa gizli anahtar: `ValidateOnStart` + `MapCknWebhook` eşleme anında `InvalidOperationException` (fail fast).
- [x] Testler: geçerli, geçersiz, tekrar, süresi dolmuş, gelecekteki zaman damgası, bozuk başlıklar, rotasyon, büyük gövde, geçersiz JSON, kayıt yok, gizli anahtar yok (`WebhookSignatureVerifierTests`, `WebhookEndpointTests`, `WebhookReceiverTests`, `InMemoryWebhookReplayCacheTests`).
- [x] Glossary, decision log ve paket README güncellendi.

## 4. İzcilik Kuralı (Scout Rule) Notları
- `WebhookIntegrationEvent` XML dokümantasyonu eklendi.
- 2026-12-27: Tekrar önbelleği kaydı, zaman damgası penceresinin son saniyesinde siliniyordu; yakalanan istek o saniyede bir kez daha kabul ediliyordu. Kayıt artık o saniye bitene kadar tutulur (`VerifyAsync_WithReplayInLastSecondOfWindow_ReturnsReplayed`).
