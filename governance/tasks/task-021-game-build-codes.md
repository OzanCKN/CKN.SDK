# Görev: CKN.Sdk.Game.BuildCodes

**Görev Adı:** Paylaşılabilir yapı kodları (BC1) için Crockford Base32 codec'i
**Sprint:** Sprint 8 — Deterministik Oyun Kütüphaneleri
**Durum:** [ ] TODO | [ ] IN PROGRESS | [x] DONE

## 1. Açıklama ve Kapsam
Oyuncular birlik/varyant yapılandırmalarını kısa metin kodlarıyla paylaşır. Kodlar sohbetten, forumdan ve panodan gelir; güvenilmez girdidir. Bu paket, insan dostu (karışan harfleri düzelten) ve kesin doğrulamalı bir codec sağlar. Oyun deposundaki karşılığı: S03-T11.

## 2. Etkilenen Sistemler (Glossary Referansları)
- `CKN.Sdk.Game.BuildCodes` (yeni): `CrockfordBase32`, `BuildCodeOptions`, `BuildCodeCodec`, `BuildCodeError`.

## 3. Yapılacaklar (Checklist)
- [x] Biçim `BC1-<yük>-<kontrol>`; kontrol `CRC-32("BC1" ‖ yük)` düşük 20 biti ([game-libraries.md](../docs/architecture/game-libraries.md#paylaşım-kodu-bc1)).
- [x] Kesin ayrıştırıcı: en fazla 96 karakter, geçersiz karakter/uzunluk/dolgu reddi, U reddi, O→0 ve I/L→1 düzeltmesi, baştaki/sondaki ASCII boşluk kırpma.
- [x] Bellek ayırmadan çözümleme (`TryDecode` hedef span'e yazar); iş miktarı `MaxLength × 4` ile sınırlı.
- [x] Bulanık ve özellik testleri: rastgele yükler gidiş-dönüş; 20.000'den fazla tek sembol hatası ve komşu sembol yer değiştirmesinin tamamı yakalanıyor.
- [x] README'de oyun şeması için örnek bağdaştırıcı (`VariantTab`) ve doğrulanmış örnek kod `BC1-043JM0RH48SG-V7QW`.
- [x] Satır kapsaması %98,9, dal %96,0.

## 4. İzcilik Kuralı (Scout Rule) Notları
- `PayloadTooLarge` hatası `TryDecode` yolunda `TooLong` kontrolünden sonra erişilemez; savunma amaçlı korundu ve kodda belirtildi.
