# CKN.Sdk.Game.Random

**Mühendislik Amacı:** Lockstep oyunlar için deterministik rastgele sayılar. Aynı tohum (seed) her makinede ve her runtime'da (.NET, Unity Mono, IL2CPP) aynı sayı dizisini verir. `System.Random` runtime'lar arasında farklı algoritma kullandığı için simülasyonda yasaktır (DET-03).

## İçerik

| Tip | Ne zaman |
| --- | --- |
| `Xoshiro256StarStar` | Varsayılan simülasyon üreteci (256 bit durum, 2^256 − 1 periyot). |
| `Pcg32` | Küçük durum (16 bayt) gerektiğinde, ör. varlık başına üreteç; seçilebilir akış. |
| `SplitMix64` | 64 bit tohumu xoshiro durumuna yaymak için. |
| `RandomStreams` | Maç tohumundan sistem ve tick başına bağımsız akış türetme. |
| `RandomExtensions` | Sapmasız tam sayı (Lemire), olasılık (`NextChance(15, 100)`), `Fixed64` kesir, karıştırma, ağırlıklı seçim. |

## Akış türetme

```csharp
using CKN.Sdk.Game.Random;

// Sistem kimlikleri sabittir; isimden türetmek için RandomStreams.SystemId kullanılır (GetHashCode değil).
static readonly uint TargetingSystem = RandomStreams.SystemId("sim.targeting");

var rng = RandomStreams.Derive(matchSeed, TargetingSystem, tick);
int pick = rng.NextInt(candidates.Length);        // sapmasız
bool critical = rng.NextChance(15, 100);           // tam olarak %15
```

`seed = XXH64(systemId (u32 LE) ‖ tick (i64 LE), seed: matchSeed)`. Bir sistemde rastgele çağrı eklemek diğer sistemlerin sayılarını kaydırmaz; eski replay'ler bozulmaz.

## Referans test vektörleri

- SplitMix64(0): `0xE220A8397B1DCDAF`, `0x6E789E6AA1B965F4`, `0x06C45D188009454F`
- xoshiro256** durum {1, 2, 3, 4}: `11520`, `0`, `1509978240`, `1215971899390074240`
- PCG32 `srandom(42, 54)`: `0xA15C02B7`, `0x7B47F409`, `0xBA1D3330`, `0x83D2F293`, `0xBFA4784B`, `0xCBED606E`

## 🤖 Yapay Zeka İçin SSS

- **Soru:** Üreteç neden `struct`?
- **Cevap:** Durum kopyalanınca akış çatallanır; yardımcılar `ref` ile çalışır (`rng.NextInt(10)` yerel değişken veya alan üzerinde). Üreteci bir metoda değer olarak geçirmeyin, `ref` ile geçirin.
