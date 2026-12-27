# Görev: Azure Service Bus Yayınlama

**Görev Adı:** `ServiceBusEventBus.PublishAsync` uygulaması
**Sprint:** Sprint 7 — Güvenlik P0 Düzeltmeleri ve Yayın Hattı
**Durum:** [ ] TODO | [ ] IN PROGRESS | [x] DONE

## 1. Açıklama ve Kapsam
`PublishAsync` `NotImplementedException` fırlatıyor, `Subscribe`/`Unsubscribe` hiçbir şey yapmadan dönüyordu; README modülü hazır gösteriyordu.

## 2. Etkilenen Sistemler (Glossary Referansları)
- `CKN.Sdk.Messaging.ServiceBus`: `ServiceBusEventBus`, `ServiceBusOptions.EntityName` (yeni)

## 3. Yapılacaklar (Checklist)
- [x] Yayınlama: olay tipi adlı kuyruk/topic'e ya da `EntityName` hedefine JSON mesaj; `MessageId`, `Subject`, `ContentType` dolu.
- [x] `Subscribe`/`Unsubscribe` sessizce yok saymak yerine `NotSupportedException` fırlatır.
- [x] Testler: `ServiceBusEventBusTests` (sahte `ServiceBusClient` ile; gerçek Azure hesabında denenmedi).
- [x] README ve durum tablosu gerçeğe göre düzeltildi.

## 4. İzcilik Kuralı (Scout Rule) Notları
- Alım (`Subscribe`) ayrı bir görevdir; Kafka sağlayıcısında da aynı eksik vardır.
