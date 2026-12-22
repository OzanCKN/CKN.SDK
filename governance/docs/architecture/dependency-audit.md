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

## ⚖️ Lisans Uyumu — 2026-12-22

| Paket | Bulgu | Karar |
| --- | --- | --- |
| MassTransit, MassTransit.RabbitMQ, MassTransit.EntityFrameworkCore 9.2.1 (net9.0/net10.0'da etkindi) | 9.x ticari lisans (`massient.com/license`) | net8.0/net9.0: 8.4.1, net10.0: 8.5.12 (Apache-2.0). 8.4.1'in EF Core 8/9 alt sınırları mevcut merkezi sürümlerle uyumlu; 8.5.x hattı net8.0'da EF Core 9 istediği için yalnızca net10.0'da kullanılıyor. |
| FluentAssertions 8.10.0 (yalnızca test) | Xceed Community License: yalnızca ticari olmayan kullanım | 7.2.2 (Apache-2.0); API uyumlu, testler değişmeden derlendi. |
| MediatR 14.2.0 (yinelenen girdi, etkin değildi) | 13+ ticari lisans | Girdi silindi; etkin 12.4.0 (Apache-2.0) kalır. |

## Bilinen Açık Konular

Bu sprintin kapsamı dışında kalan, ayrı bir sprintte ele alınması önerilen konular:

- `NoWarn` içinde NU1605 (paket düşürme), NU1603, NU1510 ve NU1511 hâlâ bastırılıyor. Örnekler: `FluentValidation` 11.11.0 merkezi sürümken `FluentValidation.DependencyInjectionExtensions` 12.1.1, `FluentValidation` ≥ 12.1.1 istiyor; `Microsoft.SemanticKernel` 1.14.1 ile `Microsoft.SemanticKernel.Connectors.Google` 1.80.1-alpha farklı çekirdek sürümleri istiyor; net8.0 için `Microsoft.Extensions.*` 8.0.0 sabitken `Microsoft.Extensions.AI` 9.x/10.x istiyor.
- Bu sapma yüzünden `CentralPackageTransitivePinningEnabled` şu an yüzlerce NU1109 hatası üretiyor; bu yüzden güvenlik sabitlemeleri proje bazında açık referansla yapıldı.
- Öneri: merkezi sürümleri TFM başına en son yama sürümlerine hizala, NU1605 bastırmasını kaldır, ardından geçişli sabitlemeyi açıp proje bazlı "Security pins" gruplarını sil.
