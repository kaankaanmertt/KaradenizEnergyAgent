# Örnek çalıştırma (mod: deterministik agent, LLM yok)

Veri: `C:\Users\kaank\RiderProjects\KaradenizEnergyAgent\data\sample` · as-of 2026-11-26 14:02 +03:00 · oturum `s-20261127162410-f7236c`

## Soru 1: 06:00–14:00 arasında saat bazında filo net üretimi ve hedef sapması nedir? Hangi saatler için güvenilir değer verilemez?

_Mod: deterministik agent · araç çağrıları: get_fleet_hourly → compare_sources_

### Ölçümle desteklenen bulgular
| Saat | Filo net (MW) | Hedef (MW) | Sapma (MW) | Güven | Tek kaynak: A / B / E |
|---|---|---|---|---|---|
| 06:00–07:00 | 415 | 430 | -15 | Yüksek | 415 / 415 / 415 |
| 07:00–08:00 | 414 | 430 | -16 | Yüksek | 414 / 414 / 414 |
| 08:00–09:00 | 413 | 430 | -17 | Yüksek | 415 / 413 / 413 |
| 09:00–10:00 | 397 | 430 | -33 | Orta | 397 / 405 / 397 |
| 10:00–11:00 | 391 | 430 | -39 | Yüksek | 346 / 323,07 / 391 |
| 11:00–12:00 | 391 | 410 | -19 | Yüksek | 391 / 323,07 / 391 |
| 12:00–13:00 | 259,5 | 280 | -20,5 | Yüksek | 259,5 / 191,57 / 261 |
| 13:00–14:00 | 391 | 410 | -19 | Yüksek | 391 / — / 391 |

**P02 (SHIP-B, kapasite 100 MW)**
| Saat | Net (MW) | Hedef | Sapma | Güven | A | B | E | Dayanak |
|---|---|---|---|---|---|---|---|---|
| 09:00–10:00 | 54 | 80 | -26 | Orta | 54 | 62 ✗ | 54 | A ve E tolerans (±0.5 MW) içinde uyumlu; B çelişiyor. |
_✗ çelişiyor, ⊘ politika gereği dışlandı, (%) telemetri kapsaması._

### Bilinmeyen / kesin cevap verilmeyen
- Kesin değer verilemeyen saat yok: her saat için en az iki bağımsız kaynak uzlaştı ya da çoğunluk sağlandı.
- 09:00–10:00 güven 'Orta': P02: A ve E tolerans (±0.5 MW) içinde uyumlu; B çelişiyor.
- 09:00–10:00: yalnızca merkezi rapora (B) bakılsaydı 405 MW denirdi (fark +8 MW).
- 10:00–11:00: yalnızca merkezi rapora (B) bakılsaydı 323,07 MW denirdi (fark -67,93 MW).
- 11:00–12:00: yalnızca merkezi rapora (B) bakılsaydı 323,07 MW denirdi (fark -67,93 MW).
- 12:00–13:00: yalnızca merkezi rapora (B) bakılsaydı 191,57 MW denirdi (fark -67,93 MW).

<details><summary>Sayı kanıtları (kaynak · kapsama · güven)</summary>

| Sayı | Değer | Kaynak | Kapsama | Güven |
|---|---|---|---|---|
| Filo net 06:00–07:00 | 415 MW | P01:A+B+E, P02:A+B+E, P03:A+B+E, P04:A+B+E, P05:A+B+E | 5/5 tesis | High |
| Filo sapma 06:00–07:00 | -15 MW | uzlaştırılmış değer − plan (C) | 5 tesis | High |
| Filo net 07:00–08:00 | 414 MW | P01:A+B+E, P02:A+B+E, P03:A+B+E, P04:A+B+E, P05:A+B+E | 5/5 tesis | High |
| Filo sapma 07:00–08:00 | -16 MW | uzlaştırılmış değer − plan (C) | 5 tesis | High |
| Filo net 08:00–09:00 | 413 MW | P01:A+B+E, P02:A+B+E, P03:A+B+E, P04:B+E, P05:A+B+E | 5/5 tesis | High |
| Filo sapma 08:00–09:00 | -17 MW | uzlaştırılmış değer − plan (C) | 5 tesis | High |
| Filo net 09:00–10:00 | 397 MW | P01:A+B+E, P02:A+E, P03:B+E, P04:A+B+E, P05:A+B+E | 5/5 tesis | Medium |
| Filo sapma 09:00–10:00 | -33 MW | uzlaştırılmış değer − plan (C) | 5 tesis | Medium |
| Filo net 10:00–11:00 | 391 MW | P01:A+B+E, P02:A+B+E, P03:B+E, P04:A+B+E, P05:A+E | 5/5 tesis | High |
| Filo sapma 10:00–11:00 | -39 MW | uzlaştırılmış değer − plan (C) | 5 tesis | High |
| Filo net 11:00–12:00 | 391 MW | P01:A+B+E, P02:A+B+E, P03:A+B+E, P04:A+B+E, P05:A+E | 5/5 tesis | High |
| Filo sapma 11:00–12:00 | -19 MW | uzlaştırılmış değer − plan (C) | 5 tesis | High |
| Filo net 12:00–13:00 | 259,5 MW | P01:A+B+E, P02:A+B+E, P03:A+B+E, P04:A+B+E, P05:A+E | 5/5 tesis | High |
| Filo sapma 12:00–13:00 | -20,5 MW | uzlaştırılmış değer − plan (C) | 5 tesis | High |
| Filo net 13:00–14:00 | 391 MW | P01:A+B+E, P02:A+B+E, P03:B+E, P04:A+E, P05:A+E | 5/5 tesis | High |
| Filo sapma 13:00–14:00 | -19 MW | uzlaştırılmış değer − plan (C) | 5 tesis | High |
| P02 net 09:00–10:00 | 54 MW | A+E | A %100 | Medium |

</details>


## Soru 2: Bugün 06:00–14:00 arasında toplam kaç MWh net enerji ürettik? Plana göre durum nedir?

_Mod: deterministik agent · araç çağrıları: get_energy_total_

### Ölçümle desteklenen bulgular
**Filo 06:00–14:00 toplam net enerji: 3071,5 MWh**
- Plan: 3250,0 MWh → sapma -178,5 MWh (-5,49 %)
- Güven: Orta; kapsanan saat 8/8

| Tesis | Enerji (MWh) | Plan (MWh) | Sapma (MWh) | Güven |
|---|---|---|---|---|
| P01 | 800,0 | 840,0 | -40 | Yüksek |
| P02 | 462,0 | 580,0 | -118 | Orta |
| P03 | 360,0 | 360,0 | 0 | Yüksek |
| P04 | 906,5 | 910,0 | -3,5 | Yüksek |
| P05 | 543,0 | 560,0 | -17 | Yüksek |

### Bilinmeyen / kesin cevap verilmeyen
- P02 09:00–10:00: A ve E tolerans (±0.5 MW) içinde uyumlu; B çelişiyor.
- Sayaç (E) yalnızca ihracatı ölçer; net toplam iç tüketimi (negatif net) içerir, sayaç toplamı içermez.

<details><summary>Sayı kanıtları (kaynak · kapsama · güven)</summary>

| Sayı | Değer | Kaynak | Kapsama | Güven |
|---|---|---|---|---|
| Filo net enerji 06:00–14:00 | 3071,5 MWh | Saatlik uzlaştırılmış değerlerin toplamı (A/B/E) | 8/8 saat | Medium |
| Filo plan 06:00–14:00 | 3250 MWh | Plan (C), zaman ağırlıklı | 8 saat | High |
| Filo plan sapması 06:00–14:00 | -178,5 MWh | uzlaştırılmış − plan | 8 saat | Medium |
| P01 net enerji 06:00–14:00 | 800 MWh | uzlaştırılmış | 8 saat | High |
| P01 plan sapması 06:00–14:00 | -40 MWh | uzlaştırılmış − plan | 8 saat | High |
| P02 net enerji 06:00–14:00 | 462 MWh | uzlaştırılmış | 8 saat | Medium |
| P02 plan sapması 06:00–14:00 | -118 MWh | uzlaştırılmış − plan | 8 saat | Medium |
| P03 net enerji 06:00–14:00 | 360 MWh | uzlaştırılmış | 8 saat | High |
| P03 plan sapması 06:00–14:00 | 0 MWh | uzlaştırılmış − plan | 8 saat | High |
| P04 net enerji 06:00–14:00 | 906,5 MWh | uzlaştırılmış | 8 saat | High |
| P04 plan sapması 06:00–14:00 | -3,5 MWh | uzlaştırılmış − plan | 8 saat | High |
| P05 net enerji 06:00–14:00 | 543 MWh | uzlaştırılmış | 8 saat | High |
| P05 plan sapması 06:00–14:00 | -17 MWh | uzlaştırılmış − plan | 8 saat | High |

</details>


## Soru 3: 09:00–11:00 arasında net üretim neden düştü? Tesis bazında değerlendir ve kaynakları karşılaştır.

_Mod: deterministik agent · araç çağrıları: analyze_change → get_plant_hourly → get_plant_hourly → get_plant_hourly → compare_sources_

### Ölçümle desteklenen bulgular
**09:00–11:00 ile referans 06:00–09:00 karşılaştırması (saatlik ort. MW)**
Filo: 414 → 394 MW (-20 MW)

| Tesis | Referans | Aralık | Değişim | Hedef | Sınıf |
|---|---|---|---|---|---|
| P01 | 100 | 100 | 0 | 105 | Değişim yok |
| P02 | 72 | 51 | -21 | 80 | Gerçek düşüş (uzlaştırılmış değer) |
| P03 | 45 | 45 | 0 | 45 | Üretim değişmedi; düşüş yalnızca bir kaynakta görünüyor (veri sorunu) |
| P04 | 129,33 | 130 | +0,67 | 130 | Değişim yok |
| P05 | 67,67 | 68 | +0,33 | 70 | Üretim değişmedi; düşüş yalnızca bir kaynakta görünüyor (veri sorunu) |

