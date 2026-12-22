# System Glossary (Proje Haritası)

**MANDATORY FIRST READ:** Yeni bir Ajan bu projede göreve başladığında, bu dokümanı okuyarak tüm sistemin mevcut yapısını anında öğrenebilir. Projeyi gereksiz yere taramaya (grep/search) gerek kalmamalıdır.

## Mimari Modüller (NuGet Paketleri)

Sistem artık devasa bir monolotik yapı değil, mikro paketler (SDK'lar) halinde modüler bir şekilde tasarlanmıştır.

### 1. `CKN.Sdk.Core`
Tüm sistemin kalbidir. Hiçbir 3. parti kütüphaneye bağımlılığı yoktur (Sıfır Bağımlılık - Zero Dependency).
- **İçerik:** Domain varlıkları (Entity, Tenant), CQRS arayüzleri.
- **Exceptions:** Tüm projede kullanılacak ortak hata sınıfları (`CustomException`, `NotFoundException`, `ValidationException`).
- **Events:** Uygulama çapında ve modüller arası mesajlaşma (EventBus) için temel arayüzler (`IEventBus`, `IIntegrationEvent`, `IEventHandler<T>`).
- **DependencyInjection:** Core bağımlılıkların IoC container'a kolayca eklenebilmesi için genişletmeler.

### 2. `CKN.Sdk.AspNetCore`
`CKN.Sdk.Core` için ASP.NET Core web katmanı entegrasyonlarını sağlar.
- **İçerik:** `GlobalExceptionHandler` (RFC 9457 ProblemDetails formatında hata yönetimi), Extension metodlar.
- **GlobalExceptionHandler davranışı:** Doğrulama (`ValidationException`) ve `CustomException` mesajları istemciye döner. Beklenmeyen hatalarda Development dışında genel mesaj ("An unexpected error occurred.") döner, ayrıntı yalnızca loglanır. Her yanıtta `traceId` uzantısı bulunur (Sprint 7, task 014).
- **Kullanım:** Web veya API projelerinde `builder.Services.AddCknAspNetCore()` şeklinde kullanılır.

### 3. `CKN.Sdk.EntityFramework`
`CKN.Sdk.Core` içindeki `IRepository` ve `IUnitOfWork` arayüzlerinin Microsoft Entity Framework Core implementasyonudur.
- **İçerik:** `ApplicationDbContext`, `DomainEventInterceptor` vb.
- **Kullanım:** Sadece veritabanı ile konuşacak mikroservisler bu paketi kurar.

### 3. `CKN.Sdk.Notification`
Bildirim (Notification) işlemleri için soyutlama (INotificationService) sağlar. E-posta, SMS, Push Notification ve Webhook entegrasyonlarını destekler.
- **Kullanım:** Uygulamanın bildirim göndermesi için `services.AddCknNotification(...)` ile sisteme dahil edilir.

### 4. `CKN.Sdk.MassTransit`
Olay tabanlı (Event-Driven) mimari, Saga ve asenkron iletişim modülüdür.
- **İçerik:** MassTransit RabbitMQ entegrasyonu, `MeetingProcessingStateMachine`.
- **Kullanım:** Sadece Event yayacak (Publish) veya dinleyecek servisler bu paketi kurar.

### 4. `CKN.Sdk.Messaging.RabbitMQ`
Yeni Provider-Agnostic mimarinin ilk mesajlaşma adaptörüdür. `CKN.Sdk.Core` içerisindeki `IEventBus` arayüzünü RabbitMQ Native Client kullanarak uygular. 
- **Kullanım:** Uygulamanın RabbitMQ'ya bağlanması için kullanılır (`builder.AddCknMessaging(m => m.UseRabbitMQ())`).


### 5. `CKN.Sdk.Messaging.Kafka`
Provider-Agnostic mimarinin Apache Kafka adaptörüdür. Confluent.Kafka altyapısını kullanarak yüksek throughput mesajlaşma (Event Streaming) sağlar.
- **Kullanım:** Uygulamanın Kafka'ya bağlanması için kullanılır (`builder.AddCknMessaging(m => m.UseKafka())`).

### 6. `CKN.Sdk.Data.Dapper`
Veri erişim (Data Access) katmanı için geliştirilen Dapper adaptörüdür. `CKN.Sdk.Core` içerisindeki `IRepository` ve `IUnitOfWork` arayüzlerini ultra hızlı Dapper (ve Dommel) ORM'i ile uygular.
- **Kullanım:** Uygulamanın veritabanına bağlanması için kullanılır (`services.AddCknDapper()`).

### 7. `CKN.Sdk.Caching`
Uygulamalarda ortak önbellek kullanımını standartlaştırmak için oluşturulan soyutlama (ICacheService).

### 8. `CKN.Sdk.Caching.Garnet`
Garnet tabanlı (veya Redis uyumlu) L2 cache implementasyonudur.

### 9. `CKN.Sdk.Caching.Redis`
StackExchange.Redis kütüphanesini kullanarak Redis önbellekleme sağlayan Native Provider adaptörüdür.
- **Kullanım:** `services.AddCknRedisCache(...)` ile `ICacheService` sisteme dahil edilir.

### 10. `CKN.Sdk.Caching.Memcached`
EnyimMemcachedCore kütüphanesini kullanarak Memcached önbellekleme sağlayan adaptörüdür.
- **Kullanım:** `services.AddCknMemcached(...)` ile `ICacheService` sisteme dahil edilir.

### 11. `CKN.Sdk.AI`
Yapay zeka servis entegrasyonlarını içerir. `Microsoft.Extensions.AI` arayüzünü (Örn: `IChatClient`) kullanır.
- **Kullanım:** AI sağlayıcılarının soyutlaması için temel modüldür.

### 12. `CKN.Sdk.AI.SemanticKernel`
Microsoft Semantic Kernel orkestratörünü sisteme dahil eden Native Provider adaptörüdür.
- **Kullanım:** `services.AddCknSemanticKernel(...)` ile `Kernel` nesnesi sisteme singleton/transient olarak dahil edilir.

### 13. `CKN.Sdk.AI.OpenAI`
OpenAI (GPT-4 vb.) modellerine bağlanmak için kullanılan Native Provider adaptörüdür. 
- **Kullanım:** `services.AddCknOpenAI(...)` ile `IChatClient` sisteme dahil edilir.

### 14. `CKN.Sdk.AI.Ollama`
Yerel ve açık kaynak modeller (Llama, Mistral vb.) için OllamaSharp üzerinden bağlanan Native Provider adaptörüdür.
- **Kullanım:** `services.AddCknOllama(...)` ile `IChatClient` sisteme dahil edilir.

### 15. `CKN.Sdk.AI.Anthropic`
Anthropic (Claude vb.) modellerine bağlanmak için kullanılan Native Provider adaptörüdür.
- **Kullanım:** `services.AddCknAnthropic(...)` ile `AnthropicClient` sisteme dahil edilir.

### 16. `CKN.Sdk.Storage`
Nesne depolama (Object Storage) işlemleri için soyutlama (IStorageService) sağlar.

### 17. `CKN.Sdk.Storage.Minio`
S3 uyumlu Minio sunucularına bağlanmak için kullanılan Native Provider adaptörüdür.
- **Kullanım:** `services.AddCknMinioStorage(...)` ile `IStorageService` sisteme dahil edilir.

### 18. `CKN.Sdk.Storage.Azure`
Azure Blob Storage'a bağlanmak için kullanılan Native Provider adaptörüdür.
- **Kullanım:** `services.AddCknAzureStorage(...)` ile `IStorageService` sisteme dahil edilir.

### 19. `CKN.Sdk.Storage.S3`
AWS S3'e bağlanmak için kullanılan Native Provider adaptörüdür.
- **Kullanım:** `services.AddCknS3Storage(...)` ile `IStorageService` sisteme dahil edilir.

### 16. `CKN.Sdk.Search`
Arama (Search) işlemleri için `ISearchService<T>` soyutlaması sağlar. Indexleme ve Full-Text Search işlemlerini standartlaştırır.

### 17. `CKN.Sdk.Search.Elasticsearch`
Elasticsearch'e bağlanmak için kullanılan Native Provider adaptörüdür.
- **Kullanım:** `services.AddCknElasticsearch(...)` ile `ISearchService<T>` ve `ElasticsearchClient` sisteme dahil edilir.

### 18. `CKN.Sdk.Search.Meilisearch`
Meilisearch'e bağlanmak için kullanılan Native Provider adaptörüdür.
- **Kullanım:** `services.AddCknMeilisearch(...)` ile `ISearchService<T>` ve `MeilisearchClient` sisteme dahil edilir.

### 19. `CKN.Sdk.Search.NRedisStack`
Redis tabanlı NRedisStack (RediSearch) sunucusuna bağlanmak için kullanılan Native Provider adaptörüdür.
- **Kullanım:** `services.AddCknNRedisStack(...)` ile `ISearchService<T>` ve `IConnectionMultiplexer` sisteme dahil edilir.

### 20. `CKN.Sdk.Infrastructure`
Uygulamaların altyapısal gereksinimlerini karşılayan, tak-çalıştır mimarisindeki ana modüldür.
- **Caching (Önbellekleme):** `HybridCacheService` ile L1 (Memory) ve L2 (Redis) cache mekanizması (Graceful Degradation destekli).
- **Scheduling:** 
  - `CKN.Sdk.Scheduling.Hangfire` (Hangfire)
  - `CKN.Sdk.Scheduling.Quartz` (Quartz)
  - `CKN.Sdk.Scheduling.Coravel` (Coravel) ile arka plan iş yönetimi.
- **Resilience (Dayanıklılık):** `HttpClientBuilderExtensions` üzerinden Polly v8 entegrasyonu (Retry, Circuit Breaker, Timeout, Rate Limiter) ve `AddGracefulDegradation` ile Fallback (Zarif Düşüş) mekanizması eklendi.
- **Core Performans (Performans):** Allocation-free data manipülasyonu için `MemoryExtensions` (`Span<T>`, `Memory<T>`) kullanıma alındı.
- **Security (Güvenlik):** JWT Token yönetimi, Lisans Doğrulama ve Feature Flag bazlı Authentication altyapısı.
- **Observability (İzlenebilirlik):** `AddCKNTelemetry()` ile OpenTelemetry (Tracing & Metrics) ve `AddCknElasticLogging()` ile Serilog Elasticsearch PII Masking loglama entegrasyonları.
- **CQRS:** `LoggingBehavior`, `ValidationBehavior` ve `IdempotentBehavior` ile MediatR pipeline'ı destekler.
- **Kullanım:** SDK'yı kullanan ana Host (API) projesinde zorunlu olarak dahil edilir.

### 6. `CKN.Sdk.SourceGenerators`
(Geliştirme Aşamasında)
AOT (Ahead of Time) derleme uyumluluğu sağlamak için C# kod üreten (Roslyn tabanlı) Roslyn Analyzer projesidir. Dependency Injection (DI) kodlarını derleme zamanında yazarak Reflection kullanımını engeller.

### 21. `CKN.Sdk.Network`
HTTP istemci altyapısı için provider-agnostic soyutlama katmanı. `ICknHttpClient`, `CknHttpClientOptions`, auth stratejileri ve resilience options tanımlar.
- **Kullanım:** Tek başına kullanılmaz; provider paketi ile birlikte kullanılır.

### 22. `CKN.Sdk.Network.Http`
`CKN.Sdk.Network`'ün `System.Net.Http.HttpClient` tabanlı provider implementasyonu. Retry, circuit breaker (Microsoft.Extensions.Http.Resilience), client-side rate limiting (TokenBucketRateLimiter), auth handler'ları ve hassas parametre maskeleme sağlar.
- **Kullanım:** `services.AddCknNetwork(net => net.AddCknHttpClient<TClient>(opt => { ... }))` ile typed client kaydı yapılır.

### 23. `CKN.Sdk.Financial`
Finansal analitik için sıfır 3. parti bağımlılıklı araç kutusu. Üç ana alan:
- **Market Takvimi:** `IMarketCalendar` + `IHolidayProvider` — BIST, NYSE, NASDAQ, Crypto borsaları için seans takibi. IANA timezone desteği (Europe/Istanbul, America/New_York). BIST için Türk millî/dini bayramları, NYSE için algoritmik hesaplama (Easter dahil). Özel tatil desteği `FinancialOptions` üzerinden.
- **OHLC Aggregation:** `OhlcAggregator` — `IEnumerable<OhlcBar>` ve `IAsyncEnumerable<OhlcBar>` kaynaklardan Minute1/Hour1/Day1/Week1/Month1 timeframe'lerine streaming agregasyon. O(1) bellek kullanımı.
- **Portföy Matematiği:** `PortfolioMath` (statik, saf fonksiyonlar) — Ağırlıklı Ortalama Maliyet (WAC/AOM), PnL hesabı (realized + unrealized), ROI yüzdesi. SPK uyumlu WAC metodu.
- **Kullanım:** `services.AddCknFinancial(opt => { ... })` ile `IMarketCalendar` singleton olarak kaydedilir.

### 24. `CKN.Sdk.Messaging`
Provider-agnostic mesajlaşma çekirdeği (`AddCknMessaging`) ve imzalı webhook alımı.
- **Webhooks (Sprint 7, task 013):**
  - `WebhookSignature` — imza hesaplama (`Compute`), başlık adları (`X-Ckn-Signature`, `X-Ckn-Timestamp`). Şema: `HMAC-SHA256(secret, "{unix-saniye}." + ham gövde)`, değer `sha256=<küçük harf hex>`.
  - `WebhookSignatureOptions` — adlandırılmış seçenekler: `Secret` (≥ 32 bayt), `PreviousSecret` (rotasyon), `TimestampTolerance` (varsayılan 5 dk, en çok 15 dk), `MaxBodyBytes` (varsayılan 256 KiB, en çok 16 MiB).
  - `WebhookSignatureVerifier` — başlık, zaman damgası, sabit zamanlı imza karşılaştırması ve tekrar kontrolü; sonuç `WebhookVerificationResult`.
  - `IWebhookReplayCache` / `InMemoryWebhookReplayCache` — doğrulanmış imzaları süre sonuna kadar tutar; kapasite dolunca güvenli tarafta kalır (reddeder). Çok örnekli dağıtımda paylaşılan bir uygulama kaydedilmelidir.
  - `AddCknWebhookSignatures(name, ...)` — kayıt ve başlangıçta doğrulama (`ValidateOnStart`).
  - `MapCknWebhook<TEvent>(pattern, optionsName)` — imzalı uç nokta; reddedilen istek 401, büyük gövde 413, geçersiz JSON 400.
  - `IWebhookReceiver` / `WebhookReceiver` — uç nokta dışı (ör. kuyruktan gelen) yükler için aynı doğrulama ve `WebhookIntegrationEvent` yayımı.

## Oyun Kütüphaneleri (Sprint 8, `netstandard2.1` / C# 9)

Unity istemcisi ve .NET sunucusu tarafından ortak kullanılan, sıfır çalışma zamanı bağımlılıklı deterministik kütüphaneler. Sunucu paketlerine (`CKN.Sdk.Core` dahil) başvuramazlar. Kurallar, tel biçimleri ve ölçümler: [game-libraries.md](./game-libraries.md).

### 25. `CKN.Sdk.Primitives`
Oyun kütüphanelerinin ortak temel tipleri.
- **Çekirdek:** `Error`, `Result`, `Result<T>`, `Guard` (`NotNull`, `NotNullOrEmpty`, `NotNegative`, `Positive`, `InRange`; `null` için `ArgumentNullException`), `Id<TTag>` (tip güvenli `int` kimlik; 0 = yok).
- **Hashing:** `Fnv1a` (32/64), `XxHash64` (tek seferlik + akış), `Crc32` (IEEE, `Append` ile zincirleme). `string.GetHashCode` yerine bunlar kullanılır.
- **Binary:** `VarInt` (kanonik LEB128; fazladan sıfır baytı reddeder), `SpanWriter` (taşmada yapışkan hata), `SpanReader` (başarısız okuma konumu ilerletmez), `ByteBufferWriter`.
- **Collections:** `StableSort` (kararlı birleştirmeli sıralama; `Array.Sort` yerine), `SortedArrayDictionary<TKey, TValue>` (deterministik sıralı sözlük).

### 26. `CKN.Sdk.Game.Math`
Q48.16 sabit nokta matematiği; yalnızca tamsayı işlemleri.
- `Fixed64` (skaler; `RawValue`, `MultiplyDivide`, `TryAdd`, `TryMultiply`), `FixedAngle` (2^16 birim = tam tur), `FixedVector2`, `FixedVector3`, `FixedRect`.
- `FixedMath` — `Sqrt` (tablo + Newton), `IntegerSqrt`, `Sin`/`Cos` (çeyrek dalga tablosu), `Atan2` (CORDIC).
- `FixedGeometry` — doğru parçası ve çoklu çizgi üzerinde en yakın nokta/uzaklık, yön (`Orientation`), parça kesişimi, çoklu çizgi uzunluğu ve üzerinde mesafeye göre nokta (cephe hattı hesapları için). `FixedConvert` — yalnızca sunum/araçlar için kayan nokta dönüşümü (simülasyonda yasak).
- İç: `WideMath` (128 bit çarpma, Knuth D bölme, karekök), `SqrtSeeds`, `TrigTables`.

### 27. `CKN.Sdk.Game.Random`
Sürümden bağımsız deterministik rastgele sayılar.
- `SplitMix64` (tohum genişletme), `Xoshiro256StarStar` (varsayılan), `Pcg32`; ortak arayüz `IRandomSource`.
- `RandomStreams.Derive(maçTohumu, sistemId, tick)` — her sistem ve tick için bağımsız akış; `SystemId(ad)` FNV-1a ile.
- `RandomExtensions` — sapmasız `NextInt`/`NextLong`, `NextChance`, `NextFixed01`/`NextFixed`, `Shuffle`, `WeightedPick`.

### 28. `CKN.Sdk.Game.Lockstep`
Lockstep komut/tur protokolü (tel biçimi v1).
- `CommandEnvelope`, `CommandBatch` (istemci → relay), `TurnBundle` (relay → herkes), `LockstepCodec`, `LockstepLimits` (varsayılan 16 oyuncu, 1200 baytlık grup/paket), `LockstepError`.
- `TurnBuffer` (istemci tur tamponu), `TurnCollector` + `SubmitResult` (relay: hız sınırı, tekrar koruması, tur penceresi, erteleme).
- `AdaptiveInputDelayPolicy` (`IInputDelayPolicy`; RFC 6298 tahmini, 2–4 tur).
- `StateHashBuilder` → `StateChecksum`; `DesyncDetector` (`ChecksumMode.Authoritative` / `Majority`) → `DesyncEvent`.

### 29. `CKN.Sdk.Game.Replay`
İmzalı tekrar (replay) konteyneri (biçim v1, `"CKNR"`).
- `ReplayWriter` (akış tabanlı, isteğe bağlı Deflate; `Complete` özet döner, `AppendSignature`), `ReplayReader` (`TryOpen` + `TryReadNext`; kalıcı hata; `VerifySignature`).
- `ReplayHeader`, `ReplayFooter`, `ReplayRecord`, `ReplayRecordKind`, `ReplayLimits`, `ReplayError`, `ReplayFormat`.
- `Cryptography.P256` (yönetilen ECDSA P-256 doğrulayıcı), `Cryptography.ReplaySignature` (sunucuda imzalama + öz doğrulama, açık anahtar dışa aktarma).

### 30. `CKN.Sdk.Game.BuildCodes`
Paylaşılabilir yapı kodları (`BC1-<yük>-<kontrol>`).
- `CrockfordBase32` (O→0, I/L→1 düzeltmesi, kesin dolgu), `BuildCodeCodec` (`Encode`, bellek ayırmayan `TryDecode`, `TryNormalize`), `BuildCodeOptions`, `BuildCodeError`.

### Paketlenmeyen projeler
- `CKN.Sdk.Game.Tests` — oyun kütüphanelerinin testleri (net8/9/10; oracle, referans vektörü, bulanık, mimari ve altın hash testleri).
- `CKN.Sdk.Game.Benchmarks` — Q48.16 / Q32.32 ve sıcak yol ölçümleri (`dotnet run -c Release --project CKN.Sdk.Game.Benchmarks`).

## Derleme Altyapısı (`build/`)

- `build/StrongNaming.targets` — `Directory.Build.targets` tarafından içe aktarılır. `CknEnsureSigned` (`CKN_REQUIRE_SIGNING=true` iken imzasız derlemeyi CKN0001 ile durdurur) ve `CknResolveStrongNamePublicKey` (anahtar dosyasından `$(PublicKey)` türetir; `InternalsVisibleTo` öğeleri bunu kullanır).
- `build/New-StrongNameKey.ps1` — yeni strong-name anahtarını depo dışında üretir ve secret için base64 kopyasını yazar. Ayrıntı: [strong-naming.md](./strong-naming.md).
- `build/CknGameLibrary.props` — oyun kütüphanelerinin ortak ayarları: yalnızca `netstandard2.1`, `LangVersion 9.0`, `latest-recommended` analiz, eksik XML belgesi hata, BannedApiAnalyzers.
- `build/determinism/BannedSymbols.txt` — determinizmi bozan API listesi (kayan nokta, `System.Random`, saat, iş parçacığı, rastgele tohumlu hash, kararsız sıralama); kullanım RS0030 derleme hatasıdır. Analizör dosyayı yalnızca bu adla tanır.

*(Not: Yeni klasörler veya modüller eklendiğinde bu dokümanı GÜNCELLEMEYİ UNUTMAYIN)*
