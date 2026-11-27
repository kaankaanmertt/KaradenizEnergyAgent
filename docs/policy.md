# Veri güven politikası (karar kaydı)

Kaynakların hiçbiri otoriter değildir. Bu yüzden tek bir kaynağa "doğru" demek yerine, **bağımsız kaynakların uyumuna** güveniyoruz.
Parametreler kodda `Policy/TrustPolicy.cs` içindedir; aşağıdaki K-numaraları koddaki yorumlarla eşleşir.

| Kaynak | Ne ölçer | Güçlü yanı | Zayıf yanı |
|---|---|---|---|
| A telemetri | 15 dk ortalama brüt/net MW | En ince çözünürlük, negatif neti (iç tüketim) gösterir | İletim kesintisi, eksik kayıt, geç düzeltme, tekrar |
| B merkezi rapor | Saatlik ort. net kW, UTC aralık sonu | Tam saat kapsaması | Birim/konfigürasyon hatası, çelişen değer, eksik kayıt, bilinmeyen kod |
| E sayaç | Kümülatif **ihracat** MWh | Fiziksel, bağımsız | Negatif neti göremez, sayaç değişiminde sıfırlanır |
| C plan | Hedef MW, `[from, to)` | Hedefin tek kaynağı | Revizyonların dosyaya yansıdığı varsayılır |
| D olaylar | Serbest metin | Bağlam | Doğrulanmamış, talimat içerebilir |

## Kararlar

**K1 — Tekrar ve düzeltme.** Aynı `record_id` aynı içerikle tekrar gelirse tek kayıt sayılır. Farklı içerikle gelirse **as-of anına kadar ulaşmış en son sürüm** kullanılır, önceki sürüm iz için saklanır.
*Gerekçe:* Geç gelen düzeltme kaynağın kendi kararıdır. As-of parametresi sayesinde "09:10'da ne biliyorduk?" sorusu da yeniden üretilebilir.

**K2 — Tolerans.** İki kaynak `max(0,5 MW; kapasitenin %0,5'i)` içinde ise uyumlu sayılır (P01–P05 için 0,5–0,75 MW).
*Gerekçe:* Veri tam sayılı ve gürültüsüz. 1 MW tolerans, P05 07:15 düzeltmesinin saatlik etkisini (68→67 MW) yutuyordu. Bkz. `ai-usage.md` §2.

**K3 — Kapsama.** Telemetri saatlik değeri yalnızca 4/4 geçerli dilimle "tam kaynak" sayılır. %50–75 kapsama yalnızca destekleyici nottur. **Boş net değer asla 0 sayılmaz.**

**K4 — Fiziksel olabilirlik.** Şu değerler hesaba alınmaz ve kritik sorun olarak raporlanır:
- net > brüt + 0,1 MW,
- net > 1,1 × kapasite,
- net < −%5 × kapasite.

0 ile −%5 × kapasite arasındaki negatif net, iç tüketim olarak geçerlidir.

**K5 — Birim hatası.** B değeri kapasitenin %2'sinden küçükse, diğer kaynak kapasitenin %20'sinden büyükse ve ham sayı MW olarak okunduğunda diğer kaynakla uyuşuyorsa, B o saatte **dışlanır**. Otomatik ×1000 düzeltmesi **yapılmaz**.
*Gerekçe:* Düzeltme bir varsayımdır. Rapora giden sayı varsayımla değiştirilmemeli, iş birimi teyit etmeli.

**K6 — Uzlaştırma ve güven.** Tam kaynaklar (A tam, B, E) arasında en geniş uyumlu küme seçilir. Kümenin temsilcisi A > B > E sırasıyla belirlenir: A ince çözünürlüklü ve işaretlidir, E yalnızca ihracatı ölçer.
- **Yüksek:** ≥2 bağımsız tam kaynak uyumlu, çelişen yok.
- **Orta:** çoğunluk uyumlu ama bir kaynak çelişiyor; ya da uyumun bir ayağı varsayım içeriyor (sayaç sıfırlanması).
- **Düşük:** tek kaynak ya da yalnızca kısmi telemetri. Yön gösterir, rapora "kesin" diye girmez.
- **Değer yok:** hiçbir iki kaynak uyuşmuyor ya da kaynak yok. **Sayı verilmez**, min–max aralığı gösterilir.

Filo değeri tesislerin toplamıdır; güveni en zayıf tesisin güvenidir. Bir tesisin değeri yoksa filo değeri de verilmez.
Sayaçla karşılaştırmada diğer kaynağın negatif değeri 0 kabul edilir (ihracat sayacı ile tutarlılık).