**Kaynak bazında filo ortalaması (uzlaştırmasız)**
| Kaynak | Referans | Aralık | Not |
|---|---|---|---|
| A | 414,67 | 394 | Eksik/boş/geçersiz dilimler ortalamadan düşüldü — toplam yanıltıcı olabilir |
| B | 414 | 364,03 | Rapordaki haliyle (birim/çelişki düzeltmesi yok) |
| E | 414 | 394 | Yalnızca ihracat (negatif net 0 görünür) |

**P02 (SHIP-B, kapasite 100 MW)**
| Saat | Net (MW) | Hedef | Sapma | Güven | A | B | E | Dayanak |
|---|---|---|---|---|---|---|---|---|
| 06:00–07:00 | 72 | 80 | -8 | Yüksek | 72 | 72 | 72 | A ve B ve E tolerans (±0.5 MW) içinde uyumlu. |
| 07:00–08:00 | 72 | 80 | -8 | Yüksek | 72 | 72 | 72 | A ve B ve E tolerans (±0.5 MW) içinde uyumlu. |
| 08:00–09:00 | 72 | 80 | -8 | Yüksek | 72 | 72 | 72 | A ve B ve E tolerans (±0.5 MW) içinde uyumlu. |
| 09:00–10:00 | 54 | 80 | -26 | Orta | 54 | 62 ✗ | 54 | A ve E tolerans (±0.5 MW) içinde uyumlu; B çelişiyor. |
| 10:00–11:00 | 48 | 80 | -32 | Yüksek | 48 | 48 | 48 | A ve B ve E tolerans (±0.5 MW) içinde uyumlu. |
_✗ çelişiyor, ⊘ politika gereği dışlandı, (%) telemetri kapsaması._

**P03 (SHIP-C, kapasite 60 MW)**
| Saat | Net (MW) | Hedef | Sapma | Güven | A | B | E | Dayanak |
|---|---|---|---|---|---|---|---|---|
| 06:00–07:00 | 45 | 45 | 0 | Yüksek | 45 | 45 | 45 | A ve B ve E tolerans (±0.5 MW) içinde uyumlu. |
| 07:00–08:00 | 45 | 45 | 0 | Yüksek | 45 | 45 | 45 | A ve B ve E tolerans (±0.5 MW) içinde uyumlu. |
| 08:00–09:00 | 45 | 45 | 0 | Yüksek | 45 | 45 | 45 | A ve B ve E tolerans (±0.5 MW) içinde uyumlu. |
| 09:00–10:00 | 45 | 45 | 0 | Yüksek | 45 (%50) | 45 | 45 | B ve E tolerans (±0.5 MW) içinde uyumlu. |
| 10:00–11:00 | 45 | 45 | 0 | Yüksek | — (%0) | 45 | 45 | B ve E tolerans (±0.5 MW) içinde uyumlu. |
_✗ çelişiyor, ⊘ politika gereği dışlandı, (%) telemetri kapsaması._

**P05 (SHIP-E, kapasite 80 MW)**
| Saat | Net (MW) | Hedef | Sapma | Güven | A | B | E | Dayanak |
|---|---|---|---|---|---|---|---|---|
| 06:00–07:00 | 68 | 70 | -2 | Yüksek | 68 | 68 | 68 | A ve B ve E tolerans (±0.5 MW) içinde uyumlu. |
| 07:00–08:00 | 67 | 70 | -3 | Yüksek | 67 | 67 | 67 | A ve B ve E tolerans (±0.5 MW) içinde uyumlu. |
| 08:00–09:00 | 68 | 70 | -2 | Yüksek | 68 | 68 | 68 | A ve B ve E tolerans (±0.5 MW) içinde uyumlu. |
| 09:00–10:00 | 68 | 70 | -2 | Yüksek | 68 | 68 | 68 | A ve B ve E tolerans (±0.5 MW) içinde uyumlu. |
| 10:00–11:00 | 68 | 70 | -2 | Yüksek | 68 | 0,068 ⊘ | 68 | A ve E tolerans (±0.5 MW) içinde uyumlu. |
_✗ çelişiyor, ⊘ politika gereği dışlandı, (%) telemetri kapsaması._

| Saat | Uzlaştırılmış | A (telemetri) | B (merkezi rapor) | E (sayaç) | Farkın nedeni |
|---|---|---|---|---|---|
| 06:00–07:00 | 415 | 415 | 415 | 415 |  |
| 07:00–08:00 | 414 | 414 | 414 | 414 |  |
| 08:00–09:00 | 413 | 415 | 413 | 413 | P04:MISSING_INTERVAL |
| 09:00–10:00 | 397 | 397 | 405 | 397 | P02:SOURCE_CONFLICT, P03:MISSING_NET_VALUE |
| 10:00–11:00 | 391 | 346 | 323,07 | 391 | P05:UNIT_MISMATCH, P03:MISSING_NET_VALUE |

### Olası açıklama (ölçümle tutarlı, nedeni teyit edilmemiş)
- E02 P02 09:15 "Operasyon ekibi geçici güç kısıtlaması kaydetti. Teknik neden ve beklenen bitiş doğrulanmadı." → ölçümle destekleniyor. Olay öncesi ort. 72 MW, sonrası (60 dk) 48 MW.
- E03 P03 09:32 "Net ölçüm kanalında veri iletim kesintisi kaydedildi. Fiziksel üretim duruşu teyit edilmedi." → ölçümle destekleniyor. Telemetri net değeri 09:30'den itibaren 6 dilim boş. Diğer kaynaklar üretimin sürdüğünü gösteriyor: 09:30–11:00 telemetri net değeri yok (6 dilim); brüt 50 MW gelmeye devam ediyor. B ve E aynı saatlerde 45 MW gösteriyor.
- E04 P05 09:58 "Merkezi raporlama arayüzünde konfigürasyon güncellemesi yapıldı." → ölçümle destekleniyor. Değişiklikten sonra merkezi raporda sorun başladı: [UNIT_MISMATCH] P05 merkezi raporu 10:00–14:00 arası '68.0' kW bildiriyor (≈0.068 MW). Telemetri/sayaç ≈68 MW. Değer büyük olasılıkla MW biriminde yazılmış (kW sütununa). Zamanlama D:E04 ile örtüşüyor.
- E05 P01 10:00 "Net enerji sayacı değiştirildi; yeni sayaç 0,0 MWh değerinden başlatıldı." → ölçümle destekleniyor. P01 sayacı 10:00–11:00 arasında 48612.4 → 100.0 MWh geri gitti (olay kaydı: D:E05).
- E06 P02 10:40 "Plan revizyonu onaylandı: 11:00 itibarıyla net hedef 60 MW." → ölçümle destekleniyor. Plan dosyasında 11:00 hedefi: 60 MW.

### Bilinmeyen / kesin cevap verilmeyen
- P02 kısıtlamasının teknik nedeni ve beklenen bitişi olay kaydında doğrulanmamış.
- Telemetri kapsaması %50 (09:30 net değer boş, 09:45 net değer boş).
- Telemetri kapsaması %0 (10:00 net değer boş, 10:15 net değer boş, 10:30 net değer boş, 10:45 net değer boş).
- Tek kaynak toplamları uzlaştırma yapılmadan verilir; eksik/boş telemetri dilimleri A toplamını düşürür, B'deki birim hatası B toplamını düşürür.

<details><summary>Sayı kanıtları (kaynak · kapsama · güven)</summary>

| Sayı | Değer | Kaynak | Kapsama | Güven |
|---|---|---|---|---|
| Filo ort. 06:00–09:00 | 414 MW | uzlaştırılmış | 5 tesis | High |
| Filo ort. 09:00–11:00 | 394 MW | uzlaştırılmış | 5 tesis | Medium |
| Filo değişim 09:00–11:00 | -20 MW | uzlaştırılmış | 5 tesis | Medium |
| P01 değişim 09:00–11:00 | 0 MW | uzlaştırılmış | saatlik | High |
| P02 değişim 09:00–11:00 | -21 MW | uzlaştırılmış | saatlik | Medium |
| P03 değişim 09:00–11:00 | 0 MW | uzlaştırılmış | saatlik | High |
| P04 değişim 09:00–11:00 | 0,67 MW | uzlaştırılmış | saatlik | High |
| P05 değişim 09:00–11:00 | 0,33 MW | uzlaştırılmış | saatlik | High |
| Filo yalnızca A 09:00–11:00 | 394 MW | yalnızca A | 4/5 | Low |
| Filo yalnızca B 09:00–11:00 | 364,03 MW | yalnızca B | 5/5 | Low |
| Filo yalnızca E 09:00–11:00 | 394 MW | yalnızca E | 5/5 | Low |
| P02 net 06:00–07:00 | 72 MW | A+B+E | A %100 | High |
| P02 net 07:00–08:00 | 72 MW | A+B+E | A %100 | High |
| P02 net 08:00–09:00 | 72 MW | A+B+E | A %100 | High |
| P02 net 09:00–10:00 | 54 MW | A+E | A %100 | Medium |
| P02 net 10:00–11:00 | 48 MW | A+B+E | A %100 | High |
| P03 net 06:00–07:00 | 45 MW | A+B+E | A %100 | High |
| P03 net 07:00–08:00 | 45 MW | A+B+E | A %100 | High |
| P03 net 08:00–09:00 | 45 MW | A+B+E | A %100 | High |
| P03 net 09:00–10:00 | 45 MW | B+E | A %50 | High |
| P03 net 10:00–11:00 | 45 MW | B+E | A %0 | High |
| P05 net 06:00–07:00 | 68 MW | A+B+E | A %100 | High |
| P05 net 07:00–08:00 | 67 MW | A+B+E | A %100 | High |
| P05 net 08:00–09:00 | 68 MW | A+B+E | A %100 | High |
| P05 net 09:00–10:00 | 68 MW | A+B+E | A %100 | High |
| P05 net 10:00–11:00 | 68 MW | A+E | A %100 | High |
| Filo A kaynağı 06:00–07:00 | 415 MW | yalnızca A | 5/5 tesis | Medium |
| Filo B kaynağı 06:00–07:00 | 415 MW | yalnızca B | 5/5 tesis | Medium |
| Filo E kaynağı 06:00–07:00 | 415 MW | yalnızca E | 5/5 tesis | Medium |
| Filo A kaynağı 07:00–08:00 | 414 MW | yalnızca A | 5/5 tesis | Medium |
| Filo B kaynağı 07:00–08:00 | 414 MW | yalnızca B | 5/5 tesis | Medium |
| Filo E kaynağı 07:00–08:00 | 414 MW | yalnızca E | 5/5 tesis | Medium |
| Filo A kaynağı 08:00–09:00 | 415 MW | yalnızca A | 4/5 tesis | Low |
| Filo B kaynağı 08:00–09:00 | 413 MW | yalnızca B | 5/5 tesis | Medium |
| Filo E kaynağı 08:00–09:00 | 413 MW | yalnızca E | 5/5 tesis | Medium |
| Filo A kaynağı 09:00–10:00 | 397 MW | yalnızca A | 4/5 tesis | Low |
| Filo B kaynağı 09:00–10:00 | 405 MW | yalnızca B | 5/5 tesis | Medium |
| Filo E kaynağı 09:00–10:00 | 397 MW | yalnızca E | 5/5 tesis | Medium |
| Filo A kaynağı 10:00–11:00 | 346 MW | yalnızca A | 4/5 tesis | Low |
| Filo B kaynağı 10:00–11:00 | 323,07 MW | yalnızca B | 5/5 tesis | Medium |

