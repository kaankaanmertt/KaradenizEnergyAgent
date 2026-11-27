# AI kullanım kaydı

Bu çalışma boyunca Claude Code (Claude Opus 5.5) kod, test ve doküman üretiminde kullanıldı. Aşağıdaki durumlar **gerçekten yaşandı**. Her birinde AI'ın ürettiği ilk sonuç yanlış ya da eksikti; düzeltme test veya çalıştırma çıktısıyla doğrulandı.

## 1. Kodlama hatası: case soruları "veri penceresi dışında" diye reddedildi
- **Ne oldu:** Bir dosya düzenlemesi Windows PowerShell 5.1 ile yapıldı (`Get-Content -Raw` → `Set-Content`). PS 5.1 UTF-8 dosyayı ANSI olarak okudu ve `Cli.cs` içindeki Türkçe karakterleri ve en-dash'i (`–`) bozdu (`06:00â€“14:00`). Demo sorusundaki "06:00–14:00" aralığı ayrıştırılamadı. Tek saat kuralı "14:00"ı 14:00–15:00 olarak okudu. Agent 1. ve 2. case sorusunu **"15:00 analiz penceresi dışında"** diye reddetti.
- **Nasıl fark edildi:** `demo` çıktısı (`transcript.md`) okunurken. İlk iki soruda hiç araç çağrısı yoktu.
- **Düzeltme:** Bozuk satırlar bayt düzeyinde geri çevrildi (cp1252 → UTF-8). İlk onarım yalnızca `Ã` içeren satırları yakaladı; `Ä/Å` içeren bir satır kaldı. Bu satır sonraki demo çıktısında görüldü ve ikinci onarımla düzeltildi. `.editorconfig` ile `charset = utf-8` sabitlendi.
- **Önlem:** `QueryParserTests.Demo_script_source_is_valid_utf8_text` ve `Parses_case_questions` testleri. Commit: "feat(agent): araç kayıt defteri…" (ilk onarım, testler) ve "feat(ui): React (Vite/TS) arayüzü…" (kalan satır, testin genişletilmesi).

## 2. Tolerans 1 MW seçildi; geç düzeltme etkisi yutuluyordu
- **Ne oldu:** AI ilk politika taslağında uyum toleransını `max(1 MW, %1 kapasite)` önerdi.
- **Nasıl fark edildi:** As-of testi yazılırken (`As_of_before_correction_uses_original_value`) şu görüldü: 09:10 itibarıyla P05 07–08 saatinde düzeltilmemiş telemetri 68, B ve E ise 67 diyordu. 1 MW toleransla üçü "uyumlu" sayılacak ve düzeltilmemiş 68 değeri "Yüksek güven"le seçilecekti. Yani önceki analizin yaptığı hata (iddia 2) sistemde de tekrar edecekti.
- **Düzeltme:** Tolerans `max(0,5 MW, %0,5 kapasite)` yapıldı (policy.md K2). Test, düzeltme öncesi as-of'ta değerin 67 ve güvenin "Orta" olduğunu doğrular. Commit: "feat(analytics): deterministik veri araçları…".

## 3. Testte yanlış kayıt kimliği kullanıldı
- **Ne oldu:** "Hiçbir iki kaynak uyuşmuyorsa değer verme" testi için P01 10–11 saatinin B kaydı değiştirilecekti. AI `B031` kimliğini kullandı. Oysa `B031` 10:00Z (yerel 12–13) kaydıdır; doğru kayıt `B021`'dir (08:00Z = yerel 10–11). Değiştirme sessizce hiçbir şey yapmadı ve test, beklenen `null` yerine 100 döndürerek başarısız oldu.
- **Nasıl fark edildi:** Kırmızı test. Aynı senaryo CLI ile çalıştırıldı; B değeri hâlâ 100 görünüyordu.
- **Düzeltme:** Kimlik `B021` yapıldı; test geçti. Commit: "feat(agent): araç kayıt defteri…".

## 4. İnceleme dokümanında yanlış kayıt kimlikleri
- **Ne oldu:** `review.md` ilk taslağında 09–10 merkezi rapor satırları `B026…B030` ve P02 değeri `B027` olarak yazıldı. Bunlar 09:00Z (yerel 11–12) kayıtlarıdır; doğrusu `B016…B020` ve `B017`'dir. P05 birim hatası satırları da `B030/B035/B041` olarak eksik yazıldı (`B025` atlanmıştı). P02 09:00 telemetrisi `A00061` olarak yazıldı; doğrusu `A00062`'dir (`A00061` P01'e aittir).
- **Nasıl fark edildi:** Doküman bitince her kimlik CSV satırlarıyla tek tek karşılaştırıldı.
- **Düzeltme:** Kimlikler düzeltildi. Sayılar (405, 397, 54…) zaten doğruydu; yanlış olan yalnızca dayanak gösterimiydi. Bu tür hata, "dayandığınız kayıtları gösterin" şartı açısından sayı hatası kadar önemlidir.

## 5. Gün özetinde veriye dayanmayan sabit cümle
- **Ne oldu:** AI'ın yazdığı `DaySummaryWriter`, "Bilinmeyenler" bölümüne bu veri paketine özgü **sabit bir cümle** koymuştu: "P02 kısıtlamasının nedeni…; P01'in 5 MW altında kalmasını açıklayan kayıt yok". Farklı bir veri paketinde bu cümle yanlış olurdu.
- **Nasıl fark edildi:** Üretilen `gun-ozeti.md` okunurken.
- **Düzeltme:** Bölüm artık açıklanmayan anomalilerden ve kısıtlama kayıtlarından üretiliyor. Commit: "fix(report): gün özetindeki sabit cümle…".

## 6. Push sırasında bir commit kayboldu (uzak repo kısa süre tutarsız kaldı)
- **Ne oldu:** Dokümanları dışarıda bırakmak için kod commit'leri ayrı bir dala tek tek aktarılıyordu (cherry-pick). AI, ikinci commit için yanlış bir referans (`HEAD@{0}`) verdi; bu çakışma üretti. Çakışma `git cherry-pick --abort` ile geri alındı. Ancak abort, aynı komutla uygulanmış **ilk commit'i de geri aldı**. Ardından yalnızca arayüz commit'i push edildi. Sonuç: uzak repoda arayüz vardı ama ihtiyaç duyduğu backend değişikliği (`/api/insights`, yeni mod alanı) yoktu.
- **Nasıl fark edildi:** Push sonrası `git log` çıktısında "deterministik agent kapsamı" commit'i görünmüyordu.
- **Düzeltme:** Eksik commit aktarılıp tekrar push edildi. Push'tan önce `git diff --quiet main HEAD -- src tests` ile kodun yerel daldan birebir aynı olduğu doğrulandı. Bu kontrol artık her push'tan önce yapılıyor. Uzak repo birkaç dakika tutarsız kaldı.

## Doğrulanmamış / çalıştırılmamış kısım (açıkça)
- **Claude modu gerçek API ile çalıştırılmadı.** Bu ortamda API anahtarı yok. `ClaudeBrain` derleniyor; hata durumunda deterministik planlayıcıya geçiş ve sayı koruyucusu sahte LLM ile test edildi (`Llm_failure_falls_back_to_deterministic_planner`, `Number_guard_flags_numbers_not_in_tool_output`). Ancak gerçek model çağrısı, araç döngüsü ve server-side fallback parametresi canlı doğrulanmadı.
- Örnek trace (`docs/ornek-calistirma/`) offline modda üretildi.
