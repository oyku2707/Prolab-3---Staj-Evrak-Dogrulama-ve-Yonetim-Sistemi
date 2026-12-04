# Ek-17 üretim akışı

Kaynak kod: `AdminController.Ek17`, `Ek17Service.GenerateAsync`, şablon `Templates/Ek17.xlsx`

```mermaid
flowchart TD
    A(["Admin Tamamlananlar sekmesini açar"]) --> B["Listeden bir veya birkaç belge seçer"]
    B --> C["Seçilenlerden Ek-17 oluştur butonuna basar"]
    C --> D{"Seçim boş mu?"}
    D -->|"evet"| E["Uyarı: en az bir belge seçin"]
    D -->|"hayır"| F{"17'den fazla belge mi?"}
    F -->|"evet"| G["Uyarı: en fazla 17 belge"]
    F -->|"hayır"| H{"Hepsi Tamamlandı statüsünde mi?"}
    H -->|"hayır"| I["Uyarı: yalnızca Tamamlandı belgeler"]
    H -->|"evet"| J["Templates/Ek17.xlsx şablonunu belleğe oku"]
    J --> K["Başlığa bölüm adı ve öğretim yılını yaz"]
    K --> L["Her belge için bir satır doldur: ad, soyad, T.C. no, doğum tarihi, sağlık statüsü, staj tarihleri, gün sayısı, yurtdışı, işletme"]
    L --> M["Alta tarih ve düzenleyen adını yaz"]
    M --> N["Ek17_tarih.xlsx dosyasını indir"]
    E --> A
    G --> A
    I --> A
```