# Görev: Gömülü JWT Yedek Anahtarının Kaldırılması

**Görev Adı:** `AddCKNAuthentication` yapılandırma eksikse başlangıçta dursun
**Sprint:** Sprint 7 — Güvenlik P0 Düzeltmeleri ve Yayın Hattı
**Durum:** [ ] TODO | [ ] IN PROGRESS | [x] DONE

## 1. Açıklama ve Kapsam
`JwtSettings:SecretKey` yoksa kod herkesin bildiği gömülü bir anahtara, `Issuer`/`Audience` yoksa sabit varsayılanlara düşüyordu. Bu anahtarı bilen herkes geçerli token üretebilirdi.

## 2. Etkilenen Sistemler (Glossary Referansları)
- `CKN.Sdk.Infrastructure.Security.AuthenticationConfigurationExtensions`

## 3. Yapılacaklar (Checklist)
- [x] Gömülü anahtar ve sabit varsayılanlar kaldırıldı.
- [x] `LocalAuth` açıkken anahtar yoksa, 32 bayttan (256 bit) kısaysa ya da `Issuer`/`Audience` yoksa `InvalidOperationException` (fail fast).
- [x] Testler: anahtar yok, kısa anahtar, issuer yok, tam yapılandırma (`AuthenticationConfigurationTests`).
- [x] `CKN.Sdk.Security` README örneği gizli anahtarı `appsettings.json` yerine secret store / ortam değişkeninden okuyacak şekilde düzeltildi.

## 4. İzcilik Kuralı (Scout Rule) Notları
- Yinelenen ve kullanılmayan `using` satırları temizlendi, XML dokümantasyonu eklendi.
