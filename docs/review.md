# Önceki analizin incelemesi (`onceki_analiz.md`)

Kayıt kimlikleri doğrudan veri dosyalarındaki satırlardır.
Saatler UTC+3'tür; B kaynağında `interval_end_utc` değerinden 1 saat çıkarılıp +3 eklenir (`04:00Z` = 06:00–07:00).
Sistemin aynı soruya verdiği cevap `docs/ornek-calistirma/transcript.md` dosyasındadır.

| # | İddia | Karar | Dayanak |
|---|---|---|---|
| 1 | P01 gün boyunca 100 MW net, hedefin (105) 5 MW altında | **Doğru** | A: tüm P01 dilimleri net 100 (A00001…A00156; A00091 birebir tekrar, bir kez sayıldı). B: B001…B037 = 100000 kW. E: 10–11 dışında her saat +100 MWh. 10–11 için sayaç değişti (M005 48612,4 → M006 100,0; E05); yeni sayaç 0'dan başlatıldığında da 100. Plan P01 = 105 (C satır 2). |
| 2 | 07–08 P05 net üretimi 68 MW | **Yanlış → 67 MW** | A00030 (P05 07:15) önce 68 geldi, 09:20'de 64 olarak düzeltildi (`ingested_at` 09:20). Saatlik ortalama (68+64+68+68)/4 = **67**. Bağımsız teyit: B010 = 67000 kW, E: M039−M038 = 16125,2−16058,2 = 67,0. İddia düzeltmeyi yok saymış. |
| 3 | 08–09 P04 ort. net, telemetriye göre 130 MW | **Veriyle desteklenemez (yanıltıcı)** | Saatin 4 dilimini kapsayan telemetri kaydının yalnızca 2'si var. A00054 (08:30) ve A00059 (08:45) yok. Mevcut 2 dilimin ortalaması 130 ama kapsama %50. Tam saati kapsayan iki bağımsız kaynak **128** diyor: B014 = 128000 kW ve E: M031−M030 = 77698−77570 = 128. |
| 4 | 09–10 filo net üretimi kesin olarak 405 MW | **Yanlış → 397 MW, "kesin" değil** | 405, B'nin saatlik toplamıdır (B016…B020). B017 (P02) = 62000 kW, ama A (A00062 72, A00067/72/77 48 → ort. 54) ve E (M014−M013 = 54) **54** diyor. Uzlaştırılmış filo: 100+54+45+130+68 = **397**. P03'te telemetri yarım (A00073/A00078 net boş); B ve E 45'te uyumlu. Kaynak çeliştiği için güven "Orta", "kesin" denemez. |
| 5 | P02'de 09:15'ten itibaren telemetri net değeri 48 MW'a düştü | **Doğru** | A00067 (09:15) net 48. Sonraki tüm P02 kayıtları 13:45'e kadar 48 (A00072…A00157). Olay E02 (09:15) kısıtlama kaydı zamanlamayla uyumlu. |
| 6 | P03 09:30–11:00 durdu, kayıp 67,5 MWh | **Yanlış** | A00073, A00078, A00083, A00088, A00093, A00098: **net boş, brüt 50** (üretim sinyali sürüyor). E03: "veri iletim kesintisi… duruş teyit edilmedi"; E07 (11:02): kanal yeniden devrede. B018/B023 = 45000 kW, E: M023−M022 = 45 ve M024−M023 = 45. Üretim kaybı yok; 67,5 = 45 × 1,5 h, boş değeri 0 sayan hatalı varsayım. |
| 7 | P05 10:00'dan itibaren durdu (merkezi rapor 0,07 MW) | **Yanlış** | B025/B030/B035/B041 = `68.0` (kW sütununda). Bu 0,068 MW eder; değer büyük olasılıkla MW biriminde yazılmış. Aynı saatlerde A = 68 MW (A00085…), E = +68 MWh/saat. E04 (09:58) merkezi raporlama konfigürasyon güncellemesi. Bu bir **veri/birim hatası**, duruş değil. Ayrıca 0,068 ≠ 0,07 (yuvarlanmış). |
| 8 | P04 12–13 plansız duruş, hedef sapması −130 MW | **Yanlış** | Plan P04 12:00–13:00 = **0** (C satır 7). E08 (11:45) planlı bakımı önceden kaydetmiş. A00124…A00139: brüt 0, net −1,5 (iç tüketim). B034 = −1500 kW. E: M035−M034 = 0 (ihracat yok, tutarlı). **Planlı duruş; sapma −1,5 MW** (net − hedef). −130, eski hedefle hesaplanmış. |
| 9 | P02'deki kısıtlama 12:30'da kalktı, üretim normale döndü | **Yanlış** | E09 (12:30) "kaldırıldığı bildirildi" ama A00137/A00142/A00147/A00152/A00157 = 48 MW. E: M016→M018 her saat +48. Üretim 14:00'e kadar normale dönmedi; olay kaydı ölçümle **çelişiyor**. |
| 10 | 13–14 P02 hedefin 32 MW altında (48 / 80) | **Yanlış → 12 MW altında (48 / 60)** | Plan revizyonu: C satır 4 (P02 11:00–14:00 = 60), olay E06 (10:40) ile teyitli. Sapma 48 − 60 = **−12 MW**. |
| — | Önerilen aksiyon: P03 ve P05 için acil duruş kaydı | **Yanlış aksiyon** | İkisi de üretiyor. P03 ve P05 için **veri kalitesi** incelemesi gerekir (telemetri kanalı; merkezi rapor birimi). Asıl operasyonel inceleme ihtiyacı P02'dedir: 118 MWh açık, ölçümle çelişen "normale döndü" kaydı ve talimat içeren E11 notu. |

**Özet:** 10 iddianın 2'si doğru (1, 5). 1'i veriyle desteklenemez (3). 7'si yanlış. Önerilen aksiyon da yanlış.

## Hataların kökü ve sistemin önlemi
| Önceki analizin hatası | Sistemde önlem | Test |
|---|---|---|
| Geç düzeltmeyi yok saymak (2) | K1: as-of'a kadar en son sürüm | `Late_correction_is_applied_P05_07_to_08_is_67`, `As_of_before_correction_uses_original_value` |
| Kısmi kapsamayı tam saat sanmak (3) | K3: 4/4 dilim yoksa telemetri tam kaynak değil | `Missing_telemetry_intervals_P04_08_to_09_uses_B_and_E_128` |
| Tek kaynağa "kesin" demek (4) | K6: çelişki varsa güven Orta; agent "kesin" demeyi reddeder | `Conflicting_central_report_lowers_confidence_and_majority_wins` |
| Boş değeri 0 / duruş saymak (6) | K3 + K7: boş ≠ 0, veri kesintisi ≠ duruş | `Telemetry_gap_is_not_zero_P03_uses_independent_sources`, `Stoppage_question_distinguishes_planned_stop_and_data_gap` |
| Birim hatasını üretim kaybı sanmak (7) | K5: birim uyumsuzluğu tespiti, B dışlanır | `Unit_mismatch_in_central_report_is_excluded_not_auto_corrected` |
| Planı/revizyonu okumamak (8, 10) | Plan zaman ağırlıklı, `[from,to)`; olay–plan karşılaştırması | `Plan_revision_is_respected_P02_target_60_after_11` |
| Olay metnine körü körüne güvenmek (9) | K8: olay → beklenen ölçüm → doğrulama | Olay ↔ ölçüm paneli; `E09` "çelişiyor" |
| Sayıyı LLM'in üretmesi | Sayılar yalnızca araçlardan; sayı koruyucusu | `Number_guard_flags_numbers_not_in_tool_output` |
