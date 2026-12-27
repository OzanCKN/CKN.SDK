# CKN.Sdk.Messaging

**Mühendislik Amacı (Engineering Intent):**
`CKN.Sdk.Messaging`, asenkron mesajlaşma altyapılarının (RabbitMQ, Kafka, Azure Service Bus vb.) CKN.SDK içindeki temel soyutlamalarını (abstractions) barındırır. **Neden var?** Tıpkı CKN.Sdk.AI paketinde olduğu gibi, mesaj üreten (Publisher) ve tüketen (Consumer) servislerinizi belirli bir mesajlaşma platformuna "tightly-coupled" (sıkı sıkıya bağlı) yapmaktan kurtarmak için. **Ne zaman kullanılmalı?** Projede Event-Driven Architecture (Olay Güdümlü Mimari) benimsenecekse, doğrudan RabbitMQ veya Kafka SDK'larını çağırmak yerine, mesaj gönderme işlemlerini bu paketin sağladığı `ICknMessagePublisher` üzerinden gerçekleştirmelisiniz.

## 🚀 Hızlı Başlangıç

### Kurulum

```bash
dotnet add package CKN.Sdk.Messaging
```

### Bağımlılık Enjeksiyonu (DI)

Bu paket genellikle kendi başına kaydedilmez. Projeye `CKN.Sdk.Messaging.RabbitMQ` veya `CKN.Sdk.Messaging.Kafka` eklendiğinde, ilgili paket bu arayüzleri doldurur.

## 💡 Gerçek Hayat Senaryoları

### Senaryo 1: Provider-Agnostic Mesaj Gönderimi

Sipariş oluşturulduğunda diğer servislere (Fatura, Stok) haber vermek için mesaj (event) yayınlama.

```csharp
using CKN.Sdk.Messaging.Abstractions;

public class OrderService(ICknMessagePublisher publisher)
{
    public async Task CreateOrderAsync(Order order)
    {
        // ... Veritabanına kaydetme işlemleri ...
        
        var orderCreatedEvent = new OrderCreatedEvent 
        { 
            OrderId = order.Id, 
            CustomerEmail = "test@test.com" 
        };
        
        // Bu mesajın RabbitMQ'ya mı Kafka'ya mı gideceğini bu sınıf bilmez.
        await publisher.PublishAsync("order-exchange", "order.created", orderCreatedEvent);
    }
}
```

### Senaryo 2: Temel Consumer (Tüketici) Arayüzü Uygulaması

Gelen bir olayı dinleyen sınıfın yapısı.

```csharp
using CKN.Sdk.Messaging.Abstractions;

public class OrderCreatedConsumer : IMessageConsumer<OrderCreatedEvent>
{
    public async Task ConsumeAsync(OrderCreatedEvent message, CancellationToken cancellationToken)
    {
        Console.WriteLine($"Yeni sipariş geldi: {message.OrderId}. Fatura kesiliyor...");
        await Task.CompletedTask;
    }
}
```

## 🔐 İmzalı Webhook Alımı

Dış bir sistemin (ödeme sağlayıcısı, partner servisi) gönderdiği webhook'ları `IEventBus` üzerinden entegrasyon olayı olarak yayımlar. **Her istek imzalı olmak zorundadır**; imzasız, süresi geçmiş, tekrarlanmış veya kurcalanmış istekler aynı genel `401` yanıtıyla reddedilir.

**İmza şeması:** `HMAC-SHA256(secret, "{unix-saniye}." + ham gövde)`

| Başlık | Değer |
| --- | --- |
| `X-Ckn-Timestamp` | Gönderim anı, Unix saniyesi (ör. `1800000000`) |
| `X-Ckn-Signature` | `sha256=<64 karakter küçük harf hex>` |

### Alıcı tarafı

