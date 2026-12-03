# Sistem İzleme

İşlemci, ekran kartı, anakart ve disk sıcaklıklarını ve güç tüketimini gösteren küçük bir Windows uygulaması.

## İndir

**[En son sürümü indir → SistemIzleme.exe](https://github.com/Kaanbrkyldz/Sistem-izleme/releases/latest/download/SistemIzleme.exe)**

Kurulum yok: indirip çift tıklamanız yeterli. Windows 10/11, 64 bit. .NET kurmanıza gerek yok.

### İlk açılış

- **Yönetici izni** ister (sensörleri okumak için gerekli) → "Evet".
- Windows **"Bilgisayarınız korundu"** derse → "Ek bilgi" → "Yine de çalıştır". Exe dijital olarak imzalı olmadığı için bu uyarı çıkar.
- İşlemci sıcaklığı için **PawnIO** sürücüsünü kurmayı önerir → "Evet". Sürücü [resmi adresinden](https://github.com/namazso/PawnIO.Setup/releases) indirilir ve SHA256 ile doğrulanır. "Hayır" derseniz işlemci dışındaki her şey yine çalışır.

## Özellikler

- **Durum şeridi**: pencerenin en üstünde tek bakışta "Her şey yolunda" (yeşil), ısınma (turuncu) veya eşiği aşan parça (kırmızı). Oyunda takılmanın nedenini de söyler: arka planda işlemciyi %10'dan fazla kullanan program ("Arka planda: chrome %18"), dolan ekran kartı belleği (VRAM) ve ısıdan yavaşlayan ekran kartı
- İşlemci ve ekran kartı için büyük kutular: sıcaklık, güç, 2 dakikalık geçmiş grafiği
- Toplam güç ve CPU/GPU payı
- VRM, yonga seti, SSD'ler ve kasa sıcaklığı
- **RAM temizle**: bekleme belleğini (standby list) boşaltır; "Oto" açıksa boş RAM azalınca kendiliğinden yapar (ISLC gibi). Çalışan programların belleğine dokunmaz, bu yüzden oyunda takılma yapmaz.
- Tüm sensörler tablosu (sıcaklık + güç / fan + yük / hepsi); başlığına tıklayınca açılır/katlanır
- Alarm: CPU veya GPU eşiği aşınca bildirim; ayrıca GPU sıcak nokta (105 °C), GPU bellek (100 °C), VRM (105 °C) ve SSD (70 °C) için. Bu eşikler `ayarlar.json` içinde değiştirilir (0 = kapalı). Tepsi menüsü → "Alarm sesi" ile tam ekran oyunda da duyulur
- **Isınma eğilimi**: son 7 günü 2-4 hafta öncesiyle *aynı güç seviyesinde* karşılaştırır; CPU/GPU 5 °C'den fazla ısınmışsa toz/fan/macun uyarısı verir (en az 2 hafta kayıt gerekir)
- **Mini mod**: her zaman üstte duran küçük pencere; **Ctrl+Alt+M** ile her yerden aç/kapat, sağ tıkla saydamlık ve "tıklamayı geçir" (fare oyuna gider; kapatmak için tepsi menüsü)
- **Tepside canlı sıcaklık**: tepsi simgesi CPU sıcaklığını rakamla gösterir, renk sıcaklığa göre değişir
- **Geçmiş**: grafikler son 2 saati gösterir (program kapalıyken boşluk bırakmaz); her dakika `%AppData%\SistemIzleme\gecmis\` altına Excel'de açılan CSV yazılır (30 gün saklanır)
- **Oyun raporu**: CS2, Valorant, Fortnite gibi bir oyun kapanınca süre, en yüksek CPU/GPU sıcaklığı, ortalama güç ve harcanan enerji (kWh) bildirilir; tepsi menüsü → Oyun raporları; her maçın sıcaklık grafiği ve aynı oyunun önceki maçlarıyla karşılaştırma. Oyun listesi `ayarlar.json` içinde düzenlenebilir
- Ayarlar (alarm eşikleri, filtre, grafik aralığı, pencere ve mini konumu) hatırlanır
- Simge durumuna küçültünce saatin yanına iner
- **Windows ile başlat**: açıksa bilgisayar açılınca onay sormadan tepside başlar (Görev Zamanlayıcı)
- **Otomatik güncelleme**: yeni sürüm çıkınca üstte mavi "Güncelleme var" düğmesi belirir; tıklayınca indirip doğrular ve kendini yeniden başlatır. Tepsi menüsü → "Güncellemeleri denetle" ile elle de bakılır

## Notlar

- FACEIT, Vanguard gibi anti-cheat'ler donanım sürücülerine hassas olabilir. Sorun olursa oyundan önce uygulamayı kapatın; gerekirse PawnIO'yu Ayarlar → Uygulamalar'dan kaldırın.
- "Kasa" değeri anakart üzerindeki sensördür, kasa içi havadan biraz yüksek gösterir.

## Geliştirme

```powershell
cd src
dotnet publish -c Release -o ..\_publish
```

Yeni sürüm yayınlamak (sürümü artırır, derler, GitHub release oluşturur):

```powershell
.\yayinla.ps1 -Surum 1.0.1 -Notlar "Neler değişti"
```

Üçüncü taraf: sensör okuma [LibreHardwareMonitorLib](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor) (MPL-2.0), CPU erişimi [PawnIO](https://pawnio.eu) sürücüsü.
