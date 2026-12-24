# Vosk, yerel kitaplığına JNA üzerinden sınıf ve metot adlarıyla bağlanır.
-keep class com.sun.jna.** { *; }
-keep class org.vosk.** { *; }
-dontwarn java.awt.**