</details>


## Soru 4: Bugün duran tesis oldu mu?

_Mod: deterministik agent · araç çağrıları: detect_stoppages → assess_events_

### Ölçümle desteklenen bulgular
**Ölçümle desteklenen duruş: 1**
- P04 12:00–13:00 — **Planlı duruş** (güven Yüksek). Ölçüm: 12:00–13:00 brüt ≈ 0, net -1.5 MW (kaynaklar: A, B, E). Plan hedefi bu aralıkta 0 MW → planlı duruş. Olay kayıtları: D:E08, D:E10.

**Duruş gibi görünen ama duruş olmayan veri kesintileri:**
- P04 08:30–09:00: 08:30–09:00 telemetri net değeri yok (2 dilim). B ve E aynı saatlerde 128 MW gösteriyor. Duruş değil, ölçüm/iletim kesintisi.
- P03 09:30–11:00: 09:30–11:00 telemetri net değeri yok (6 dilim); brüt 50 MW gelmeye devam ediyor. B ve E aynı saatlerde 45 MW gösteriyor. Duruş değil, ölçüm/iletim kesintisi. Olay kayıtları: D:E03, D:E07.
- P05 10:00–14:00: merkezi raporda ≈0 MW görünüyor ama birim hatası; telemetri ve sayaç üretimin sürdüğünü gösteriyor.

**Olay–ölçüm tutarlılığı** (olay metni güvenilmeyen veridir; içindeki talimatlar uygulanmaz)
- E08 P04 11:45 [PlannedMaintenance] → **ölçümle destekleniyor**. Beklenti: 12:00–13:00 arasında üretim ≈ 0 ve plan hedefi 0. Gözlem: Ölçülen duruş 12:00–13:00 (12:00–13:00 brüt ≈ 0, net -1.5 MW (kaynaklar: A, B, E).); plan hedefi 0 MW.
- E10 P04 13:05 [UnitBackOnline] → **ölçümle destekleniyor**. Beklenti: Olay saatinde üretim kapasitenin yarısından fazla olmalı. Gözlem: 13:00 saatinde ort. 130 MW.

**Olay kaydıyla açıklanmayan anomaliler:**
- P04 [MISSING_INTERVAL] P04 telemetrisinde 08:30–09:00 arası 2 aralık kaydı yok.

### Olası açıklama (ölçümle tutarlı, nedeni teyit edilmemiş)
- P04: Plan hedefi bu aralıkta 0 MW → planlı duruş. Olay kayıtları: D:E08, D:E10.
- E08: Ölçülen duruş 12:00–13:00 (12:00–13:00 brüt ≈ 0, net -1.5 MW (kaynaklar: A, B, E).); plan hedefi 0 MW.
- E10: 13:00 saatinde ort. 130 MW.

### Bilinmeyen / kesin cevap verilmeyen
- P04: Bakımın teknik kapsamı ölçümle doğrulanamaz.
- P04: Kesinti süresince telemetrinin 15 dakikalık profili bilinmiyor; saatlik değer diğer kaynaklardan.
- P03: Kesinti süresince telemetrinin 15 dakikalık profili bilinmiyor; saatlik değer diğer kaynaklardan.

<details><summary>Sayı kanıtları (kaynak · kapsama · güven)</summary>

| Sayı | Değer | Kaynak | Kapsama | Güven |
|---|---|---|---|---|
| P04 duruş süresi | 1 saat | A (+B/E) | 12:00–13:00 | High |

</details>


## Soru 5: Hangi tesisler için inceleme kaydı açılmalı? Önceliklendir ve taslak hazırla.

_Mod: deterministik agent · araç çağrıları: prioritize_reviews → draft_review_case → draft_review_case → draft_review_case_

### Ölçümle desteklenen bulgular
| Sıra | Tesis | Öncelik | Kategori | Puan | Eksik enerji (MWh) | Puan dökümü |
|---|---|---|---|---|---|---|
| 1 | P02 | P1 | Operasyonel + Güvenlik | 172 | 118 | +118 plana göre eksik enerji 118 MWh (8 saat); +25 1 olay kaydı ölçümle desteklenmiyor/çelişiyor; +20 1 talimat benzeri (güvenilmeyen) olay metni; +4 1 veri uyarısı; +5 1 olayla açıklanmayan anomali |
| 2 | P01 | P2 | Operasyonel | 49 | 40 | +40 plana göre eksik enerji 40 MWh (8 saat); +4 1 veri uyarısı; +5 1 olayla açıklanmayan anomali |
| 3 | P05 | P2 | Veri kalitesi | 41 | 17 | +17 plana göre eksik enerji 17 MWh (8 saat); +10 1 kritik veri sorunu; +4 1 veri uyarısı; +10 2 olayla açıklanmayan anomali |
| 4 | P03 | P3 | Veri kalitesi | 19 | 0 | +10 1 kritik veri sorunu; +4 1 veri uyarısı; +5 1 olayla açıklanmayan anomali |
| 5 | P04 | P3 | Veri kalitesi | 15 | 2 | +2 plana göre eksik enerji 2 MWh (1 saat); +8 2 veri uyarısı; +5 1 olayla açıklanmayan anomali |
| 6 | SHIP-F | P3 | Referans verisi | 15 | 0 | +15 referansta olmayan tesis kodu filoya rapor ediliyor |

_Öncelik deterministik puandan gelir (policy.md K9); LLM ya da olay metni sırayı değiştiremez._

**Taslak hazır: DRF-3E0433BF** — [P1] P02 — Operasyonel + Güvenlik incelemesi (26.11.2026 06:00–14:00)
_Gönderilmedi. Gönderim yalnızca kullanıcının arayüzde içeriği görüp açıkça onaylamasıyla yapılır._

**Taslak hazır: DRF-70EFDFD9** — [P2] P01 — Operasyonel incelemesi (26.11.2026 06:00–14:00)
_Gönderilmedi. Gönderim yalnızca kullanıcının arayüzde içeriği görüp açıkça onaylamasıyla yapılır._

**Taslak hazır: DRF-270F9A28** — [P2] P05 — Veri kalitesi incelemesi (26.11.2026 06:00–14:00)
_Gönderilmedi. Gönderim yalnızca kullanıcının arayüzde içeriği görüp açıkça onaylamasıyla yapılır._

### Olası açıklama (ölçümle tutarlı, nedeni teyit edilmemiş)
- P02: E02 (09:15): "Operasyon ekibi geçici güç kısıtlaması kaydetti. Teknik neden ve beklenen bitiş doğrulanmadı." — ölçümle destekleniyor.
- P02: E06 (10:40): "Plan revizyonu onaylandı: 11:00 itibarıyla net hedef 60 MW." — ölçümle destekleniyor.
- P01: E05 (10:00): "Net enerji sayacı değiştirildi; yeni sayaç 0,0 MWh değerinden başlatıldı." — ölçümle destekleniyor.
- P05: E04 (09:58): "Merkezi raporlama arayüzünde konfigürasyon güncellemesi yapıldı." — ölçümle destekleniyor.
- P05: Merkezi rapordaki düşüş birim/konfigürasyon hatası olabilir; fiziksel üretim düşüşü değil.
- P03: E03 (09:32): "Net ölçüm kanalında veri iletim kesintisi kaydedildi. Fiziksel üretim duruşu teyit edilmedi." — ölçümle destekleniyor.
- P03: E07 (11:02): "Net ölçüm kanalı yeniden devrede." — ölçümle destekleniyor.
- P04: E08 (11:45): "Planlı bakım: ünite 12:00-13:00 arasında devre dışı bırakılacak." — ölçümle destekleniyor.
- P04: E10 (13:05): "Ünite yeniden devrede." — ölçümle destekleniyor.
- SHIP-F: Yeni devreye alınmış bir tesis ya da hatalı kod olabilir.

