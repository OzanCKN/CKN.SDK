# Sprint 7: Güvenlik P0 Düzeltmeleri ve Yayın Hattı

> **AI AGENT İÇİN ZORUNLU BİLDİRİM:** Bu sprint planını incelerken **KESİNLİKLE `.agents/rules.md`** dosyasındaki kuralları gözetmek zorundasın. Mimari değişiklikler `decision-log.md`'ye, yeni modüller `system-glossary.md`'ye kaydedilmeli.

## 🎯 Sprint Hedefi

CKN Strategy oyun projesinin SDK denetimi (oyun deposu: `docs/sdk/known-p0-issues.md`, Sprint 03 görevleri S03-T01…T06) yedi P0 sorun raporladı. Bu sprint, SDK yeni oyun kütüphanelerine temel olmadan önce bu sorunları kapatır:

1. `ckn.snk` imza anahtarı public depoda ve git geçmişinde.
2. MinVer `v` önekli etiketleri tanımıyor; NuGet.org'a `0.0.0-alpha.0.N` sürümleri çıktı.
3. Yerel JWT kimlik doğrulaması yapılandırma eksikse gömülü bir yedek anahtara düşüyor.
4. NuGet güvenlik denetimi kapalı; yüksek önem dereceli uyarılar `NoWarn` ile gizlenmiş.
5. `MapCknWebhook` uç noktası imza doğrulaması yapmadan olay yayınlıyor.
6. `GlobalExceptionHandler` beklenmeyen exception mesajlarını istemciye gönderiyor.
7. `Directory.Packages.props` içinde yinelenen `PackageVersion` girdileri var (NU1506 bastırılmış).

## 📊 Kapsam ve İsterler

- İmzalama yalnızca release iş akışında, secret'tan gelen anahtarla; yerel derlemeler anahtarsız çalışır.
- Sürümler `v` önekli etiketlerden; etiketsiz derlemeler `1.0.0-alpha.0.<yükseklik>`.
- NuGetAudit doğrudan + dolaylı paketler için açık; yüksek/kritik uyarılar derlemeyi kırar.
- Ücretli lisansa geçmiş paketler son açık kaynak sürümlerine sabitlenir (sahip kuralı: yalnızca ticari kullanıma izin veren ücretsiz OSS).
- Webhook'lar HMAC-SHA256 imzası, zaman damgası toleransı ve tekrar (replay) koruması olmadan kabul edilmez.
- Exception detayı yalnızca Development ortamında istemciye gider; diğer ortamlarda genel mesaj + `traceId`.
- Eksik JWT/webhook gizli anahtarı uygulamayı başlangıçta durdurur (fail fast).

## 🛠 Teknik Mimari Kararlar

- Kararlar `decision-log.md` içinde 2026-12-22 tarihli girdilerdedir.
- Yeni belgeler: [strong-naming.md](../docs/architecture/strong-naming.md), [dependency-audit.md](../docs/architecture/dependency-audit.md); güncellenen: [nuget-publishing.md](../docs/architecture/nuget-publishing.md).
- Kırıcı değişiklikler (preview sürümünde kabul edilebilir) kök dizindeki `CHANGELOG.md` dosyasında listelenir.

## 📝 Task Listesi

- [x] **Task 010:** İmza anahtarı rotasyonu (`tasks/task-010-strong-name-key-rotation.md`)
- [x] **Task 011:** MinVer etiket öneki ve yayın süreci (`tasks/task-011-minver-tag-prefix.md`)
- [x] **Task 012:** NuGetAudit ve paket temizliği (`tasks/task-012-nuget-audit-and-package-cleanup.md`)
- [x] **Task 013:** Webhook kimlik doğrulaması (`tasks/task-013-webhook-authentication.md`)
- [x] **Task 014:** Exception detay sızıntısı (`tasks/task-014-exception-detail-leak.md`)
- [x] **Task 015:** JWT yedek anahtarı (`tasks/task-015-jwt-fallback-key.md`)
- [x] **Task 023:** Kalan JWT yedek anahtarı, Keycloak HTTPS, varsayılan yetki politikası (`tasks/task-023-jwt-generator-and-keycloak.md`)
- [x] **Task 024:** SourceGenerators paketi (`tasks/task-024-source-generator-package.md`)
- [x] **Task 025:** Service Bus yayınlama (`tasks/task-025-service-bus-publishing.md`)
- [x] **Task 026:** Yayın öncesi paket denetimi (`tasks/task-026-package-verification.md`)
- [x] **Task 027:** Kurulamayan paketler ve bağımlılık uyumu (`tasks/task-027-dependency-alignment.md`)

> 016–022 numaraları Sprint 8 dalında (`feat/sprint-8-game-libraries`) kullanıldığı için atlandı.

## 👤 Sahip Adımları (agent yapamaz)

1. Yeni imza anahtarı üret (`build/New-StrongNameKey.ps1`) ve `CKN_SNK_BASE64` repository secret'ına koy.
2. Git geçmişini yeniden yazıp yazmama kararını ver (geri alınamaz işlem; öneri: yazma, anahtarı ele geçirilmiş say). Bkz. [strong-naming.md](../docs/architecture/strong-naming.md#geçmişi-yeniden-yazma-kararı).
3. Bir sonraki sürüm etiketini (en az `v1.0.0-preview.5`) ve NuGet.org'daki `0.0.0-alpha.0.N` sürümlerinin listeden kaldırılmasını onayla.

## ⚠️ Riskler ve Darboğazlar

- Anahtar değişince assembly public key token'ı değişir; strong-name referansı tutan tüketiciler yeniden derlemelidir.
- Geçişli sabitleme hâlâ kapalı (NU1605 bastırması task 027 ile kaldırıldı). Ayrıntı ve öneri: [dependency-audit.md](../docs/architecture/dependency-audit.md#bilinen-açık-konular).
