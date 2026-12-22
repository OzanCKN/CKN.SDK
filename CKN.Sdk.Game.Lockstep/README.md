# CKN.Sdk.Game.Lockstep

Deterministik lockstep ağ oyunları için motor bağımsız yapı taşları. Hedef `netstandard2.1` / C# 9; Unity (Mono ve IL2CPP) ile .NET 8/9/10 sunucularında aynı ikili çalışır. Sunucu tarafı .NET 8+ paketlerine bağımlılığı yoktur.

İstemciler yalnızca **komut** gönderir, birim durumu asla gönderilmez; bu yüzden bant genişliği birim sayısından bağımsızdır. Relay tek sıralama otoritesidir: komutları turlara atar, turları kapatır ve kanonik tur paketlerini yayınlar. Paket akışı maçın kendisidir; tekrar (replay) dosyası da bu akıştır.

## 📦 İçerik

| Tür | Görev |
| --- | --- |
| `CommandEnvelope` | Tek komut: oyuncu slotu, sıra numarası, hedef tur, komut tipi, opak yük (payload). |
| `CommandBatch` | Bir oyuncunun bir tur için relay'e gönderdiği komutlar. Slot kablo üzerinde **yoktur**; relay onu kimliği doğrulanmış bağlantıdan alır. |
| `TurnBundle` | Bir turun kanonik sıralı (slot, sıra) komut kümesi ve duyurulan giriş gecikmesi. |
| `LockstepCodec` | Kanonik ikili kodlama/çözme. Her mesajın tek geçerli kodlaması vardır; minimal olmayan varint, sıra dışı komut ve sondaki fazla bayt reddedilir. |
| `LockstepLimits` | Boyut, hız, komut sayısı ve tur penceresi sınırları (varsayılanlar PERF-09: paket ≤ 1.200 bayt, oyuncu başına ~4 kbit/s ortalama). |
| `TurnCollector` | Relay tarafı sıralayıcı: hız sınırı (token bucket), tekrar saldırısı koruması (artan sıra numarası), tur penceresi, geç gelen komutların sonraki tura atanması, paket boyutu tavanı. |
| `TurnBuffer` | İstemci tarafı sabit bellekli paket penceresi; çakışan yinelenen paketleri yakalar. |
| `AdaptiveInputDelayPolicy` | RFC 6298 tamsayı tahmincileri ile 2–4 tur giriş gecikmesi; artış hemen, azalış histerezisle ve adım adım. |
| `StateHashBuilder` / `StateChecksum` | xxHash64 tabanlı artımlı durum hash'i; yalnızca açık genişlikli ekleme metotları. |
| `DesyncDetector` | Her K turda (varsayılan 10) istemci hash'lerini doğrulayıcı (validator) hash'i veya çoğunlukla karşılaştırır. |

## 🔐 Güvenlik Modeli

- Relay **sözdizimi, boyut, hız ve tur penceresini** denetler; **anlam** (sahiplik, maliyet, yerleşim) simülasyonda denetlenir ve geçersiz komutlar deterministik olarak yok sayılır.
- Çözme işlemi önce boyutu sınırlar, sonra ayrıştırır; sahte bir `count` değeri büyük bellek ayırtamaz.
- Hız bütçesi çözmeden **önce** düşülür: bozuk veri seli de kısıtlanır.
- `LockstepError` değerleri kararlıdır. `StaleTurn`, `TurnFull` ve `PlayerNotConnected` dışındaki her hata dürüst bir istemcinin üretmeyeceği veridir; `TurnCollector.GetViolationCount` ve `DesyncDetector.GetDesyncCount` oturum işaretleme için kullanılır.

## 🚀 Kullanım

### İstemci: komut gönderme

```csharp
using CKN.Sdk.Game.Lockstep;

var limits = LockstepLimits.Default;
var commands = new[]
{
    new CommandEnvelope(playerSlot: 2, sequence: 41, targetTurn: currentTurn + inputDelay, commandType: 7, payload: movePayload),
};
var batch = new CommandBatch(playerSlot: 2, targetTurn: currentTurn + inputDelay, commands);

if (LockstepCodec.Validate(batch, limits) == LockstepError.None)
{
    transport.Send(LockstepCodec.Encode(batch));
}
```