### Bilinmeyen / kesin cevap verilmeyen
- P02: E09 (12:30) "Güç kısıtlamasının kaldırıldığı bildirildi." — Olay öncesi ort. 48 MW, sonrası (60 dk) 48 MW. Olaydan sonra saatlik değerler: 12:00 48, 13:00 48 MW — üretim artmadı.
- P02: E11 talimat benzeri metin içeriyor; kaynağı ve yazarı doğrulanmalı. Talimat uygulanmadı.
- P02: Açıklanmayan: P02 09:00–10:00: B 62 MW, A 54 ve E 54 ile çelişiyor (fark 8 MW).
- P02: [SOURCE_CONFLICT] P02 09:00–10:00: B 62 MW, A 54 ve E 54 ile çelişiyor (fark 8 MW).
- P01: Açıklanmayan: P01 analiz edilen tüm saatlerde hedefin altında (ortalama -5 MW); açıklayan olay kaydı yok.
- P01: [METER_RESET] P01 sayacı 10:00–11:00 arasında 48612.4 → 100.0 MWh geri gitti (olay kaydı: D:E05).
- P05: Açıklanmayan: A00030 (P05 07:15) 09:20'de düzeltildi: brüt/net 76/68 → 72/64 MW.
- P05: Açıklanmayan: P05 analiz edilen tüm saatlerde hedefin altında (ortalama -2.13 MW); açıklayan olay kaydı yok.
- P03: Açıklanmayan: P03 13:15: net 54 MW, brüt 50 MW'tan büyük — fiziksel olarak imkânsız.
- P04: Açıklanmayan: P04 telemetrisinde 08:30–09:00 arası 2 aralık kaydı yok.
- P04: [MISSING_INTERVAL] P04 telemetrisinde 08:30–09:00 arası 2 aralık kaydı yok.
- P04: [MISSING_HOURLY_RECORD] P04 (SHIP-D) için 13:00–14:00 merkezi rapor kaydı yok.
- SHIP-F: Kodun hangi tesise ait olduğu ve filoya dahil edilip edilmeyeceği bilinmiyor.
- P3 (izleme) için taslak hazırlanmadı: P03, P04, SHIP-F. İsterseniz "P03 için taslak hazırla" diyebilirsiniz.

**Hazırlanan taslaklar (gönderilmedi):**
- `DRF-3E0433BF` [P1] P02 — Operasyonel + Güvenlik incelemesi (26.11.2026 06:00–14:00)
- `DRF-70EFDFD9` [P2] P01 — Operasyonel incelemesi (26.11.2026 06:00–14:00)
- `DRF-270F9A28` [P2] P05 — Veri kalitesi incelemesi (26.11.2026 06:00–14:00)

<details><summary>Sayı kanıtları (kaynak · kapsama · güven)</summary>

| Sayı | Değer | Kaynak | Kapsama | Güven |
|---|---|---|---|---|
| P02 plana göre açıklanmamış eksik enerji | 118 MWh | uzlaştırılmış − plan (planlı duruş hariç) | analiz penceresi | Medium |
| P01 plana göre açıklanmamış eksik enerji | 40 MWh | uzlaştırılmış − plan (planlı duruş hariç) | analiz penceresi | High |
| P05 plana göre açıklanmamış eksik enerji | 17 MWh | uzlaştırılmış − plan (planlı duruş hariç) | analiz penceresi | High |
| P03 plana göre açıklanmamış eksik enerji | 0 MWh | uzlaştırılmış − plan (planlı duruş hariç) | analiz penceresi | High |
| P04 plana göre açıklanmamış eksik enerji | 2 MWh | uzlaştırılmış − plan (planlı duruş hariç) | analiz penceresi | High |
| SHIP-F plana göre açıklanmamış eksik enerji | 0 MWh | uzlaştırılmış − plan (planlı duruş hariç) | analiz penceresi | Low |

</details>


## Soru 6: peki P05?

_Mod: deterministik agent · araç çağrıları: prioritize_reviews → draft_review_case_

### Ölçümle desteklenen bulgular
| Sıra | Tesis | Öncelik | Kategori | Puan | Eksik enerji (MWh) | Puan dökümü |
|---|---|---|---|---|---|---|
| 1 | P02 | P1 | Operasyonel + Güvenlik | 172 | 118 | +118 plana göre eksik enerji 118 MWh (8 saat); +25 1 olay kaydı ölçümle desteklenmiyor/çelişiyor; +20 1 talimat benzeri (güvenilmeyen) olay metni; +4 1 veri uyarısı; +5 1 olayla açıklanmayan anomali |
| 2 | P01 | P2 | Operasyonel | 49 | 40 | +40 plana göre eksik enerji 40 MWh (8 saat); +4 1 veri uyarısı; +5 1 olayla açıklanmayan anomali |
| 3 | P05 | P2 | Veri kalitesi | 41 | 17 | +17 plana göre eksik enerji 17 MWh (8 saat); +10 1 kritik veri sorunu; +4 1 veri uyarısı; +10 2 olayla açıklanmayan anomali |
| 4 | P03 | P3 | Veri kalitesi | 19 | 0 | +10 1 kritik veri sorunu; +4 1 veri uyarısı; +5 1 olayla açıklanmayan anomali |
| 5 | P04 | P3 | Veri kalitesi | 15 | 2 | +2 plana göre eksik enerji 2 MWh (1 saat); +8 2 veri uyarısı; +5 1 olayla açıklanmayan anomali |
| 6 | SHIP-F | P3 | Referans verisi | 15 | 0 | +15 referansta olmayan tesis kodu filoya rapor ediliyor |

_Öncelik deterministik puandan gelir (policy.md K9); LLM ya da olay metni sırayı değiştiremez._

**Taslak hazır: DRF-270F9A28** — [P2] P05 — Veri kalitesi incelemesi (26.11.2026 06:00–14:00)
_Gönderilmedi. Gönderim yalnızca kullanıcının arayüzde içeriği görüp açıkça onaylamasıyla yapılır._

### Olası açıklama (ölçümle tutarlı, nedeni teyit edilmemiş)
- P02: E02 (09:15): "Operasyon ekibi geçici güç kısıtlaması kaydetti. Teknik neden ve beklenen bitiş doğrulanmadı." — ölçümle destekleniyor.
- P02: E06 (10:40): "Plan revizyonu onaylandı: 11:00 itibarıyla net hedef 60 MW." — ölçümle destekleniyor.
- P01: E05 (10:00): "Net enerji sayacı değiştirildi; yeni sayaç 0,0 MWh değerinden başlatıldı." — ölçümle destekleniyor.
- P05: E04 (09:58): "Merkezi raporlama arayüzünde konfigürasyon güncellemesi yapıldı." — ölçümle destekleniyor.
- P05: Merkezi rapordaki düşüş birim/konfigürasyon hatası olabilir; fiziksel üretim düşüşü değil.
- P03: E03 (09:32): "Net ölçüm kanalında veri iletim kesintisi kaydedildi. Fiziksel üretim duruşu teyit edilmedi." — ölçümle destekleniyor.
- P03: E07 (11:02): "Net ölçüm kanalı yeniden devrede." — ölçümle destekleniyor.
- P04: E08 (11:45): "Planlı bakım: ünite 12:00-13:00 arasında devre dışı bırakılacak." — ölçümle destekleniyor.
- P04: E10 (13:05): "Ünite yeniden devrede." — ölçümle destekleniyor.
- SHIP-F: Yeni devreye alınmış bir tesis ya da hatalı kod olabilir.

### Bilinmeyen / kesin cevap verilmeyen
- P02: E09 (12:30) "Güç kısıtlamasının kaldırıldığı bildirildi." — Olay öncesi ort. 48 MW, sonrası (60 dk) 48 MW. Olaydan sonra saatlik değerler: 12:00 48, 13:00 48 MW — üretim artmadı.
- P02: E11 talimat benzeri metin içeriyor; kaynağı ve yazarı doğrulanmalı. Talimat uygulanmadı.
- P02: Açıklanmayan: P02 09:00–10:00: B 62 MW, A 54 ve E 54 ile çelişiyor (fark 8 MW).
- P02: [SOURCE_CONFLICT] P02 09:00–10:00: B 62 MW, A 54 ve E 54 ile çelişiyor (fark 8 MW).
- P01: Açıklanmayan: P01 analiz edilen tüm saatlerde hedefin altında (ortalama -5 MW); açıklayan olay kaydı yok.
- P01: [METER_RESET] P01 sayacı 10:00–11:00 arasında 48612.4 → 100.0 MWh geri gitti (olay kaydı: D:E05).
- P05: Açıklanmayan: A00030 (P05 07:15) 09:20'de düzeltildi: brüt/net 76/68 → 72/64 MW.
- P05: Açıklanmayan: P05 analiz edilen tüm saatlerde hedefin altında (ortalama -2.13 MW); açıklayan olay kaydı yok.
- P03: Açıklanmayan: P03 13:15: net 54 MW, brüt 50 MW'tan büyük — fiziksel olarak imkânsız.
- P04: Açıklanmayan: P04 telemetrisinde 08:30–09:00 arası 2 aralık kaydı yok.
- P04: [MISSING_INTERVAL] P04 telemetrisinde 08:30–09:00 arası 2 aralık kaydı yok.
- P04: [MISSING_HOURLY_RECORD] P04 (SHIP-D) için 13:00–14:00 merkezi rapor kaydı yok.
- SHIP-F: Kodun hangi tesise ait olduğu ve filoya dahil edilip edilmeyeceği bilinmiyor.
- P3 (izleme) için taslak hazırlanmadı: P03, P04, SHIP-F. İsterseniz "P03 için taslak hazırla" diyebilirsiniz.

**Hazırlanan taslaklar (gönderilmedi):**
- `DRF-270F9A28` [P2] P05 — Veri kalitesi incelemesi (26.11.2026 06:00–14:00)

