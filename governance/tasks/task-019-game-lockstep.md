# Görev: CKN.Sdk.Game.Lockstep

**Görev Adı:** Lockstep komut ve tur protokolü, relay toplayıcısı, desync tespiti
**Sprint:** Sprint 8 — Deterministik Oyun Kütüphaneleri
**Durum:** [ ] TODO | [ ] IN PROGRESS | [x] DONE

## 1. Açıklama ve Kapsam
Oyun deposundaki ağ mimarisi: relay sunucusu komutları sıralayan ve doğrulayan taraftır; 100 ms'lik turlar, 2–4 tur uyarlanır giriş gecikmesi, oyuncu başına ≈ 4 kbit/s bütçe (PERF-09) ve her K=10 turda durum kontrolü. Bu paket protokolün sürümlü tel biçimini, istemci tarafı tur tamponunu, relay tarafı tur toplayıcısını ve desync dedektörünü sağlar. Oyun deposundaki karşılığı: S03-T10 (lockstep kısmı).

## 2. Etkilenen Sistemler (Glossary Referansları)
- `CKN.Sdk.Game.Lockstep` (yeni): `LockstepLimits`, `LockstepError`, `CommandEnvelope`, `CommandBatch`, `TurnBundle`, `LockstepCodec`, `TurnBuffer`, `SubmitResult`, `TurnCollector`, `IInputDelayPolicy`, `AdaptiveInputDelayPolicy`, `StateChecksum`, `StateHashBuilder`, `ChecksumMode`, `DesyncEvent`, `DesyncDetector`.

## 3. Yapılacaklar (Checklist)
- [x] Tel biçimi v1 (grup ve paket), kanonik sıra, sınırlar ve kesin doğrulama ([game-libraries.md](../docs/architecture/game-libraries.md#lockstep-v1)).
- [x] Relay korumaları: çözümlemeden önce token bucket hız sınırı; oyuncu başına kesin artan sıra numarası (tekrar koruması); tur penceresi; atanan tur geri gitmez; geç gelen grup açık tura taşınır; dolu turda bir sonraki uygun tura erteleme, yer yoksa `TurnFull`; ihlal sayacı.
- [x] Uyarlanır giriş gecikmesi: RFC 6298 tamsayı SRTT/RTTVAR tahmini, [2, 4] tur aralığı, artış hemen, azalma 30 değerlendirmede bir adım.
- [x] Durum hash'i (xxHash64) ve desync dedektörü (yetkili ve çoğunluk modu, sınırlı olay kuyruğu, tahliyede zorunlu çözüm).
- [x] Testler: codec gidiş-dönüş ve bulanık girdi, sıralama/hız sınırı/pencere, giriş gecikmesi, desync senaryoları; altın hash `0xB8DD6349EF239E42` üç çalışma zamanında aynı.
- [x] Satır kapsaması %98,8, dal %92,0.
- [ ] Oyun deposundaki ağ prototipinin bu kütüphaneye taşınması: oyun deposu Sprint 04 işidir.

## 4. İzcilik Kuralı (Scout Rule) Notları
- Test sınırları, hız sınırı patlama kovasının grup boyutundan küçük olamayacağı kuralına uyacak şekilde düzeltildi (kurucu bunu doğrular).
