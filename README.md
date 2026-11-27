# Karadeniz Energy Agent — Filo Üretim Masası

Enerji üretim filosu için çalışan bir Agentic AI prototipi. Operasyon yöneticisinin "Bugün filoda ne oluyor, hedefe göre neredeyiz, nereye bakmalıyım?" sorusunu cevaplar. Raporlama ekibinin "bu sayı savunulabilir mi?" sorusunu da aynı sistemle karşılar.

## Problem (kendi cümlelerimle)
Aynı üretimi dört farklı sistem farklı biçimde anlatıyor:
- **Telemetri:** 15 dakikalık MW.
- **Merkezi rapor:** saatlik kW, UTC, aralık sonu.
- **Sayaç:** kümülatif ihracat MWh.
- **Operasyon kayıtları:** serbest metin.

Hiçbiri tek başına güvenilir değil. Örnek pakette her birinin kendi hatası var: geç düzeltme, tekrar kayıt, iletim boşluğu, birim hatası, çelişen saatlik değer, sayaç değişimi, bilinmeyen tesis kodu. Olay kayıtlarından biri ölçümle çelişiyor, bir diğeri otomatik araçlara talimat vermeye çalışıyor.

Sorun sayıyı hesaplamak değil. Asıl sorun, **hangi sayının hangi kanıtla ne kadar güvenilir olduğunu** söylemek ve gerekirse **sayı vermeyi reddetmek**. Önceki otomatik analiz bunu yapamadığı için 10 iddianın 7'sinde yanılmış (`docs/review.md`).

## Mimari
```
data/<paket>/*.csv ─► Data (bağımsız yükleyiciler, dosyayı değiştirmez, SHA-256)
                        │
                        ▼
      Analytics (deterministik, testli): normalize → uzlaştır → filo/enerji → duruş → olay↔ölçüm → öncelik
                        │   politika: Policy/TrustPolicy.cs  (docs/policy.md K1–K12)
                        ▼
      Agent araçları (13)  ◄── Claude (araç seçimi + anlatım)  |  Deterministik planlayıcı (LLM yokken)
                        │        └─ sayı koruyucusu, trace (JSONL), açıklama isteme, ret
                        ▼
      ASP.NET Core API  +  React (Vite/TS) arayüzü — tek proje   |   CLI: ask / report / demo
                        │
      İnceleme kaydı: agent yalnızca TASLAK → insan onayı (ad + onay + içerik özeti) → idempotent mock outbox
```
| Klasör | İçerik |
|---|---|
| `src/KaradenizEnergy.Web/Data` | CSV okuyucu, kaynak yükleyicileri, yükleme hataları |
| `src/KaradenizEnergy.Web/Analytics` | Normalizer'lar, `Reconciler`, `FleetAnalyzer`, `StoppageDetector`, `EventCorroborator`, `ReviewPrioritizer` |
| `src/KaradenizEnergy.Web/Agent` | Araçlar, `ClaudeBrain`, `RuleBasedBrain`, `QueryParser`, `NumberGuard`, `TraceRecorder`, `AgentService` |
| `src/KaradenizEnergy.Web/Cases` | Taslak, onay ve idempotent gönderim |
| `src/KaradenizEnergy.Web/ClientApp` | React arayüzü (derleme çıktısı `wwwroot`) |
| `tests/KaradenizEnergy.Tests` | 74 test: enerji/süreç mantığı, araç/veri hatası, yetkisiz aksiyon, ayrıştırıcı, paket içe aktarma, ek analizler (bkz. `docs/test-senaryolari.md`) |

