# Değişiklik Günlüğü (CHANGELOG)

Bu dosya [Keep a Changelog](https://keepachangelog.com/tr-TR/1.1.0/) biçimini izler. Sürümler [SemVer](https://semver.org/lang/tr/) kurallarına uyar ve git etiketinden MinVer ile hesaplanır (`v` önekli etiketler; ayrıntı: [nuget-publishing.md](governance/docs/architecture/nuget-publishing.md)).

`v1.0.0-preview.5` öncesi sürümlerin notları yalnızca git etiketlerinde ve GitHub Releases sayfasındadır.

## [Unreleased]

### ⚠️ Kırıcı Değişiklikler

- **CKN.Sdk.Messaging — webhook uç noktaları imza ister.** `MapCknWebhook<TEvent>(pattern, optionsName)` artık `AddCknWebhookSignatures(name, ...)` kaydı ve en az 32 baytlık bir secret olmadan uygulama başlarken `InvalidOperationException` fırlatır. Göndericiler `X-Ckn-Timestamp` ve `X-Ckn-Signature` başlıklarını eklemelidir (şema: [CKN.Sdk.Messaging/README.md](CKN.Sdk.Messaging/README.md), "İmzalı Webhook Alımı" bölümü).
- **CKN.Sdk.Messaging — `IWebhookReceiver.ReceiveAsync`** imzası `ReceiveAsync(payload, signature, timestamp, optionsName, eventName, cancellationToken)` oldu.
- **CKN.Sdk.Messaging — `WebhookReceiver`** kurucusu `(IEventBus, WebhookSignatureVerifier, IOptionsMonitor<WebhookSignatureOptions>, ILogger<WebhookReceiver>)` oldu. DI ile kullananlar etkilenmez.
- **CKN.Sdk.Infrastructure — yerel JWT** artık gömülü yedek anahtar ve varsayılan issuer/audience kullanmaz. Yerel kimlik doğrulama açıkken `SecretKey` (en az 32 bayt), `Issuer` ve `Audience` zorunludur; eksikse uygulama başlarken hata verir.
- **CKN.Sdk.AspNetCore — `GlobalExceptionHandler`** Development dışında beklenmeyen hataların mesajını artık istemciye dönmez (genel mesaj + `traceId`). Hata mesajını istemcide gösteren kod `CustomException` kullanmalıdır.
- **Strong naming — public key token değişecek.** Eski `ckn.snk` anahtarı (token `8a617cc379bb6d37`) ele geçirilmiş sayıldı. Bir sonraki imzalı sürüm yeni anahtarla imzalanır; .NET Framework bağlama yönlendirmeleri veya `InternalsVisibleTo` ile bu assembly'lere bağlanan tüketiciler yeni token'a geçmelidir.
- **MassTransit (CKN.Sdk.MassTransit, CKN.Sdk.Messaging)** net9.0 ve net10.0 hedeflerinde 9.2.1'den son Apache-2.0 hattına indi: net8.0/net9.0 → 8.4.1, net10.0 → 8.5.12. MassTransit 9.x ticari lisanslıdır.

### 🔒 Güvenlik

- Webhook isteklerinde HMAC-SHA256 imza, zaman damgası penceresi, tekrar (replay) koruması ve gövde boyutu sınırı (Sprint 7, task 013).
- Beklenmeyen hataların iç ayrıntıları HTTP yanıtına sızmıyor (task 014).
- Kaynak koddaki JWT yedek anahtarı kaldırıldı; eksik yapılandırma fail-fast (task 015).
- `ckn.snk` depodan kaldırıldı; imzalama yalnızca CI secret'ı ile yapılır, imzasız yayın engellenir (task 010).
- NuGetAudit doğrudan ve dolaylı paketlerde açıldı. Güncellenen paketler: MessagePack 3.1.12, Microsoft.Bcl.Cryptography 10.0.16, Microsoft.Bcl.Memory 10.0.16, Microsoft.Extensions.Caching.Memory 8.0.1 (net8.0), Microsoft.AspNetCore.Identity.EntityFrameworkCore 10.0.16 (net10.0), Newtonsoft.Json 13.0.4, System.Security.Cryptography.Pkcs 10.0.16, System.Text.Json 10.0.16 (task 012, ayrıntı: [dependency-audit.md](governance/docs/architecture/dependency-audit.md)).

### Eklenenler

- **Oyun kütüphaneleri (Sprint 8, `netstandard2.1` / C# 9, sıfır bağımlılık):** `CKN.Sdk.Primitives` (Result/Error, Guard, Id, FNV-1a/xxHash64/CRC-32, kanonik VarInt, span okuyucu/yazıcı, kararlı sıralama), `CKN.Sdk.Game.Math` (Q48.16 `Fixed64`, açı, vektör, karekök, trigonometri, geometri), `CKN.Sdk.Game.Random` (xoshiro256**, PCG32, SplitMix64, akış türetme), `CKN.Sdk.Game.Lockstep` (tel biçimi v1, tur tamponu, relay toplayıcısı, uyarlanır giriş gecikmesi, desync dedektörü), `CKN.Sdk.Game.Replay` (imzalı tekrar konteyneri v1, yönetilen ECDSA P-256 doğrulayıcı), `CKN.Sdk.Game.BuildCodes` (`BC1` paylaşım kodları). Ayrıntı: [game-libraries.md](governance/docs/architecture/game-libraries.md).
- `build/CknGameLibrary.props` ve `build/determinism/BannedSymbols.txt`: oyun kütüphanelerinde determinizmi bozan API'ler derleme hatasıdır.
- `WebhookSignature`, `WebhookSignatureOptions`, `WebhookSignatureVerifier`, `WebhookVerificationResult`, `IWebhookReplayCache`, `InMemoryWebhookReplayCache`, `AddCknWebhookSignatures`.
- `GlobalExceptionHandler` yanıtlarına `traceId` uzantısı.
- `build/StrongNaming.targets` (CKN0001 imza zorunluluğu, `InternalsVisibleTo` için türetilmiş public key) ve `build/New-StrongNameKey.ps1`.

### Değişenler

- MinVer `v` etiket önekini tanıyor; etiketsiz derlemeler `1.0.0-alpha.0.N` (task 011).
- Yayın iş akışı yalnızca `v*.*.*` etiketinde push eder; elle çalıştırma kuru çalıştırmadır.
- CI pull request'lerde de çalışır, .NET 8/9/10 SDK'larını kurar ve açık içeren paket raporunu basar.
- `Directory.Packages.props` içindeki yinelenen girdiler silindi (MediatR 14.2.0, Hangfire 1.8.14, Microsoft.SemanticKernel 1.80.1, Meilisearch 0.15.3); etkin sürümler değişmedi.
- Testler FluentAssertions 7.2.2 (Apache-2.0) kullanır; tüketicileri etkilemez.
- Merkezi paket sürümlerine `Microsoft.CodeAnalysis.BannedApiAnalyzers` 4.14.0 (yalnızca derleme analizörü) ve `System.IO.Hashing` 10.0.16 (yalnızca test oracle'ı) eklendi; oyun kütüphanelerinin çalışma zamanı bağımlılığı yoktur.
