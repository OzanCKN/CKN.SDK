# CKN.Sdk.Game.BuildCodes

Oyuncuların bir donanımı (loadout; örneğin şasi + yuva başına parça) kısa bir metinle paylaşmasını sağlayan genel kodlayıcı. Hedef `netstandard2.1` / C# 9; Unity ve .NET 8/9/10'da aynı ikili çalışır.

```text
BC1-<yük>-<kontrol>      örnek: BC1-043JM0RH48SG-V7QW
```

| Parça | İçerik |
| --- | --- |
| `BC1` | Biçim işareti + sürüm. Ürün adı içermez; adlandırma kararından etkilenmez. |
| `yük` | Oyunun tanımladığı ikili kaydın Crockford Base32 kodlaması. |
| `kontrol` | İşaret + yük üzerinden CRC-32'nin düşük 20 biti (4 sembol). Yazım hatası yakalar; **güvenlik özelliği değildir**. |

## 🔐 Güvenlik

- Kod **güvenilmeyen girdidir**. Çözücü önce işi sınırlar (en fazla `MaxLength × 4` karakter incelenir), sonra işaret, sürüm, yapı, alfabe, uzunluk ve dolgu bitlerini denetler.
- Çözme bellek ayırmaz; çağıranın verdiği arabelleğe yazar. `MaxPayloadBytes` bayt her zaman yeterlidir.
- Çözülen yük her zaman oyun kurallarına karşı yeniden doğrulanmalıdır (fraksiyon, şasi, yuva uyumu, maliyet). Dereceli maçta relay ve simülasyon maç başında her donanımı tekrar doğrular.
- Serbest metin (isim) koda girmez; moderasyon ve enjeksiyon riski yoktur.

## 🚀 Kullanım

```csharp
using CKN.Sdk.Game.BuildCodes;

var codec = BuildCodeCodec.Default;              // BC1, en fazla 96 karakter
string code = codec.Encode(payloadBytes);

Span<byte> buffer = stackalloc byte[codec.MaxPayloadBytes];
BuildCodeError error = codec.TryDecode(input, buffer, out int length);
if (error != BuildCodeError.None)
{
    ShowLocalizedReason(error);                  // ChecksumMismatch, UnsupportedVersion ...
}
```

`TryNormalize` girdiyi kanonik biçime çevirir (büyük harf, `O→0`, `I/L→1` takma adları çözülmüş, baştaki/sondaki boşluk atılmış).

## 🧩 Örnek oyun adaptörü

Genel kodlayıcı yükü yorumlamaz; kayıt şemasını oyun tanımlar. Aşağıdaki adaptör bir strateji oyununun "varyant sekmesini" kodlar: kural dönemi (epoch), fraksiyon, şasi, yuva sayısı ve yuva başına parça kimliği.

```csharp
using CKN.Sdk.Game.BuildCodes;
using CKN.Sdk.Primitives.Binary;

public sealed class VariantTab
{
    public uint RulesEpoch;
    public uint FactionId;
    public uint ChassisId;
    public uint[] PartIds = System.Array.Empty<uint>();
}

public static class VariantTabCodes
{
    private const int MaxSlots = 12;
    private const uint MaxId = 65535;

    public static string Encode(VariantTab tab)
    {
        var writer = new ByteBufferWriter(64);
        writer.WriteVarUInt64(tab.RulesEpoch);
        writer.WriteVarUInt64(tab.FactionId);
        writer.WriteVarUInt64(tab.ChassisId);
        writer.WriteByte((byte)tab.PartIds.Length);
        foreach (uint part in tab.PartIds)
        {
            writer.WriteVarUInt64(part);
        }

        return BuildCodeCodec.Default.Encode(writer.WrittenSpan);
    }

    public static bool TryDecode(string text, out VariantTab? tab, out BuildCodeError error)
    {
        tab = null;
        Span<byte> buffer = stackalloc byte[BuildCodeCodec.Default.MaxPayloadBytes];
        error = BuildCodeCodec.Default.TryDecode(text, buffer, out int length);
        if (error != BuildCodeError.None)
        {
            return false;
        }

        var reader = new SpanReader(buffer.Slice(0, length));
        if (!reader.TryReadVarUInt32(uint.MaxValue, out uint epoch) ||
            !reader.TryReadVarUInt32(MaxId, out uint faction) ||
            !reader.TryReadVarUInt32(MaxId, out uint chassis) ||
            !reader.TryReadByte(out byte slots) || slots > MaxSlots)
        {
            return false;                                   // şema hatası: kod bozuk veya başka bir oyuna ait
        }

        var parts = new uint[slots];
        for (int i = 0; i < slots; i++)
        {
            if (!reader.TryReadVarUInt32(MaxId, out parts[i]))
            {
                return false;
            }
        }

        if (!reader.IsAtEnd)
        {
            return false;                                   // fazladan bayt: kanonik değil
        }

        tab = new VariantTab { RulesEpoch = epoch, FactionId = faction, ChassisId = chassis, PartIds = parts };
        return true;                                        // sıradaki adım: kural blob'una karşı doğrulama
    }
}
```

## ❓ SSS

**Neden Crockford Base32?** Karıştırılan harfler (I, L, O, U) yoktur; kod sesli okunabilir ve elle yazılabilir. Küçük harf ve takma adlar kabul edilir, çıktı her zaman kanoniktir.

**Kontrol neden yalnızca 20 bit?** Amaç yazım hatası yakalamaktır (rastgele hatada kaçma olasılığı ~1/1.000.000). Kurcalamaya karşı koruma kural doğrulamasından gelir, kontrol toplamından değil.

**Sürüm değişirse?** Yeni biçim yeni bir sürüm numarası (`BC2`) alır; eski çözücü `UnsupportedVersion` döner ve arayüz net bir neden gösterir.