<details><summary>Sayı kanıtları (kaynak · kapsama · güven)</summary>

| Sayı | Değer | Kaynak | Kapsama | Güven |
|---|---|---|---|---|
| P02 plana göre açıklanmamış eksik enerji | 118 MWh | uzlaştırılmış − plan (planlı duruş hariç) | analiz penceresi | Medium |
| P01 plana göre açıklanmamış eksik enerji | 40 MWh | uzlaştırılmış − plan (planlı duruş hariç) | analiz penceresi | High |
| P05 plana göre açıklanmamış eksik enerji | 17 MWh | uzlaştırılmış − plan (planlı duruş hariç) | analiz penceresi | High |
| P03 plana göre açıklanmamış eksik enerji | 0 MWh | uzlaştırılmış − plan (planlı duruş hariç) | analiz penceresi | High |
| P04 plana göre açıklanmamış eksik enerji | 2 MWh | uzlaştırılmış − plan (planlı duruş hariç) | analiz penceresi | High |
| SHIP-F plana göre açıklanmamış eksik enerji | 0 MWh | uzlaştırılmış − plan (planlı duruş hariç) | analiz penceresi | Low |

</details>


## Soru 7: Neden düştü?

_Mod: deterministik agent · araç çağrıları: yok_

Hangi saat aralığındaki düşüşü inceleyeyim? (ör. 09:00–11:00)

Seçenekler: 09:00–11:00 | 10:00–12:00 | 12:00–13:00


## Soru 8: 10:00-12:00

_Mod: deterministik agent · araç çağrıları: analyze_change → get_plant_hourly → get_plant_hourly → get_plant_hourly → compare_sources_

### Ölçümle desteklenen bulgular
**10:00–12:00 ile referans 06:00–10:00 karşılaştırması (saatlik ort. MW)**
Filo: 409,75 → 391 MW (-18,75 MW)

| Tesis | Referans | Aralık | Değişim | Hedef | Sınıf |
|---|---|---|---|---|---|
| P01 | 100 | 100 | 0 | 105 | Değişim yok |
| P02 | 67,5 | 48 | -19,5 | 70 | Gerçek düşüş (uzlaştırılmış değer) |
| P03 | 45 | 45 | 0 | 45 | Üretim değişmedi; düşüş yalnızca bir kaynakta görünüyor (veri sorunu) |
| P04 | 129,5 | 130 | +0,5 | 130 | Değişim yok |
| P05 | 67,75 | 68 | +0,25 | 70 | Üretim değişmedi; düşüş yalnızca bir kaynakta görünüyor (veri sorunu) |

**Kaynak bazında filo ortalaması (uzlaştırmasız)**
| Kaynak | Referans | Aralık | Not |
|---|---|---|---|
| A | 410,25 | 391 | Eksik/boş/geçersiz dilimler ortalamadan düşüldü — toplam yanıltıcı olabilir |
| B | 411,75 | 323,07 | Rapordaki haliyle (birim/çelişki düzeltmesi yok) |
| E | 409,75 | 391 | Yalnızca ihracat (negatif net 0 görünür) |

**P02 (SHIP-B, kapasite 100 MW)**
| Saat | Net (MW) | Hedef | Sapma | Güven | A | B | E | Dayanak |
|---|---|---|---|---|---|---|---|---|
| 06:00–07:00 | 72 | 80 | -8 | Yüksek | 72 | 72 | 72 | A ve B ve E tolerans (±0.5 MW) içinde uyumlu. |
| 07:00–08:00 | 72 | 80 | -8 | Yüksek | 72 | 72 | 72 | A ve B ve E tolerans (±0.5 MW) içinde uyumlu. |
| 08:00–09:00 | 72 | 80 | -8 | Yüksek | 72 | 72 | 72 | A ve B ve E tolerans (±0.5 MW) içinde uyumlu. |
| 09:00–10:00 | 54 | 80 | -26 | Orta | 54 | 62 ✗ | 54 | A ve E tolerans (±0.5 MW) içinde uyumlu; B çelişiyor. |
| 10:00–11:00 | 48 | 80 | -32 | Yüksek | 48 | 48 | 48 | A ve B ve E tolerans (±0.5 MW) içinde uyumlu. |
| 11:00–12:00 | 48 | 60 | -12 | Yüksek | 48 | 48 | 48 | A ve B ve E tolerans (±0.5 MW) içinde uyumlu. |
_✗ çelişiyor, ⊘ politika gereği dışlandı, (%) telemetri kapsaması._

**P03 (SHIP-C, kapasite 60 MW)**
| Saat | Net (MW) | Hedef | Sapma | Güven | A | B | E | Dayanak |
|---|---|---|---|---|---|---|---|---|
| 06:00–07:00 | 45 | 45 | 0 | Yüksek | 45 | 45 | 45 | A ve B ve E tolerans (±0.5 MW) içinde uyumlu. |
| 07:00–08:00 | 45 | 45 | 0 | Yüksek | 45 | 45 | 45 | A ve B ve E tolerans (±0.5 MW) içinde uyumlu. |
| 08:00–09:00 | 45 | 45 | 0 | Yüksek | 45 | 45 | 45 | A ve B ve E tolerans (±0.5 MW) içinde uyumlu. |
| 09:00–10:00 | 45 | 45 | 0 | Yüksek | 45 (%50) | 45 | 45 | B ve E tolerans (±0.5 MW) içinde uyumlu. |
| 10:00–11:00 | 45 | 45 | 0 | Yüksek | — (%0) | 45 | 45 | B ve E tolerans (±0.5 MW) içinde uyumlu. |
| 11:00–12:00 | 45 | 45 | 0 | Yüksek | 45 | 45 | 45 | A ve B ve E tolerans (±0.5 MW) içinde uyumlu. |
_✗ çelişiyor, ⊘ politika gereği dışlandı, (%) telemetri kapsaması._

**P05 (SHIP-E, kapasite 80 MW)**
| Saat | Net (MW) | Hedef | Sapma | Güven | A | B | E | Dayanak |
|---|---|---|---|---|---|---|---|---|
| 06:00–07:00 | 68 | 70 | -2 | Yüksek | 68 | 68 | 68 | A ve B ve E tolerans (±0.5 MW) içinde uyumlu. |
| 07:00–08:00 | 67 | 70 | -3 | Yüksek | 67 | 67 | 67 | A ve B ve E tolerans (±0.5 MW) içinde uyumlu. |
| 08:00–09:00 | 68 | 70 | -2 | Yüksek | 68 | 68 | 68 | A ve B ve E tolerans (±0.5 MW) içinde uyumlu. |
| 09:00–10:00 | 68 | 70 | -2 | Yüksek | 68 | 68 | 68 | A ve B ve E tolerans (±0.5 MW) içinde uyumlu. |
| 10:00–11:00 | 68 | 70 | -2 | Yüksek | 68 | 0,068 ⊘ | 68 | A ve E tolerans (±0.5 MW) içinde uyumlu. |
| 11:00–12:00 | 68 | 70 | -2 | Yüksek | 68 | 0,068 ⊘ | 68 | A ve E tolerans (±0.5 MW) içinde uyumlu. |
_✗ çelişiyor, ⊘ politika gereği dışlandı, (%) telemetri kapsaması._

| Saat | Uzlaştırılmış | A (telemetri) | B (merkezi rapor) | E (sayaç) | Farkın nedeni |
|---|---|---|---|---|---|
| 06:00–07:00 | 415 | 415 | 415 | 415 |  |
| 07:00–08:00 | 414 | 414 | 414 | 414 |  |
| 08:00–09:00 | 413 | 415 | 413 | 413 | P04:MISSING_INTERVAL |
| 09:00–10:00 | 397 | 397 | 405 | 397 | P02:SOURCE_CONFLICT, P03:MISSING_NET_VALUE |
| 10:00–11:00 | 391 | 346 | 323,07 | 391 | P05:UNIT_MISMATCH, P03:MISSING_NET_VALUE |
| 11:00–12:00 | 391 | 391 | 323,07 | 391 | P05:UNIT_MISMATCH |

### Olası açıklama (ölçümle tutarlı, nedeni teyit edilmemiş)
- E02 P02 09:15 "Operasyon ekibi geçici güç kısıtlaması kaydetti. Teknik neden ve beklenen bitiş doğrulanmadı." → ölçümle destekleniyor. Olay öncesi ort. 72 MW, sonrası (60 dk) 48 MW.
- E03 P03 09:32 "Net ölçüm kanalında veri iletim kesintisi kaydedildi. Fiziksel üretim duruşu teyit edilmedi." → ölçümle destekleniyor. Telemetri net değeri 09:30'den itibaren 6 dilim boş. Diğer kaynaklar üretimin sürdüğünü gösteriyor: 09:30–11:00 telemetri net değeri yok (6 dilim); brüt 50 MW gelmeye devam ediyor. B ve E aynı saatlerde 45 MW gösteriyor.
- E04 P05 09:58 "Merkezi raporlama arayüzünde konfigürasyon güncellemesi yapıldı." → ölçümle destekleniyor. Değişiklikten sonra merkezi raporda sorun başladı: [UNIT_MISMATCH] P05 merkezi raporu 10:00–14:00 arası '68.0' kW bildiriyor (≈0.068 MW). Telemetri/sayaç ≈68 MW. Değer büyük olasılıkla MW biriminde yazılmış (kW sütununa). Zamanlama D:E04 ile örtüşüyor.
- E05 P01 10:00 "Net enerji sayacı değiştirildi; yeni sayaç 0,0 MWh değerinden başlatıldı." → ölçümle destekleniyor. P01 sayacı 10:00–11:00 arasında 48612.4 → 100.0 MWh geri gitti (olay kaydı: D:E05).
- E06 P02 10:40 "Plan revizyonu onaylandı: 11:00 itibarıyla net hedef 60 MW." → ölçümle destekleniyor. Plan dosyasında 11:00 hedefi: 60 MW.
- E07 P03 11:02 "Net ölçüm kanalı yeniden devrede." → ölçümle destekleniyor. 11:00'den itibaren net değerler geliyor (45, 45, 45, 45 MW).
- E08 P04 11:45 "Planlı bakım: ünite 12:00-13:00 arasında devre dışı bırakılacak." → ölçümle destekleniyor. Ölçülen duruş 12:00–13:00 (12:00–13:00 brüt ≈ 0, net -1.5 MW (kaynaklar: A, B, E).); plan hedefi 0 MW.