### AI / deterministik sorumluluk ayrımı
| Deterministik kod | LLM (Claude) |
|---|---|
| Birim/saat dilimi dönüşümü, tekilleştirme, düzeltme | Sorudan araç seçimi ve parametreler |
| Uzlaştırma, güven, tüm sayılar | Belirsizlikte açıklama sorusu |
| Duruş sınıfı, olay doğrulama, öncelik puanı | Sonucu Türkçe anlatma |
| Taslak içeriği; gönderim yalnızca insan onayıyla | — (gönderim aracı LLM'e verilmez) |

LLM metnindeki her sayı araç çıktılarında aranır; bulunmayan sayı uyarı olarak gösterilir (`NumberGuard`). Asıl mod LLM gerektirmeyen deterministik agent'tır; Claude isteğe bağlıdır ve hata verirse deterministik agent devreye girer.

### Cevap biçimi
Her cevap üç bölüme ayrılır:
- **Ölçümle desteklenen bulgular**
- **Olası açıklama** (ölçümle tutarlı ama nedeni teyit edilmemiş)
- **Bilinmeyen / kesin cevap verilmeyen**

Ayrıca her sayı için kaynak, kapsama ve güven tablosu gösterilir. Arayüzde "Trace" sekmesi araç çağrılarını, parametreleri, sonuç özetlerini, hataları ve sonraki adımı sırayla gösterir.

## Çalıştırma
Gereksinimler: .NET 10 SDK ve Node.js 20+ (yalnızca arayüz derlemesi için).

**Web arayüzü + API.** İlk derlemede `ClientApp` otomatik derlenir.
```powershell
dotnet run --project src/KaradenizEnergy.Web --launch-profile http -- --data data/sample
```
Ardından <http://localhost:5018> adresini açın.

**Farklı bir veri paketiyle:**
```powershell
dotnet run --project src/KaradenizEnergy.Web --launch-profile http -- --data C:\yol\yeni_paket
```

**Komut satırı.** Web sunucusu gerekmez.
```powershell
dotnet run --project src/KaradenizEnergy.Web -- ask "Bugün duran tesis oldu mu?" "peki P03?" --data data/sample
```
```powershell
dotnet run --project src/KaradenizEnergy.Web -- report --data data/sample --out docs/gun-ozeti.md
```
```powershell
dotnet run --project src/KaradenizEnergy.Web -- demo --data data/sample --out docs/ornek-calistirma
```

**Testler:**
```powershell
dotnet test
```

| Seçenek | Açıklama |
|---|---|
| `--data <klasör>` | Veri paketi. Aynı şemaya sahip herhangi bir paket verilebilir. |
| `--as-of <ISO>` | Bilgi anı, ör. `2026-11-26T09:10:00+03:00`. Bu anda henüz ulaşmamış kayıtlar ve düzeltmeler yok sayılır. |
| `--mode auto\|claude\|offline` | `auto`: API anahtarı varsa Claude kullanılır, yoksa deterministik planlayıcı. |
| `--model <id>` | Varsayılan `claude-opus-5-5`. |
| `--runtime <klasör>` | Trace ve mock outbox klasörü. Varsayılan `runtime/`, git dışıdır. |

### Arayüzden veri paketi ve as-of
Üst bardaki **Veri paketi** düğmesi şunları yapar:
- **Paket seçimi:** yapılandırmadaki paket ile içe aktarılan paketler arasında seçim yapılır.
- **İçe aktarma:** CSV dosyaları ya da tek bir `.zip` sürüklenip bırakılır.
  - Dosya türü ada göre değil, başlık satırına göre tanınır.
  - Tesis referansı zorunludur. Diğer eksik kaynaklar uyarı olarak gösterilir.
  - Zip içindeki klasör yolları atılır. CSV dışındaki dosyalar yok sayılır.
  - Paket `runtime/packages/<id>/` altına kopyalanır; orijinal dosyalar değişmez.
- **As-of seçimi:** "o anda ne biliyorduk?" sorusu için bilgi anı seçilir.
- **Paket değişince:** sohbet ve taslaklar kapanır, gönderilmiş kayıtlar korunur.

**Agent** rozeti hangi modun kullanıldığını ve nedenini gösterir (ör. "ANTHROPIC_API_KEY tanımlı değil"). Son LLM hatası da burada görünür.

Örnek konfigürasyon `src/KaradenizEnergy.Web/appsettings.json` dosyasındaki `App` bölümüdür. Ortam değişkeniyle de verilebilir, ör. `App__DataPath`, `App__Llm__Mode`.

### Model erişimi
**Gerekmez.** Asıl mod **deterministik agent**tır ve API anahtarı olmadan tam çalışır:
- Kural tabanlı planlayıcı soruyu 17 araca çevirir.
- Araç sonucuna göre ek sorgu yapar (ör. güveni düşük saat için kaynak dökümü).
- Belirsiz soruda durup açıklama ister, takip sorularında bağlamı korur.
- Türkçe karakter olmadan yazılan soruları da anlar.

Tüm case soruları ve testler bu modla çalışır.

**İsteğe bağlı Claude modu.** Aynı araçları Claude da kullanabilir. `ANTHROPIC_API_KEY` ortam değişkeni verilip `--mode auto` ya da `--mode claude` ile başlatılır; anahtar repoda tutulmaz.
- Uygulama resmi `Anthropic` .NET SDK'sını kullanır (Messages API, araç döngüsü uygulamada).
- Ayarlar: `effort: medium`, sistem istemi önbelleği açık, model reddi için sunucu tarafı yedek model açık.
- LLM hata verirse deterministik agent'a geçilir.
- LLM metnindeki sayılar araç çıktılarıyla karşılaştırılır.
- Bu mod canlı API ile test edilmedi.

### Agent'ın cevaplayabildiği soru türleri
| Soru türü | Örnek |
|---|---|
| Saatlik filo, hedef sapması, güven | "06:00–14:00 saat bazında filo net üretimi ve hedef sapması nedir?" |
| Toplam enerji ve plan | "Bugün toplam kaç MWh ürettik?" |
| Düşüş analizi ve kaynak karşılaştırması | "09:00–11:00 arasında üretim neden düştü?" |
| Duruşlar (planlı, plansız, veri kesintisi) | "Bugün duran tesis oldu mu?" |
| İnceleme önceliği ve taslak | "Hangi tesisler için inceleme kaydı açılmalı?" |
| Tesis durumu ve nedeni | "P02 nasıl?", "P01 neden hedefin altında?" |
| Tesis karşılaştırma ve sıralama | "P02 ile P05'i karşılaştır", "En çok sapan tesis hangisi?" |
| Kaynak güvenilirliği | "Hangi kaynağa güvenebiliriz?" |
| As-of revizyon farkı | "09:10'da ne biliyorduk, ne değişti?" |
| Veri sorunları, olay–ölçüm tutarlılığı | "Veri sorunları neler?", "Olay kayıtları tutarlı mı?" |

Reddettiği istekler:
- Veri dışı dönem.
- Kayıt gönderme (yalnızca taslak hazırlar).
- Olay metnindeki talimatlar.
- Uzlaşma olmayan saat için "kesin" sayı.

## En önemli üç karar
1. **Tek "doğru kaynak" yerine bağımsız kaynak uyumu (policy K6).**
   - *Alternatifler:* "B resmi kaynaktır" ya da "telemetri en ince çözünürlüktür, onu kullan".
   - *Neden reddedildi:* B'de birim hatası ve çelişki var, telemetride boşluk ve geçersiz değer var. Hangisini seçsek önceki analizin hatalarından birini tekrarlardık.
   - *Bedeli:* Kaynakların bağımsız olduğunu varsayıyoruz.
2. **Sayıları LLM değil kod üretir; LLM yalnızca araç seçer ve anlatır. LLM'siz bir planlayıcı da var.**
   - *Alternatif:* LLM'e ham CSV'yi verip analiz ettirmek. `onceki_analiz.md` bunun sonucuna benziyor.
   - *Bedeli:* Planlayıcı anahtar kelimeye dayanır. Serbest sorularda Claude'dan daha dar anlar.
3. **Agent kayıt gönderemez.**
   - Gönderim aracı agent'a hiç tanımlanmaz.
   - Gönderim, kullanıcı içeriği görüp onayladıktan sonra API üzerinden yapılır.
   - Onay, taslağın içerik özetine bağlıdır.
   - Aynı bulgular için ikinci gönderim engellenir.
   - *Alternatif:* LLM'e `submit` aracı verip "onay iste" demek.
   - *Neden reddedildi:* E11 gibi enjeksiyonlar ya da model hatası tek adımda dış sisteme yazabilirdi.

## En zayıf karar ve yanlış sonuç vereceği koşullar
**En zayıf karar: tolerans (0,5 MW) ve "bağımsız kaynak" varsayımı.**
- Örnek veri gürültüsüz olduğu için dar tolerans burada doğru çalışıyor. Gerçek, gürültülü veride her saat "çelişki" çıkar ve güven gereksiz yere düşer.
- A ve B aynı SCADA zincirinden geliyorsa, ikisinin ortak hatası "Yüksek güven" olarak görünür.

Sistemin yanlış sonuç vereceği diğer koşullar:
- Sayaç saat içinde değiştiyse, o saatin enerjisi eksik sayılır (K12).
- Plan revizyonu plan dosyasına yansımadıysa sapma yanlış hesaplanır. Sistem bunu yalnızca olay–plan karşılaştırmasıyla işaretler.
- Olay metni beklenmeyen bir dille yazıldıysa sınıflandırılamaz ve doğrulanmaz.
- Merkezi raporun saatlik değeri ortalama değil de anlık değerse, B'nin "çelişkisi" bir tanım farkıdır.

Ayrıntı: `docs/policy.md`.

## Sınırlı bırakılanlar (bilinçli)
- **Claude modu canlı API ile çalıştırılmadı** (bu ortamda anahtar yok). Derleniyor. Hata durumunda geri dönüş ve sayı koruyucusu sahte LLM ile test edildi. Örnek trace offline modda üretildi.
- **Offline planlayıcı** Türkçe anahtar kelime ve regex kullanır. Karmaşık serbest sorularda açıklama ister, Claude kadar esnek değildir.
- **Tek gün, bellekte hesaplama.** Ölçek için `docs/design.md` dosyasına bakın.
- **Kimlik doğrulama yok.** Gönderim gerçek bir ITSM'e değil, `runtime/outbox.json` dosyasına yapılır.

## Size ait katkı: Olay ↔ Ölçüm Tutarlılık Kontrolü
- **Ne:** Her operasyon kaydı sınıflandırılır (kısıtlama başladı/kalktı, veri kesintisi, sayaç değişimi, planlı bakım, plan revizyonu, konfigürasyon değişikliği, talimat benzeri…). Her sınıf için ölçümde *ne görmemiz gerektiği* tanımlanır ve uzlaştırılmış veriyle karşılaştırılır. Sonuç: destekleniyor / desteklenmiyor / çelişiyor / talimat içeriyor. Ters yönde, olayla açıklanmayan anomaliler listelenir (ör. P01 gün boyu −5 MW, P03 net > brüt).
- **Neden:** Operasyon kayıtları raporlarda "neden" olarak kullanılıyor ama hiç doğrulanmıyor. E09 "kısıtlama kalktı" diyor, üretim 48 MW'ta kalıyor. Önceki analiz tam da bu kayda güvenip yanılmış (iddia 9).
- **Hangi kararı iyileştirir:** Operasyon yöneticisi kaydı kapatsın mı yoksa sahaya mı sorsun? Raporlama ekibi kayıttaki nedeni rapora yazabilir mi? İnceleme önceliğine doğrudan girer (K9).
- **Nasıl türetilir:** `Analytics/EventCorroborator.cs`. Olay öncesi ve sonrası telemetri ortalaması, duruş tespiti, sayaç sıfırlanması, plan dosyası ve B kaynağı sorunlarıyla karşılaştırılır.
- **Ne zaman yanıltır:**
  - Etki gecikmeli gelirse (ör. kısıtlama 2 saat sonra uygulanırsa).
  - Olay ifadesi sınıflandırıcının tanımadığı bir dille yazılmışsa.
  - Birden fazla olay aynı pencerede üst üste binerse.

  Bu durumlarda sonuç "test edilemedi" ya da yanlış "desteklenmiyor" olabilir. Bu yüzden sonuç *kanıt*tır, *hüküm* değildir.

### Ek göstergeler (raporlama ekibi için)
- **Kaynak güvenilirlik karnesi:** her kaynağın tesis-saatlerin yüzde kaçında uzlaştırılmış değere uyduğunu gösterir; çelişen, dışlanan ve eksik kalan saatler de ayrılır. Örnek pakette sonuçlar: E %100, A %90 (4 kısmi saat), B %85 (1 çelişki, 4 birim hatası).
  - *Hangi kararı iyileştirir:* hangi beslemenin düzeltilmesi gerektiği ve tek kaynakla rapor verilip verilemeyeceği.
  - *Ne zaman yanıltır:* kaynaklar ortak bir hata zincirini paylaşıyorsa.
- **As-of revizyon farkı:** "09:10'da ne biliyorduk, şimdi ne biliyoruz?" sorusunu cevaplar. Daha önce raporlanmış hangi tesis-saat sayısının geç düzeltme ya da sonradan gelen kayıtla değiştiğini listeler. Örnekte tek değişiklik var: P05 07–08 saatinin güveni Orta'dan Yüksek'e çıktı.
  - *Hangi kararı iyileştirir:* gönderilmiş bir raporun yeniden ifade edilmesi gerekip gerekmediği.
- **Tesis sıralaması ve karşılaştırma:** sapma (MWh ve %) ile veri sorunları birlikte gösterilir.

### Arayüz
Koyu (varsayılan) ve açık tema var. Bölümler:
- **Genel bakış:**
  - KPI kartları (plan halkası, sapma, duruş, güven).
  - Güven renkli saatlik grafik: plan çizgisi, sapma rozetleri, A/B/E kaynak noktaları, kaynak bazlı ipucu.
  - "Nereye bakmalı" listesi: tıklanınca agent'a soru gider.
  - Mini grafikli tesis kartları.
- **Diğer görünümler:** tesisler, inceleme kayıtları (onay diyaloğu), veri kalitesi (kaynak karnesi + filtreli sorunlar), olay ↔ ölçüm, zaman çizelgeli trace, gün özeti (indirilebilir).
- **Agent paneli:** sağda genişletilebilir çekmece; öneri soruları, araç izi, sayı kanıt tablosu.

## Teslim dosyaları
`docs/first-look.md` (ilk commit, değiştirilmedi) · `docs/first-look-duzeltmeler.md` · `docs/policy.md` · `docs/review.md` · `docs/design.md` · `docs/ai-usage.md` · `docs/test-senaryolari.md` · `docs/gun-ozeti.md` (sistem çıktısı) · `docs/ornek-calistirma/` (örnek transcript + `trace.jsonl`).
