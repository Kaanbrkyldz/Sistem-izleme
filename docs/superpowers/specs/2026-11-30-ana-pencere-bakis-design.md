# Ana pencere: bir bakışta "sorun var mı?"

## Neden
Ana pencere oyun sırasında ikinci monitörde açık duruyor. Bakış tek bir soruya cevap arıyor: sorun var mı? Bugün bu cevap küçük bir çipte ve kutulara dağılmış rakamlarda. Gözün aramadan bulması gerekiyor. Mini mod tek ekranlı arkadaşlar için ve bu işin dışında.

## Hedefler
- Pencerenin en üstünde, tam genişlikte tek bir **durum şeridi**:
  - Yeşil: "✓ Her şey yolunda"
  - Turuncu: "Sıcak: CPU 82 °C"
  - Kırmızı: "⚠ GPU çok sıcak: 88 °C"
- Birden fazla sorun varsa ilki yazılır, sonuna "(+2)" eklenir.
- **Tüm sensörler** tablosu katlanır. Varsayılan hâli kapalı; açık/kapalı durumu hatırlanır.
- Tablo kapalıyken üstteki kutular boşalan yeri doldurur.

## Hedef dışı
- Kutuların, grafiklerin ve rakamların yeniden çizimi; mevcut bento düzeni kalır.
- Oyuna göre otomatik görünüm değiştirme (yol 2) ve elle Bakış/Ayrıntı düğmesi (yol 3).
- Mini mod.

## Kaçınılacaklar (çalışsa bile başarısızlık sayılır)
- Şeridin her saniye boyut değiştirip pencereyi zıplatması: şeridin yüksekliği sabit olmalı.
- Ek FPS/CPU yükü: şerit, `ApplyTrayAndAlarm` içinde zaten hesaplanan `hot` listesini ve seviyeyi kullanır, yeni sensör okuması yapmaz.

## Yaklaşımlar
1. **Tek düzen (seçilen):** Şerit hep üstte durur, ayrıntılar altta katlanır. Tek görünüm olduğu için bakımı en kolayı. Kırmızı şerit sorun olduğunda zaten göze batıyor.
2. **Oyuna göre otomatik sade görünüm:** Kullanıcı bunu oyun sırasında ikinci ekranda zaten açık tutuyor; görünümün kendiliğinden değişmesi şaşırtır ve iki düzenin bakımı gerekir.
3. **Elle Bakış/Ayrıntı düğmesi:** İki düzen gerektirir, üstelik her seferinde tıklamak gerekir.

## Tasarım
- **Şerit:** `MainForm` kökünde başlık satırı ile `_warning` arasına yeni bir satır eklenir; sabit yükseklikte, büyük yazılı bir panel olur.
  - Renk ve metin `ApplyTrayAndAlarm` içindeki seviye (0/1/2) ve `hot` listesinden gelir.
  - Seviye 1'de en sıcak CPU/GPU yazılır. "CPU okunamıyor" durumu turuncu gösterilir.
- **Başlıktaki `StatusChip` kaldırılır.** Şerit aynı bilgiyi daha büyük gösterdiği için ikisi birden tekrar olur. Bu benim kararım.
- **Katlama:** "Tüm sensörler ▾/▸" başlığı tıklanınca tablo gizlenir veya gösterilir. Kök satır stilleri değişir: kapalıyken bento satırı yüzde 100 olur, liste satırı yalnızca başlık yüksekliğinde kalır.
  - Durum `Settings.SensorsOpen` (bool, varsayılan false) alanında saklanır.
  - Tablo kapalıyken satırları güncellenmez.
- `_warning` satırı (PawnIO, ısınma eğilimi vb.) olduğu gibi kalır.

## Builder'a kalanlar
- Şerit yüksekliği, yazı boyutu, renk tonları: mevcut `Ok`/`Warn`/`Bad` renkleri ve `S()` ölçekleme kullanılır.
- Katlama başlığının görünüşü: mevcut `Card` başlık stiline uyar.
