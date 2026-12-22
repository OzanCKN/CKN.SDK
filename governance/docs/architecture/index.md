# Architecture (Mimari) İndeksi

## 📌 Amaç
Bu dizin, sistemin temel kurallarını, Zero-Warning Policy gibi katı yönergeleri ve tüm sistem bileşenlerinin görevlerini bir sözlük mantığında açıklamak için oluşturulmuştur.

## 📂 İçerik
- [📄 standards.md](./standards.md) - Temel mimari standartlar, CKN.SDK kural setleri ve Clean Code yönergeleri.
- [📄 system-glossary.md](./system-glossary.md) - MANDATORY READ (Zorunlu Okuma) belgesidir. Projedeki tüm SDK modüllerinin ve arayüzlerinin haritası.
- [📄 decision-log.md](./decision-log.md) - Mimari kararların gerekçeleri (tarih sıralı).
- [📄 nuget-publishing.md](./nuget-publishing.md) - Sürümleme (MinVer, `v` önekli etiketler) ve yayın süreci.
- [📄 strong-naming.md](./strong-naming.md) - Koşullu imzalama, imza anahtarı rotasyonu ve eski anahtarın durumu.
- [📄 dependency-audit.md](./dependency-audit.md) - NuGet güvenlik denetimi politikası, triage kaydı ve lisans uyumu.
- [📄 game-libraries.md](./game-libraries.md) - Deterministik oyun kütüphaneleri: katman ve determinizm kuralları, tel biçimleri, güvenlik, test ve performans ölçümleri.

## 📝 Diğer Bilgiler (Şablon Dışı Notlar)
Sisteme yeni bir SDK modülü veya arayüz eklendiğinde `system-glossary.md` kesinlikle güncellenmelidir. Herhangi bir AI ajanı projede çalışmaya başlamadan önce bu sözlüğü hafızasına almalıdır.
