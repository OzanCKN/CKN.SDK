# Mimari Karar Günlüğü (Architecture Decision Log - ADR)

Bu belge, proje yaşam döngüsü boyunca alınan kritik mimari ve altyapı kararlarının kayıt altına alındığı yerdir. "Neden bu yolu seçtik?" sorusunun cevabı burada bulunur.

## Format Şablonu

```markdown
### [Tarih] - [Karar Başlığı]
- **Durum (Context):** Kararın alınmasına neden olan problem veya ihtiyaç.
- **Karar (Decision):** Seçilen çözüm ve uygulanan teknoloji/desen.
- **Sonuçlar (Consequences):** Bu kararın getirdiği avantajlar, dezavantajlar ve teknik borçlar.
```

---

### 2026-09-06 - SDK'nın Mikro Paketlere Bölünmesi (Modularity)
- **Durum:** `CKN.Sdk.Infrastructure` projesi; EF Core, MassTransit, OpenAI ve Security gibi devasa kütüphaneleri tek potada eritiyordu. SDK'yi kullanan bir projenin kullanmayacağı bağımlılıkları indirmesi gerekiyordu (Dependency Bloat).
- **Karar:** Infrastructure yapısı parçalanarak; `CKN.Sdk.EntityFramework`, `CKN.Sdk.MassTransit`, `CKN.Sdk.AI` ve `CKN.Sdk.Infrastructure` olmak üzere modüler kütüphanelere ayrıştırıldı.
- **Sonuçlar:** Tüketici (Consumer) projeler sadece ihtiyaç duydukları paketi (Örn: Sadece MassTransit) indirebilecek. NuGet boyutu küçüldü. Ajanların projeyi haritalandırması ve dosyalara müdahalesi çok daha izole hale geldi.

### 2026-09-06 - Merkezi Paket Yönetimine (CPM) Geçiş
- **Durum:** Farklı projelerde (.Core, .AI, .MassTransit vs.) NuGet versiyon çatışmaları (DLL Hell) yaşanma riski mevcuttu. Ayrıca modülerleşme sonrasında paketlerin yönetimi zorlaşmıştı.
- **Karar:** `Directory.Packages.props` dosyası oluşturularak Central Package Management (CPM) aktif edildi.
- **Sonuçlar:** `NU1015` hataları engellendi. Artık herhangi bir projeye kurulan NuGet paketinin sürümü, kök dizindeki tek bir dosyadan kontrol ediliyor.

### 2026-09-06 - Native AOT Uyumluluğu ve Source Generators
- **Durum:** Projenin 2026 bulut (Cloud-Native) standartlarında mikroservis yapısında, milisaniyelik başlatma (startup) hızlarına ulaşması bekleniyordu. Reflection tabanlı işlemler AOT'yi engelliyordu.
- **Karar:** `<IsAotCompatible>true</IsAotCompatible>` bayrağı `Directory.Build.props` ile global olarak zorunlu kılındı. CQRS (MediatR) ve DI işlemleri için Reflection yerine derleme anında kod üreten `CKN.Sdk.SourceGenerators` projesi yapıya eklendi.
- **Sonuçlar:** Performans artışı sağlandı ancak geliştirme karmaşıklığı (Source Generator yazımı) arttı.

### 2026-09-06 - AI Governance ve Klasör Yapısının Kurulumu
- **Durum:** Projede bir veya daha fazla AI ajanının (Agent) aynı standartlarda ve birbiriyle uyumlu çalışması için rehber eksikliği mevcuttu.
- **Karar:** `governance` klasörünün oluşturulmasına, görev ve sprint yönetiminin buraya taşınmasına karar verildi. `.agents/rules.md` eklenerek projenin AI dostu hale getirilmesi sağlandı. Ayrıca proje ismi CKN.SDK olarak güncellendi.
- **Sonuçlar:** Ajanlar artık kodu körlemesine okumak yerine bu klasörlerdeki dokümanlara bakarak doğrudan hedef odaklı çalışabilecek. Geliştirme süreci ve token kullanımı daha efektif hale geldi.