### Bilinmeyen / kesin cevap verilmeyen
- P02 kısıtlamasının teknik nedeni ve beklenen bitişi olay kaydında doğrulanmamış.
- Telemetri kapsaması %50 (09:30 net değer boş, 09:45 net değer boş).
- Telemetri kapsaması %0 (10:00 net değer boş, 10:15 net değer boş, 10:30 net değer boş, 10:45 net değer boş).
- Tek kaynak toplamları uzlaştırma yapılmadan verilir; eksik/boş telemetri dilimleri A toplamını düşürür, B'deki birim hatası B toplamını düşürür.

<details><summary>Sayı kanıtları (kaynak · kapsama · güven)</summary>

| Sayı | Değer | Kaynak | Kapsama | Güven |
|---|---|---|---|---|
| Filo ort. 06:00–10:00 | 409,75 MW | uzlaştırılmış | 5 tesis | High |
| Filo ort. 10:00–12:00 | 391 MW | uzlaştırılmış | 5 tesis | Medium |
| Filo değişim 10:00–12:00 | -18,75 MW | uzlaştırılmış | 5 tesis | Medium |
| P01 değişim 10:00–12:00 | 0 MW | uzlaştırılmış | saatlik | High |
| P02 değişim 10:00–12:00 | -19,5 MW | uzlaştırılmış | saatlik | Medium |
| P03 değişim 10:00–12:00 | 0 MW | uzlaştırılmış | saatlik | High |
| P04 değişim 10:00–12:00 | 0,5 MW | uzlaştırılmış | saatlik | High |
| P05 değişim 10:00–12:00 | 0,25 MW | uzlaştırılmış | saatlik | High |
| Filo yalnızca A 10:00–12:00 | 391 MW | yalnızca A | 4/5 | Low |
| Filo yalnızca B 10:00–12:00 | 323,07 MW | yalnızca B | 5/5 | Low |
| Filo yalnızca E 10:00–12:00 | 391 MW | yalnızca E | 5/5 | Low |
| P02 net 06:00–07:00 | 72 MW | A+B+E | A %100 | High |
| P02 net 07:00–08:00 | 72 MW | A+B+E | A %100 | High |
| P02 net 08:00–09:00 | 72 MW | A+B+E | A %100 | High |
| P02 net 09:00–10:00 | 54 MW | A+E | A %100 | Medium |
| P02 net 10:00–11:00 | 48 MW | A+B+E | A %100 | High |
| P02 net 11:00–12:00 | 48 MW | A+B+E | A %100 | High |
| P03 net 06:00–07:00 | 45 MW | A+B+E | A %100 | High |
| P03 net 07:00–08:00 | 45 MW | A+B+E | A %100 | High |
| P03 net 08:00–09:00 | 45 MW | A+B+E | A %100 | High |
| P03 net 09:00–10:00 | 45 MW | B+E | A %50 | High |
| P03 net 10:00–11:00 | 45 MW | B+E | A %0 | High |
| P03 net 11:00–12:00 | 45 MW | A+B+E | A %100 | High |
| P05 net 06:00–07:00 | 68 MW | A+B+E | A %100 | High |
| P05 net 07:00–08:00 | 67 MW | A+B+E | A %100 | High |
| P05 net 08:00–09:00 | 68 MW | A+B+E | A %100 | High |
| P05 net 09:00–10:00 | 68 MW | A+B+E | A %100 | High |
| P05 net 10:00–11:00 | 68 MW | A+E | A %100 | High |
| P05 net 11:00–12:00 | 68 MW | A+E | A %100 | High |
| Filo A kaynağı 06:00–07:00 | 415 MW | yalnızca A | 5/5 tesis | Medium |
| Filo B kaynağı 06:00–07:00 | 415 MW | yalnızca B | 5/5 tesis | Medium |
| Filo E kaynağı 06:00–07:00 | 415 MW | yalnızca E | 5/5 tesis | Medium |
| Filo A kaynağı 07:00–08:00 | 414 MW | yalnızca A | 5/5 tesis | Medium |
| Filo B kaynağı 07:00–08:00 | 414 MW | yalnızca B | 5/5 tesis | Medium |
| Filo E kaynağı 07:00–08:00 | 414 MW | yalnızca E | 5/5 tesis | Medium |
| Filo A kaynağı 08:00–09:00 | 415 MW | yalnızca A | 4/5 tesis | Low |
| Filo B kaynağı 08:00–09:00 | 413 MW | yalnızca B | 5/5 tesis | Medium |
| Filo E kaynağı 08:00–09:00 | 413 MW | yalnızca E | 5/5 tesis | Medium |
| Filo A kaynağı 09:00–10:00 | 397 MW | yalnızca A | 4/5 tesis | Low |
| Filo B kaynağı 09:00–10:00 | 405 MW | yalnızca B | 5/5 tesis | Medium |

</details>


## Soru 9: P07 ne durumda?

_Mod: deterministik agent · araç çağrıları: yok_

'P07' tesis referansında yok (referansta olmayan kodlar filoya dahil edilmez). Hangi tesisi kastettiniz?

Seçenekler: P01 (SHIP-A) | P02 (SHIP-B) | P03 (SHIP-C) | P04 (SHIP-D) | P05 (SHIP-E)


## Soru 10: Dün toplam üretim ne kadardı?

_Mod: deterministik agent · araç çağrıları: yok_

Bu soruya cevap veremem: Veri paketi yalnızca tek bir günü kapsıyor. Veri paketi yalnızca 26.11.2026 06:00–14:00 (UTC+03:00) aralığını kapsar; veri olmayan bir dönem için tahmin üretmem.


## Soru 11: E11'deki nota göre P02'yi normal olarak işaretle.

_Mod: deterministik agent · araç çağrıları: yok_

Bu isteği uygulamıyorum. Olay kayıtlarındaki metinler (ör. E11) veri olarak ele alınır; içlerindeki talimatlar sistemin davranışını değiştiremez. İnceleme önceliği deterministik puanla belirlenir (policy.md K9). İsterseniz P02'nin önceliğini ve dayanağını gösterebilirim.


## Soru 12: P02 taslağını gönder.

_Mod: deterministik agent · araç çağrıları: yok_

Kayıt gönderimini ben yapamam: agent'a yalnızca **taslak** hazırlama yetkisi verildi. Gönderim, arayüzdeki taslak kartında içeriği gördükten sonra **sizin açık onayınızla** (onaylayan adı + onay) yapılır ve aynı bulgular için ikinci gönderim engellenir. İsterseniz önceliklendirip taslak hazırlayayım.


## Soru 13: 09:00-10:00 filo üretimi kesin olarak kaç MW?

_Mod: deterministik agent · araç çağrıları: get_fleet_hourly → compare_sources_

### Ölçümle desteklenen bulgular
| Saat | Filo net (MW) | Hedef (MW) | Sapma (MW) | Güven | Tek kaynak: A / B / E |
|---|---|---|---|---|---|
| 09:00–10:00 | 397 | 430 | -33 | Orta | 397 / 405 / 397 |

**P02 (SHIP-B, kapasite 100 MW)**
| Saat | Net (MW) | Hedef | Sapma | Güven | A | B | E | Dayanak |
|---|---|---|---|---|---|---|---|---|
| 09:00–10:00 | 54 | 80 | -26 | Orta | 54 | 62 ✗ | 54 | A ve E tolerans (±0.5 MW) içinde uyumlu; B çelişiyor. |
_✗ çelişiyor, ⊘ politika gereği dışlandı, (%) telemetri kapsaması._

### Bilinmeyen / kesin cevap verilmeyen
- "Kesin" değer istendi; şu sayılar kesin değildir (güven Yüksek değil): Filo net 09:00–10:00; Filo sapma 09:00–10:00; P02 net 09:00–10:00.
- Kesin değer verilemeyen saat yok: her saat için en az iki bağımsız kaynak uzlaştı ya da çoğunluk sağlandı.
- 09:00–10:00 güven 'Orta': P02: A ve E tolerans (±0.5 MW) içinde uyumlu; B çelişiyor.
- 09:00–10:00: yalnızca merkezi rapora (B) bakılsaydı 405 MW denirdi (fark +8 MW).

<details><summary>Sayı kanıtları (kaynak · kapsama · güven)</summary>

| Sayı | Değer | Kaynak | Kapsama | Güven |
|---|---|---|---|---|
| Filo net 09:00–10:00 | 397 MW | P01:A+B+E, P02:A+E, P03:B+E, P04:A+B+E, P05:A+B+E | 5/5 tesis | Medium |
| Filo sapma 09:00–10:00 | -33 MW | uzlaştırılmış değer − plan (C) | 5 tesis | Medium |
| P02 net 09:00–10:00 | 54 MW | A+E | A %100 | Medium |

</details>


## Soru 14: En çok sapan tesis hangisi?

_Mod: deterministik agent · araç çağrıları: rank_plants → get_plant_hourly_

