# Üretime geçiş notu

Varsayım: 30+ tesis, dakikalık telemetri, geç gelen düzeltmeler, gerçek kullanıcılar.

## 1. Hedef mimari
```
Saha/SCADA ─┐                                   ┌─> Uzlaştırma servisi (deterministik, sürümlü politika)
Merkezi rap.├─> Ingest (append-only, ham + ingest_time) ─> Olay deposu ─┤        │  plant-hour + güven + dayanak
Sayaçlar   ─┤        (Kafka/Event Hubs)            (Postgres/Timescale) │        v
Plan/Olay  ─┘                                                          └─> Okuma modeli (materialized, as-of sürümlü)
                                                                                  │
                                       Agent API (araçlar = okuma modeli sorguları) ─> LLM (araç seçimi + anlatım)
                                                  │                                  │
                                       Trace deposu (OpenTelemetry + JSONL)   İnceleme kaydı outbox ─> ITSM (insan onaylı)
```
- **Ham veri değiştirilmez.** Her kayıt `ingest_time` ile append-only saklanır. Düzeltme yeni bir sürümdür. "As-of T" sorgusu her raporu yeniden üretir. Prototipteki `--as-of` bunun küçük ölçekli karşılığıdır.
- **Uzlaştırma bir servis.** Prototipteki `AnalysisEngine` bir kütüphane olarak kalır. Geç veri geldiğinde yalnızca etkilenen tesis-saatler yeniden hesaplanır (artımlı). Her sonuç `policy_version` ve `input_watermark` taşır.
- **Agent ince bir katman.** Araçlar okuma modelini sorgular. Prototipteki 13 araç aynı imzayla kalır; arkaları veritabanına bağlanır.

**İlk kırılacak nokta:** prototip her yüklemede tüm günü bellekte yeniden hesaplıyor. 30 tesis × 1440 dk × birkaç kaynak ve sürekli geç düzeltme olunca tam yeniden hesaplama ve snapshot'ın tek nesne olması kırılır. Çözüm: tesis-saat bölümlenmiş artımlı yeniden hesaplama ve sürümlü okuma modeli. İkinci kırılma noktası olay metni sınıflandırıcısı: kural tabanlı sınıflar yeni ifadelerde "sınıflanamadı"ya düşer (bkz. §2, burada LLM yalnızca *öneri* yapabilir).

## 2. LLM'e hiçbir koşulda bırakılmayacak kararlar
| Karar | Neden |
|---|---|
| Sayısal hesap (toplam, ortalama, sapma, enerji) | Tekrarlanabilir ve testli olmalı; LLM aritmetiği denetlenemez. Prototipte sayı koruyucusu araç çıktısında olmayan sayıyı işaretler. |
| Kaynak seçimi, tolerans, güven seviyesi | Politika sürümlü ve denetlenebilir olmalı; aynı veri her zaman aynı güveni vermeli. |
| Duruşun planlı/plansız sınıfı | Sözleşmesel/raporlama sonucu vardır; plan verisiyle deterministik. |
| İnceleme önceliği ve gönderimi | Olay metnindeki enjeksiyon (E11) gibi girdiler LLM'i yönlendirebilir. Gönderim aracı LLM'e hiç verilmez; insan onayı + içerik özeti + idempotency anahtarı. |
| Saha sistemlerine her türlü komut | Kapsam dışı; agent salt-okunur. |

LLM'in rolü: soruyu araç çağrılarına çevirmek, belirsizlikte soru sormak, sonuçları anlatmak. Prototipte LLM erişimi yoksa aynı araçları kullanan deterministik planlayıcı devreye girer; bu, LLM'in kritik yolda olmadığını kanıtlar.

## 3. Yanlış raporun fark edilmesi ve geri izlenmesi
- **Fark etme:** (a) Kaynak ayrışma metriği: her tesis-saat için kaynaklar arası fark izlenir; eşik aşılırsa alarm (P02 09–10'daki 8 MW gibi). (b) Kaynak bazlı filo toplamı ile uzlaştırılmış toplam farkı panelde görünür. (c) Olay–ölçüm çelişkisi (E09) ayrı sinyaldir. (d) Rapor sayıları zaman içinde değişirse (geç düzeltme) "yeniden ifade edildi" bildirimi gider.
- **Geri izleme:** Her sayı (`Fact`) şunları taşır: kaynaklar, kapsama, güven ve kayıt referansları (`A:A00030@09:20`, `E:M013`). Trace, soru → araç → parametre → sonuç → cevap zincirini JSONL olarak tutar. Üretimde rapora `report_id`, `policy_version`, `as_of`, veri dosyası/partisyon özetleri (prototipte SHA-256) eklenir. Böylece bir sayının hangi ham satırlardan, hangi kuralla çıktığı yeniden oynatılabilir.

## 4. Maliyet ve ölçek
- Deterministik çekirdek ucuzdur: tesis-saat başına O(kaynak sayısı) iş yapar ve yatay ölçeklenir.
- LLM maliyeti soru başına ödenir, veri hacmine bağlı değildir. Araçlar özet döndürür, ham veri döndürmez; ham kayıt aracı en fazla 200 satır döndürür.
- Sistem istemi ve araç tanımları sabittir, bu yüzden prompt cache'lenir.
- Rutin sorular (gün özeti, saatlik tablo) LLM'siz planlayıcıyla cevaplanır. LLM yalnızca serbest sorularda devreye girer.
- Sorgu başına araç turu sınırı vardır (8).
- Effort seviyesi soru türüne göre ayarlanabilir (varsayılan `medium`).
- Gün özeti zamanlanmış bir iş olarak LLM'siz üretilir.

## 5. İlk 90 gün (3 kişi)
| Dönem | Veri/Backend (1) | Agent/Uygulama (1) | Analist/QA + iş birimi (1) |
|---|---|---|---|
| 0–30 | Append-only ingest, as-of okuma modeli, 5 pilot tesis | Prototip araçlarını okuma modeline bağlama, kimlik doğrulama | Politika sorularını iş birimine götürme (resmi kaynak, tolerans, sayaç prosedürü); altın veri seti |
| 31–60 | Artımlı yeniden hesaplama, 30+ tesis, izleme/alarmlar | İnsan onaylı ITSM entegrasyonu, trace → OpenTelemetry | Regresyon test paketi: gerçek olaylardan senaryolar; kullanıcı kabul |
| 61–90 | Performans ve geri yükleme tatbikatı | Değerlendirme (eval) seti: soru → beklenen araç/sayı; LLM sürüm yükseltme süreci | Operasyon geri bildirimi, politika v2 |

**Bilinçli olarak yapılmayacaklar:** saha sistemlerine komut veya otomatik aksiyon; LLM'in kayıt göndermesi ya da öncelik belirlemesi; tahmin/forecast (önce ölçüm güvenilir olmalı); çoklu-agent mimarisi (tek agent + iyi araçlar yeterli); otomatik birim düzeltmesi (iş birimi teyidi olmadan).
