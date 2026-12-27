# Bağımlılık Güvenlik Denetimi (NuGet Audit) ve Lisans Uyumu

## 📌 Politika

- `Directory.Build.props`: `NuGetAudit=true`, `NuGetAuditMode=all` (doğrudan + dolaylı), `NuGetAuditLevel=low`.
- Yüksek (NU1903) ve kritik (NU1904) danışmalar `TreatWarningsAsErrors` ile restore/derlemeyi kırar. Düşük (NU1901) ve orta (NU1902) uyarı olarak görünür kalır (`WarningsNotAsErrors`); sıfır uyarı politikası gereği bunlar da triage edilir.
- Triage seçenekleri, tercih sırasıyla:
  1. Doğrudan paketi yamalı sürüme yükselt.
  2. Dolaylı paket için `Directory.Packages.props` içindeki **Security pins** grubuna yamalı sürümü ekle ve etkilenen projede `Label="Security pins"` grubuna açık `PackageReference` koy. Üst paket düzeldiğinde ikisini de kaldır.
  3. Paket gerçekten etkilenmiyorsa `<NuGetAuditSuppress Include="<danışma URL'si>" />` ekle ve gerekçeyi aşağıdaki tabloya yaz.
- CI her pull request'te `dotnet list package --vulnerable --include-transitive` raporunu da basar.
- **Lisans kuralı (sahip):** yalnızca ticari kullanıma izin veren ücretsiz açık kaynak lisanslar. Ücretli lisansa geçen paketler son açık kaynak sürüm hattına sabitlenir.

## 🔍 Triage Kaydı — 2026-12-22 (Sprint 7, task 012)

İlk denetim: 9 paket, 13 farklı danışma (yüksek ve orta). Sonuç: `dotnet restore CKN.SDK.slnx` → 0 denetim uyarısı; tam derleme 0 uyarı / 0 hata; 192 test × net8.0, net9.0, net10.0 geçti.

| Paket ve eski sürüm | Danışma (önem) | Nereden geliyor | Etkilenen projeler | Çözüm |
| --- | --- | --- | --- | --- |
| MessagePack 3.1.4 | GHSA-382j-8mxh-c7x2, GHSA-hv8m-jj95-wg3x, GHSA-vh6j-jc39-fggf (yüksek); GHSA-2f33-pr97-265q ve 9 orta | EnyimMemcachedCore 3.5.1 | Caching.Memcached | Security pin 3.1.12 |
| Microsoft.Bcl.Cryptography 10.0.2 | GHSA-jhxf-6qff-p2jg (yüksek) | System.IdentityModel.Tokens.Jwt 8.22.0 → Microsoft.IdentityModel.Tokens | Infrastructure, Security | Security pin 10.0.16 |
| Microsoft.Bcl.Memory 9.0.0 | GHSA-73j8-2gch-69rq (yüksek) | Twilio 8.0.0 → Microsoft.IdentityModel.Tokens 8.3.1 (yalnızca net8.0) | Notification | Security pin 10.0.16 (net8.0) |
| Microsoft.Extensions.Caching.Memory 8.0.0 | GHSA-qj66-m88j-hmgj (yüksek) | Doğrudan (net8.0) | Infrastructure | Merkezi sürüm 8.0.1 |
| Microsoft.AspNetCore.Identity.EntityFrameworkCore 10.0.11 | GHSA-47j5-f64q-w7xc (orta) | Doğrudan (net10.0) | EntityFramework | Merkezi sürüm 10.0.16 |
| Microsoft.Extensions.Identity.Core 10.0.11 | GHSA-fq9x-gv3c-8fxr (yüksek), GHSA-47j5-f64q-w7xc (orta) | Identity.EntityFrameworkCore | EntityFramework | Üst paketle 10.0.16 |
| Newtonsoft.Json 11.0.1 | GHSA-5crp-9r3c-p9vr (yüksek) | Hangfire.Core 1.8.25 | Scheduling.Hangfire | Security pin 13.0.4 |
| System.Security.Cryptography.Pkcs 8.0.1, 10.0.0 | GHSA-846f-f764-76mx (yüksek), GHSA-2fmv-rv2c-59x7 (orta) | MailKit 4.17.0 → MimeKit | Notification | Security pin 10.0.16 |
| System.Text.Json 10.0.0 … 10.0.12 | GHSA-jhxf-6qff-p2jg, GHSA-mr7c-36pq-2g89 (yüksek) | Serilog.AspNetCore → DependencyModel; Azure.Core / System.ClientModel; Microsoft.Extensions.AI; OpenAI; OllamaSharp; Elastic; RepoDb; Service Bus | Infrastructure, Search.Elasticsearch, AI, AI.Ollama, AI.OpenAI, AI.Anthropic, AI.SemanticKernel, Storage.Azure, Data.RepoDb, Messaging.ServiceBus | Security pin 10.0.16 |

