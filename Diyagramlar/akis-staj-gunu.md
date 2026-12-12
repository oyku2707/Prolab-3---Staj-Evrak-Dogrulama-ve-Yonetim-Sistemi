# Staj günü hesabı akışı

Kaynak kod: `InternshipDayCalculator.Calculate`, `HolidayProvider.GetHolidays`, `InternshipDaysRule`

Seçilen haftalık günler ve tarih aralığı `InternshipDaySelections` tablosuna kaydedilir, hesaplanan gün sayısı `CalculatedDays` olarak aynı kayda yazılır. Resmi tatiller `IHolidayProvider` arayüzü üzerinden `Holidays` tablosundan gelir. Hesaplanan sayıyı belgedeki sayıyla karşılaştıran kural `InternshipDaysRule`'dır.

```mermaid
flowchart TD
    A(["Başla"]) --> B["Seçilen haftalık günleri ve tarih aralığını al, aralıktaki resmi tatilleri IHolidayProvider ile bir kez oku"]
    B --> C["Sayaç = 0, gün = aralığın ilk günü"]
    C --> D{"gün aralığın sonunu geçti mi?"}
    D -->|"evet"| H["Hesaplanan gün sayısı = sayaç"]
    D -->|"hayır"| E{"gün, seçilen haftalık günlerden biri mi?"}
    E -->|"hayır"| G["Bir sonraki güne geç"]
    E -->|"evet"| F{"gün tatil kümesinde mi?"}
    F -->|"evet"| G
    F -->|"hayır"| F2["Sayaç artır"]
    F2 --> G
    G --> D
    H --> I{"Hesaplanan sayı belgedeki staj gün sayısına eşit mi?"}
    I -->|"evet"| J["Sonuç: geçti"]
    I -->|"hayır"| K["Sonuç: uyuşmazlık, raporda göster"]
    J --> L(["Bitiş"])
    K --> L
```
