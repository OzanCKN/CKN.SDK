# Oyun Kütüphaneleri (Sprint 8)

Bu belge, deterministik oyun simülasyonu için yazılan altı paketin mimarisini, kurallarını, tel (wire) biçimlerini ve performans ölçümlerini anlatır. İlk tüketici CKN Strategy RTS projesidir: lockstep ağ yapısı, sunucuda yeniden simülasyon ve imzalı tekrar (replay) dosyaları bu paketlerin üzerine kurulur.

## İçindekiler

1. [Paketler ve bağımlılık grafiği](#paketler-ve-bağımlılık-grafiği)
2. [Katman kuralları: Unity uyumu](#katman-kuralları-unity-uyumu)
3. [Determinizm kuralları](#determinizm-kuralları)
4. [Sabit nokta biçimi: Q48.16](#sabit-nokta-biçimi-q4816)
5. [Tamsayı algoritmaları](#tamsayı-algoritmaları)
6. [Tel biçimleri](#tel-biçimleri)
7. [Güvenlik ilkeleri](#güvenlik-ilkeleri)
8. [Test stratejisi](#test-stratejisi)
9. [Performans ölçümleri](#performans-ölçümleri)
10. [Unity'de kullanım](#unityde-kullanım)

## Paketler ve bağımlılık grafiği

| Paket | Sorumluluk | Bağımlılıklar |
| :--- | :--- | :--- |
| `CKN.Sdk.Primitives` | `Result`/`Error`, `Guard`, `Id<T>`, FNV-1a / xxHash64 / CRC-32, kanonik VarInt, `SpanReader`/`SpanWriter`, `StableSort`, `SortedArrayDictionary` | — |
| `CKN.Sdk.Game.Math` | `Fixed64` (Q48.16), `FixedAngle`, `FixedVector2/3`, `FixedMath` (karekök, sinüs, kosinüs, atan2), `FixedGeometry` | — |
| `CKN.Sdk.Game.Random` | `SplitMix64`, `Xoshiro256StarStar`, `Pcg32`, `RandomStreams` (hash ile akış türetme), karıştırma ve ağırlıklı seçim | Primitives, Game.Math |
| `CKN.Sdk.Game.Lockstep` | Komut zarfı, tur paketi, codec, `TurnBuffer`, `TurnCollector` (relay), uyarlanır giriş gecikmesi, durum hash'i, desync dedektörü | Primitives, Game.Math |
| `CKN.Sdk.Game.Replay` | Tekrar konteyneri (yazıcı/okuyucu), SHA-256 özeti, ECDSA P-256 imzası ve yönetilen (managed) doğrulayıcı | Primitives, Game.Lockstep |
| `CKN.Sdk.Game.BuildCodes` | Crockford Base32, `BC1-…` paylaşım kodu codec'i | Primitives |

Test ve ölçüm projeleri paketlenmez: `CKN.Sdk.Game.Tests` (xUnit, net8/9/10) ve `CKN.Sdk.Game.Benchmarks` (net10.0 konsol uygulaması).

## Katman kuralları: Unity uyumu

- Hedef **yalnızca `netstandard2.1`**, dil sürümü **C# 9** (`build/CknGameLibrary.props`). Unity 6.x hâlâ .NET Standard 2.1 ve C# 9 ile derler; `record`, `init`, `Int128`, `BitOperations` ve `Math.BigMul` bu yüzden kullanılmaz.
- **Sıfır çalışma zamanı bağımlılığı.** Paketler yalnızca birbirine ve `netstandard` kütüphanesine başvurur. `CknGameLibrary.props` içindeki tek paket (`Microsoft.CodeAnalysis.BannedApiAnalyzers`) bir derleme analizörüdür ve `PrivateAssets="all"` ile tüketiciye geçmez.
- **Sunucu paketlerine asla bağımlı değildir.** `CKN.Sdk.Core` ve diğer `net8.0+` paketleri oyun kütüphanelerine giremez (oyun deposundaki DEP-01 kuralı ve ADR-0008). `ArchitectureTests` her test koşusunda hedef çatıyı (`.NETStandard,Version=v2.1`) ve başvurulan assembly'leri doğrular; yasaklı bir başvuru eklenirse CI kırılır.
- XML belge yorumları zorunludur (CS1591 bu paketlerde uyarı → hata). Analiz düzeyi `latest-recommended`.

## Determinizm kuralları

Aynı komut akışı her makinede bit bit aynı durumu üretmelidir; aksi hâlde lockstep oyunu desync olur. `build/determinism/BannedSymbols.txt` aşağıdaki API'leri derleme hatasına (RS0030) çevirir:

| Yasak | Neden | Yerine |
| :--- | :--- | :--- |
| `float`, `double`, `decimal`, `System.Math`, `MathF` | Kayan nokta sonucu CPU'ya, FMA kullanımına, JIT/IL2CPP derleyici optimizasyonuna göre değişebilir | `Fixed64`, `FixedMath` |
| `System.Random`, `Guid.NewGuid`, `RandomNumberGenerator` | Algoritma .NET sürümleri arasında değişti; tekrar üretilemez | `Xoshiro256StarStar`, `Pcg32`, `RandomStreams` |
| `DateTime.Now/UtcNow`, `DateTimeOffset.Now/UtcNow`, `Stopwatch`, `Environment`, `Timer` | Duvar saati ve makineye bağlı değerler | Simülasyon zamanı = tur/tick sayacı |
| `Thread`, `Task`, `Parallel`, `ThreadPool` | Simülasyon adımı tek iş parçacıklıdır | — |
| `string.GetHashCode`, `object.GetHashCode`, `HashCode` | Süreç başına rastgele tohum | `Fnv1a`, `XxHash64` |
| `Array.Sort`, `List<T>.Sort`, `MemoryExtensions.Sort` | Kararsız (introsort); eşit anahtarların sırası çalışma zamanına göre değişir | `StableSort` |

Kurallar oyun deposundaki DET-01…DET-07 maddelerine karşılık gelir. Test projesinde analizör kapalıdır (oracle'lar `BigInteger` ve `double` kullanır).

Tek bilinçli istisna `FixedConvert`'tir: sunum katmanı ve araçlar için `Fixed64` ↔ `float`/`double` dönüşümü yapar, dosya düzeyinde RS0030 kapalıdır ve simülasyon kodundan çağrılmaz. Kayan nokta bir değer (ör. tıklanan zemin noktası) üretildiği makinede bir kez `Fixed64`'e çevrilir ve komutun içinde öyle taşınır (oyun deposu DET-14).

## Sabit nokta biçimi: Q48.16

`Fixed64`, 64 bitlik işaretli bir tamsayıdır: 48 bit tam kısım, 16 bit kesir. Çözünürlük 1/65536 ≈ 0,0000153; aralık ±1,4 · 10^14.

Neden Q48.16 (Q32.32 değil):

1. **En sık işlem çarpmadır** ve Q48.16'da `|değer| < 32768` iken 64 bitlik hızlı yol vardır. Q32.32 her çarpmada 128 bitlik ara sonuç ister; `netstandard2.1`'de `Int128` olmadığı için bu yazılımla yapılır. .NET 10'un donanım destekli `Int128`'i ile bile Q48.16 çarpması %30 daha hızlıdır (ölçümler aşağıda).
2. RTS dünya koordinatları (birkaç bin birim) ve hızlar için 1/65536 çözünürlük yeterlidir; büyük tam kısım, ara hesaplarda taşma riskini azaltır.
3. Q32.32'nin karekökte görünen avantajı, kayan nokta tohumu (`Math.Sqrt`) kullanmasından gelir ve bu, simülasyon kodunda yasaktır.

Taşma davranışı (belgelenmiş ve testli):

- `+`, `-`, `*` iki tümleyen aritmetiğiyle **sarar** (deterministik ama yanlış). Simülasyon değerleri tasarımla sınırlandırılır; kontrol gereken yerde `TryAdd` ve `TryMultiply` taşmayı `false` ile bildirir.
- `/` ve `MultiplyDivide` sıfıra bölmede `DivideByZeroException` fırlatır; `MultiplyDivide` 128 bitlik ara değer kullandığı için çarpım taşmaz ve tek yuvarlama yapar.
- `FixedMath.Sqrt` negatif girdide 0 döner; böylece −ε'luk bir yuvarlama hatası maçı düşüremez.
- Yuvarlama kuralı: çarpma ve bölmede "yarım sıfırdan uzağa".

## Tamsayı algoritmaları

Tüm algoritmalar yalnızca tamsayı işlemleri kullanır ve testlerde `BigInteger` oracle'larıyla bit bit karşılaştırılır.

| İşlem | Algoritma | Not |
| :--- | :--- | :--- |
| 64 bit karekök | 768 girişli tohum tablosu (üst 10 anlamlı bit) + iki Newton adımı + dalsız (branch-free) düzeltme | Tohum ⌊√v⌋ ≤ x₀ ≤ √v·(1+2⁻⁹); yukarıdan Newton tabana inmez; ikinci adımdan sonra sonuç ⌊√v⌋ veya bir fazlasıdır. Tablo tür yüklenirken bit-bit yöntemle (`SqrtBitwise`) bir kez kurulur. |
| 128 bit karekök | Çift kaydırmayla normalleştirme, yüksek kelimenin 64 bit kökünden tohum, tek Newton adımı, çarpma-karşılaştırma düzeltmesi | Tohumun göreli hatası < 2⁻³¹. |
| 128/64 bölme | Knuth D algoritması, iki adet 32 bitlik bölüm basamağı (Hacker's Delight, 2. baskı, §9-4 "divlu") | Yüksek kelime sıfırsa tek donanım bölmesi. |
| Sinüs/kosinüs | Çeyrek dalga tablosu | Hata ≤ 1/65536. |
| atan2 | CORDIC | Tablo sabitleri tamsayıdır. |
| Çarpma/bölme | 64 bit hızlı yol + 128 bit yazılım yolu | `WideMath` içinde. |

## Tel biçimleri

Tüm biçimler sürüm baytıyla başlar ve küçük endian (little-endian) tamsayılar ile **kanonik** VarInt kullanır (fazladan sıfır baytlı kodlama reddedilir).

### Lockstep v1

```
Komut grubu (istemci → relay; oyuncu yuvası bağlantıdan gelir, telde yoktur):
  u8 sürüm(1) | varuint tur | varuint adet | adet × (varuint sıra_no | u16 komut_tipi | varuint uzunluk | yük)

Tur paketi (relay → herkes):
  u8 sürüm(1) | varuint tur | u8 giriş_gecikmesi(1..255) | varuint adet
  | adet × (u8 yuva | varuint sıra_no | u16 komut_tipi | varuint uzunluk | yük)
```

- Paket içindeki komutlar kanonik sıradadır: yuva, sonra sıra numarası. Codec sıra dışı paketi reddeder.
- Varsayılan sınırlar (`LockstepLimits.Default`): 16 oyuncu, yük ≤ 256 bayt, oyuncu başına tur başına ≤ 32 komut, grup ≤ 1200 bayt, paket ≤ 1200 bayt, 16 turluk pencere, oyuncu başına tur başına 100 bayt hız sınırı ve 2400 baytlık patlama kovası.
- Durum doğrulaması: `StateHashBuilder` (xxHash64) her K turda bir `StateChecksum` üretir; `DesyncDetector` yetkili (sunucu) veya çoğunluk modunda karşılaştırır.

### Replay v1

```
"CKNR" | u16 sürüm(1) | u8 sıkıştırma(0 = yok, 1 = Deflate) | gövde
gövde = kayıt*        kayıt = u8 tip | varuint uzunluk | yük
tipler: 1 Header, 2 Bundle, 3 Checkpoint, 4 Keyframe, 5 Footer, 6 Signature
```

- Sıra: tam olarak bir Header, ardışık turlarla Bundle kayıtları (aralarında artan turlu Checkpoint/Keyframe), bir Footer, isteğe bağlı bir Signature.
- Özet: `SHA-256("CKNR-DIGEST-1" ‖ Header…Footer kayıtlarının baytları)`.
- İmza: özet üzerinde ECDSA P-256, 64 bayt (r ‖ s). Doğrulama `P256` sınıfında tamamen yönetilen kodla yapılır; platformun kripto kütüphanesine (Unity'de konsol ve mobil hedeflerde farklılık gösterir) bağlı değildir. İmzalama sunucuda platform `ECDsa` ile yapılır ve sonuç yönetilen doğrulayıcıyla hemen tekrar doğrulanır.
- Varsayılan sınırlar (`ReplayLimits`): dosya 64 MiB, açılmış veri 256 MiB, keyframe 32 MiB, oyun verisi 256 KiB, sonuç 64 KiB, 1.000.000 tur.

### Paylaşım kodu BC1

```
BC1-<Crockford Base32 yük>-<4 karakter kontrol>
```

- Kontrol: `CRC-32("BC1" ‖ yük)` değerinin düşük 20 biti.
- Ayrıştırıcı büyük/küçük harf duyarsızdır, O→0 ve I/L→1 düzeltmesi yapar, U'yu reddeder, sıfır olmayan dolgu bitlerini reddeder, en fazla 96 karakter kabul eder ve bellek ayırmadan çalışır.
- Varsayılan en büyük yük 54 bayttır.

## Güvenlik ilkeleri

Ağdan, dosyadan ve kullanıcıdan gelen her bayt güvenilmez kabul edilir:

1. **Önce sınır, sonra ayırma.** Uzunluk ve adet alanları, bellek ayırmadan önce sınırlarla ve kalan bayt sayısıyla karşılaştırılır (ör. adet × asgari kayıt boyu > kalan bayt ise ret).
2. **Kanonik kodlama.** Aynı mesajın tek geçerli bayt dizisi vardır; fazladan bayt (`TrailingBytes`), kanonik olmayan VarInt ve sıra dışı komutlar reddedilir. Bu, hash ve imza karşılaştırmalarını güvenilir kılar.
3. **Kalıcı hata.** `ReplayReader` bir hatadan sonra her çağrıda aynı hatayı döner; yarım okunmuş durumla devam edilmez.
4. **Relay korumaları.** Hız sınırı (token bucket) çözümlemeden önce uygulanır; sıra numaraları her oyuncu için kesin artan olmalıdır (tekrar saldırısı koruması); tur penceresi dışındaki ve eski turlar reddedilir; atanan tur hiçbir oyuncu için geri gitmez; ihlaller sayılır.
5. **Sıkıştırma bombası koruması.** Açılmış veri ve tek kayıt boyları `BoundedReadStream` ile sınırlandırılır.
6. **Kriptografi.** P-256 doğrulayıcı açık anahtarın eğri üzerinde olduğunu ve r, s ∈ [1, n−1] olduğunu denetler; sabitler FIPS 186-4'ten alınmıştır ve RFC 6979 test vektörleriyle doğrulanır.

## Test stratejisi

- **166 test**, net8.0, net9.0 ve net10.0 üzerinde (her biri ayrı koşu).
- **Oracle testleri:** sabit nokta çarpma, bölme, `MultiplyDivide`, karekök ve 128 bitlik yardımcılar `BigInteger` ile; karekök 2²⁰'ye kadar her değer için ve tam kare sınırlarında (k²−1, k², k²+2k) denenir.
- **Referans vektörleri:** PCG32 ve xoshiro256** yayımlanmış vektörler; ECDSA için RFC 6979 "sample" ve "test" vektörleri ve platform `ECDsa` ile çapraz doğrulama; CRC-32 ve xxHash64 için `System.IO.Hashing` (yalnızca test bağımlılığı).
- **Altın (golden) hash'ler:** `GoldenTests` binlerce matematik ve lockstep işleminin sonucunu tek bir hash'te toplar (`Math 0x79DB244FEDD7B434`, `Lockstep 0xB8DD6349EF239E42`). Üç .NET çalışma zamanında aynıdır; algoritma değişikliği sonucu bir bit bile değiştirirse test kırılır. Unity Mono ve IL2CPP karşılaştırması oyun deposundaki Unity test assembly'si ile yapılır.
- **Bulanık (fuzz) testler:** codec'ler, tekrar okuyucu ve paylaşım kodu ayrıştırıcısı rastgele ve kesilmiş girdilerle; hiçbir girdi istisna fırlatmamalıdır.
- **Mimari testler:** hedef çatı ve izinli başvurular (coverlet enstrümantasyonunun eklediği başvurular tanınır).
- **Kapsama (Sprint 8 sonu):** satır %97,0, dal %90,5. Paket bazında satır: BuildCodes %98,9, Lockstep %98,8, Math %97,5, Primitives %96,7, Replay %95,7, Random %90,7.

Komutlar:

```bash
dotnet test CKN.Sdk.Game.Tests/CKN.Sdk.Game.Tests.csproj -c Release
dotnet test CKN.Sdk.Game.Tests/CKN.Sdk.Game.Tests.csproj -c Release --collect:"XPlat Code Coverage"
```

## Performans ölçümleri

Ortam: AMD Ryzen 7 5800X, Windows 11, .NET 10.0.15, x64, Release. İşlem başına nanosaniye; 65.536 işlenen × 200 tur. Komut:

```bash
dotnet run -c Release --project CKN.Sdk.Game.Benchmarks
```

Q48.16 ve Q32.32 (Q32.32, .NET 10 `Int128` ile; `netstandard2.1`'de bu tür yoktur):

| İşlem | Q48.16 | Q32.32 |
| :--- | ---: | ---: |
| Çarpma | 4,46 | 6,45 |
| Bölme | 11,40 | 10,47 |
| Çarp-topla (nokta çarpım) | 4,38 | 3,24 |
| Karekök | 16,88 | 8,97 (kayan nokta tohumlu; simülasyonda yasak) |

Simülasyonun sık kullandığı yollar (Q48.16):

| İşlem | ns |
| :--- | ---: |
| `MultiplyDivide` (64 bit çarpım) | 21,26 |
| `MultiplyDivide` (128 bit çarpım) | 28,44 |
| `FixedVector2.Length` | 18,24 |
| `FixedVector3.Length` | 17,21 |
| `FixedVector2.MoveTowards` | 21,36 |
| `FixedMath.Sqrt` (2³¹ üstü, 128 bit yol) | 49,38 |

Sprint 8 içinde değiştirilen çekirdekler (eski kod karşılaştırma için benchmark projesinde durur):

| Çekirdek | Yeni | Eski | Kazanç |
| :--- | ---: | ---: | ---: |
| 64 bit karekök | 7,43 (tablo + Newton) | 90,40 (bit-bit) | ≈ 12× |
| 128/64 bölme | 9,57 (Knuth D) | 104,43 (kaydır-çıkar) | ≈ 11× |

Bu değişikliklerden sonra `FixedMath.Sqrt` 76,65 ns'den 16,88 ns'ye indi. Dalsız bir `LeadingZeroCount` denendi ve yaklaşık %50 daha yavaş ölçüldüğü için alınmadı. Bütçe bağlamı: 2.000 birimin her tick'te bir `MoveTowards` ve bir `Length` çağırması, 10 tick/sn'de saniyede yaklaşık 0,8 ms tutar.

## Unity'de kullanım

- NuGet paketlerindeki `netstandard2.1` DLL'leri, oyunun UPM paketine önceden derlenmiş eklenti (`Plugins/`) olarak konur. Yansıma (reflection) kullanılmadığı için IL2CPP kod ayıklaması (stripping) için `link.xml` gerekmez.
- Paketler Unity API'sine bağımlı değildir; aynı DLL'ler hem istemcide hem de sunucudaki doğrulayıcıda (yeniden simülasyon) çalışır. Simülasyon ikilisinin her yerde aynı olması kuralı (DEP-04) bu sayede sağlanır.
- Oyun tarafındaki kurallar oyun deposunun `docs/architecture/layering-and-dependency-rules.md` ve `docs/architecture/determinism.md` belgelerindedir (özel depo).
