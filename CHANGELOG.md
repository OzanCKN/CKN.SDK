# Değişiklik Günlüğü (CHANGELOG)

Bu dosya [Keep a Changelog](https://keepachangelog.com/tr-TR/1.1.0/) biçimini izler. Sürümler [SemVer](https://semver.org/lang/tr/) kurallarına uyar ve git etiketinden MinVer ile hesaplanır (`v` önekli etiketler; ayrıntı: [nuget-publishing.md](governance/docs/architecture/nuget-publishing.md)).

`v1.0.0-preview.5` öncesi sürümlerin notları yalnızca git etiketlerinde ve GitHub Releases sayfasındadır.

## [Unreleased]

## [1.0.0-preview.5] - 2026-12-27

`0.0.0-alpha.0.55` ve öncesinden güncelleyen herkes aşağıdaki "Yükseltme notları" bölümünü okumalıdır.

### ⚠️ Kırıcı Değişiklikler

- **CKN.Sdk.Messaging — webhook uç noktaları imza ister.** `MapCknWebhook<TEvent>(pattern, optionsName)` artık `AddCknWebhookSignatures(name, ...)` kaydı ve en az 32 baytlık bir secret olmadan uygulama başlarken `InvalidOperationException` fırlatır. Göndericiler `X-Ckn-Timestamp` ve `X-Ckn-Signature` başlıklarını eklemelidir (şema: [CKN.Sdk.Messaging/README.md](CKN.Sdk.Messaging/README.md), "İmzalı Webhook Alımı" bölümü).
- **CKN.Sdk.Messaging — `IWebhookReceiver.ReceiveAsync`** imzası `ReceiveAsync(payload, signature, timestamp, optionsName, eventName, cancellationToken)` oldu.
- **CKN.Sdk.Messaging — `WebhookReceiver`** kurucusu `(IEventBus, WebhookSignatureVerifier, IOptionsMonitor<WebhookSignatureOptions>, ILogger<WebhookReceiver>)` oldu. DI ile kullananlar etkilenmez.
- **CKN.Sdk.Infrastructure — yerel JWT** artık gömülü yedek anahtar ve varsayılan issuer/audience kullanmaz. Yerel kimlik doğrulama açıkken `SecretKey` (en az 32 bayt), `Issuer` ve `Audience` zorunludur; eksikse uygulama başlarken hata verir. `JwtTokenGenerator` aynı kuralları token üretirken uygular. Eski yedek anahtar yapılandırmada verilse bile reddedilir.
- **CKN.Sdk.Infrastructure — Keycloak** meta verisi varsayılan olarak yalnızca HTTPS üzerinden alınır. `http` adresli `Keycloak:Authority`, `Keycloak:RequireHttpsMetadata=false` yazılmadıkça uygulamayı başlangıçta durdurur.
- **CKN.Sdk.Messaging.ServiceBus — `ServiceBusEventBus`** kurucusu `(ServiceBusClient, IOptions<ServiceBusOptions>)` oldu (DI ile kullananlar etkilenmez). `Subscribe`/`Unsubscribe` artık sessizce yok saymak yerine `NotSupportedException` fırlatır.
- **CKN.Sdk.SourceGenerators** artık gerçekten çalışır: kurulu olduğu projede `CKN.Sdk.Generated.HandlerRegistrationExtensions` sınıfını üretir. Paketin `lib/` klasörü yoktur.
- **CKN.Sdk.AspNetCore — `GlobalExceptionHandler`** Development dışında beklenmeyen hataların mesajını artık istemciye dönmez (genel mesaj + `traceId`). Hata mesajını istemcide gösteren kod `CustomException` kullanmalıdır.
- **Strong naming — public key token değişecek.** Eski `ckn.snk` anahtarı (token `8a617cc379bb6d37`) ele geçirilmiş sayıldı. Bir sonraki imzalı sürüm yeni anahtarla imzalanır; .NET Framework bağlama yönlendirmeleri veya `InternalsVisibleTo` ile bu assembly'lere bağlanan tüketiciler yeni token'a geçmelidir.
- **MassTransit (CKN.Sdk.MassTransit, CKN.Sdk.Messaging)** net9.0 ve net10.0 hedeflerinde 9.2.1'den son Apache-2.0 hattına indi: net8.0/net9.0 → 8.4.1, net10.0 → 8.5.12. MassTransit 9.x ticari lisanslıdır.

### 🔒 Güvenlik

- Webhook isteklerinde HMAC-SHA256 imza, zaman damgası penceresi, tekrar (replay) koruması ve gövde boyutu sınırı (Sprint 7, task 013).
- Beklenmeyen hataların iç ayrıntıları HTTP yanıtına sızmıyor (task 014).
- Kaynak koddaki JWT yedek anahtarı kaldırıldı; eksik yapılandırma fail-fast (task 015: doğrulama, task 023: üretim).
- Keycloak imza anahtarları varsayılan olarak yalnızca HTTPS üzerinden alınır (task 023).
- Webhook tekrar koruması, zaman damgası penceresinin son saniyesini de kapsar (task 013).
- Paketler yayından önce eski anahtar ve anahtar dosyası için taranır (task 026).
- `ckn.snk` depodan kaldırıldı; imzalama yalnızca CI secret'ı ile yapılır, imzasız yayın engellenir (task 010).
- NuGetAudit doğrudan ve dolaylı paketlerde açıldı. Güncellenen paketler: MessagePack 3.1.12, Microsoft.Bcl.Cryptography 10.0.16, Microsoft.Bcl.Memory 10.0.16, Microsoft.Extensions.Caching.Memory 8.0.1 (net8.0), Microsoft.AspNetCore.Identity.EntityFrameworkCore 10.0.16 (net10.0), Newtonsoft.Json 13.0.4, System.Security.Cryptography.Pkcs 10.0.16, System.Text.Json 10.0.16 (task 012, ayrıntı: [dependency-audit.md](governance/docs/architecture/dependency-audit.md)).

### Eklenenler

- `WebhookSignature`, `WebhookSignatureOptions`, `WebhookSignatureVerifier`, `WebhookVerificationResult`, `IWebhookReplayCache`, `InMemoryWebhookReplayCache`, `AddCknWebhookSignatures`.
- `GlobalExceptionHandler` yanıtlarına `traceId` uzantısı.
- `ServiceBusEventBus.PublishAsync` uygulaması ve `ServiceBusOptions.EntityName` (task 025).
- `build/Test-Packages.ps1`: yayın öncesi paket denetimi (task 026).

### Düzeltilenler

- `CKN.Sdk.Network.Http`, `CKN.Sdk.AI`, `CKN.Sdk.AI.OpenAI` ve `CKN.Sdk.AI.SemanticKernel` artık başka projelere kurulabilir. Önceki sürümlerde `dotnet restore` NU1605 (package downgrade) hatasıyla duruyordu (task 027).
- `AddCKNSemanticKernel` ile OpenAI, Azure OpenAI ve yerel Ollama sohbet çağrıları `MissingMethodException` vermiyor; Semantic Kernel paketleri aynı sürüme getirildi (task 027).
- `AddCKNAuthentication`: yalnızca yerel JWT ya da yalnızca Keycloak açıkken `[Authorize]` uç noktaları "No authentication handler is registered for the scheme" hatası vermiyor (task 023).
- `CKN.Sdk.SourceGenerators` paketi derleyicinin yüklediği `analyzers/dotnet/cs` klasöründedir ve .NET SDK 8.0.100'den itibaren çalışır; derlenmeyen kod üretmez (task 024).
- `build/StrongNaming.targets` (CKN0001 imza zorunluluğu, `InternalsVisibleTo` için türetilmiş public key) ve `build/New-StrongNameKey.ps1`.

### Değişenler

- MinVer `v` etiket önekini tanıyor; etiketsiz derlemeler `1.0.0-alpha.0.N` (task 011).
- Yayın iş akışı yalnızca `v*.*.*` etiketinde push eder; elle çalıştırma kuru çalıştırmadır.
- CI pull request'lerde de çalışır, .NET 8/9/10 SDK'larını kurar ve açık içeren paket raporunu basar.
- `Directory.Packages.props` içindeki yinelenen girdiler silindi (MediatR 14.2.0, Hangfire 1.8.14, Microsoft.SemanticKernel 1.80.1, Meilisearch 0.15.3); etkin sürümler değişmedi.
- Güncellenen bağımlılıklar (task 027): Microsoft.SemanticKernel 1.14.1 → 1.80.1; Microsoft.Extensions.AI net8.0/net9.0'da 9.0.0 → 10.10.0; Azure.Identity 1.12.0 (kullanımdan kaldırılmış) → 1.21.0; Microsoft.EntityFrameworkCore ve `.Relational` net10.0'da 10.0.16; Microsoft.Extensions.Options ve Logging.Abstractions net8.0'da 8.0.2 / 8.0.3, net9.0'da 9.0.19.
- Paket düşürme (NU1605) ve bulunamayan sürüm (NU1603) uyarıları artık bastırılmıyor; derlemeyi durdurur.
- Testler FluentAssertions 7.2.2 (Apache-2.0) kullanır; tüketicileri etkilemez.

### Yükseltme notları (0.0.0-alpha.0.x → 1.0.0-preview.5)

1. **Yerel JWT kullanıyorsanız:** `JwtSettings:SecretKey` için en az 32 baytlık rastgele bir değeri secret store'dan veya `JwtSettings__SecretKey` ortam değişkeninden verin; `Issuer` ve `Audience` değerlerini yazın. Eskiden varsayılanlara güveniyorsanız mevcut token'ların geçerli kalması için `CKN-API` ve `CKN-Clients` yazın.
2. **Uygulamanız `SecretKey` ayarlanmadan çalıştıysa** herkesin bildiği anahtarı kullanmıştır: yeni bir anahtar üretin. Eski token'ların tümü geçersiz olur, kullanıcılar yeniden giriş yapar. O dönemin erişim kayıtlarını gözden geçirin; sahte token'lar gerçeklerinden ayırt edilemez.
3. **Keycloak'a HTTP ile bağlanıyorsanız** adresi `https` yapın. Yalnızca yerel geliştirmede `Keycloak:RequireHttpsMetadata=false` kullanın.
4. **`MapCknWebhook` kullanıyorsanız** `AddCknWebhookSignatures` kaydını ekleyin ve göndericilere imza başlıklarını ekletin.
5. **`IWebhookReceiver` veya `WebhookReceiver` kullanıyorsanız** yeni `ReceiveAsync` imzasına geçin.
6. **Semantic Kernel'i doğrudan kullanıyorsanız** kendi `Microsoft.SemanticKernel*` başvurularınızı 1.80.1'e getirin; farklı sürümler derlenir ama çalışırken hata verir.
7. **MassTransit'i .NET 9/10'da kullanıyorsanız** 9.x'e özgü API çağrılarınız olup olmadığını kontrol edin; sürüm 8.x'e iner.
