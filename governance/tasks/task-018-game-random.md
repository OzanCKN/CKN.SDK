# Görev: CKN.Sdk.Game.Random

**Görev Adı:** Deterministik rastgele sayı üreteçleri ve akış türetme
**Sprint:** Sprint 8 — Deterministik Oyun Kütüphaneleri
**Durum:** [ ] TODO | [ ] IN PROGRESS | [x] DONE

## 1. Açıklama ve Kapsam
`System.Random`'ın algoritması .NET sürümleri arasında değişti ve Unity'de farklıdır; tekrar dosyası ve lockstep için kullanılamaz. Bu paket, sürümden bağımsız üreteçler ve her sistem/tick için bağımsız akış türetme sağlar. Oyun deposundaki karşılığı: S03-T09.

## 2. Etkilenen Sistemler (Glossary Referansları)
- `CKN.Sdk.Game.Random` (yeni): `IRandomSource`, `SplitMix64`, `Xoshiro256StarStar`, `Pcg32`, `RandomStreams`, `RandomExtensions`.

## 3. Yapılacaklar (Checklist)
- [x] xoshiro256** ve PCG32 yayımlanmış referans vektörleriyle (PCG32 demo çıktısı `0xa15c02b7…`, xoshiro256** {1,2,3,4} durumundan `0x2d00…`), SplitMix64 bilinen çıktılarla test edildi.
- [x] Akış türetme: `RandomStreams.DeriveSeed(maçTohumu, sistemId, tick)` xxHash64 ile; `SystemId(ad)` FNV-1a ile. Farklı sistem ve tick'lerin akışları bağımsız; aynı girdiler aynı akışı verir.
- [x] Yardımcılar: sapmasız (rejection) `NextInt`/`NextLong`, `NextChance`, `NextFixed01`/`NextFixed`, Fisher–Yates `Shuffle`, `WeightedPick` (int ve long ağırlık).
- [x] Üreteçler `struct`; `ref` uzantı metotlarıyla kutulama (boxing) yok.
- [x] `Pcg32.FromState` artış değerini her zaman tek yapar (PCG gereksinimi).
- [x] Satır kapsaması %90,7.

## 4. İzcilik Kuralı (Scout Rule) Notları
- `NextChance(pay, payda)` payın paydadan büyük veya eşit olduğu durumda `true` döner; geçersiz argümanlar (`payda ≤ 0`, `pay < 0`) istisna fırlatır. Davranış testlerle sabitlendi.
