# Görev: CKN.Sdk.Game.Math

**Görev Adı:** Q48.16 sabit nokta matematiği, vektörler, açılar ve ölçümler
**Sprint:** Sprint 8 — Deterministik Oyun Kütüphaneleri
**Durum:** [ ] TODO | [ ] IN PROGRESS | [x] DONE

## 1. Açıklama ve Kapsam
Simülasyon kayan nokta kullanamaz (platformlar arası farklı sonuç). Bu paket, yalnızca tamsayı işlemleriyle çalışan sabit nokta skaler, vektör, açı, karekök, trigonometri ve geometri yardımcılarını sağlar. Oyun deposundaki karşılığı: S03-T08.

## 2. Etkilenen Sistemler (Glossary Referansları)
- `CKN.Sdk.Game.Math` (yeni): `Fixed64`, `FixedAngle`, `FixedVector2`, `FixedVector3`, `FixedRect`, `FixedMath`, `FixedGeometry`, `FixedConvert`.
- İç yardımcılar: `WideMath` (128 bit çarpma/bölme/karekök), `SqrtSeeds` (karekök tohum tablosu), `TrigTables`.
- `CKN.Sdk.Game.Benchmarks` (yeni, paketlenmez): Q48.16 / Q32.32 karşılaştırması ve sıcak yol ölçümleri.

## 3. Yapılacaklar (Checklist)
- [x] Skaler, vektör, açı; karekök, sinüs/kosinüs (tablo), atan2 (CORDIC) yalnızca tamsayı ile.
- [x] Taşma davranışı belgelendi ve test edildi: `+ - *` sarar; `TryAdd`/`TryMultiply` bildirir; `MultiplyDivide` 128 bit ara değerle tek yuvarlama yapar; sıfıra bölme `DivideByZeroException`; negatif karekök 0.
- [x] Tüm aritmetik `BigInteger` oracle'larıyla karşılaştırıldı (`Fixed64Tests`, `TrigAndVectorTests`, `WideMathTests`).
- [x] Benchmark kaydedildi ([game-libraries.md](../docs/architecture/game-libraries.md#performans-ölçümleri)). Ölçüm sonucunda karekök tablo + Newton'a (≈ 12×) ve 128/64 bölme Knuth D'ye (≈ 11×) geçirildi; `FixedVector3.Length` için 64 bit hızlı yol eklendi.
- [x] Yasaklı API analizörü temiz (RS0030 yok).
- [x] Altın hash `0x79DB244FEDD7B434` net8.0 / net9.0 / net10.0'da aynı; algoritma değişiklikleri hash'i değiştirmedi (bit bit aynı sonuç).
- [x] Satır kapsaması %97,5.
- [ ] Unity Mono ve IL2CPP üzerinde altın hash: oyun deposundaki Unity test assembly'si ile doğrulanacak (oyun deposu Sprint 04).

## 4. İzcilik Kuralı (Scout Rule) Notları
- `FixedGeometry.ClosestPointOnSegment` ve `FixedVector2.MoveTowards` iki kez yuvarlıyordu (ör. 4 yerine 3,9999); tek yuvarlamalı `MultiplyDivide` ile düzeltildi.
- Dalsız `LeadingZeroCount` denendi, %50 daha yavaş ölçüldü; alınmadı (gerekçe kod yorumunda).