### 2026-09-06 - Hibrid Önbellekleme (Hybrid Caching) ve Graceful Degradation
- **Durum:** Salt Redis kullanımında Redis çöktüğünde sistemin tamamen durması riski (Single Point of Failure) vardı.
- **Karar:** `HybridCacheService` yazılarak L1 (MemoryCache) ve L2 (Redis) mimarisi kuruldu. Redis'e ulaşılamadığında sistem MemoryCache ile çalışmaya devam eder (Graceful Degradation).
- **Sonuçlar:** Sistem dayanıklılığı artırıldı. Ancak verilerin iki katmanda senkronize tutulması karmaşıklığı eklendi.

### 2026-09-06 - CQRS Idempotency (MediatR Pipeline)
- **Durum:** Aynı isteğin (örn. Ödeme, Sipariş) ağ kopmaları sebebiyle birden çok kez gönderilmesi veri bütünlüğünü bozuyordu.
- **Karar:** `IdempotentBehavior` adlı MediatR Pipeline Behavior yazılarak, `X-Idempotency-Key` başlığı üzerinden dağıtık kilit (Distributed Lock) ve işleme kontrolü eklendi.
- **Sonuçlar:** Tüm CKN SDK kullanan projeler otomatik olarak tekrarlanan istek korumasına sahip oldu.

### 2026-09-06 - Kurumsal İzlenebilirlik (Elasticsearch & OpenTelemetry)
- **Durum:** Mikroservis mimarisinde hata takibi ve performans darboğazlarını bulmak imkansızlaşıyordu. Hassas veriler (PII) loglara sızıyordu.
- **Karar:** Loglama için Serilog (Elasticsearch Sink) entegre edildi ve PII Masking eklendi. Metrik ve Tracing için OpenTelemetry standardı kabul edildi.
- **Sonuçlar:** `AddCknElasticLogging()` ve `AddCKNTelemetry()` eklentileri ile tek satır kodla devasa bir izlenebilirlik ağı kuruldu.

### 2026-09-06 - Plugin Tabanlı Multi-Provider Mimarisine Geçiş
- **Durum:** CKN.SDK'nın Data Access, Messaging ve Caching gibi modülleri EF Core, MassTransit ve Redis gibi teknolojilere sıkı sıkıya bağlıydı (Hard-coupled). Bu durum esnekliği kısıtlıyordu.
- **Karar:** 30 maddelik "Dev Mimari Genişleme" planı onaylandı. Tüm bağımlılıklar Core katmanında soyutlanarak (IEventBus, IRepository, vb.) her modül için en popüler 3 teknolojinin native adaptörleri yazılacak. (Örn: RabbitMQ, Kafka, Azure Service Bus).
- **Sonuçlar:** CKN.SDK, sadece birkaç teknolojiye bağlı bir wrapper olmaktan çıkıp, `builder.UseKafka()` gibi eklenebilir tak-çalıştır modüllere sahip devasa bir Enterprise Framework'e dönüşecek.

