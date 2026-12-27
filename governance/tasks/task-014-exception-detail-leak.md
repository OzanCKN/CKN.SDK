# Görev: Exception Detay Sızıntısını Durdurma

**Görev Adı:** `GlobalExceptionHandler` beklenmeyen exception mesajlarını istemciye göndermesin
**Sprint:** Sprint 7 — Güvenlik P0 Düzeltmeleri ve Yayın Hattı
**Durum:** [ ] TODO | [ ] IN PROGRESS | [x] DONE

## 1. Açıklama ve Kapsam
Beklenmeyen exception'ların `Message` değeri ProblemDetails `detail` alanında istemciye dönüyordu (bağlantı dizesi, iç yol, SQL gibi bilgiler sızabilir).

## 2. Etkilenen Sistemler (Glossary Referansları)
- `CKN.Sdk.AspNetCore.Middlewares.GlobalExceptionHandler`

## 3. Yapılacaklar (Checklist)
- [x] Development dışında beklenmeyen exception'lar genel `detail` (`GenericErrorDetail`) ile döner.
- [x] Her yanıtta `traceId` (`Activity.Current.Id` ya da `HttpContext.TraceIdentifier`); tam exception yalnızca sunucu loguna yazılır.
- [x] `ValidationException` ve `CustomException` mesajları (istemci için yazılmış) korunur.
- [x] İki kurucu: `(ILogger)` her ortamda güvenli; `(ILogger, IHostEnvironment)` yalnızca Development'ta detay verir.
- [x] Testler: üretimde sızıntı yok, Development'ta detay var, genel exception yanıtında `traceId` var.

## 4. İzcilik Kuralı (Scout Rule) Notları
- README'deki RFC 7807 referansı RFC 9457 olarak güncellendi.
