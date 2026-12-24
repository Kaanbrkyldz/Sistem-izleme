# Halı Saha Skor

Haftalık halı saha maçları için Android uygulaması ve ana ekran widget'ı. Sistem İzleme'den bağımsızdır, sadece aynı depoda durur.

## Nasıl çalışır

- **Widget**: solda Siyah, sağda Beyaz takım. `+` gol ekler, `−` o takımın son golünü siler. Altta oyuncu isimleri var; isme dokununca gol hem oyuncuya hem takımına yazılır. İnternet gerekmez.
- **Önce `+`, sonra isim**: aynı takımda `+`'dan sonraki 20 saniye içinde isme dokunulursa yeni gol eklenmez, o gol oyuncuya yazılır.
- **Kadro**: oyuncular bir kez eklenir; her hafta Siyah / Beyaz / Yok seçilir.
- **Kilit ekranı**: Maç sekmesindeki "Kilit ekranında" açıkken skor bildirim olarak durur. Genişletince isimler çıkar; `+`, `−` ve isimler telefonun kilidi açılmadan çalışır.
- **Sesli komut**: açıkken telefon maç boyunca dinler. "Kaan gol attı" ya da sadece "Kaan" golü yazar ve skoru sesli okur, "geri al" son golü siler. "Kaan pas ver" gibi cümleler sayılmaz; aynı oyuncu 10 saniye içinde ikinci kez yazılmaz.
- **Ekran görüntüsünden kadro**: Kadrova'daki saha görünümünün ekran görüntüsü uygulamaya paylaşılınca (ya da Kadro'dan seçilince) isimler okunur; beyaz zemindekiler Beyaz'a, siyah zemindekiler Siyah'a geçer.
- **Maçı bitir**: skor, golleri atanlar ve atamayanlar Geçmiş'e kaydedilir, skor sıfırlanır.

Android 8.0 ve üstü. Ses ve resim telefonda işlenir; uygulamanın internet izni yoktur.

### Sesle tanınmayan isimler

Konuşma modeli yaklaşık 98 bin kelime bilir ve listesinde olmayan ismi duyamaz. Kadro'da böyle oyuncuların altında "Sesle tanınmaz" yazar; isme dokunup "Sesle söylenen ad" girilir.

## Geliştirme

```bash
./gradlew testDebugUnitTest   # testler
./gradlew assembleRelease     # app/build/outputs/apk/release/app-release.apk
```

Android SDK (platform 36) ve JDK 17+ gerekir. İlk derleme konuşma modelini (35 MB) indirir ve SHA-256 ile doğrular. x86_64 emülatör için `-Pemulator` ekleyin.

Kitaplıklar: [Vosk](https://alphacephei.com/vosk/) ve `vosk-model-small-tr-0.3` (Apache 2.0), [ML Kit metin tanıma](https://developers.google.com/ml-kit/vision/text-recognition/v2).

### İmza anahtarı

Yayın APK'sı `halisaha.jks` ve `keystore.properties` ile imzalanır. İkisi de bu klasörde durmalıdır; depo herkese açık olduğu için git'e eklenmezler. Dosyalar yoksa APK debug anahtarıyla imzalanır ve telefondaki uygulamanın üstüne kurulamaz: önce eskisini silmek gerekir, bu da kayıtlı maçları siler.

### GitHub Releases'a APK koymayın

Sistem İzleme'nin otomatik güncellemesi bu deponun *en son* sürümüne (`releases/latest`) bakar. Buraya APK sürümü eklenirse Windows uygulamasının güncellemesi bozulur.
