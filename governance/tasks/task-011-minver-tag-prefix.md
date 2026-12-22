# Görev: MinVer Etiket Öneki ve Yayın Süreci

**Görev Adı:** Paket sürümlerinin `v` önekli etiketlerden hesaplanması
**Sprint:** Sprint 7 — Güvenlik P0 Düzeltmeleri ve Yayın Hattı
**Durum:** [ ] TODO | [ ] IN PROGRESS | [x] DONE

## 1. Açıklama ve Kapsam
Etiketler `v1.0.0-preview.4` biçiminde, MinVer ise önek beklemiyordu. Sonuç: her yayın `0.0.0-alpha.0.<yükseklik>` sürümüyle NuGet.org'a çıktı (`0.0.0-alpha.0.37` … `0.0.0-alpha.0.55`).

## 2. Etkilenen Sistemler (Glossary Referansları)
- `Directory.Build.props`: `MinVerTagPrefix=v`, `MinVerMinimumMajorMinor=1.0`.
- `governance/docs/architecture/nuget-publishing.md`: yayın süreci yeniden yazıldı.

## 3. Yapılacaklar (Checklist)
- [x] `MinVerTagPrefix` ayarlandı.
- [x] Mevcut etiketler için hesaplanan sürümler doğrulandı (geçici worktree'lerde `-t:MinVer`):
  - `v0.4.0` → `0.4.0`
  - `v1.0.0-preview.1` → `1.0.0-preview.1`
  - `v1.0.0-preview.4` → `1.0.0-preview.4`
  - Önek olmadan HEAD → `0.0.0-alpha.0.55` (eski hata yeniden üretildi).
- [x] `v0.4.0` etiketi `v1.0.0-preview.4`'ten sonra oluşturulduğu için main'deki en yakın etiket o; `MinVerMinimumMajorMinor=1.0` ile etiketsiz HEAD artık `1.0.0-alpha.0.44` (önceden `0.4.1-alpha.0.44`).
- [x] Yayın süreci belgelendi: [nuget-publishing.md](../docs/architecture/nuget-publishing.md).
- [x] `nuget-publish.yml` yalnızca `refs/tags/v*` için push eder; elle çalıştırma kuru çalıştırmadır (paketler artifact olarak yüklenir).

## 4. İzcilik Kuralı (Scout Rule) Notları
- CI artık .NET 8, 9 ve 10 çalışma zamanlarını kurar; önceki CI yalnızca 10'u kurduğu için net8.0/net9.0 testleri çalışamazdı.
