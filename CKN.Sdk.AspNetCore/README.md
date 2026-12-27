# CKN.Sdk.AspNetCore

Bu kütüphane, CKN.SDK'nın ASP.NET Core tabanlı Web veya API projelerine entegrasyonu için gerekli olan altyapı kodlarını barındırır. SDK'nın "Native AOT" ve "Agnostic" (bağımlılıksız) prensibini korumak amacıyla Web/API spesifik kodlar (Örn: `ProblemDetails`, `IExceptionHandler`) bu projeye ayrılmıştır.

## 📦 Kurulum (NuGet)
```bash
dotnet add package CKN.Sdk.AspNetCore
```

## 🚀 Kullanım (Quick Start)
`Program.cs` içerisinde SDK middleware ve hata yönetimini aktif etmek için:

```csharp
var builder = WebApplication.CreateBuilder(args);

// CKN.Sdk.AspNetCore bileşenlerini (GlobalExceptionHandler vb.) ekler
builder.Services.AddCknAspNetCore();

var app = builder.Build();

// ProblemDetails formatında hata dönüşlerini aktif eder
app.UseExceptionHandler();

app.Run();
```

## 🛠 Neler İçerir? (Engineering Intent)
- **`GlobalExceptionHandler`**: Uygulama genelinde fırlatılan tüm Exception'ları (özellikle `ValidationException` ve `CustomException`) yakalar ve standart **RFC 9457 ProblemDetails** (HTTP 400, 404, 500 vb.) formatına dönüştürür.
  - `ValidationException` ve `CustomException` mesajları istemciye döner; bunlar bilinçli olarak kullanıcıya gösterilmek için yazılmış mesajlardır.
  - Beklenmeyen hatalarda **Development dışındaki** ortamlarda yalnızca genel mesaj döner (`"An unexpected error occurred."`). Exception ayrıntısı (mesaj, yığın izi) yalnızca sunucu loguna yazılır; bağlantı dizesi, dosya yolu gibi iç bilgiler istemciye sızmaz.
  - Her yanıtta `traceId` uzantısı bulunur (`Activity.Current?.Id` veya `HttpContext.TraceIdentifier`). Destek ekibi bu değerle ilgili log kaydına ulaşır.
- Sistemdeki diğer `Result<T>` veya hata dönüş mekanizmaları ile uyumlu çalışır.

## 🤖 FAQs for Machines (Yapay Zeka Yardımcısı)
**Soru:** Yeni bir middleware veya ASP.NET Core MVC Attribute yazmam gerekirse nereye koymalıyım?
**Cevap:** Yalnızca web katmanını ilgilendiren her türlü Action Filter, Middleware ve IExceptionHandler implementasyonunu bu projeye koymalısınız.
