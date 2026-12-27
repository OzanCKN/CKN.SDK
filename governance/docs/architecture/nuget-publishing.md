# NuGet Paketi Yayınlama (Release Süreci)

CKN.SDK, tüm mikroservisler ve oyun projeleri tarafından paylaşılan merkezi bir kütüphanedir. Bu belge sürümlemeyi, yayın adımlarını ve önkoşulları tanımlar (Sprint 7, task 011).

## 1. Sürümleme (MinVer)

- Sürüm, git etiketinden hesaplanır: `MinVerTagPrefix=v`. Etiket `v1.0.0-preview.5` → paket `1.0.0-preview.5`.
- Etiketsiz commit'ler: `1.0.0-alpha.0.<son etiketten beri commit sayısı>` (`MinVerMinimumMajorMinor=1.0`). Bu sürümler yalnızca geliştirme içindir, yayımlanmaz.
- Sürüm numarası `Directory.Build.props` içinde elle yazılmaz.
- Doğrulama (2026-12-22): `v0.4.0` → `0.4.0`, `v1.0.0-preview.1` → `1.0.0-preview.1`, `v1.0.0-preview.4` → `1.0.0-preview.4`.

> **Not:** `v0.4.0` etiketi `v1.0.0-preview.4`'ten sonra (daha yeni bir commit'e) konduğu için main üzerindeki en yakın etiket odur. Bir sonraki sürüm etiketi **en az `v1.0.0-preview.5`** olmalıdır. NuGet.org'daki `0.0.0-alpha.0.37` … `0.0.0-alpha.0.55` sürümleri önek hatasından geldi; listeden kaldırılmaları (unlist) sahip adımıdır.

## 2. Yayın Adımları

1. `main` yeşil olmalı (CI: restore + güvenlik denetimi, build, testler net8.0/net9.0/net10.0).
2. `CHANGELOG.md` içindeki "Unreleased" bölümünü yeni sürüm başlığına taşı ve commit'le.
3. Etiketi oluştur ve gönder:
   ```bash
   git tag -a v1.0.0-preview.5 -m "CKN.SDK 1.0.0-preview.5"
   git push origin v1.0.0-preview.5
   ```
4. `.github/workflows/nuget-publish.yml` çalışır:
   - imza anahtarını `CKN_SNK_BASE64` secret'ından çözer (`CKN_REQUIRE_SIGNING=true`; secret yoksa iş durur),
   - restore (güvenlik denetimi), build, test, pack,
   - paketlerin içini denetler (`build/Test-Packages.ps1`: eski anahtar, sürüm = etiket, üreteç yerleşimi),
   - NuGet.org'a trusted publishing (OIDC) ile ve GitHub Packages'a push eder (`--skip-duplicate`),
   - anahtar dosyasını siler.
5. Elle çalıştırma (*Run workflow*) kuru çalıştırmadır: imzalı paketleri artifact olarak yükler, hiçbir yere push etmez.

## 3. Önkoşullar (sahip)

- `CKN_SNK_BASE64` repository secret'ı: [strong-naming.md](./strong-naming.md#-rotasyon-prosedürü-sahip-adımları).
- NuGet.org trusted publishing politikası: depo `OzanCKN/CKN.SDK`, iş akışı `nuget-publish.yml`.

## 4. Yerel Paket (Local Feed)

Uzak sunucuya gitmeden başka bir projede denemek için `pack-local.ps1` paketleri imzasız olarak `artifacts/packages` altına üretir:

```powershell
.\pack-local.ps1
```

## 5. Yeni Proje Ekleme

1. `dotnet sln CKN.SDK.slnx add CKN.Sdk.<Ad>/CKN.Sdk.<Ad>.csproj`
2. Bağımlılık sürümlerini `Directory.Packages.props` dosyasına ekle (paket kimliği başına tek `PackageVersion`; lisans ve güvenlik kuralları: [dependency-audit.md](./dependency-audit.md)).
3. Paket `dotnet pack` sırasında otomatik üretilir; sürümü MinVer verir.
