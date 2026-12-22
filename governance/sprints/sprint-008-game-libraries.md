# Sprint 8: Deterministik Oyun Kütüphaneleri

> **AI AGENT İÇİN ZORUNLU BİLDİRİM:** Bu sprint planını incelerken **KESİNLİKLE `.agents/rules.md`** dosyasındaki kuralları gözetmek zorundasın. Mimari değişiklikler `decision-log.md`'ye, yeni modüller `system-glossary.md`'ye kaydedilmeli.

## 🎯 Sprint Hedefi

CKN Strategy RTS projesi lockstep ağ yapısı, sunucuda yeniden simülasyon ve imzalı tekrar dosyaları kullanır. Bunun için Unity istemcisinde ve .NET sunucusunda **bit bit aynı sonucu** üreten, Unity'nin desteklediği `netstandard2.1` / C# 9 hedefinde, sıfır bağımlılıklı kütüphaneler gerekir. Bu sprint, oyun deposunun Sprint 03 planındaki S03-T07…S03-T12 görevlerini SDK tarafında karşılar.

## 📊 Kapsam ve İsterler

- Altı paket: `CKN.Sdk.Primitives`, `CKN.Sdk.Game.Math`, `CKN.Sdk.Game.Random`, `CKN.Sdk.Game.Lockstep`, `CKN.Sdk.Game.Replay`, `CKN.Sdk.Game.BuildCodes`.
- Hedef yalnızca `netstandard2.1`, `LangVersion 9.0`; çalışma zamanı bağımlılığı yok; sunucu (`net8.0+`) paketlerine başvuru yasak.
- Determinizm: kayan nokta, `System.Random`, saat, iş parçacığı, rastgele tohumlu hash ve kararsız sıralama API'leri derleme hatası.
- Ağdan, dosyadan veya kullanıcıdan gelen her girdi sınırlarla doğrulanır; kodlamalar kanoniktir.
- Testler net8.0, net9.0, net10.0 üzerinde; paket başına satır kapsaması ≥ %90; altın hash'ler üç çalışma zamanında aynı.
- Performans ölçümü: Q48.16 ile Q32.32 karşılaştırması ve sık kullanılan simülasyon yolları.

## 🛠 Teknik Mimari Kararlar

- Mimari belge: [game-libraries.md](../docs/architecture/game-libraries.md) (katman kuralları, determinizm, tel biçimleri, güvenlik, test, performans, Unity kullanımı).
- Kararlar `decision-log.md` içinde "Sprint 8" etiketli 2026-12-22 girdilerindedir.
- Derleme altyapısı: `build/CknGameLibrary.props`, `build/determinism/BannedSymbols.txt`.
- Yeni merkezi paket sürümleri: `Microsoft.CodeAnalysis.BannedApiAnalyzers` 4.14.0 (yalnızca derleme analizörü, MIT), `System.IO.Hashing` 10.0.16 (yalnızca test oracle'ı, MIT). Oyun kütüphanelerinin çalışma zamanı bağımlılığı yoktur.

## 📝 Task Listesi

- [x] **Task 016:** `CKN.Sdk.Primitives` (`tasks/task-016-primitives.md`)
- [x] **Task 017:** `CKN.Sdk.Game.Math` ve benchmark (`tasks/task-017-game-math.md`)
- [x] **Task 018:** `CKN.Sdk.Game.Random` (`tasks/task-018-game-random.md`)
- [x] **Task 019:** `CKN.Sdk.Game.Lockstep` (`tasks/task-019-game-lockstep.md`)
- [x] **Task 020:** `CKN.Sdk.Game.Replay` (`tasks/task-020-game-replay.md`)
- [x] **Task 021:** `CKN.Sdk.Game.BuildCodes` (`tasks/task-021-game-build-codes.md`)
- [x] **Task 022:** Determinizm ve bağımlılık korkulukları, çözüm ve CI entegrasyonu (`tasks/task-022-game-library-guardrails.md`)

## ✅ Sonuç

- Çözüm derlemesi 0 uyarı, 0 hata. Mevcut 192 test ve yeni 166 test, net8.0 / net9.0 / net10.0 üzerinde geçti.
- Kapsama: satır %97,0, dal %90,5 (paket bazında en düşük satır: Random %90,7).
- Altın hash'ler (`Math 0x79DB244FEDD7B434`, `Lockstep 0xB8DD6349EF239E42`) üç çalışma zamanında aynı.
- Karekök 76,65 ns → 16,88 ns; 128/64 bölme ≈ 11× hızlandı (ölçümler mimari belgede).

## 👤 Sahip Adımları (agent yapamaz)

1. Yeni paketlerin NuGet.org'da ilk kez yayımlanması bir sonraki sürüm etiketiyle olur (en az `v1.0.0-preview.5`); etiketleme ve yayın sahip adımıdır ([nuget-publishing.md](../docs/architecture/nuget-publishing.md)).
2. Sprint 7'den kalan adımlar (yeni imza anahtarı, `CKN_SNK_BASE64` secret'ı, geçmişi yeniden yazma kararı) bu paketleri de kapsar.

## ⚠️ Riskler ve Darboğazlar

- Unity Mono ve IL2CPP üzerinde altın hash karşılaştırması oyun deposundaki Unity test assembly'sine bağlıdır; IL2CPP C++ derleyicisinin tamsayı davranışı standarttır, ancak doğrulama yapılmadan "aynı" denmez.
- Taşma sarma (wrap) davranışıdır; simülasyon değer aralıkları oyun tasarımında sınırlandırılmalıdır.
- Tel biçimleri v1'dir; değişiklik sürüm baytını artırmayı ve eski tekrar dosyaları için okuyucu desteğini gerektirir.
