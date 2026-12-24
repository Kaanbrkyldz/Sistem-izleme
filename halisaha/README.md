# Halı Saha Skor

Haftalık halı saha maçları için Android uygulaması ve ana ekran widget'ı. Sistem İzleme'den bağımsızdır, sadece aynı depoda durur.

## Nasıl çalışır

- **Widget**: solda Siyah, sağda Beyaz takım. `+` gol ekler, `−` o takımın son golünü siler. Altta oyuncu isimleri var; isme dokununca gol hem oyuncuya hem takımına yazılır. İnternet gerekmez.
- **Önce `+`, sonra isim**: aynı takımda `+`'dan sonraki 20 saniye içinde isme dokunulursa yeni gol eklenmez, o gol oyuncuya yazılır.
- **Kadro**: oyuncular bir kez eklenir; her hafta Siyah / Beyaz / Yok seçilir.
- **Maçı bitir**: skor, golleri atanlar ve atamayanlar Geçmiş'e kaydedilir, skor sıfırlanır.

Android 8.0 ve üstü.

## Geliştirme

```bash
./gradlew testDebugUnitTest   # testler
./gradlew assembleRelease     # app/build/outputs/apk/release/app-release.apk
```

Android SDK (platform 36) ve JDK 17+ gerekir.

### İmza anahtarı

Yayın APK'sı `halisaha.jks` ve `keystore.properties` ile imzalanır. İkisi de bu klasörde durmalıdır; depo herkese açık olduğu için git'e eklenmezler. Dosyalar yoksa APK debug anahtarıyla imzalanır ve telefondaki uygulamanın üstüne kurulamaz: önce eskisini silmek gerekir, bu da kayıtlı maçları siler.

### GitHub Releases'a APK koymayın

Sistem İzleme'nin otomatik güncellemesi bu deponun *en son* sürümüne (`releases/latest`) bakar. Buraya APK sürümü eklenirse Windows uygulamasının güncellemesi bozulur.