Bastırılan danışma: yok.

## 🔍 Sürüm Uyumu — 2026-12-27 (Sprint 7, task 027)

37 paketin her biri boş bir projeye net8.0, net9.0 ve net10.0 için kurularak denendi. Yayındaki `0.0.0-alpha.0.55` sürümünde 4 paket hiç kurulamıyordu; task 012'deki Identity güncellemesi EntityFramework'ü de net10.0'da kurulamaz yapmıştı.

| Paket | Sorun | Çözüm |
| --- | --- | --- |
| Microsoft.Extensions.AI (net8.0/net9.0) | 9.0.0 hiç yayınlanmadı; Semantic Kernel 1.80 ≥ 10.5.0 istiyor | 10.10.0 (bütün hedefler) |
| Microsoft.SemanticKernel 1.14.1 | Çekirdek 1.80.1'e çözülüyor, OpenAI bağlayıcısı 1.14.1 kalıyor: çağrıda `MissingMethodException` | 1.80.1 (MIT) |
| Microsoft.EntityFrameworkCore, `.Relational` (net10.0) | Identity 10.0.16 ≥ 10.0.16 istiyor | 10.0.16 |
| Microsoft.Extensions.Options, Logging.Abstractions, Options.ConfigurationExtensions | Http.Resilience 10.9.0 daha yeni yama istiyor | net8.0: 8.0.2 / 8.0.3, net9.0: 9.0.19 |
| Azure.Identity 1.12.0 | Kullanımdan kaldırılmış MSAL sürümüne bağlı | 1.21.0 (MIT) |

`dotnet list package --vulnerable --include-transitive`: 0 bulgu. Çalışan diğer paketler yükseltilmedi.

## ⚖️ Lisans Uyumu — 2026-12-22

| Paket | Bulgu | Karar |
| --- | --- | --- |
| MassTransit, MassTransit.RabbitMQ, MassTransit.EntityFrameworkCore 9.2.1 (net9.0/net10.0'da etkindi) | 9.x ticari lisans (`massient.com/license`) | net8.0/net9.0: 8.4.1, net10.0: 8.5.12 (Apache-2.0). 8.4.1'in EF Core 8/9 alt sınırları mevcut merkezi sürümlerle uyumlu; 8.5.x hattı net8.0'da EF Core 9 istediği için yalnızca net10.0'da kullanılıyor. |
| FluentAssertions 8.10.0 (yalnızca test) | Xceed Community License: yalnızca ticari olmayan kullanım | 7.2.2 (Apache-2.0); API uyumlu, testler değişmeden derlendi. |
| MediatR 14.2.0 (yinelenen girdi, etkin değildi) | 13+ ticari lisans | Girdi silindi; etkin 12.4.0 (Apache-2.0) kalır. |

## Bilinen Açık Konular

Bu sprintin kapsamı dışında kalan, ayrı bir sprintte ele alınması önerilen konular:

- `NoWarn` içinde yalnızca NU1510 ve NU1511 (gereksiz başvuru) bastırılıyor. NU1605 ve NU1603 2026-12-27'de açıldı (task 027).
- `CentralPackageTransitivePinningEnabled` kapalı; bu yüzden güvenlik sabitlemeleri proje bazında açık referansla yapılıyor. Öneri: merkezi sürümleri TFM başına en son yamaya hizala, geçişli sabitlemeyi aç, proje bazlı "Security pins" gruplarını sil.
- `Serilog.Sinks.Elasticsearch` 10.0.0 NuGet'te kullanımdan kaldırılmış (yerine `Elastic.Serilog.Sinks`). Bilinen açığı yok; değişim yapılandırmayı kıracağı için ayrı bir görevdir.
