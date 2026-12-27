# Görev: Yayın Öncesi Paket Denetimi

**Görev Adı:** Üretilen paketlerin yayından önce otomatik denetimi
**Sprint:** Sprint 7 — Güvenlik P0 Düzeltmeleri ve Yayın Hattı
**Durum:** [ ] TODO | [ ] IN PROGRESS | [x] DONE

## 1. Açıklama ve Kapsam
Yedek anahtar, yanlış sürüm ve çalışmayan üreteç NuGet.org'a paketlerin içine bakılmadığı için ulaştı. Yayınlanan sürüm değiştirilemez, bu yüzden denetim push'tan önce çalışmalıdır.

## 2. Etkilenen Sistemler (Glossary Referansları)
- `build/Test-Packages.ps1` (yeni), `ci.yml`, `nuget-publish.yml`, `pack-local.ps1`

## 3. Yapılacaklar (Checklist)
- [x] Paketlerde eski yedek anahtar (UTF-8 ve UTF-16) ve anahtar dosyası aranır.
- [x] Bütün paketler aynı sürümde; `0.0.0` reddedilir; yayında sürüm etiketle birebir aynı olmalıdır.
- [x] `CKN.Sdk.SourceGenerators` yerleşimi denetlenir.
- [x] Betiğin NuGet.org'daki `0.0.0-alpha.0.55` paketlerini reddettiği doğrulandı.

## 4. İzcilik Kuralı (Scout Rule) Notları
- Yok.