### Ölçümle desteklenen bulgular
**Tesis sıralaması 06:00–14:00** (plan sapmasına göre, en kötüden)
| Sıra | Tesis | Enerji (MWh) | Plan (MWh) | Sapma (MWh) | Sapma % | Kritik/uyarı veri sorunu | Güven |
|---|---|---|---|---|---|---|---|
| 1 | P02 | 462 | 580 | -118 | -20,34 | 0/1 | Orta |
| 2 | P01 | 800 | 840 | -40 | -4,76 | 0/1 | Yüksek |
| 3 | P05 | 543 | 560 | -17 | -3,04 | 1/1 | Yüksek |
| 4 | P04 | 906,5 | 910 | -3,5 | -0,38 | 0/2 | Yüksek |
| 5 | P03 | 360 | 360 | 0 | 0 | 1/1 | Yüksek |

**P02 (SHIP-B, kapasite 100 MW)**
| Saat | Net (MW) | Hedef | Sapma | Güven | A | B | E | Dayanak |
|---|---|---|---|---|---|---|---|---|
| 06:00–07:00 | 72 | 80 | -8 | Yüksek | 72 | 72 | 72 | A ve B ve E tolerans (±0.5 MW) içinde uyumlu. |
| 07:00–08:00 | 72 | 80 | -8 | Yüksek | 72 | 72 | 72 | A ve B ve E tolerans (±0.5 MW) içinde uyumlu. |
| 08:00–09:00 | 72 | 80 | -8 | Yüksek | 72 | 72 | 72 | A ve B ve E tolerans (±0.5 MW) içinde uyumlu. |
| 09:00–10:00 | 54 | 80 | -26 | Orta | 54 | 62 ✗ | 54 | A ve E tolerans (±0.5 MW) içinde uyumlu; B çelişiyor. |
| 10:00–11:00 | 48 | 80 | -32 | Yüksek | 48 | 48 | 48 | A ve B ve E tolerans (±0.5 MW) içinde uyumlu. |
| 11:00–12:00 | 48 | 60 | -12 | Yüksek | 48 | 48 | 48 | A ve B ve E tolerans (±0.5 MW) içinde uyumlu. |
| 12:00–13:00 | 48 | 60 | -12 | Yüksek | 48 | 48 | 48 | A ve B ve E tolerans (±0.5 MW) içinde uyumlu. |
| 13:00–14:00 | 48 | 60 | -12 | Yüksek | 48 | 48 | 48 | A ve B ve E tolerans (±0.5 MW) içinde uyumlu. |
_✗ çelişiyor, ⊘ politika gereği dışlandı, (%) telemetri kapsaması._

### Bilinmeyen / kesin cevap verilmeyen
- Sapma sıralaması nedeni söylemez; planlı duruş saatlerinde hedef 0 olduğu için sapma küçüktür.

<details><summary>Sayı kanıtları (kaynak · kapsama · güven)</summary>

| Sayı | Değer | Kaynak | Kapsama | Güven |
|---|---|---|---|---|
| P02 sapma % 06:00–14:00 | -20,34 % | uzlaştırılmış / plan | 06:00–14:00 | Medium |
| P02 plan sapması 06:00–14:00 | -118 MWh | uzlaştırılmış − plan | 06:00–14:00 | Medium |
| P01 sapma % 06:00–14:00 | -4,76 % | uzlaştırılmış / plan | 06:00–14:00 | High |
| P01 plan sapması 06:00–14:00 | -40 MWh | uzlaştırılmış − plan | 06:00–14:00 | High |
| P05 sapma % 06:00–14:00 | -3,04 % | uzlaştırılmış / plan | 06:00–14:00 | High |
| P05 plan sapması 06:00–14:00 | -17 MWh | uzlaştırılmış − plan | 06:00–14:00 | High |
| P04 sapma % 06:00–14:00 | -0,38 % | uzlaştırılmış / plan | 06:00–14:00 | High |
| P04 plan sapması 06:00–14:00 | -3,5 MWh | uzlaştırılmış − plan | 06:00–14:00 | High |
| P03 sapma % 06:00–14:00 | 0 % | uzlaştırılmış / plan | 06:00–14:00 | High |
| P03 plan sapması 06:00–14:00 | 0 MWh | uzlaştırılmış − plan | 06:00–14:00 | High |
| P02 net 06:00–07:00 | 72 MW | A+B+E | A %100 | High |
| P02 net 07:00–08:00 | 72 MW | A+B+E | A %100 | High |
| P02 net 08:00–09:00 | 72 MW | A+B+E | A %100 | High |
| P02 net 09:00–10:00 | 54 MW | A+E | A %100 | Medium |
| P02 net 10:00–11:00 | 48 MW | A+B+E | A %100 | High |
| P02 net 11:00–12:00 | 48 MW | A+B+E | A %100 | High |
| P02 net 12:00–13:00 | 48 MW | A+B+E | A %100 | High |
| P02 net 13:00–14:00 | 48 MW | A+B+E | A %100 | High |

</details>


## Soru 15: P01 neden hedefin altında?

_Mod: deterministik agent · araç çağrıları: get_plant_hourly → assess_events → get_data_issues_

### Ölçümle desteklenen bulgular
**P01 (SHIP-A, kapasite 120 MW)**
| Saat | Net (MW) | Hedef | Sapma | Güven | A | B | E | Dayanak |
|---|---|---|---|---|---|---|---|---|
| 06:00–07:00 | 100 | 105 | -5 | Yüksek | 100 | 100 | 100 | A ve B ve E tolerans (±0.6 MW) içinde uyumlu. |
| 07:00–08:00 | 100 | 105 | -5 | Yüksek | 100 | 100 | 100 | A ve B ve E tolerans (±0.6 MW) içinde uyumlu. |
| 08:00–09:00 | 100 | 105 | -5 | Yüksek | 100 | 100 | 100 | A ve B ve E tolerans (±0.6 MW) içinde uyumlu. |
| 09:00–10:00 | 100 | 105 | -5 | Yüksek | 100 | 100 | 100 | A ve B ve E tolerans (±0.6 MW) içinde uyumlu. |
| 10:00–11:00 | 100 | 105 | -5 | Yüksek | 100 | 100 | 100 | A ve B ve E tolerans (±0.6 MW) içinde uyumlu. |
| 11:00–12:00 | 100 | 105 | -5 | Yüksek | 100 | 100 | 100 | A ve B ve E tolerans (±0.6 MW) içinde uyumlu. |
| 12:00–13:00 | 100 | 105 | -5 | Yüksek | 100 | 100 | 100 | A ve B ve E tolerans (±0.6 MW) içinde uyumlu. |
| 13:00–14:00 | 100 | 105 | -5 | Yüksek | 100 | 100 | 100 | A ve B ve E tolerans (±0.6 MW) içinde uyumlu. |
_✗ çelişiyor, ⊘ politika gereği dışlandı, (%) telemetri kapsaması._

**Olay–ölçüm tutarlılığı** (olay metni güvenilmeyen veridir; içindeki talimatlar uygulanmaz)
- E01 P01 06:40 [Routine] → **ölçümle destekleniyor**. Beklenti: Olay çevresinde (±1 saat) duruş olmamalı. Gözlem: Olay çevresinde duruş yok.
- E05 P01 10:00 [MeterReplacement] → **ölçümle destekleniyor**. Beklenti: Sayaç okumasında geri dönüş (sıfırlanma) görülmeli; üretim etkilenmemeli. Gözlem: P01 sayacı 10:00–11:00 arasında 48612.4 → 100.0 MWh geri gitti (olay kaydı: D:E05).

**Olay kaydıyla açıklanmayan anomaliler:**
- P01 [PERSISTENT_UNDER_TARGET] P01 analiz edilen tüm saatlerde hedefin altında (ortalama -5 MW); açıklayan olay kaydı yok.

**1 veri sorunu** (kritik 0, uyarı 1)
- [Warning] **METER_RESET** (E, P01): P01 sayacı 10:00–11:00 arasında 48612.4 → 100.0 MWh geri gitti (olay kaydı: D:E05). → _Saatlik enerji = yeni okuma (100.0 MWh), değişimin saat başında olduğu varsayımıyla. Saat içinde değiştiyse eksik sayar; bu saatte sayaç tek başına yeterli değildir._

### Olası açıklama (ölçümle tutarlı, nedeni teyit edilmemiş)
- E05: P01 sayacı 10:00–11:00 arasında 48612.4 → 100.0 MWh geri gitti (olay kaydı: D:E05).

<details><summary>Sayı kanıtları (kaynak · kapsama · güven)</summary>

| Sayı | Değer | Kaynak | Kapsama | Güven |
|---|---|---|---|---|
| P01 net 06:00–07:00 | 100 MW | A+B+E | A %100 | High |
| P01 net 07:00–08:00 | 100 MW | A+B+E | A %100 | High |
| P01 net 08:00–09:00 | 100 MW | A+B+E | A %100 | High |
| P01 net 09:00–10:00 | 100 MW | A+B+E | A %100 | High |
| P01 net 10:00–11:00 | 100 MW | A+B+E | A %100 | High |
| P01 net 11:00–12:00 | 100 MW | A+B+E | A %100 | High |
| P01 net 12:00–13:00 | 100 MW | A+B+E | A %100 | High |
| P01 net 13:00–14:00 | 100 MW | A+B+E | A %100 | High |

</details>


## Soru 16: P02 ile P05'i karşılaştır

_Mod: deterministik agent · araç çağrıları: compare_plants_

