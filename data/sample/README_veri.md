# Veri paketi

Tüm veriler sentetiktir. Kayıtlar 26.11.2026 tarihine, 06:00-14:00 (UTC+3) aralığına aittir. Senaryo saati 14:05 (UTC+3).

| Dosya | İçerik |
|---|---|
| kaynak_a_telemetri.csv | Saha telemetrisi. Her kayıt 15 dakikalık bir aralığın ortalama brüt ve net gücüdür (MW). `interval_start` aralığın başlangıcıdır (UTC+3 ortak raporlama saati; tesisin yerel saati değildir). `ingested_at` kaydın merkezi sisteme ulaştığı andır. |
| kaynak_b_merkezi_rapor.csv | Merkezi raporlama. Her kayıt bir saatlik aralığın ortalama net gücüdür (kW). `interval_end_utc` aralığın bitişidir (UTC). Tesisler B koduyla gelir. |
| kaynak_c_tesis_referans.csv | Tesis, B kodu ve referans net kapasite (MW). |
| kaynak_c_plan.csv | Üretim planı: geçerlilik aralığına göre ortalama net güç hedefi (MW). `valid_from` dahil, `valid_to` hariçtir. |
| kaynak_d_olaylar.csv | Serbest metinli operasyon kayıtları (UTC+3). |
| kaynak_e_sayac.csv | Tesis çıkışındaki ihracat enerji sayacının saat başı kümülatif değeri (MWh). Sayaç yalnızca dışarı verilen enerjiyi sayar. |

Kaynakların hiçbiri için kesinleşmiş veya otoriter statü tanımlanmamıştır. Veri kalitesi, kayıt düzeltme kuralı, tolerans ve kaynak önceliği hakkında başka bilgi verilmemiştir.
