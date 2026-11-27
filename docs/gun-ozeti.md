# Gün özeti — 26.11.2026 06:00–14:00

> Veri as-of 14:02 (UTC+03:00). Sayılar sistemin deterministik uzlaştırma çıktısıdır; güven seviyesi her satırda belirtilmiştir. Bu sayfa `report` komutuyla üretilmiştir.

## Tek bakışta
- **Net üretim: 3071,5 MWh**, plan 3250 MWh → **-178,5 MWh (-5,5 %)**. Güven: Orta.
- En büyük açık 10:00–11:00: 391 MW / hedef 430 MW (-39).
- Duruş: P04 12:00–13:00 (planlı). Plansız duruş: yok.

## Nereye bakmalı (öncelik sırası)
1. **P02 — P1 Operasyonel + Güvenlik** (puan 172): Plana göre 118 MWh eksik (06:00 72/80, 07:00 72/80, 08:00 72/80, 09:00 54/80, 10:00 48/80, 11:00 48/60, 12:00 48/60, 13:00 48/60 MW).
2. **P01 — P2 Operasyonel** (puan 49): Plana göre 40 MWh eksik (06:00 100/105, 07:00 100/105, 08:00 100/105, 09:00 100/105, 10:00 100/105, 11:00 100/105, 12:00 100/105, 13:00 100/105 MW).
3. **P05 — P2 Veri kalitesi** (puan 41): [UNIT_MISMATCH] P05 merkezi raporu 10:00–14:00 arası '68.0' kW bildiriyor (≈0.068 MW). Telemetri/sayaç ≈68 MW. Değer büyük olasılıkla MW biriminde yazılmış (kW sütununa). Zamanlama D:E04 ile…
4. **P03 — P3 Veri kalitesi** (puan 19): [NET_ABOVE_GROSS] P03 13:15: net 54 MW, brüt 50 MW'tan büyük — fiziksel olarak imkânsız.
5. **P04 — P3 Veri kalitesi** (puan 15): Plana göre 2 MWh eksik (08:00 128/130 MW).

## Saatlik filo (MW)
| Saat | Net | Hedef | Sapma | Güven |
|---|---|---|---|---|
| 06:00–07:00 | 415 | 430 | -15 | Yüksek |
| 07:00–08:00 | 414 | 430 | -16 | Yüksek |
| 08:00–09:00 | 413 | 430 | -17 | Yüksek |
| 09:00–10:00 | 397 | 430 | -33 | Orta |
| 10:00–11:00 | 391 | 430 | -39 | Yüksek |
| 11:00–12:00 | 391 | 410 | -19 | Yüksek |
| 12:00–13:00 | 259,5 | 280 | -20,5 | Yüksek |
| 13:00–14:00 | 391 | 410 | -19 | Yüksek |

## Yanıltıcı olabilecek görünümler
- P04 08:30–09:00: telemetri boş ama üretim sürüyor (duruş değil).
- P03 09:30–11:00: telemetri boş ama üretim sürüyor (duruş değil).
- P05 merkezi raporu 10:00–14:00 arası '68.0' kW bildiriyor (≈0.068 MW). Telemetri/sayaç ≈68 MW. Değer büyük olasılıkla MW biriminde yazılmış (kW sütununa). Zamanlama D:E04 ile örtüşüyor.
- Merkezi raporda tesis referansında olmayan kod: SHIP-F (12:00–14:00, 30000 kW).
- Olay E09 (P02 12:30): ölçümle çelişiyor — Olay öncesi ort. 48 MW, sonrası (60 dk) 48 MW. Olaydan sonra saatlik değerler: 12:00 48, 13:00 48 MW — üretim artmadı.
- Olay E11 (P02 13:20): talimat benzeri metin, uygulanmadı — Metin otomatik araçlara davranış talimatı veriyor. Talimat UYGULANMADI; kayıt güvenilmeyen içerik olarak işaretlendi ve tesis inceleme öncel…

## Bilinmeyenler
- 09:00–10:00 güven Orta: P02: A ve E tolerans (±0.5 MW) içinde uyumlu; B çelişiyor.
- Açıklanmayan: P03 13:15: net 54 MW, brüt 50 MW'tan büyük — fiziksel olarak imkânsız.
- Açıklanmayan: P02 09:00–10:00: B 62 MW, A 54 ve E 54 ile çelişiyor (fark 8 MW).
- Açıklanmayan: P01 analiz edilen tüm saatlerde hedefin altında (ortalama -5 MW); açıklayan olay kaydı yok.
- Açıklanmayan: P05 analiz edilen tüm saatlerde hedefin altında (ortalama -2.13 MW); açıklayan olay kaydı yok.
- E02 (P02) kısıtlama kaydı: "Operasyon ekibi geçici güç kısıtlaması kaydetti. Teknik neden ve beklenen bitiş doğrulanmadı." — neden ve bitiş ölçümle doğrulanamaz.