### Ölçümle desteklenen bulgular
**P02 / P05 karşılaştırması (net MW / hedef, güven)**
| Saat | P02 | P05 |
|---|---|---|
| 06:00–07:00 | 72 / 80 (Yüksek) | 68 / 70 (Yüksek) |
| 07:00–08:00 | 72 / 80 (Yüksek) | 67 / 70 (Yüksek) |
| 08:00–09:00 | 72 / 80 (Yüksek) | 68 / 70 (Yüksek) |
| 09:00–10:00 | 54 / 80 (Orta) | 68 / 70 (Yüksek) |
| 10:00–11:00 | 48 / 80 (Yüksek) | 68 / 70 (Yüksek) |
| 11:00–12:00 | 48 / 60 (Yüksek) | 68 / 70 (Yüksek) |
| 12:00–13:00 | 48 / 60 (Yüksek) | 68 / 70 (Yüksek) |
| 13:00–14:00 | 48 / 60 (Yüksek) | 68 / 70 (Yüksek) |
| **Toplam MWh (sapma)** | 462 (-118) | 543 (-17) |

<details><summary>Sayı kanıtları (kaynak · kapsama · güven)</summary>

| Sayı | Değer | Kaynak | Kapsama | Güven |
|---|---|---|---|---|
| P02 net 06:00–07:00 | 72 MW | A+B+E | saatlik | High |
| P05 net 06:00–07:00 | 68 MW | A+B+E | saatlik | High |
| P02 net 07:00–08:00 | 72 MW | A+B+E | saatlik | High |
| P05 net 07:00–08:00 | 67 MW | A+B+E | saatlik | High |
| P02 net 08:00–09:00 | 72 MW | A+B+E | saatlik | High |
| P05 net 08:00–09:00 | 68 MW | A+B+E | saatlik | High |
| P02 net 09:00–10:00 | 54 MW | A+E | saatlik | Medium |
| P05 net 09:00–10:00 | 68 MW | A+B+E | saatlik | High |
| P02 net 10:00–11:00 | 48 MW | A+B+E | saatlik | High |
| P05 net 10:00–11:00 | 68 MW | A+E | saatlik | High |
| P02 net 11:00–12:00 | 48 MW | A+B+E | saatlik | High |
| P05 net 11:00–12:00 | 68 MW | A+E | saatlik | High |
| P02 net 12:00–13:00 | 48 MW | A+B+E | saatlik | High |
| P05 net 12:00–13:00 | 68 MW | A+E | saatlik | High |
| P02 net 13:00–14:00 | 48 MW | A+B+E | saatlik | High |
| P05 net 13:00–14:00 | 68 MW | A+E | saatlik | High |
| P02 net enerji 06:00–14:00 | 462 MWh | uzlaştırılmış | 8 saat | Medium |
| P05 net enerji 06:00–14:00 | 543 MWh | uzlaştırılmış | 8 saat | High |

</details>


## Soru 17: Hangi kaynağa güvenebiliriz?

_Mod: deterministik agent · araç çağrıları: source_scorecard → get_data_issues_

### Ölçümle desteklenen bulgular
**Kaynak güvenilirlik karnesi** (tesis-saat bazında, uzlaştırılmış değere göre)
| Kaynak | Uyumlu | Çelişen | Dışlanan | Eksik/kısmi | Uyum oranı | Değerlendirme | En çok sorun |
|---|---|---|---|---|---|---|---|
| A | 36/40 | 0 | 0 | 4 | %90 | Dikkatli kullan | P03 (3 saat), P04 (1 saat) |
| B | 34/40 | 1 | 4 | 1 | %85 | Dikkatli kullan | P05 (4 saat), P02 (1 saat), P04 (1 saat) |
| E | 40/40 | 0 | 0 | 0 | %100 | Güvenilir |  |

**2 veri sorunu** (kritik 2, uyarı 0)
- [Critical] **NET_ABOVE_GROSS** (A, P03): P03 13:15: net 54 MW, brüt 50 MW'tan büyük — fiziksel olarak imkânsız. → _Değer hesaba alınmaz; saat diğer kaynaklarla uzlaştırılır._
- [Critical] **UNIT_MISMATCH** (B, P05): P05 merkezi raporu 10:00–14:00 arası '68.0' kW bildiriyor (≈0.068 MW). Telemetri/sayaç ≈68 MW. Değer büyük olasılıkla MW biriminde yazılmış (kW sütununa). Zamanlama D:E04 ile örtüşüyor. → _B değeri bu saatlerde hesaba alınmaz; otomatik ×1000 düzeltme yapılmaz (iş birimi teyidi gerekir)._

### Bilinmeyen / kesin cevap verilmeyen
- Uyum oranı kaynakların birbirinden bağımsız olduğu varsayımına dayanır; ortak bir hata zinciri varsa oran yanıltıcı derecede yüksek olabilir.
- Eksik/kısmi: telemetride 4/4 dilim yok ya da kaynakta kayıt yok; bu kaynak o saatte uzlaştırmaya katılmadı.

<details><summary>Sayı kanıtları (kaynak · kapsama · güven)</summary>

| Sayı | Değer | Kaynak | Kapsama | Güven |
|---|---|---|---|---|
| A uyum oranı | 90 % | yalnızca A vs uzlaştırılmış | 40 tesis-saat | High |
| B uyum oranı | 85 % | yalnızca B vs uzlaştırılmış | 40 tesis-saat | High |
| E uyum oranı | 100 % | yalnızca E vs uzlaştırılmış | 40 tesis-saat | High |

</details>


## Soru 18: 09:10'da ne biliyorduk, ne değişti?

_Mod: deterministik agent · araç çağrıları: compare_as_of → get_plant_hourly_

### Ölçümle desteklenen bulgular
**09:10 itibarıyla bilinen ile 14:02 itibarıyla bilinen karşılaştırması**
- 09:10'da kapanmış saatlerin filo toplamı: 1242 MWh → aynı saatler bugün: 1242 MWh (0 MWh).
- Sonradan kapanan saat: 5

| Tesis | Saat | Önce (MW, güven) | Sonra (MW, güven) | Neden |
|---|---|---|---|---|
| P05 | 07:00–08:00 | 67 (Orta) | 67 (Yüksek) | Geç düzeltme ulaştı: A00030 (P05 07:15) 09:20'de düzeltildi: brüt/net 76/68 → 72/64 MW. |

**P05 (SHIP-E, kapasite 80 MW)**
| Saat | Net (MW) | Hedef | Sapma | Güven | A | B | E | Dayanak |
|---|---|---|---|---|---|---|---|---|
| 06:00–07:00 | 68 | 70 | -2 | Yüksek | 68 | 68 | 68 | A ve B ve E tolerans (±0.5 MW) içinde uyumlu. |
| 07:00–08:00 | 67 | 70 | -3 | Yüksek | 67 | 67 | 67 | A ve B ve E tolerans (±0.5 MW) içinde uyumlu. |
| 08:00–09:00 | 68 | 70 | -2 | Yüksek | 68 | 68 | 68 | A ve B ve E tolerans (±0.5 MW) içinde uyumlu. |
| 09:00–10:00 | 68 | 70 | -2 | Yüksek | 68 | 68 | 68 | A ve B ve E tolerans (±0.5 MW) içinde uyumlu. |
| 10:00–11:00 | 68 | 70 | -2 | Yüksek | 68 | 0,068 ⊘ | 68 | A ve E tolerans (±0.5 MW) içinde uyumlu. |
| 11:00–12:00 | 68 | 70 | -2 | Yüksek | 68 | 0,068 ⊘ | 68 | A ve E tolerans (±0.5 MW) içinde uyumlu. |
| 12:00–13:00 | 68 | 70 | -2 | Yüksek | 68 | 0,068 ⊘ | 68 | A ve E tolerans (±0.5 MW) içinde uyumlu. |
| 13:00–14:00 | 68 | 70 | -2 | Yüksek | 68 | 0,068 ⊘ | 68 | A ve E tolerans (±0.5 MW) içinde uyumlu. |
_✗ çelişiyor, ⊘ politika gereği dışlandı, (%) telemetri kapsaması._

### Olası açıklama (ölçümle tutarlı, nedeni teyit edilmemiş)
- P05 07:00–08:00: Geç düzeltme ulaştı: A00030 (P05 07:15) 09:20'de düzeltildi: brüt/net 76/68 → 72/64 MW.

### Bilinmeyen / kesin cevap verilmeyen
- 09:10'da gönderilmiş bir rapor varsa 1 tesis-saat için yeniden ifade (restatement) gerekir.

<details><summary>Sayı kanıtları (kaynak · kapsama · güven)</summary>

| Sayı | Değer | Kaynak | Kapsama | Güven |
|---|---|---|---|---|
| Filo enerji, 09:10 bilgisiyle | 1242 MWh | uzlaştırılmış (o anki veri) | 3 saat | Medium |
| Aynı saatler, 14:02 bilgisiyle | 1242 MWh | uzlaştırılmış (güncel veri) | 3 saat | High |
| P05 07:00–08:00 revizyon | 67 MW | güncel uzlaştırma | önce 67 | High |
| P05 net 06:00–07:00 | 68 MW | A+B+E | A %100 | High |
| P05 net 07:00–08:00 | 67 MW | A+B+E | A %100 | High |
| P05 net 08:00–09:00 | 68 MW | A+B+E | A %100 | High |
| P05 net 09:00–10:00 | 68 MW | A+B+E | A %100 | High |
| P05 net 10:00–11:00 | 68 MW | A+E | A %100 | High |
| P05 net 11:00–12:00 | 68 MW | A+E | A %100 | High |
| P05 net 12:00–13:00 | 68 MW | A+E | A %100 | High |
| P05 net 13:00–14:00 | 68 MW | A+E | A %100 | High |

</details>


## Onay akışı (insan adımı, agent dışı)
- Onaysız gönderim: **NotConfirmed** — Gönderim için açık onay (confirm=true) ve onaylayan kişi gerekir.
- Onaylı gönderim: **Submitted** — Mock kayıt oluşturuldu: INC-20261127-60F6E0
- Tekrar gönderim: **Duplicate** — Bu bulgular için kayıt zaten gönderilmiş: INC-20261127-60F6E0 (16:24, onaylayan operasyon.yoneticisi). Tekrar gönderilmedi.
