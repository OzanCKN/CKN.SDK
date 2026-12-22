# CKN.Sdk.Game.Replay

Deterministik lockstep oyunları için akış tabanlı tekrar (replay) kapsayıcısı. Hedef `netstandard2.1` / C# 9; Unity (Mono ve IL2CPP) ve .NET 8/9/10 üzerinde aynı ikili çalışır.

Bir tekrar dosyası maçı yeniden simüle etmek için gereken her şeyi içerir: başlık, her turun kanonik komut paketi, durum kontrol noktaları, isteğe bağlı anahtar kareler (keyframe) ve altbilgi. Resmî (dereceli) tekrarlar doğrulayıcı sunucu tarafından **ECDSA P-256** ile imzalanır; imza her istemcide çalışan taşınabilir bir doğrulayıcıyla kontrol edilir.

## 📦 İçerik

| Tür | Görev |
| --- | --- |
| `ReplayWriter` | Maç sürerken herhangi bir `Stream`'e yazar; sıralama kurallarını yazarken de uygular. |
| `ReplayReader` | Güvenilmeyen dosyalar için katı akış okuyucu; hata fırlatmaz, `ReplayError` döner. |
| `ReplayHeader` / `ReplayFooter` | Oyun kimliği, sürüm, simülasyon ve kural hash'leri, tohum (seed), tur süresi, oyuncu sayısı, oyuna özel veri / bitiş nedeni ve sonuç. |
| `ReplayLimits` | Dosya, açılmış akış, keyframe, oyun verisi, sonuç ve tur sayısı sınırları. |
| `ReplayFormat` | Kapsayıcı sabitleri ve biçim tanımı. |
| `Cryptography.P256` | Yalnızca `BigInteger` kullanan taşınabilir ECDSA P-256 doğrulayıcı. |
| `Cryptography.ReplaySignature` | Sunucuda platform `ECDsa` ile imzalama (imza sonrası öz-doğrulama dahil) ve doğrulama. |

## 📐 Biçim (kapsayıcı sürüm 1)

```text
dosya  = "CKNR" | u16 sürüm (1) | u8 sıkıştırma (0 yok, 1 Deflate) | gövde
gövde  = kayıt*                     (sıkıştırma = 1 ise tek bir ham Deflate akışı)
kayıt  = u8 tip | varuint uzunluk | yük
sıra   = Başlık, { Paket | KontrolNoktası | AnahtarKare }, Altbilgi, [ İmza ]
özet   = SHA-256( "CKNR-DIGEST-1" | Başlık'tan Altbilgi'ye kadar her kayıt baytı )
```

Özet sıkıştırılmamış kayıtlar üzerinden hesaplanır; bu yüzden dosyayı hangi Deflate uygulamasının yazdığından bağımsızdır. İmza kaydı özeti imzalar ve kendisi özete dahil değildir.

## 🔐 Güvenlik

- Okuyucu her boyutu bellek ayırmadan **önce** sınırlar; sıkıştırılmış dosya ve açılmış akış ayrı ayrı sınırlanır (sıkıştırma bombası koruması).
- Paketler `CKN.Sdk.Game.Lockstep` kanonik kodlamasıyla doğrulanır; slotlar başlıktaki oyuncu sayısıyla sınırlıdır, turlar ardışık olmalıdır.
- Bilinmeyen kayıt tipi, sıra dışı kayıt, kayıt sonunda fazla bayt ve eksik altbilgi reddedilir.
- İmza anahtarı yalnızca sunucuda, gizli anahtar deposunda (secret store) tutulur; depoya asla girmez. İstemciler yalnızca açık anahtarı (65 bayt, SEC1 sıkıştırılmamış) bilir.
- `ReplaySignature.Sign`, ürettiği imzayı taşınabilir doğrulayıcıyla kontrol eder; yanlış eğri veya hatalı sağlayıcı sessizce geçersiz tekrar üretemez.

## 🚀 Kullanım

### Kaydetme (relay veya doğrulayıcı)

```csharp
using CKN.Sdk.Game.Replay;
using CKN.Sdk.Game.Replay.Cryptography;

var header = new ReplayHeader("ckn-strategy", buildId, simulationHash, rulesHash, seed,
    turnMilliseconds: 100, playerCount: 2, createdUnixMilliseconds: nowUnixMs, gameData: mapAndPlayers);

using var file = File.Create(path);
using var writer = new ReplayWriter(file, header);

writer.AppendBundle(bundle);                       // her kapanan tur
writer.AppendCheckpoint(checksum);                 // her K turda
writer.AppendKeyframe(turn, snapshotBytes);        // isteğe bağlı, arama için

byte[] digest = writer.Complete(new ReplayFooter(writer.NextTurn, endReason: 1, resultBytes));
writer.AppendSignature(ReplaySignature.Sign(digest, validatorKey)); // yalnızca resmî tekrarlar
```

### Okuma ve doğrulama (istemci, araçlar)

```csharp
ReplayError error = ReplayReader.TryOpen(File.OpenRead(path), out ReplayReader? reader);
if (error != ReplayError.None) { /* reddet */ }

using (reader)
{
    if (!reader!.Header.SimulationHash.SequenceEqual(localSimulationHash)) { /* bu sürümde oynatılamaz */ }

    while ((error = reader.TryReadNext(out ReplayRecord? record)) == ReplayError.None && record!.Kind != ReplayRecordKind.End)
    {
        if (record.Kind == ReplayRecordKind.Bundle) simulation.Execute(record.Bundle!);
    }

    bool official = error == ReplayError.None && reader.VerifySignature(validatorPublicKey);
}
```

## ❓ SSS

**Neden kendi P-256 doğrulayıcımız var?** `ECDsa` her Unity betik arka ucunda bulunmuyor; tekrar imzası ise her istemcide doğrulanabilmeli. Doğrulama yalnızca açık veri işlediği için sabit zamanlı olması gerekmez. Testler, .NET `ECDsa` ile üretilen imzalar ve RFC 6979 vektörleriyle çapraz doğrulama yapar.

**Yarıda kalan (çöken) kayıt okunur mu?** Hayır; altbilgisi olmayan dosya `Truncated` döner. Oyun, kayıt sırasında çökme kurtarması gerekiyorsa paketleri ayrıca saklamalıdır.

**Neden zaman damgası simülasyonda kullanılmıyor?** Başlıktaki zaman yalnızca bilgi amaçlıdır; deterministik kurallar gereği simülasyon saat okumaz.
