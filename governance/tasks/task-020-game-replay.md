# Görev: CKN.Sdk.Game.Replay

**Görev Adı:** İmzalı tekrar (replay) konteyneri ve yönetilen ECDSA P-256 doğrulayıcı
**Sprint:** Sprint 8 — Deterministik Oyun Kütüphaneleri
**Durum:** [ ] TODO | [ ] IN PROGRESS | [x] DONE

## 1. Açıklama ve Kapsam
Tekrar dosyaları maç sonuçlarının kanıtıdır: sunucu maçı yeniden simüle eder, sonucu imzalar; istemci ve araçlar imzayı doğrular. Dosya güvenilmez girdidir (paylaşılır, değiştirilebilir). Bu paket sınırlı, akış tabanlı yazıcı/okuyucu ve platformdan bağımsız imza doğrulaması sağlar. Oyun deposundaki karşılığı: S03-T10 (replay kısmı).

## 2. Etkilenen Sistemler (Glossary Referansları)
- `CKN.Sdk.Game.Replay` (yeni): `ReplayFormat`, `ReplayHeader`, `ReplayFooter`, `ReplayRecord`, `ReplayRecordKind`, `ReplayLimits`, `ReplayError`, `ReplayWriter`, `ReplayReader`.
- `CKN.Sdk.Game.Replay.Cryptography`: `P256` (yönetilen doğrulayıcı), `ReplaySignature` (imzalama, doğrulama, açık anahtar dışa aktarma).

## 3. Yapılacaklar (Checklist)
- [x] Konteyner v1: önsöz, kayıt akışı, Deflate seçeneği, SHA-256 özeti, 64 baytlık imza kaydı ([game-libraries.md](../docs/architecture/game-libraries.md#replay-v1)).
- [x] Kesin sınırlar (dosya, açılmış veri, keyframe, oyun verisi, sonuç, tur sayısı) ve sıkıştırma bombası koruması (`BoundedReadStream`).
- [x] Kalıcı hata semantiği; kayıt sırası, ardışık tur ve paket içeriği doğrulaması (paket sınırları başlıktaki oyuncu sayısıyla yeniden kurulur).
- [x] Bulanık testler: kesilmiş, bit çevrilmiş ve rastgele dosyalar istisna fırlatmıyor; kesilmiş sıkıştırılmış dosyalar (son 16 bayt dışında) hata veriyor.
- [x] ECDSA P-256: RFC 6979 "sample" ve "test" vektörleri, platform `ECDsa` ile çapraz doğrulama, eğri dışı anahtar ve aralık dışı r/s reddi. net8.0 / net9.0 / net10.0'da test edildi.
- [x] Satır kapsaması %95,7.
- [ ] Unity üzerinde imza doğrulama testi: oyun deposundaki Unity test assembly'si ile (oyun deposu Sprint 04).

## 4. İzcilik Kuralı (Scout Rule) Notları
- Deflate akış sonu işaretini zorunlu tutmadığı için son birkaç baytı kesilmiş bir dosyanın hâlâ geçerli okunabileceği belgelendi; özet ve imza bu durumda yine bütünlüğü korur.