### 2026-09-07 - Rate Limiting, Graceful Degradation ve Performans Optimizasyonları (Sprint 3)
- **Durum:** Dış servislere (AI, DB, Harici API'ler) yapılan isteklerin kota aşımından (429) dönmesi veya yanıt vermemesi ihtimali sistemin kararlılığını bozuyordu. Ayrıca string manipülasyonlarında ve byte işlenmesinde fazla Memory Allocation yapılıyordu.
- **Karar:** Polly HTTP Resilience hattına Rate Limiting (Kısıtlama) ve Graceful Degradation (Fallback) stratejileri dahil edildi. String ve Byte tabanlı parsing işlemleri için `MemoryExtensions` sınıfında `Span<T>` kullanımı zorunlu hale getirildi. RabbitMQ ve Elasticsearch modülleri için `IHealthCheck` (Sağlık kontrolü) yetenekleri standartlaştırıldı.
- **Sonuçlar:** Sistem yüksek yük altındayken bile çökmeden, sınırlı sayıda istek atarak ve kota aşımlarında sahte/cache verisi dönerek hayatta kalabiliyor. Bellek (Memory) kullanımı azaltılarak çöp toplayıcı (Garbage Collector) üstündeki yük hafifletildi.

### 2026-09-07 - Güvenlik, DevOps ve Multi-Targeting (Sprint 4)
- **Durum:** Projenin .NET 8, 9 ve 10 ortamlarında ortak çalışabilirliği için çoklu hedefleme gerekiyordu. Ayrıca NuGet sürümlerinin yönetimi karmaşıktı ve Secret'lar güvende değildi.
- **Karar:** `Directory.Build.props` üzerinden `net8.0;net9.0;net10.0` hedeflemesi açıldı. Azure KeyVault entegrasyonu sağlandı. DLL'ler `ckn.snk` ile imzalandı (Strong Naming). *(İmzalama kısmı 2026-12-22 "Koşullu Strong Naming" kararıyla değiştirildi; `ckn.snk` ele geçirilmiş sayılır.)*
- **Sonuçlar:** Tüm SDK modülleri farklı .NET sürümlerinde uyumlu hale getirildi ve derleme uyarıları (NU1605, NU1510) merkezi olarak yönetilip `NoWarn` ile güvenli şekilde izole edildi. Mimari CQRS kuralları `NetArchTest.Rules` ile güvence altına alındı.

### 2026-09-27 - Provider-Agnostic HTTP İstemci Altyapısı (CKN.Sdk.Network)
- **Durum:** CKN.Finance'te üç fiyat sağlayıcısı ham `HttpClient` ile yazılmış; merkezi rate limiting, retry ve log maskeleme yoktu. SDK sarmalayıcısı kuralı çiğnendi (Finance Decision 13).
- **Karar:** `CKN.Sdk.Network` (abstraction) + `CKN.Sdk.Network.Http` (HttpClient provider) ikili paketi oluşturuldu. Faz 2'de Flurl/RestSharp/Refit provider'ları eklenecek. `Microsoft.Extensions.Http.Resilience` zaten `Directory.Packages.props`'ta bulunduğundan sıfır yeni 3rd-party bağımlılık eklenmedi. `System.Threading.RateLimiting` .NET 7+ built-in.
- **Sonuçlar:** Finance'teki `AddHttpClient<T>` + `Task.Delay` çağrıları `AddCknHttpClient<T>` ile değiştirilebilir. Tüm API key'ler `SensitiveQueryMaskingHandler` sayesinde loglardan otomatik maskelenir.

### 2026-09-27 - CKN.Sdk.Financial — Sıfır Bağımlılıklı Finansal Araç Kutusu
- **Durum:** CKN.Finance projesinde piyasa takvimi ve portföy matematiği iş mantığı, birden fazla handler sınıfına dağılmış durumdaydı. SDK sarmalayıcısı kuralı (Decision 13) çiğneniyordu. Ayrıca BIST seans takibi için TZ yönetimi hatalıydı.
- **Karar:** `CKN.Sdk.Financial` paketi oluşturuldu. Sıfır 3. parti bağımlılık; yalnızca .NET 6+ built-in IANA timezone (`TimeZoneInfo.FindSystemTimeZoneById`), `IOptions<T>` ve `IServiceCollection`. NYSE tatilleri (Easter dahil) tamamıyla algoritmik — hardcoded tablo yok. `OhlcAggregator` IAsyncEnumerable desteğiyle O(1) memory kullanımında streaming agregasyon sağlıyor. Portföy matematiği SPK uyumlu WAC metodunu kullanıyor.
- **Sonuçlar:** Finance projesindeki tüm takvim ve portföy kodu tek bir bağımlılıkla değiştirilebilir. `IHolidayProvider` ve `FinancialOptions` ile tatil verisi override edilebilir — 2030 sonrası İslami tatil tarihleri güncellenebilir.

### 2026-09-27 - Microsoft.Extensions.AI.OpenAI Sürüm Yükseltmesi (NU1608 Çözümü)
- **Durum:** `Microsoft.Extensions.AI.OpenAI 10.9.0` `OpenAI >= 2.12.0 && < 2.13.0` istiyordu, Finance 2.14.0 resolve ediyordu. NU1608 uyarısı oluşuyordu.
- **Karar:** `Microsoft.Extensions.AI.OpenAI 10.10.0`'a yükseltildi (NuGet'teki en yüksek sürüm). Bu sürüm `OpenAI >= 2.14.0` kabul ediyor. `OpenAI 2.14.0` explicit olarak `Directory.Packages.props`'a pinlendi.
- **Sonuçlar:** NU1608 uyarısı kalktı. `IChatClient` API'si değişmediğinden breaking change yok.

