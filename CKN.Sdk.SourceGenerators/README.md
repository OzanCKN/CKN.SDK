# CKN.Sdk.SourceGenerators

**Mühendislik Amacı (Engineering Intent):**
Projedeki CQRS handler'larını derleme zamanında bulur ve DI kayıt kodunu üretir. Uygulama açılışında reflection ile assembly taraması gerekmez; Native AOT ile uyumludur.

## 🚀 Kurulum

```bash
dotnet add package CKN.Sdk.SourceGenerators
```

.NET SDK 8.0.100 veya üstü gerekir. Paket yalnızca derleme sırasında çalışır, uygulamanızın çıktısına DLL eklemez.

## 💡 Kullanım

```csharp
using CKN.Sdk.Core.CQRS;

public record GetOrder(int Id) : IQuery<string>;

public class GetOrderHandler : IQueryHandler<GetOrder, string>
{
    public Task<string> Handle(GetOrder request, CancellationToken cancellationToken) => Task.FromResult($"Order {request.Id}");
}
```

```csharp
using CKN.Sdk.Generated;

builder.Services.AddCknGeneratedHandlers(); // üretilen metot
```

Üretilen kod, handler'ın uyguladığı her `IRequestHandler`, `ICommandHandler` ve `IQueryHandler` arayüzü için bir `AddTransient` satırıdır. `IMediator` kaydını yapmaz; MediatR'ı ayrıca kaydedin.

## Sınırlar

- Şunlar kaydedilmez: açık generic (`Handler<T>`), `abstract`, `file` erişimli ve `private`/`protected` iç içe handler'lar.
- Yalnızca paketin kurulu olduğu projedeki handler'lar bulunur; her projede ayrı metot üretilir.
- `Microsoft.Extensions.DependencyInjection` başvurusu olmayan projede kod üretilmez.
