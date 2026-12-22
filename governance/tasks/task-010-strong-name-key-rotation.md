# Görev: İmza Anahtarı Rotasyonu (Strong Naming)

**Görev Adı:** `ckn.snk` anahtarını depodan kaldırma, koşullu imzalama ve rotasyon prosedürü
**Sprint:** Sprint 7 — Güvenlik P0 Düzeltmeleri ve Yayın Hattı
**Durum:** [ ] TODO | [ ] IN PROGRESS | [x] DONE (sahip adımları: yeni anahtar + secret, geçmiş kararı)

## 1. Açıklama ve Kapsam
`ckn.snk` 2026-09-07'den (commit `fc66d38`) beri public depoda. Anahtar ele geçirilmiş kabul edilir. Hedef: anahtarı çalışma ağacından kaldırmak, release derlemelerinin yeni anahtarı yalnızca secret'tan okumasını sağlamak, yerel derlemeleri anahtarsız çalışır bırakmak ve rotasyonu belgelemek.

## 2. Etkilenen Sistemler (Glossary Referansları)
- `Directory.Build.props`: `SignAssembly` yalnızca `CKN_SNK_PATH` doluysa açılır.
- `build/StrongNaming.targets` (yeni): `CKN_REQUIRE_SIGNING` kontrolü (CKN0001) ve `InternalsVisibleTo` için public key'in anahtardan türetilmesi.
- `build/New-StrongNameKey.ps1` (yeni): depo dışında anahtar üretir, Base64 çıktısını verir; git çalışma ağacı içine yazmayı reddeder.
- `CKN.Sdk.Financial`, `CKN.Sdk.Network.Http`: sabit public key'li `InternalsVisibleTo` yerine `<InternalsVisibleTo Include="CKN.Sdk.Tests" />`.
- `.github/workflows/nuget-publish.yml`: anahtarı `CKN_SNK_BASE64` secret'ından çözer, iş sonunda siler.
- `.gitignore`: `*.snk` ve `*.snk.base64.txt` engellendi.

## 3. Yapılacaklar (Checklist)
- [x] `ckn.snk` çalışma ağacından ve indeksten kaldırıldı (`git rm`).
- [x] Release derlemesi anahtarı secret'tan okur; yerel derleme anahtarsız çalışır (doğrulandı: imzasız `dotnet build` 0 uyarı / 0 hata).
- [x] Tek kullanımlık 2048 bit test anahtarıyla imzalı derleme: 192 test geçti; DLL public key'i ile `InternalsVisibleTo` anahtarı eşleşti; test anahtarı silindi.
- [x] `CKN_REQUIRE_SIGNING=true` ve anahtar yokken derleme CKN0001 ile durur (doğrulandı).
- [x] Eski anahtar ele geçirilmiş olarak belgelendi (public key token `8a617cc379bb6d37`): [strong-naming.md](../docs/architecture/strong-naming.md).
- [ ] **Sahip:** yeni anahtarı üret, `CKN_SNK_BASE64` secret'ına koy, çevrimdışı yedekle.
- [ ] **Sahip:** git geçmişini yeniden yazma kararı (geri alınamaz işlem kapısı). Karar bekleniyor; öneri: yeniden yazma.
- [x] Decision log ve glossary güncellendi.

## 4. İzcilik Kuralı (Scout Rule) Notları
- Sabit public key içeren iki `AssemblyAttribute` bloğu kaldırıldı; artık her rotasyonda elle güncelleme gerekmiyor.
