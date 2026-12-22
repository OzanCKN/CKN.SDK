# CKN.Sdk.Game.Math

Deterministik oyun simülasyonları için sabit noktalı (fixed-point) matematik. Hedef `netstandard2.1` / C# 9, sıfır bağımlılık. Aynı girdi her platformda (Windows, Linux, macOS, Unity Mono, Unity IL2CPP, ARM, x64) **bit düzeyinde aynı** sonucu verir; lockstep ağ oyunu, sunucu yeniden simülasyonu ve tekrar dosyaları buna dayanır.

`float`/`double` kullanılmaz: IEEE kayan nokta işlemleri derleyici, JIT ve işlemciye göre farklı yuvarlanabilir. Bu kütüphane yalnızca 64 bit tamsayı ve 128 bit ara çarpım kullanır.

## 📦 İçerik

| Tür | Açıklama |
| --- | --- |
| `Fixed64` | Q48.16 sabit noktalı sayı (16 kesir biti, ±1,4·10¹⁴ tamsayı aralığı, 1/65536 çözünürlük). Çarpma ve bölme 128 bit ara değerle, sıfırdan uzağa yuvarlanarak yapılır. |
| `FixedAngle` | 16 bit ikili açı (tur başına 65.536 birim); taşma doğal olarak sarılır. |
| `FixedMath` | Karekök (tohum tablosu + iki Newton adımı, her girdi için kesin), sinüs/kosinüs (16.385 girişlik çeyrek tablo, tamsayı Taylor serisiyle üretilir), CORDIC tabanlı `Atan2`. |
| `FixedVector2` / `FixedVector3` | Vektör işlemleri; uzunluk ve mesafe karşılaştırmaları 128 bit hassasiyetle taşmasız yapılır. |
| `FixedRect` | Eksen hizalı dikdörtgen: içerme, kesişim, kenetleme. |
| `FixedGeometry` | Doğru parçası ve çoklu çizgi (polyline) işlemleri: en yakın nokta, kesişim, çizgi boyunca konum (cephe hatları için). |
| `FixedConvert` | Yalnızca sunum ve araçlar için `float`/`double` dönüşümü; simülasyon kodunda kullanılmaz. |

## 🚀 Kullanım

```csharp
using CKN.Sdk.Game.Math;

Fixed64 speed = Fixed64.FromFraction(35, 10);            // 3,5 (tam, yuvarlamasız)
FixedVector2 position = new FixedVector2(10, 20);
FixedVector2 target = new FixedVector2(Fixed64.Parse("42.25"), 7);

FixedVector2 next = FixedVector2.MoveTowards(position, target, speed);
FixedAngle heading = (target - position).ToAngle();
bool inRange = FixedVector2.IsWithinDistance(position, target, 50);   // 128 bit, taşmasız

Fixed64 s = FixedMath.Sin(heading);
float forRendering = FixedConvert.ToSingle(next.X);     // yalnızca sunum katmanında
```

## 📐 Neden Q48.16?

- RTS haritaları ve birim hızları için ±1,4·10¹⁴ aralık ve 1/65536 çözünürlük fazlasıyla yeterlidir; harita koordinatlarının karesi bile 64 bit sınırına yaklaşmaz.
- Q32.32'ye göre çarpımların büyük kısmı 64 bit hızlı yoldan çıkar (iki işlenen de 32 bite sığıyorsa). Ölçüm (Ryzen 7 5800X, .NET 10): çarpma 4,46 ns (Q32.32, donanım `Int128` ile bile 6,45 ns), `FixedVector2.Length` 18 ns, `MoveTowards` 21 ns. Tüm tablolar: [game-libraries.md](../governance/docs/architecture/game-libraries.md#performans-ölçümleri); ölçümü yeniden çalıştırmak için `dotnet run -c Release --project CKN.Sdk.Game.Benchmarks`.
- Taşma davranışı belgelenmiştir: `+`, `-`, `*` iki tümleyen sarmasıyla taşar; taşmanın önemli olduğu yerde `TryAdd`/`TryMultiply` kullanılır.

## 🔒 Determinizm Kuralları

Projeye eklenen `BannedSymbols.txt` (yasaklı API çözümleyicisi) simülasyon kütüphanelerinde `float`, `double`, `decimal`, `System.Math`, `System.Random`, saat, iş parçacığı, `GetHashCode` ve kararsız sıralama kullanımını **derleme hatası** yapar. İstisna yalnızca `FixedConvert`'tir ve gerekçesiyle işaretlenmiştir.

## ❓ SSS

**`Sin`/`Cos` doğruluğu nedir?** Tablo Q16 çözünürlükte üretilir; hata en fazla 1 LSB (1/65536) civarındadır. Testler `System.Math` ile karşılaştırır (yalnızca test projesinde).

**Neden `ToString` kendi yazdığımız?** Kültürden bağımsız ve kesin (exact) olmalı; `Parse(x.ToString())` her zaman aynı değeri verir.
