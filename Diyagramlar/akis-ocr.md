# Görsel (OCR) okuma akışı

Kaynak kod: `ImageFieldExtractor`, `CachingOcrClient`, `GoogleVisionOcrClient`, `ImageMarkDetector`

```mermaid
flowchart TD
    A(["JPEG veya PNG belge okunacak"]) --> B["ImageFieldExtractor.Extract"]
    B --> C{"Görselin SHA-256 özetiyle önbellekte sonuç var mı?"}
    C -->|"evet"| D["OCR sonucunu Uploads/ocr-cache klasöründen oku"]
    C -->|"hayır"| E["GoogleVisionOcrClient: Google Cloud Vision ile metni ve kelime konumlarını oku"]
    E --> F{"Okuma başarılı ve sonuç boş değil mi?"}
    F -->|"hayır"| G["Hata fırlatılır, sonuç önbelleğe yazılmaz"]
    G --> H["ValidationService raporda Belge okunamadı yazar"]
    F -->|"evet"| I["Sonucu önbelleğe yaz"]
    D --> J
    I --> J["Kelimeleri konumlarına göre diz: eğimi düzelt, sütunları kalibre et"]
    J --> K["Etiketleri bulanık eşleştir, her etiketin değerini Ek16Data alanına yaz"]
    K --> L["ImageMarkDetector: görseli aç, işveren, öğrenci ve danışman alanlarındaki mürekkebi ölç"]
    L --> M{"İşveren alanında yeterli mürekkep var mı?"}
    M -->|"evet"| N["EmployerHasSignature ve EmployerHasStamp doğru"]
    M -->|"hayır"| O["EmployerHasSignature ve EmployerHasStamp yanlış"]
    N --> P["Öğrenci ve danışman onay alanlarında mürekkep varsa StudentApprovalFilled ve AdvisorApprovalFilled doğru"]
    O --> P
    P --> Q(["Ek16Data kurallara gönderilir"])
```
