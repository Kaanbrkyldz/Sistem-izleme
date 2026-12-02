# Oyunda "neden takılıyor?": arka plan, VRAM, kısma ve maç grafiği

## Neden
Kullanıcı maç sırasında ikinci monitörden "sorun var mı?" diye bakıyor. Sıcaklık tek başına yetmiyor: FPS düşünce **nedenini** görmek istiyor. Bu dört özellik, yeni durum şeridine ve oyun raporlarına oturuyor.

## Hedefler
1. **Arka planda CPU yiyen program:** oyun açıkken şeritte "Arka planda: chrome %18".
2. **VRAM:** GPU kutusunda "VRAM 11,2 / 16 GB". %95 ve üstünde şeritte "VRAM dolu: 15,6 / 16 GB".
3. **Kısma:** ekran kartı ısıdan yavaşlıyorsa şeritte "GPU ısıdan yavaşlıyor".
4. **Maç grafiği:** oyun raporları penceresinde seçili maçın CPU/GPU sıcaklık grafiği ve "son maçların ortalamasına göre ±X °C" karşılaştırması. Aynı karşılaştırma maç sonu bildirimine de eklenir.

## Hedef dışı / kaçınılacaklar
- Oyunun içine dokunan hiçbir şey olmayacak (FACEIT). Sadece Windows'un süreç listesi ve mevcut sensörler okunacak.
- Program öldürme ya da öncelik değiştirme yapılmayacak: sadece gösterilecek.
- Bildirim balonu çıkmayacak (1, 2, 3 yalnızca şeritte); oyun sırasında rahatsız etmesin.
- FPS'e etki olmayacak. Süreç taraması 5 sn'de bir ve arka iş parçacığında yapılacak.

## Keşif bulguları (bu bilgisayarda, RTX 5070 Ti / 9800X3D)
- VRAM için "GPU Memory Used / Total" (MB) sensörleri hazır, sadece gösterilmiyorlar.
- Kısmayı LibreHardwareMonitor doğrudan söylemiyor; "performans sınırı" sensörü yok. Saat hızı, yük ve sıcaklık var. Bu yüzden kısma bir **tahmin** olacak (aşağıda).
- Güç sınırına dayanmak (GPU Power %100) ekran kartı tam çalışırken normaldir, sorun değildir. Gösterilmeyecek.
- CPU kısması 95 °C civarında başlıyor ama mevcut CPU alarmı (85 °C) zaten daha önce kırmızı yanıyor. Ayrı CPU kısma uyarısı gereksiz.

## Yaklaşımlar
- **Şerit uyarı listesi (seçilen):** Şerit artık iki liste alıyor: kırmızı `hot` (eşik aşımı) ve turuncu `warn` (sıcak, CPU okunamıyor, VRAM dolu, kısma, arka plan). İlki yazılır, gerisi "(+N)". Tek yer, tek öncelik sırası.
- *Ayrı satır ya da kutu:* Şerit fikrine ters düşer; bakılacak ikinci bir yer çıkarır.
- *Bildirim balonu:* Tam ekranda zaten görünmüyor, oyunda da rahatsız eder.

## Tasarım
**Şerit metni** — `Alarms.Banner(IReadOnlyList<string> hot, IReadOnlyList<string> warn, bool loading)`:
- `hot` doluysa kırmızı "⚠  Çok sıcak: {hot[0]}" ve gerekirse "(+N)".
- `warn` doluysa turuncu "{warn[0]}" ve gerekirse "(+N)".
- İkisi de boşsa yeşil "✓  Her şey yolunda".
- `warn` sırası: "CPU okunamıyor", "Sıcak: CPU/GPU X °C", VRAM, kısma, arka plan.

**1. Arka plan** — yeni `BackgroundCpu` sınıfı:
- Yalnızca oyun açıkken 5 sn'de bir `Process.GetProcesses()` ile `TotalProcessorTime` farkı alınır. Erişilemeyen süreçler atlanır.
- Yüzde, tüm çekirdeklere göredir (Görev Yöneticisi gibi).
- Hariç tutulanlar: oyunun kendisi, Sistem İzleme, "Idle". Aynı isimli süreçler toplanır (chrome'un 20 alt süreci tek "chrome" olur).
- Son iki ölçümün ortalaması **%10 veya üstündeyse** en yüksek olan gösterilir.
- Oyun yokken hiçbir şey yapmaz.

**2. VRAM:**
- GPU kutusundaki üçüncü bilgi "Güç maks" yerine "VRAM 11,2 / 16 GB" olur. Güç maks zaten güç grafiğinde görünüyor.
- Kullanılan / toplam oranı %95 ve üstünde ise `warn` listesine eklenir.
- Sensör yoksa (bazı kartlar) gösterilmez.

**3. Kısma (tahmin):** Son 2 dakikada GPU yükü %90 veya üstündeyken ve sıcaklık 83 °C veya üstündeyken çekirdek saati, aynı 2 dakikadaki en yüksek saatin %90'ının altına düştüyse "GPU ısıdan yavaşlıyor" uyarısı çıkar. 83 °C, NVIDIA'nın varsayılan hedef sıcaklığı.

**4. Maç grafiği:**
- `GameReport`a `float?[]? CpuTrace, GpuTrace` eklenir. Her 30 sn'de bir, o aralığın en yüksek sıcaklığı kaydedilir.
- Eski raporlarda bu alan `null` olur, grafik çıkmaz.
- Raporlar penceresinde tablonun altında seçili maçın grafiği gösterilir; CPU turkuaz, GPU mor, mevcut grafik çizimi kullanılır.
- Altında karşılaştırma satırı: "GPU ort. 66 °C · aynı oyunun son 10 maçının ortalamasından +4 °C". En az 3 önceki maç yoksa satır çıkmaz.
- Maç sonu balonuna da aynı ±°C eklenir.

## Builder'a kalanlar
- Grafik kartının yüksekliği ve eksen yazıları; mevcut `HeroTile`/`PowerTile` grafik stiline uyar.
- `BackgroundCpu` için erişim hatalarının yutulması ve süreç nesnelerinin dispose edilmesi; `GameWatcher.FindRunning` ile aynı desen.
