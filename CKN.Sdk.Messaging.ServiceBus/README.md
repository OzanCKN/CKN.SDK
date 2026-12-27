# CKN.Sdk.Messaging.ServiceBus

**Mühendislik Amacı (Engineering Intent):**
`CKN.Sdk.Messaging.ServiceBus`, `IEventBus` üzerinden yayınlanan entegrasyon olaylarını Azure Service Bus kuyruk veya topic'lerine gönderir. Broker'ı kendiniz işletmek istemediğiniz Azure projeleri içindir.

| Yetenek | Durum |
| :--- | :--- |
| `PublishAsync` | 🟢 Hazır |
| `Subscribe` / `Unsubscribe` | 🔴 Yok; `NotSupportedException` fırlatır (sessizce yok saymaz). Alım için aşağıdaki `ServiceBusProcessor` örneğine bakın. |

## 🚀 Hızlı Başlangıç

```bash
dotnet add package CKN.Sdk.Messaging.ServiceBus
```

`appsettings.json` dosyasına yalnızca gizli olmayan değeri yazın; bağlantı dizesi secret store'dan veya `Messaging__ServiceBus__ConnectionString` ortam değişkeninden gelir:

```json
{
  "Messaging": {
    "ServiceBus": {
      "EntityName": "ckn-events"
    }
  }
}
```

```csharp
builder.Services.AddCknServiceBus(options =>
    builder.Configuration.GetSection("Messaging:ServiceBus").Bind(options));
```

## 📤 Yayınlama

```csharp
using CKN.Sdk.Core.Events;

public sealed record InvoiceApprovedEvent(string InvoiceNo, decimal TotalAmount) : IntegrationEvent;

public class InvoiceApprovalService(IEventBus eventBus)
{
    public Task ApproveAsync(Invoice invoice, CancellationToken cancellationToken) =>
        eventBus.PublishAsync(new InvoiceApprovedEvent(invoice.No, invoice.Total), cancellationToken);
}
```

- **Hedef:** `EntityName` doluysa bütün olaylar o kuyruk/topic'e gider. Boşsa her olay, tipinin adını taşıyan kuyruk/topic'e gider (`InvoiceApprovedEvent`). Hedef Azure'da önceden oluşturulmuş olmalıdır; paket oluşturmaz.
- **Mesaj:** gövde JSON, `ContentType` = `application/json`, `Subject` = olay tipi adı (topic aboneliklerinde filtre için), `MessageId` = `EventId` (hedefte *duplicate detection* açıksa tekrar gönderimler elenir).
- **Hata:** gönderim hatası (`ServiceBusException`) çağırana iletilir. Geçici hatalarda yeniden denemeyi Azure istemcisi yapar.

## 📥 Alma

Kayıtlı `ServiceBusClient` ile Azure'un kendi işleyicisini kullanın:

```csharp
public sealed class InvoiceListener(ServiceBusClient client) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await using var processor = client.CreateProcessor("ckn-events", "invoices");
        processor.ProcessMessageAsync += async args =>
        {
            var invoice = args.Message.Body.ToObjectFromJson<InvoiceApprovedEvent>();
            // ... işle; hata fırlarsa mesaj yeniden denenir, sonunda dead-letter kuyruğuna düşer.
            await args.CompleteMessageAsync(args.Message, args.CancellationToken);
        };
        processor.ProcessErrorAsync += _ => Task.CompletedTask; // ILogger ile loglayın

        await processor.StartProcessingAsync(stoppingToken);
        await Task.Delay(Timeout.Infinite, stoppingToken);
    }
}
```
