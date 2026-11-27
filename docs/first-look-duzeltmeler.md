# first-look.md sonrası düzeltmeler ve eklemeler

`first-look.md` değiştirilmedi. Kodla doğrulama sonrası durum:

- **Elle hesaplanan saatlik filo değerleri ve 3071,5 / 3250 MWh toplamı kodla birebir doğrulandı** (`ReconciliationTests`).
- **Eklenen gözlem:** P05 gün boyu plandan 2 MW aşağıda (07–08'de 3 MW); toplam −17 MWh. İlk notta yoktu. Açıklayan olay kaydı da yok.
- **Eklenen gözlem:** P01'in −5 MW'lık sürekli açığını açıklayan bir olay kaydı yok. E01 "rutin kontrol" yalnızca duruş olmadığını söylüyor.
- **Netleşen:** P04 08:30–08:45 eksik telemetri kayıtları kimlik boşluğuyla (A00054, A00059) birebir örtüşüyor. B ve E 128 diyor; telemetrinin mevcut yarısı 130. Bu fark, kısmi kapsamanın neden kullanılmadığının somut örneği.
- **Karar değişikliği:** İlk fikir "tolerans içinde ≥2 kaynak" idi. Tolerans ilk taslakta 1 MW'tı, 0,5 MW'a indirildi (`ai-usage.md` §2).
- **Açık soru hâlâ açık:** B'nin P02 09–10 için 62 MW demesinin nedeni bilinmiyor. (72+48+48+48)/4 = 54; (72+72+48+48)/4 = 60. 62'yi veren basit bir hesap bulunamadı.
