# Görev: SourceGenerators Paketini Çalışır Hale Getirme

**Görev Adı:** `CKN.Sdk.SourceGenerators` NuGet'ten kurulduğunda çalışsın ve kuran projeyi kırmasın
**Sprint:** Sprint 7 — Güvenlik P0 Düzeltmeleri ve Yayın Hattı
**Durum:** [ ] TODO | [ ] IN PROGRESS | [x] DONE

## 1. Açıklama ve Kapsam
DLL `lib/netstandard2.0` altına paketleniyordu; derleyici üreteci yalnızca `analyzers/dotnet/cs` altından yükler. Paket kurulabiliyor ama hiçbir şey yapmıyordu. Paket artık çalışacağı için, güncelleyen projelerde derlenmeyen kod üretmemesi de gerekir.

## 2. Etkilenen Sistemler (Glossary Referansları)
- `CKN.Sdk.SourceGenerators`, `Directory.Packages.props`

## 3. Yapılacaklar (Checklist)
- [x] DLL `analyzers/dotnet/cs` altında; `lib/` yok; geliştirme bağımlılığı (`DevelopmentDependency`).
- [x] `Microsoft.CodeAnalysis.CSharp` 5.9.0 → 4.8.0: 5.9.0 ile derlenen üreteç eski SDK'larda CS9057 uyarısıyla atlanır.
- [x] Açık generic, `file`, `abstract` ve erişilemeyen handler'lar atlanır; DI başvurusu yoksa kod üretilmez.
- [x] `partial` handler bir kez kaydedilir; artımlı önbellek değer eşitliğiyle çalışır.
- [x] Testler: `CknHandlerGeneratorTests` (üretilen kod tüketicide derlenir) ve paket yerleşimi (`build/Test-Packages.ps1`).

## 4. İzcilik Kuralı (Scout Rule) Notları
- README'deki olmayan özellikler (`[ScopedService]`, `[GenerateBuilder]`) kaldırıldı.