### 2026-09-20 - Web Bağımlılıklarının (AspNetCore) İzolasyonu ve DDD Temelleri
- **Durum:** Core kütüphanesinde `Result<T>` deseni ile CQRS handler'larının Validation Exception fırlatması gerekiyordu, ancak bu Exception'ların Web (API) tarafında ProblemDetails standardında dönülmesi lazımdı. Aynı zamanda `CKN.Sdk.Core` "Zero-Dependency" prensibine sahipti, yani `Microsoft.AspNetCore` kütüphaneleri eklenemezdi.
- **Karar:** Web API ve middleware sorumlulukları için yeni `CKN.Sdk.AspNetCore` projesi oluşturuldu. `GlobalExceptionHandler` bu projeye eklendi. Ayrıca Domain Driven Design (DDD) için `AggregateRoot` ve `Result<T>` yapıları dış bağımlılıksız olarak Core projeye eklendi.
- **Sonuçlar:** Core projesi %100 bağımlılıksız (zero-dependency) kalmaya devam etti. İsteyen projeler ASP.NET Core kullanmadan da (örneğin Worker servisleri) CKN.SDK'yı rahatça kullanabilir. Web tabanlı API'ler ise `CKN.Sdk.AspNetCore` modülünü projesine dahil ederek standart hata yönetimini elde eder.