Komut olmasa bile her tur boş bir batch gönderin: relay, tüm bağlı oyuncular hazır olduğunda turu süre dolmadan kapatabilir.

### Relay: turları toplama ve kapatma

```csharp
var collector = new TurnCollector(playerCount: 4, limits);
var delay = new AdaptiveInputDelayPolicy(playerCount: 4);

// Ağdan gelen her batch için (slot, kimliği doğrulanmış bağlantıdan gelir):
SubmitResult result = collector.Submit(slot, receivedBytes);
if (!result.IsAccepted && collector.GetViolationCount(slot) > threshold)
{
    FlagSession(slot, result.Error);
}

// Her tur, tüm oyuncular hazırsa veya tur süresi dolduysa:
if (collector.IsOpenTurnReady || deadlinePassed)
{
    collector.InputDelay = delay.Evaluate();
    TurnBundle bundle = collector.CloseTurn();
    byte[] bytes = LockstepCodec.Encode(bundle);
    Broadcast(bytes);          // istemciler + doğrulayıcı
    replayWriter.Append(bytes); // paket akışı tekrar dosyasıdır
}
```

### İstemci: paketleri sırayla yürütme

```csharp
var buffer = new TurnBuffer(firstTurn: 0, capacity: limits.MaxTurnWindow);

LockstepError error = LockstepCodec.TryDecode(received, limits, out TurnBundle? bundle);
if (error == LockstepError.None)
{
    error = buffer.TryAdd(bundle!);   // DuplicateConflict => hatalı veya kurcalanmış relay
}

while (buffer.TryTake(out TurnBundle? next))
{
    simulation.Execute(next);
    inputDelay = next.InputDelay;
}
```

### Durum hash'i ve desync tespiti

```csharp
var hash = new StateHashBuilder();
hash.AddTag(0x554E4954 /* "UNIT" */).AddInt32(unitCount);
foreach (var unit in unitsInHandleOrder)
{
    hash.AddInt32(unit.Handle).AddVector(unit.Position).AddFixed(unit.Health);
}

StateChecksum checksum = hash.ToChecksum(turn);

// Relay:
var detector = new DesyncDetector(playerCount: 4, ChecksumMode.Authoritative, checksumInterval: 10);
detector.ReportClient(slot, checksum.Turn, checksum.Hash);
detector.ReportAuthoritative(turn, validatorHash);
while (detector.TryDequeue(out DesyncEvent desync))
{
    StartDesyncProcedure(desync.PlayerSlot, desync.Turn);
}
```

## 📐 Kablo Biçimi (sürüm 1)

```text
Batch : u8 sürüm | varuint hedefTur | varuint adet | adet × ( varuint sıra | u16 komutTipi | varuint uzunluk | yük )
Paket : u8 sürüm | varuint tur | u8 girişGecikmesi | varuint adet | adet × ( u8 slot | varuint sıra | u16 komutTipi | varuint uzunluk | yük )
```

Sabit genişlikli tamsayılar little-endian, `varuint` işaretsiz LEB128'dir. Biçim değişikliği yeni bir sürüm numarası ister; eski sürümler `UnsupportedVersion` ile reddedilir.

## ❓ SSS

**Geç gelen komut ne olur?** Hedef turu kapanmışsa açık tura atanır (`SubmitResult.Reassigned = true`). Bir oyuncunun komutları hiçbir zaman sıra numarası sırasının dışında yürütülmez.

**Bir oyuncu bağlantıyı koparırsa?** `SetConnected(slot, false)` ile işaretleyin; relay artık onu beklemez, turları boş komut kümesiyle kapatır.

**Neden saat yok?** Kütüphane deterministik kod kurallarına uyar (saat, iş parçacığı, `float` yasak). Tur süresini barındıran uygulama ölçer ve `CloseTurn` çağrısını o yapar.
