# Sprints (Sprintler) İndeksi

## 📌 Amaç
Bu dizin, projenin tüm çevik geliştirme (agile) döngülerinin, geçmiş ve aktif sprint süreçlerinin ana yönetim (tracking) belgesi olarak oluşturulmuştur.

## 📂 İçerik
Yeni bir özellik veya güncelleme yapılmadan önce, ilgili aktif Sprint içerisine bir Task dosyası açılmalı ve buraya referansı eklenmelidir.

### 🏃 Aktif Sprint
- **[Sprint 8 - Deterministik Oyun Kütüphaneleri](./sprint-008-game-libraries.md)**

### Tüm Sprintler

#### Sprint 1
**Hedef:** Proje altyapısının kurulması, kurumsal kimlik entegrasyonu (CKN isimlendirmeleri) ve AI Yönetişim altyapısının oluşturulması.

**Görevler:**
- [x] Projedeki EnAI isimlendirmelerinin CKN olarak güncellenmesi.
- [x] AI Governance yapısının kurulması (`governance/` klasörleri).
- [x] [task-001-implement-redis-cache.md](../tasks/task-001-implement-redis-cache.md) : Redis Önbellek (Cache) Entegrasyonu
- [x] [task-002-sdk-documentation-and-governance.md](../tasks/task-002-sdk-documentation-and-governance.md) : SDK Dokümantasyonları ve Glossary Güncellemesi

#### Sprint 2: Temel Mimari ve Kullanıcı Deneyimi (DX)
**Hedef:** SDK'nın dışarıdan tüketimi (DI, Fluent API, Exception handling) ve AOT Native Source Generator entegrasyonu.
**Durum:** TODO
**Görevler:**
- [ ] [task-003-sprint-2-dx.md](../tasks/task-003-sprint-2-dx.md) : DI, Options Pattern, Exceptions ve AOT Source Generator geliştirimi.

#### Sprint 3: Dayanıklılık, Performans ve Ölçeklenebilirlik
**Hedef:** Polly, Caching, Pagination, Circuit Breaker ve Health Checks entegrasyonu.
**Durum:** DONE
**Görevler:**
- [x] [task-004-sprint-3-resilience.md](../tasks/task-004-sprint-3-resilience.md) : Resilience, Circuit Breaker ve Memory Optimization.

#### Sprint 4: Güvenlik, Gözlemlenebilirlik ve DevOps
**Hedef:** Otomatik Elastic Logging, OpenTelemetry, Güçlü İsimlendirme, CI/CD ve NetArchTest mimari testleri.
**Durum:** DONE
**Görevler:**
- [x] [task-005-sprint-4-observability.md](../tasks/task-005-sprint-4-observability.md) : Elastic Logging, OpenTelemetry ve DevOps.

#### Sprint 5: Provider-Agnostic Architecture Phase 1
**Hedef:** Farklı AI Provider'ları (OpenAI, Anthropic, Gemini) için soyutlama (abstraction) katmanının oluşturulması ve ortak messaging arayüzlerinin tanımlanması.
**Durum:** TODO
**Görevler:**
- [x] [task-006-messaging-abstraction.md](../tasks/task-006-messaging-abstraction.md) : Provider-Agnostic Abstractions & Messaging Modülü.

#### Sprint 6: Finance SDK Gap Closure
**Hedef:** CKN.Finance'in ham HttpClient ve dağınık hesaplama kodundan kurtulması için eksik paketleri geliştir.
**Durum:** IN PROGRESS
**Görevler:**
- [x] [task-007-network-http-client.md](../tasks/task-007-network-http-client.md) : CKN.Sdk.Network + CKN.Sdk.Network.Http
- [x] [task-008-ai-dependency-fix.md](../tasks/task-008-ai-dependency-fix.md) : AI bug fix + XML docs + NU1608
- [x] [task-009-financial.md](../tasks/task-009-financial.md) : CKN.Sdk.Financial