### 2026-12-22 - Koşullu Strong Naming, Türetilmiş IVT Anahtarı ve Eski Anahtarın İptali (Sprint 7, task 010)
- **Durum:** 2026-09-07 kararıyla eklenen `ckn.snk` (private key) public depoya commit'lenmişti (`fc66d38`). Anahtar herkesin elindeydi; `InternalsVisibleTo` public key'i iki proje dosyasına elle gömülmüştü ve rotasyon her seferinde proje dosyalarını değiştirmeyi gerektiriyordu.
- **Karar:** `ckn.snk` çalışma ağacından kaldırıldı ve **ele geçirilmiş** sayıldı (2026-09-07 kararının "DLL'ler ckn.snk ile imzalandı" kısmının yerini alır). İmzalama koşullu: yalnızca `CKN_SNK_PATH` doluyken. Release iş akışı anahtarı `CKN_SNK_BASE64` secret'ından geçici dosyaya çözer ve `CKN_REQUIRE_SIGNING=true` ile imzasız yayını engeller (CKN0001). `build/StrongNaming.targets` public key'i anahtar dosyasından türetip `$(PublicKey)` olarak verir; proje dosyaları `<InternalsVisibleTo Include="..." />` kullanır. Yeni anahtar depo dışında `build/New-StrongNameKey.ps1` ile üretilir.
- **Sonuçlar:** Rotasyon proje dosyası değişikliği gerektirmez. Yerel ve PR derlemeleri imzasızdır. Yeni anahtarla public key token değişir (kırıcı değişiklik, CHANGELOG'da). Git geçmişini yeniden yazma kararı sahipte bekliyor ([strong-naming.md](./strong-naming.md)).

### 2026-12-22 - MinVer Etiket Öneki ve Asgari Sürüm (Sprint 7, task 011)
- **Durum:** Etiketler `v` önekliydi (`v1.0.0-preview.4`) ama MinVer önek bilmediği için hiçbir etiketi tanımıyordu; NuGet.org'a yalnızca `0.0.0-alpha.0.N` sürümleri gitti.
- **Karar:** `MinVerTagPrefix=v` ve `MinVerMinimumMajorMinor=1.0`. Yayın iş akışı yalnızca `v*.*.*` etiketinde push eder; elle çalıştırma kuru çalıştırmadır.
- **Sonuçlar:** Etiketten doğru sürüm hesaplanır (geçici çalışma ağaçlarında doğrulandı). Etiketsiz commit'ler `1.0.0-alpha.0.N` olur. Bir sonraki etiket en az `v1.0.0-preview.5` olmalı; eski `0.0.0-alpha` sürümlerinin listeden kaldırılması sahip adımıdır.

### 2026-12-22 - NuGet Güvenlik Denetimi, Security Pin'leri ve Lisans Sabitlemeleri (Sprint 7, task 012)
- **Durum:** NuGetAudit kapalıydı ve NU1902–NU1904 `NoWarn` ile bastırılıyordu; 9 pakette 13 yüksek/orta danışma vardı. Ayrıca MassTransit 9.x ve FluentAssertions 8.x ticari/ticari olmayan lisanslara geçmişti; `Directory.Packages.props` içinde yinelenen girdiler vardı.
- **Karar:** `NuGetAudit=true`, `NuGetAuditMode=all`, `NuGetAuditLevel=low`; yüksek/kritik danışmalar derlemeyi kırar. Dolaylı açıklar için merkezi "Security pins" sürümleri ve etkilenen projelerde açık `PackageReference`. Geçişli sabitleme (`CentralPackageTransitivePinningEnabled`) mevcut sürüm sapması yüzünden şimdilik açılmadı. Lisans kuralı gereği MassTransit 8.x (Apache-2.0), FluentAssertions 7.2.2 (Apache-2.0), MediatR 12.4.0 (Apache-2.0) hatlarına sabitlendi; yinelenen girdiler silindi.
- **Sonuçlar:** Restore 0 denetim uyarısı, derleme 0 uyarı, 192 test × 3 TFM geçti. net9.0/net10.0 tüketicileri için MassTransit 9 → 8 kırıcı değişikliktir. Ayrıntı ve açık konular: [dependency-audit.md](./dependency-audit.md).

### 2026-12-22 - Webhook İmza Şeması (Sprint 7, task 013)
- **Durum:** `MapCknWebhook` uç noktası kimlik doğrulamasızdı; herkes sahte entegrasyon olayı yayımlatabiliyordu. `WebhookReceiver` imzayı yalnızca var olup olmadığına bakarak "doğruluyordu".
- **Karar:** İmza `HMAC-SHA256(secret, "{unix-saniye}." + ham gövde)`, başlıklar `X-Ckn-Signature: sha256=<hex>` ve `X-Ckn-Timestamp`. Varsayılan tolerans 5 dk (en çok 15 dk), secret en az 32 bayt, `PreviousSecret` ile kesintisiz rotasyon, sabit zamanlı karşılaştırma, yalnızca doğrulanmış imzaları tutan tekrar (replay) önbelleği, gövde sınırı (varsayılan 256 KiB). Reddedilen her istek aynı genel 401 yanıtını alır. Yapılandırma eksikse uygulama başlarken (`ValidateOnStart`) ve uç nokta eşlenirken hata verir.
- **Sonuçlar:** `MapCknWebhook` artık `AddCknWebhookSignatures` kaydı ister; `IWebhookReceiver.ReceiveAsync` imzası değişti (kırıcı değişiklik). Çok örnekli dağıtımda tekrar koruması için paylaşılan bir `IWebhookReplayCache` (ör. Redis) kaydedilmelidir.

### 2026-12-22 - Üretimde Güvenli Exception Yanıtı (Sprint 7, task 014)
- **Durum:** `GlobalExceptionHandler` beklenmeyen hataların mesajını istemciye dönüyordu (bağlantı dizesi, dosya yolu gibi iç bilgiler sızabiliyordu).
- **Karar:** Development dışında beklenmeyen hatalar için genel RFC 9457 yanıtı ("An unexpected error occurred."); doğrulama ve `CustomException` mesajları korunur. Her yanıta `traceId` uzantısı eklenir; ayrıntı yalnızca sunucu loguna yazılır.
- **Sonuçlar:** İç bilgi sızıntısı kapandı; destek ekibi `traceId` ile loga ulaşır. Development ortamında ayrıntı görünmeye devam eder.

### 2026-12-22 - JWT Yapılandırmasında Fail-Fast (Sprint 7, task 015)
- **Durum:** `SecretKey` yoksa koda gömülü bir yedek anahtar ve varsayılan issuer/audience kullanılıyordu; bu anahtar kaynak kodda herkese açıktı ve token sahteciliğine izin veriyordu.
- **Karar:** Yedek anahtar ve varsayılanlar kaldırıldı. Yerel JWT etkinken `SecretKey` (en az 32 bayt), `Issuer` ve `Audience` zorunlu; eksikse uygulama başlarken `InvalidOperationException` fırlatılır.
- **Sonuçlar:** Yanlış yapılandırma üretime ulaşmadan yakalanır. Bu ayarlara güvenen tüketiciler değerleri secret store veya ortam değişkeninden vermelidir.

### 2026-12-22 - Oyun Kütüphaneleri: netstandard2.1, C# 9 ve Sıfır Bağımlılık (Sprint 8, task 016 ve 022)
- **Durum:** CKN Strategy RTS'nin simülasyonu Unity istemcisinde ve .NET sunucusundaki doğrulayıcıda aynı ikiliyle çalışmalıdır. Unity 6.x yalnızca .NET Standard 2.1 ve C# 9 destekler; mevcut SDK paketleri `net8.0+` hedeflediği için Unity'de kullanılamaz.
- **Karar:** Oyun kütüphaneleri yalnızca `netstandard2.1` ve `LangVersion 9.0` hedefler (`build/CknGameLibrary.props`), çalışma zamanı bağımlılığı taşımaz ve sunucu paketlerine başvuramaz. Kural `ArchitectureTests` ile her test koşusunda doğrulanır. Ortak temel tipler `CKN.Sdk.Core`'dan kopyalanmadı, Unity'ye uygun biçimde `CKN.Sdk.Primitives` içinde yeniden tasarlandı.
- **Sonuçlar:** Aynı DLL Unity (Mono/IL2CPP) ve .NET 8/9/10'da çalışır. `record`, `init`, `Int128`, `BitOperations` gibi modern özellikler bu paketlerde kullanılamaz; 128 bit aritmetik `WideMath` içinde elle yazıldı.

### 2026-12-22 - Determinizm İçin Yasaklı API Analizörü (Sprint 8, task 022)
- **Durum:** Kayan nokta, `System.Random`, duvar saati, iş parçacıkları, süreç başına rastgele hash ve kararsız sıralama lockstep oyunlarında desync'e yol açar; kod incelemesi tek başına yakalayamaz.
- **Karar:** `Microsoft.CodeAnalysis.BannedApiAnalyzers` 4.14.0 (MIT, yalnızca derleme zamanı, `PrivateAssets=all`) ve `build/determinism/BannedSymbols.txt`. Her yasak, gerekçe ve alternatif ile listelenir (RS0030 hata). Tek istisna `FixedConvert` (sunum ve araçlar için kayan nokta dönüşümü; dosya düzeyinde gerekçeli bastırma).
- **Sonuçlar:** Yasaklı bir API derlemeyi kırar. Oyun deposundaki simülasyon projesi aynı listeyi kullanacaktır.

### 2026-12-22 - Q48.16 Sabit Nokta ve Tamsayı Çekirdekleri (Sprint 8, task 017)
- **Durum:** Simülasyon kayan nokta kullanamaz; sabit nokta biçimi ve karekök/bölme algoritmaları hem doğruluk hem performans açısından seçilmeliydi.
- **Karar:** `Fixed64` = Q48.16. Ölçüm (Ryzen 7 5800X, .NET 10): çarpma Q48.16 4,46 ns, Q32.32 (donanım `Int128` ile) 6,45 ns; bölme 11,40 / 10,47 ns. `netstandard2.1`'de `Int128` olmadığı için Q32.32 çarpması yazılımla daha da yavaş olurdu. Karekök tohum tablosu + iki Newton adımı + dalsız düzeltmeye (bit-bit yönteme göre ≈ 12×), 128/64 bölme Knuth D algoritmasına (kaydır-çıkar döngüsüne göre ≈ 11×) geçirildi. Dalsız `LeadingZeroCount` %50 daha yavaş ölçüldüğü için alınmadı. Taşma sarar; `TryAdd`/`TryMultiply` bildirir; `MultiplyDivide` 128 bit ara değerle tek yuvarlama yapar.
- **Sonuçlar:** `FixedMath.Sqrt` 76,65 → 16,88 ns. Tüm sonuçlar `BigInteger` oracle'larıyla bit bit aynı; altın hash algoritma değişikliğinden sonra değişmedi. Ölçüm tabloları: [game-libraries.md](./game-libraries.md#performans-ölçümleri).

### 2026-12-22 - Hash Tabanlı Rastgele Akış Türetme (Sprint 8, task 018)
- **Durum:** Tek bir paylaşılan üreteç, sistemlerin çağrı sırasına bağımlılık yaratır; bir sisteme eklenen tek bir çağrı tüm maçın rastgele dizisini kaydırır ve eski tekrar dosyalarını bozar.
- **Karar:** Varsayılan üreteç xoshiro256** (alternatif PCG32); her sistem ve tick için tohum `xxHash64(maçTohumu, sistemId, tick)` ile türetilir, `SplitMix64` ile genişletilir. Sistem kimlikleri adlardan FNV-1a ile üretilir.
- **Sonuçlar:** Sistemler birbirinin rastgele dizisini etkilemez; aynı girdi her platformda aynı akışı verir.

### 2026-12-22 - Lockstep Tel Biçimi v1 ve Relay Korumaları (Sprint 8, task 019)
- **Durum:** Oyuncu başına ≈ 4 kbit/s bant genişliği bütçesi (paket ≤ 1200 bayt) ve kötü niyetli istemcilere karşı dayanıklı bir relay gerekiyordu.
- **Karar:** Sürüm baytlı, kanonik VarInt'li, oyuncu yuvası telde taşınmayan (bağlantıdan alınan) grup biçimi; kanonik sıralı tur paketi. Relay'de çözümlemeden önce token bucket hız sınırı, oyuncu başına kesin artan sıra numarası, 16 turluk pencere, geri gitmeyen tur ataması, kapasiteye göre erteleme ve ihlal sayacı. Giriş gecikmesi RFC 6298 tamsayı tahminiyle 2–4 tur. Desync tespiti xxHash64 durum özetiyle, yetkili veya çoğunluk modunda.
- **Sonuçlar:** Biçim değişikliği sürüm baytının artırılmasını gerektirir. Sınırlar `LockstepLimits` ile maç başına ayarlanabilir; kurucu tutarsız sınırları (ör. patlama kovası < grup boyutu) reddeder.

### 2026-12-22 - Tekrar Dosyası v1 ve Yönetilen ECDSA P-256 Doğrulama (Sprint 8, task 020)
- **Durum:** Tekrar dosyaları maç sonucunun kanıtıdır ve güvenilmez girdidir. Platform kripto kütüphanesi Unity hedefleri (konsol, mobil, IL2CPP) arasında tutarlı değildir.
- **Karar:** Kayıt tabanlı konteyner, isteğe bağlı Deflate, tüm kayıtlar için sınırlar ve sıkıştırma bombası koruması, `SHA-256("CKNR-DIGEST-1" ‖ kayıtlar)` özeti, 64 baytlık ECDSA P-256 imzası. Doğrulama `BigInteger` tabanlı yönetilen P-256 uygulamasıyla (Jacobian koordinatlar, Shamir hilesi, FIPS 186-4 sabitleri; eğri ve aralık kontrolleri). İmzalama sunucuda platform `ECDsa` ile yapılır ve yönetilen doğrulayıcıyla hemen tekrar doğrulanır.
- **Sonuçlar:** Doğrulama her platformda aynı kodla çalışır. RFC 6979 vektörleri ve platform `ECDsa` ile çapraz testler net8/9/10'da geçer. Doğrulama sabit zamanlı değildir; yalnızca açık veriler (açık anahtar, imza) işlendiği için yan kanal riski yoktur.

### 2026-12-22 - Paylaşım Kodu BC1 Biçimi (Sprint 8, task 021)
- **Durum:** Oyuncular yapılandırmaları sohbet ve forumlarda paylaşır; kodlar kısa, insan dostu ve hataya dayanıklı olmalı, ayrıştırıcı ise güvenilmez girdiye karşı sınırlı çalışmalıdır.
- **Karar:** `BC1-<Crockford Base32 yük>-<CRC-32 düşük 20 bit>`; büyük/küçük harf duyarsız, O/I/L düzeltmeli, U reddi, kesin dolgu, en fazla 96 karakter, bellek ayırmayan çözümleme.
- **Sonuçlar:** Tek sembol hataları ve komşu sembol yer değiştirmelerinin tamamı yakalanır (20.000+ test vakası). Yük düzeni oyuna aittir; README örnek bağdaştırıcı içerir.

### 2026-12-22 - System.IO.Hashing Yalnızca Test Oracle'ı (Sprint 8, task 016)
- **Durum:** CRC-32 ve xxHash64 uygulamalarının bağımsız bir referansla doğrulanması gerekiyordu; ancak oyun kütüphaneleri bağımlılık taşıyamaz.
- **Karar:** `System.IO.Hashing` 10.0.16 (MIT) yalnızca `CKN.Sdk.Game.Tests` projesine eklendi; kütüphaneler kendi uygulamalarını kullanır.
- **Sonuçlar:** Tüketicilere yeni bağımlılık geçmez; hash uygulamaları Microsoft'un uygulamasıyla bit bit karşılaştırılır.
