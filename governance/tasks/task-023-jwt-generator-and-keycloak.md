# Görev: Kalan JWT Yedek Anahtarı, Keycloak HTTPS ve Varsayılan Yetki Politikası

**Görev Adı:** Yerel JWT üretiminde gömülü anahtarı kaldırma ve kimlik doğrulama kaydını güvenli hale getirme
**Sprint:** Sprint 7 — Güvenlik P0 Düzeltmeleri ve Yayın Hattı
**Durum:** [ ] TODO | [ ] IN PROGRESS | [x] DONE

## 1. Açıklama ve Kapsam
Task 015 yedek anahtarı yalnızca token **doğrulayan** koddan kaldırmıştı. Token **üreten** `JwtTokenGenerator` aynı anahtarı hâlâ içeriyordu. Aynı kayıt kodunda iki sorun daha vardı: Keycloak meta verisi varsayılan olarak HTTP üzerinden kabul ediliyordu ve varsayılan yetki politikası kayıtlı olmayan şemaları da istiyordu.

## 2. Etkilenen Sistemler (Glossary Referansları)
- `CKN.Sdk.Infrastructure.Security`: `LocalJwtSettings` (yeni, internal), `JwtTokenGenerator`, `AuthenticationConfigurationExtensions`

## 3. Yapılacaklar (Checklist)
- [x] Üretim ve doğrulama anahtarı tek yerden okur (`LocalJwtSettings`): anahtar yoksa, 32 bayttan kısaysa ya da `Issuer`/`Audience` yoksa `InvalidOperationException`.
- [x] Eski yedek anahtar yapılandırmaya elle yazılsa da reddedilir. Kodda yalnızca SHA-256 özeti durur.
- [x] `Keycloak:RequireHttpsMetadata` varsayılanı `true`; `http` adresi, ayar açıkça `false` değilse uygulamayı başlangıçta durdurur.
- [x] Varsayılan politika yalnızca kayıtlı şemaları içerir. Önceden tek şema açıkken her `[Authorize]` isteği "No authentication handler is registered for the scheme" hatasıyla düşüyordu.
- [x] Testler: eski anahtarla sahte token reddi, üretilen token'ın kabulü, eksik ayarlar, Keycloak varsayılanı (`AuthenticationConfigurationTests`).

## 4. İzcilik Kuralı (Scout Rule) Notları
- `JwtTokenGenerator` XML dokümantasyonu eklendi.
- Kapsam dışı bırakılanlar: `AddCKNAuthentication` içindeki `BuildServiceProvider()` ve `.GetAwaiter().GetResult()` (P1).
