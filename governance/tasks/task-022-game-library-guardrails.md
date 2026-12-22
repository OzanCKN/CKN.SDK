# Görev: Oyun Kütüphanesi Korkulukları

**Görev Adı:** Determinizm analizörü, bağımlılık kuralları, altın testler, çözüm ve CI entegrasyonu
**Sprint:** Sprint 8 — Deterministik Oyun Kütüphaneleri
**Durum:** [ ] TODO | [ ] IN PROGRESS | [x] DONE

## 1. Açıklama ve Kapsam
Kurallar yalnızca belgede kalırsa ilk acil düzeltmede çiğnenir. Bu görev, determinizm ve bağımlılık kurallarını derleme ve test aşamasında zorunlu kılar. Oyun deposundaki karşılığı: S03-T12 (SDK tarafı; Unity `package.json`/`.asmdef` denetimi oyun deposunun CI'ındadır).

## 2. Etkilenen Sistemler (Glossary Referansları)
- `build/CknGameLibrary.props` (yeni): `netstandard2.1`, `LangVersion 9.0`, `latest-recommended` analiz, CS1591 hata, BannedApiAnalyzers.
- `build/determinism/BannedSymbols.txt` (yeni): yasaklı API listesi ve gerekçeleri.
- `CKN.Sdk.Game.Tests/ArchitectureTests.cs`, `GoldenTests.cs`.
- `CKN.SDK.slnx`: sekiz yeni proje eklendi; `ci.yml` çözümü derleyip test ettiği için CI otomatik kapsar.
- `Directory.Packages.props`: BannedApiAnalyzers 4.14.0, System.IO.Hashing 10.0.16.

## 3. Yapılacaklar (Checklist)
- [x] Yasaklı API'ler derleme hatası (RS0030); analizör yolu doğrulandı (deneme kodu hatayı tetikledi, sonra kaldırıldı).
- [x] Mimari testler: hedef çatı `.NETStandard,Version=v2.1`; yalnızca `netstandard` ve oyun kütüphaneleri başvurusu (DEP-01, DEP-03, DEP-06 karşılığı). Coverlet enstrümantasyonunun eklediği başvurular ayrı tanınıyor.
- [x] Altın hash testleri (Math, Lockstep) üç çalışma zamanında aynı.
- [x] Çözüm: restore, derleme (0 uyarı) ve test (192 × 3 + 166 × 3) yeşil; `dotnet pack` oyun paketlerini `netstandard2.1` olarak üretiyor.
- [x] Mimari belge: [game-libraries.md](../docs/architecture/game-libraries.md).
- [ ] Bilerek kırılan bir dal ile CI kanıtı: dal açıp push etmek yayın sürecini etkilemez, ancak kanıt oyun deposunun CI görevinde (oyun deposu Sprint 04) toplanacak.

## 4. İzcilik Kuralı (Scout Rule) Notları
- Analizör `BannedSymbols.txt` dosyasını yalnızca bu tam adla tanır; props dosyasındaki yol düzeltildi ve kural belgeye yazıldı.