```csharp
using CKN.Sdk.Messaging.Webhooks;

// Secret asla appsettings.json'a yazılmaz: ortam değişkeni veya secret store
// (ör. Webhooks__Payments__Secret) üzerinden gelir. En az 32 bayt olmalıdır.
builder.Services.AddCknWebhookSignatures("payments", builder.Configuration.GetSection("Webhooks:Payments"));

var app = builder.Build();

// Yapılandırma eksikse uygulama başlarken hata verir (fail-fast).
app.MapCknWebhook<PaymentCompletedEvent>("/webhooks/payments", "payments");
```

| Seçenek | Varsayılan | Not |
| --- | --- | --- |
| `Secret` | — | Zorunlu, en az 32 bayt (UTF-8). |
| `PreviousSecret` | boş | Rotasyon sırasında eski secret; geçiş bitince silinir. |
| `TimestampTolerance` | 5 dk | En çok 15 dk. Saat kayması ve tekrar penceresi. |
| `MaxBodyBytes` | 256 KiB | En çok 16 MiB; aşan gövde `413`. |

Yanıtlar: geçerli istek `200`, reddedilen istek `401` ("Webhook rejected."), büyük gövde `413`, geçersiz JSON `400`.

> **Çok örnekli dağıtım:** Varsayılan `InMemoryWebhookReplayCache` yalnızca kendi süreci içinde tekrarı engeller. Birden fazla örnek çalışıyorsa `AddCknWebhookSignatures` çağrısından **önce** paylaşılan bir `IWebhookReplayCache` (ör. Redis tabanlı) kaydedin.

### Gönderici tarafı

```csharp
using System.Globalization;
using System.Text;
using CKN.Sdk.Messaging.Webhooks;

var body = Encoding.UTF8.GetBytes(json);
var timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds();

using var request = new HttpRequestMessage(HttpMethod.Post, url)
{
    Content = new ByteArrayContent(body)
};
request.Content.Headers.ContentType = new("application/json");
request.Headers.Add(WebhookSignature.TimestampHeaderName, timestamp.ToString(CultureInfo.InvariantCulture));
request.Headers.Add(WebhookSignature.SignatureHeaderName, WebhookSignature.Compute(secret, timestamp, body));
```

İmzayı gönderilen baytların **aynısı** üzerinden hesaplayın; gövdeyi imzadan sonra yeniden serileştirmek imzayı bozar.

### Uç nokta dışı alım

Webhook yükü bir kuyruktan veya başka bir taşıyıcıdan geliyorsa `IWebhookReceiver.ReceiveAsync(payload, signature, timestamp, optionsName, eventName)` aynı doğrulamayı yapar ve geçerli yükü `WebhookIntegrationEvent` olarak yayımlar.

## 🤖 Yapay Zeka İçin SSS (FAQs for Machines)

- **Soru:** Sadece bu paketi kursam mesaj atabilir miyim?
- **Cevap:** Hayır. Bu sadece "Interface" (Sözleşme) katmanıdır. Kodunuzun çalışması için (DI hatası almamak için) RabbitMQ, Kafka veya Azure Service Bus entegrasyon paketlerinden birini de referans vermelisiniz.
- **Soru:** Neden MassTransit kullanmak yerine bu kendi soyutlamamızı kullanıyoruz?
- **Cevap:** Çoğu zaman `CKN.Sdk.MassTransit` kullanılması tercih edilir. Ancak projede dış bağımlılıkları (MassTransit gibi ağır framework'leri) sıfıra indirme kararı alındıysa (micro-optimization), bu hafif (lightweight) CKN soyutlaması tercih edilir.
- **Soru:** Webhook uç noktasını imzasız açabilir miyim?
- **Cevap:** Hayır. `MapCknWebhook`, `AddCknWebhookSignatures` kaydı ve geçerli bir secret olmadan uygulama başlarken `InvalidOperationException` fırlatır. Bu bilinçli bir güvenlik kararıdır (Sprint 7, task 013).
