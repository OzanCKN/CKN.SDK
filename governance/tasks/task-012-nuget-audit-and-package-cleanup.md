# Görev: NuGetAudit, Güvenlik Sabitlemeleri ve Paket Temizliği

**Görev Adı:** Bağımlılık güvenlik denetimini açma, uyarıları triage etme, yinelenen sürümleri ve ücretli lisansları temizleme
**Sprint:** Sprint 7 — Güvenlik P0 Düzeltmeleri ve Yayın Hattı
**Durum:** [ ] TODO | [ ] IN PROGRESS | [x] DONE

## 1. Açıklama ve Kapsam
`NuGetAudit=false` ve `NoWarn` içindeki NU1902–NU1904 yüzünden bilinen açıklar görünmüyordu; NU1506 bastırıldığı için `Directory.Packages.props` içindeki yinelenen girdiler fark edilmiyordu.

## 2. Etkilenen Sistemler (Glossary Referansları)
- `Directory.Build.props`: `NuGetAudit=true`, `NuGetAuditMode=all`, `NuGetAuditLevel=low`, `WarningsNotAsErrors=NU1901;NU1902`; NoWarn'dan NU1902, NU1903, NU1904 ve NU1506 kaldırıldı.
- `Directory.Packages.props`: yinelenenler silindi, "Security pins" grubu eklendi, ücretli lisanslı paketler sabitlendi.
- 14 projede `Label="Security pins"` grubu (açık `PackageReference`).
- `.github/workflows/ci.yml`: pull request tetikleyicisi, `dotnet list package --vulnerable --include-transitive` raporu.

## 3. Yapılacaklar (Checklist)
- [x] NuGetAudit doğrudan ve dolaylı paketler için açık; yüksek (NU1903) ve kritik (NU1904) derlemeyi kırar.
- [x] Mevcut uyarılar triage edildi (9 paket, 13 danışma): [dependency-audit.md](../docs/architecture/dependency-audit.md). Sonuç: `dotnet restore` 0 denetim uyarısı.
- [x] Yinelenen `PackageVersion` girdileri silindi (Meilisearch, MediatR, Hangfire.Core, Hangfire.AspNetCore, Microsoft.SemanticKernel); etkin olan sürümler korundu. NU1506 artık bastırılmıyor.
- [x] Lisans uyumu: MassTransit 9.2.1 (ticari) → 8.4.1 / 8.5.12; FluentAssertions 8.10.0 (yalnızca ticari olmayan kullanım) → 7.2.2; MediatR 14.2.0 girdisi silindi (12.4.0 kalır).
- [x] Tam derleme 0 uyarı / 0 hata; 192 test × net8.0/net9.0/net10.0 geçti.

## 4. İzcilik Kuralı (Scout Rule) Notları
- Global geçişli sabitleme denendi, merkezi sürümlerin eskiliği nedeniyle yüzlerce NU1109 çıkardığı için geri alındı. Bu sapma ve bastırılmış NU1605 ayrı bir sprint için not edildi.
