# Strong Naming ve İmza Anahtarı Rotasyonu

## 📌 Durum Özeti

| Konu | Değer |
| --- | --- |
| Eski anahtar | `ckn.snk`, 1024 bit, public key token `8a617cc379bb6d37` |
| Depoya ekleniş | 2026-09-07, commit `fc66d38` (public depo) |
| Eski anahtarın durumu | **Ele geçirilmiş (compromised).** Bu anahtarla imzalanmış hiçbir assembly kimlik kanıtı sayılmaz. |
| Çalışma ağacından kaldırılış | Sprint 7, task 010 |
| Yeni anahtar | Henüz üretilmedi; **sahip adımı** (aşağıda) |

Strong naming .NET (Core) üzerinde bir güvenlik sınırı değildir; çalışma zamanı imzayı doğrulamaz. İmzalama assembly kimliğini (.NET Framework tüketicileri, bağlama yönlendirmeleri) korumak için sürdürülür. Bu yüzden anahtarın sızması kod çalıştırma riski değil, kimlik taklidi riskidir.

## ⚙️ Nasıl Çalışır

- `Directory.Build.props`: `CKN_SNK_PATH` ortam değişkeni (veya MSBuild özelliği) doluysa `SignAssembly=true` ve `AssemblyOriginatorKeyFile=$(CKN_SNK_PATH)`. Boşsa derleme imzasızdır; yerel ve pull request derlemeleri böyle çalışır.
- `build/StrongNaming.targets`:
  - `CknEnsureSigned`: `CKN_REQUIRE_SIGNING=true` iken imza yoksa derleme **CKN0001** ile durur. Release iş akışı bunu açar; secret eksikse imzasız paket yayımlanamaz.
  - `CknResolveStrongNamePublicKey`: `InternalsVisibleTo` imzalı derlemede arkadaş assembly'nin tam public key'ini ister. Anahtar dosyasından (CryptoAPI PRIVATEKEYBLOB) public key türetilir ve `$(PublicKey)` olarak verilir; .NET SDK bunu her `<InternalsVisibleTo Include="..." />` öğesine ekler. Rotasyonda proje dosyası değişmez.
- `.github/workflows/nuget-publish.yml`: `CKN_SNK_BASE64` secret'ını `$RUNNER_TEMP` altına çözer, `CKN_SNK_PATH` ve `CKN_REQUIRE_SIGNING` ayarlar, iş sonunda dosyayı siler.
- `.gitignore`: `*.snk` ve `*.snk.base64.txt` engellenir.

## 🔁 Rotasyon Prosedürü (sahip adımları)

> **Windows'ta kısa yol:** `build/Copy-StrongNameKey.ps1` dosyasına sağ tıklayıp *Run with PowerShell* seçin. 1. adımı yapar (anahtar varsa onu kullanır), secret metnini yalnızca panoya kopyalar ve tarihli sonuç dosyasını Notepad'de açar. Ardından metni GitHub'da `CKN_SNK_BASE64` secret'ına yapıştırıp 3. adımdan devam edin.

1. Anahtarı depo dışında üret:
   ```powershell
   ./build/New-StrongNameKey.ps1            # varsayılan: ~/ckn-sdk-strong-name.snk, 2048 bit
   ```
   Betik git çalışma ağacı içine yazmayı ve var olan dosyanın üzerine yazmayı reddeder.
2. Secret'ı ayarla (GitHub arayüzü veya CLI):
   ```powershell
   gh secret set CKN_SNK_BASE64 --repo OzanCKN/CKN.SDK --body (Get-Content -Raw "$HOME/ckn-sdk-strong-name.snk.base64.txt")
   ```
3. Anahtarın çevrimdışı yedeğini al (parola yöneticisi veya çevrimdışı ortam), ardından `.base64.txt` dosyasını sil.
4. Doğrula: GitHub Actions → "Publish NuGet Packages" → *Run workflow* (elle çalıştırma kuru çalıştırmadır; paketler artifact olarak yüklenir, hiçbir yere push edilmez).
5. Sonraki sürüm etiketiyle imzalı paketler yayımlanır. Public key token değiştiği için `CHANGELOG.md` içinde kırıcı değişiklik olarak belirtilir.

Yerelde imzalı derleme gerekirse: `$env:CKN_SNK_PATH = "$HOME/ckn-sdk-strong-name.snk"; dotnet build -c Release --no-incremental`. `--no-incremental` önemlidir; MSBuild imza ayarı değişikliğini artımlı derlemede algılamaz.

## Geçmişi Yeniden Yazma Kararı

Geri alınamaz işlem kapısı: **sahip kararı bekleniyor.** Hiçbir agent bu işlemi kendi başına yapmaz.

| Seçenek | Etki |
| --- | --- |
| A — Geçmişi yeniden yaz (`git filter-repo`), force push | Tüm commit kimlikleri ve etiketler değişir; açık fork ve klonlar eski anahtarı tutmaya devam eder; NuGet paketlerindeki SourceLink commit bağlantıları kırılır. Sızıntıyı geri almaz. |
| B — Geçmişi bırak, anahtarı ele geçirilmiş say ve rotasyon yap | Anahtar zaten yayımlandı; rotasyon tek etkili önlemdir. Geçmiş ve etiketler korunur. |

**Öneri:** B. Karar verildiğinde bu bölüme tarih ve karar yazılmalı ve `decision-log.md` güncellenmelidir.