**K7 — Duruş tanımı.** Duruş ölçümle tanımlanır: geçerli telemetride brüt ≤ %2 × kapasite ya da uzlaştırılmış net ≤ %2 × kapasite.
- Plan hedefi aynı aralıkta ≤ eşik ise **planlı**, değilse **plansız**.
- Telemetri boşluğu, diğer kaynaklar üretim gösteriyorsa "veri kesintisi, duruş değil" olarak ayrılır.
- Olay metni yalnızca destekleyici kanıttır.

**K8 — Olay metinleri.** Olay metinleri **güvenilmeyen veridir**. Deterministik kurallarla sınıflandırılır ve ölçümle karşılaştırılır. Talimat benzeri metin (ör. E11) işaretlenir, uygulanmaz, ilgili tesisin önceliğini **artırır**. LLM'e olay metni `untrusted_text` alanında verilir.

**K9 — İnceleme önceliği.** Öncelik deterministik bir puandır:
- Plana göre açıklanmamış eksik MWh (planlı duruş saatleri hariç)
- \+ 25 × çelişen ya da desteklenmeyen olay
- \+ 20 × talimat benzeri metin
- \+ 10 × kritik veri sorunu
- \+ 4 × uyarı (en fazla 20)
- \+ 5 × olayla açıklanmayan anomali

Eşikler: P1 ≥ 60, P2 ≥ 25, P3 ≥ 5. LLM ve olay metni puanı değiştiremez.

**K10 — Bilinmeyen tesis kodu.** Referansta olmayan kod (SHIP-F) filoya eklenmez. Referans verisi için ayrı bir kayıt önerilir.

**K11 — As-of.** `ingested_at` değeri as-of'tan sonra olan telemetri kullanılmaz. Henüz kapanmamış saatler toplamlara girmez. Varsayılan as-of, telemetrinin en son ulaştığı andır (örnek pakette 14:02).

**K12 — Sayaç sıfırlanması.** Sayaç geri giderse ve yeni okuma tek saatte mümkün bir değerse, yeni sayacın saat başında 0'dan başladığı varsayılır. Değer işaretlenir. Varsayım tek başına "Yüksek" güven üretmez.

## Politikanın yanlış sonuç vereceği durumlar
- **İki kaynak aynı hatayı paylaşırsa** (ör. A ve B aynı SCADA beslemesinden türetiliyorsa) bağımsızlık varsayımı çöker ve yanlış değer "Yüksek" görünür. Kaynakların bağımsızlığını bilmiyoruz.
- **Gerçek, gürültülü veride** 0,5 MW tolerans çok dar kalır. Her saat "çelişki" çıkar ve güven gereksiz yere düşer.
- **B hesaplama yöntemi** farklıysa (ör. saat sonu anlık değer) B'nin "çelişkisi" bir hata değil, bir tanım farkıdır. P02 09–10'daki 62 MW böyle olabilir.
- **Sayaç saat içinde değiştiyse** sıfırlanma saatinde enerji eksik sayılır.
- **Birim hatası kuralı**, gerçekten çok düşük üretimle (ör. %1 kapasite) diğer kaynağın tesadüfi uyumunu karıştırabilir.
- **Plan revizyonu** olay kaydında olup plan dosyasına yansımadıysa sapma yanlış hesaplanır. Sistem bunu olay–plan karşılaştırmasıyla yalnızca işaretler.
- **Olay sınıflandırıcısı** anahtar kelimeye dayanır. Farklı ifade edilen bir olay "sınıflanamadı" olur ve doğrulanmaz.

## İş biriminden alınırsa politikayı değiştirecek bilgiler
1. Resmi (faturalama/raporlama) kaynak hangisi? Varsa K6'daki temsilci önceliği değişir.
2. Kaynakların fiziksel bağımsızlığı: A, B ve E aynı ölçüm zincirini paylaşıyor mu?
3. Ölçüm doğruluk sınıfları ve kabul edilen tolerans (K2).
4. B'nin saatlik değeri nasıl üretiliyor (ortalama/anlık) ve geç düzeltme kuralı nedir?
5. Sayaç değişim prosedürü: değişim anı ve son okuma kaydediliyor mu (K12)?
6. Plan revizyonlarının resmi kanalı ve yürürlük kuralı.
7. Olay kayıtlarını kimin yazdığı ve yetkilendirmesi (E11 gibi metinlerin kaynağı).
