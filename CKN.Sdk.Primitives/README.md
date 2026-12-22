# CKN.Sdk.Primitives

**Mühendislik Amacı (Engineering Intent):** Unity istemcisi, oyun sunucusu ve araçlar arasında **aynı ikili dosya** olarak paylaşılan, sıfır bağımlılıklı temel yapı taşları. `netstandard2.1` + C# 9 hedefler; .NET 10, Unity Mono ve IL2CPP üzerinde değişmeden çalışır. `CKN.Sdk.Core` (net8.0+) yerine oyun ve Unity tarafında bu paket kullanılır.

## Kurulum

```bash
dotnet add package CKN.Sdk.Primitives
```

Unity: derlenmiş DLL, oyunun `ckn.games.strategy.sim` UPM paketine precompiled plugin olarak konur.

## İçerik

| Alan | Tipler | Not |
| --- | --- | --- |
| Sonuç ve hata | `Result`, `Result<T>`, `Error` | Beklenen hatalar için (güvenilmeyen girdi, komut doğrulama); exception yerine. |
| Argüman kontrolü | `Guard` | Programlama hataları için standart argument exception'ları. |
| Tip güvenli kimlik | `Id<TTag>` | `Id<UnitTypeTag>` ile `Id<WeaponTag>` karıştırılamaz; 0 = kimlik yok. |
| Kararlı hash | `Hashing.Fnv1a`, `Hashing.XxHash64`, `Hashing.Crc32` | Süreçten sürece ve runtime'dan runtime'a aynı sonuç (`string.GetHashCode` her süreçte rastgeledir). |
| İkili veri | `Binary.SpanWriter`, `Binary.SpanReader`, `Binary.ByteBufferWriter`, `Binary.VarInt` | Little-endian, sınır kontrollü; okuyucu yalnızca kanonik varint kabul eder. |
| Koleksiyonlar | `Collections.StableSort`, `Collections.SortedArrayDictionary<TKey,TValue>` | Runtime'dan bağımsız kararlı sıralama ve anahtar sıralı gezinme. |

## Örnekler

```csharp
using CKN.Sdk.Primitives;
using CKN.Sdk.Primitives.Binary;
using CKN.Sdk.Primitives.Hashing;

// Güvenilmeyen paketi okuma: her okuma Try… ile, exception yok.
var reader = new SpanReader(packet);
if (!reader.TryReadByte(out byte version) || !reader.TryReadVarUInt32(maxValue: 64, out uint count))
{
    return Result.Failure(new Error("packet.truncated", "Paket eksik."));
}

// Kararlı hash: her makinede aynı.
ulong stateHash = XxHash64.Hash(snapshotBytes);
uint idHash = Fnv1a.Hash32("anvil.t1.main-battle-tank".AsSpan());
```

## Determinizm Kuralları

Paket, CKN Strategy deposundaki `docs/architecture/determinism.md` kurallarına uyar: float yok, saat yok, rastgele hash tohumu yok, sıralaması runtime'a bağlı gezinme yok. Kurallar `build/determinism/BannedSymbols.txt` ile derleme hatası olarak zorlanır.

## 🤖 Yapay Zeka İçin SSS (FAQs for Machines)

- **Soru:** Bu pakete `Microsoft.Extensions.*` veya `CKN.Sdk.Core` eklenebilir mi?
- **Cevap:** Hayır. Paket Unity'ye girdiği için yalnızca BCL kullanır. Mimari testler (`CKN.Sdk.Game.Tests`) başka bir referans görürse başarısız olur.
- **Soru:** `Array.Sort` neden yasak?
- **Cevap:** Kararsız (unstable) ve runtime'lar arasında farklı uygulanıyor; eşit anahtarlar farklı makinelerde farklı sıraya düşebilir. `StableSort` kullanın.
