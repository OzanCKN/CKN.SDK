# Görev: CKN.Sdk.Primitives

**Görev Adı:** Oyun kütüphaneleri için sıfır bağımlılıklı temel tipler
**Sprint:** Sprint 8 — Deterministik Oyun Kütüphaneleri
**Durum:** [ ] TODO | [ ] IN PROGRESS | [x] DONE

## 1. Açıklama ve Kapsam
`CKN.Sdk.Core` `net8.0+` hedeflediği için Unity'de kullanılamaz. Oyun kütüphanelerinin ortak ihtiyaçları (sonuç tipi, argüman kontrolü, kararlı hash, ikili okuma/yazma, kararlı sıralama) `netstandard2.1` / C# 9 hedefli ayrı bir pakette toplandı. Oyun deposundaki karşılığı: S03-T07.

## 2. Etkilenen Sistemler (Glossary Referansları)
- `CKN.Sdk.Primitives` (yeni): `Error`, `Result`, `Result<T>`, `Guard`, `Id<TTag>`.
- `CKN.Sdk.Primitives.Hashing`: `Fnv1a`, `XxHash64` (tek seferlik ve akış), `Crc32` (IEEE, `Append` ile zincirleme).
- `CKN.Sdk.Primitives.Binary`: `VarInt` (kanonik LEB128), `SpanWriter` (taşmada yapışkan hata), `SpanReader` (başarısız okuma konumu ilerletmez), `ByteBufferWriter` (`IBufferWriter<byte>`).
- `CKN.Sdk.Primitives.Collections`: `StableSort` (birleştirmeli sıralama; geçici alan verilebilir), `SortedArrayDictionary<TKey, TValue>` (sıralı dizi üzerinde deterministik sözlük).

## 3. Yapılacaklar (Checklist)
- [x] `netstandard2.1`, C# 9, sıfır bağımlılık, XML belgeleri tam, 0 uyarı.
- [x] Hash'ler `System.IO.Hashing` oracle'ı ve yayımlanmış vektörlerle test edildi (CRC-32 "123456789" = `0xCBF43926`).
- [x] VarInt: kanonik olmayan, taşan ve kesik kodlamalar reddediliyor; tüm 64 bit sınırlarında gidiş-dönüş testi.
- [x] `StableSort` eşit anahtarların sırasını koruyor; rastgele dizilerde referans sıralamayla karşılaştırıldı.
- [x] `Guard.NotNullOrEmpty`: `null` → `ArgumentNullException`, boş dize → `ArgumentException` (BCL sözleşmesiyle aynı).
- [x] Satır kapsaması %96,7 (≥ %90).
- [x] Glossary ve paket README'si (Türkçe) yazıldı.

## 4. İzcilik Kuralı (Scout Rule) Notları
- CA isimlendirme uyarıları tür adları düzeltilerek giderildi. Tek bastırma `Error` tipindeki CA1716'dır (ad Visual Basic anahtar kelimesiyle çakışır): tüketiciler yalnızca C# (Unity'de VB yok) ve ad `CKN.Sdk.Core.Error` ile tutarlı; gerekçe `SuppressMessage` içinde yazılı.
