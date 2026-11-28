# Sistem İzleme

Bilgisayarındaki bileşenlerin **sıcaklıklarını (°C)** ve **güç tüketimlerini (Watt)** tek pencerede gösteren Windows uygulaması.

Veriler [LibreHardwareMonitor](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor) kütüphanesiyle okunur ve her saniye yenilenir.

## Ne gösterir?

**Üstteki özet kutuları**

| Kutu | Açıklama |
|---|---|
| CPU Sıcaklık | CPU Package (Intel) / Tctl-Tdie (AMD) |
| CPU Güç | CPU paket gücü (W) |
| GPU Sıcaklık | Ekran kartı çekirdek sıcaklığı |
| GPU Güç | Ekran kartı gücü (W) |
| Toplam Güç | CPU paketi + harici ekran kart(lar)ı. **Tahminidir**; anakart, RAM, disk, fan gibi parçaları içermez. Duvardan çekilen gerçek güç için prizli wattmetre gerekir. |

Sıcaklık renkleri: yeşil < 60 °C, turuncu 60–80 °C, kırmızı ≥ 80 °C.

**Alttaki tablo**: CPU, GPU, anakart, RAM, diskler (NVMe/SSD), PSU vb. tüm bileşenlerin sensörleri; anlık, en düşük ve en yüksek değerleriyle. "Göster" menüsünden sadece Sıcaklık + Güç, ek olarak Fan + Yük ya da tüm sensörler seçilebilir.

## Kurulum / Çalıştırma

1. `SistemIzleme.exe` dosyasını indir (kurulum gerekmez, .NET yüklü olması gerekmez).
2. Çift tıkla. Sensörlere erişmek için **yönetici izni** ister, "Evet" de.
3. **CPU sıcaklığı "—" görünüyorsa**: [PawnIO](https://pawnio.eu) sürücüsünü kur ve uygulamayı yeniden aç. (LibreHardwareMonitor'ın yeni sürümleri işlemci sensörlerini bu sürücüyle okur.) Uygulama bu durumda üstte uyarı gösterir.

> Windows SmartScreen "tanınmayan uygulama" uyarısı verirse: **Ek bilgi → Yine de çalıştır**. (Dosya imzasız olduğu için bu normaldir.)

## Kaynaktan derleme

.NET 8 SDK gerekir:

```
dotnet publish src/SistemIzleme/SistemIzleme.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o dist
```

GitHub Actions her push'ta `.exe`'yi derleyip **Actions → son çalıştırma → Artifacts** altına koyar. `v1.0.0` gibi bir tag atılırsa Releases sayfasına da ekler.

## Gereksinimler

- Windows 10 / 11 (64-bit)
- Yönetici izni
