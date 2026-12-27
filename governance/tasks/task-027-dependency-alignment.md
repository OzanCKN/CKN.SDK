# Görev: Kurulamayan Paketler ve Bağımlılık Uyumu

**Görev Adı:** Yayınlanan her paketin bütün hedeflerde kurulabilmesi
**Sprint:** Sprint 7 — Güvenlik P0 Düzeltmeleri ve Yayın Hattı
**Durum:** [ ] TODO | [ ] IN PROGRESS | [x] DONE

## 1. Açıklama ve Kapsam
Bağımlılıklarda yalnızca gereken güncellemeler: bilinen açık, hedefe uymayan sürüm, birlikte çalışmayan paketler. Çalışan paketler yükseltilmedi.

## 2. Etkilenen Sistemler (Glossary Referansları)
- `Directory.Packages.props`, `Directory.Build.props`, `CKN.Sdk.AI`

## 3. Yapılacaklar (Checklist)
- [x] 37 paketin tamamı boş projeye net8.0/net9.0/net10.0 için kurulup derlendi; önceki sürümde 4 paket kurulamıyordu.
- [x] Semantic Kernel 1.80.1'e hizalandı; yerel sunucuya gerçek sohbet çağrısı yapan test eklendi (`SemanticKernelPackagePairingTests`).
- [x] NU1605 ve NU1603 bastırması kaldırıldı.
- [x] Bilinen açık taraması: 0 bulgu.
- [x] Ayrıntı: [dependency-audit.md](../docs/architecture/dependency-audit.md).

## 4. İzcilik Kuralı (Scout Rule) Notları
- `AddCKNSemanticKernel` XML dokümantasyonu eklendi.