#### Sprint 7: Güvenlik P0 Düzeltmeleri ve Yayın Hattı
**Hedef:** Dış denetimde raporlanan P0 güvenlik ve yayın sorunlarını kapatmak: depodaki imzalama anahtarı, MinVer etiket öneki, kapalı bağımlılık denetimi ve yinelenen paket sürümleri, imzasız webhook uç noktası, istemciye sızan exception detayı ve gömülü JWT anahtarı. Plan: [sprint-007-security-p0.md](./sprint-007-security-p0.md).
**Durum:** DONE (sahip adımları bekliyor: yeni imza anahtarı + `CKN_SNK_BASE64` secret'ı, git geçmişini yeniden yazma kararı)
**Görevler:**
- [x] [task-010-strong-name-key-rotation.md](../tasks/task-010-strong-name-key-rotation.md) : İmza anahtarını depodan kaldırma, koşullu imzalama ve rotasyon prosedürü
- [x] [task-011-minver-tag-prefix.md](../tasks/task-011-minver-tag-prefix.md) : MinVer `v` etiket öneki ve yayın süreci
- [x] [task-012-nuget-audit-and-package-cleanup.md](../tasks/task-012-nuget-audit-and-package-cleanup.md) : NuGetAudit, güvenlik sabitlemeleri, yinelenen sürümler ve lisans uyumu
- [x] [task-013-webhook-authentication.md](../tasks/task-013-webhook-authentication.md) : Webhook imza doğrulaması (zaman damgası + tekrar koruması)
- [x] [task-014-exception-detail-leak.md](../tasks/task-014-exception-detail-leak.md) : GlobalExceptionHandler'da exception detayının sızmasını durdurma
- [x] [task-015-jwt-fallback-key.md](../tasks/task-015-jwt-fallback-key.md) : Gömülü JWT yedek anahtarının kaldırılması

#### Sprint 8: Deterministik Oyun Kütüphaneleri
**Hedef:** Unity (netstandard2.1 / C# 9) ve .NET sunucusunda bit bit aynı sonuç üreten, sıfır bağımlılıklı oyun kütüphaneleri: temel tipler, Q48.16 sabit nokta matematiği, deterministik rastgele sayılar, lockstep protokolü, imzalı tekrar dosyaları ve paylaşım kodları. Plan: [sprint-008-game-libraries.md](./sprint-008-game-libraries.md).
**Durum:** DONE (sahip adımı: paketlerin ilk yayını bir sonraki sürüm etiketiyle; Unity Mono/IL2CPP altın hash doğrulaması oyun deposunda)
**Görevler:**
- [x] [task-016-primitives.md](../tasks/task-016-primitives.md) : CKN.Sdk.Primitives
- [x] [task-017-game-math.md](../tasks/task-017-game-math.md) : CKN.Sdk.Game.Math ve benchmark
- [x] [task-018-game-random.md](../tasks/task-018-game-random.md) : CKN.Sdk.Game.Random
- [x] [task-019-game-lockstep.md](../tasks/task-019-game-lockstep.md) : CKN.Sdk.Game.Lockstep
- [x] [task-020-game-replay.md](../tasks/task-020-game-replay.md) : CKN.Sdk.Game.Replay
- [x] [task-021-game-build-codes.md](../tasks/task-021-game-build-codes.md) : CKN.Sdk.Game.BuildCodes
- [x] [task-022-game-library-guardrails.md](../tasks/task-022-game-library-guardrails.md) : Determinizm ve bağımlılık korkulukları, çözüm ve CI entegrasyonu

## 📝 Diğer Bilgiler (Şablon Dışı Notlar)
Yapay Zeka (AI) ajanları, yeni bir geliştirme talebi geldiğinde öncelikle hangi sprinte ait olacağına karar vermeli ve `governance/tasks` altında oluşturulan görevi bu Sprint dizinindeki ilgili Sprint başlığının altına eklemelidir. Yeni görevler için daima `task-template.md` şablonu baz alınmalıdır.

