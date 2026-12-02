# Oyunda "neden takılıyor?" Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Şeride arka plan CPU, VRAM ve GPU kısma uyarıları eklemek; maç raporlarına sıcaklık grafiği ve karşılaştırma eklemek.

**Architecture:** Kararlar saf, test edilebilir fonksiyonlarda verilir (`Alarms`, `GpuThrottle`, `BackgroundCpu.Pick`, `GameWatcher.Compare`). `MainForm` bunları her saniye çağırıp şeride iki liste verir: `hot` ve `warn`.

**Tech Stack:** .NET 8 WinForms, LibreHardwareMonitorLib 0.9.6, `System.Diagnostics.Process`.

**Spec:** `docs/superpowers/specs/2026-12-02-oyunda-neden-yavas-design.md`

## Global Constraints
- Eşikler: arka plan ≥ %10 (tüm çekirdeklere göre, son 2 ölçüm ortalaması); VRAM ≥ %95; kısma: yük ≥ %90, sıcaklık ≥ 83 °C, saat < 2 dk içindeki en yüksek saatin %90'ı.
- Yeni uyarılar için balon çıkmaz. Süreç taraması yalnızca oyun açıkken, 5 sn'de bir ve arka iş parçacığında yapılır.
- `warn` sırası: CPU okunamıyor → Sıcak → VRAM → kısma → arka plan.
- Eski `raporlar.json` dosyası okunmaya devam eder (yeni alanlar `null` olur).

## Review Focus
- Saniyelik `Tick` içinde menüde yük düşünce saat düşmesi → kısma sayılmaz (yük < %90). Test: Task 2.
- Kısma değerlendirmesinde 2 dk'dan eski en yüksek saat → hesaba katılmaz. Test: Task 2.
- chrome'un birden fazla süreci → tek satırda toplanır; yeni açılan süreç (önceki ölçümde yok) → ilk ölçümde sayılmaz. Test: Task 2.
- Eski rapor (trace yok), aynı oyundan 3'ten az önceki maç → karşılaştırma `null`. Test: Task 3.
- VRAM sensörü olmayan kart → bilgi gösterilmez ("—" değil), uyarı da çıkmaz. Test: Task 1.

---

### Task 1: Şerit iki liste + VRAM
**Files:** `Alarms.cs`, `MainForm.cs` (`ApplyTrayAndAlarm`, `ApplySummary`), test `updtest/Program.cs`
**Produces:**
- `Alarms.Banner(IReadOnlyList<string> hot, IReadOnlyList<string> warn, bool loading) -> (string Text, int Level)`
- `Alarms.Vram(IReadOnlyList<SensorReading> r, string? gpuName) -> (float UsedMb, float TotalMb)?`, okuduğu sensörler "GPU Memory Used" ve "GPU Memory Total"
- `Alarms.VramText((float, float) v) -> string`, örnek: `"11,2 / 16 GB"` (GB = MB/1024, 1 ondalık, toplam yuvarlanır)
- [ ] Testler:
  - `Banner([], [], false) == ("✓  Her şey yolunda", 0)`
  - `Banner(["GPU 88 °C","SSD 72 °C"], ["VRAM dolu: …"], false) == ("⚠  Çok sıcak: GPU 88 °C  (+1)", 2)`
  - `Banner([], ["Sıcak: CPU 82 °C","Arka planda: chrome %18"], false) == ("Sıcak: CPU 82 °C  (+1)", 1)`
  - `loading` → `("Yükleniyor", -1)`
  - `Vram` sensör yokken `null` döner
  - `VramText((11469, 16303)) == "11,2 / 16 GB"`
- [ ] Uygula. Bu iş eski `Banner` testlerinin yerini alır.

### Task 2: GPU kısma + arka plan CPU
**Files:** create `Slowdown.cs` (`GpuThrottle`, `BackgroundCpu`), test `updtest/Program.cs`
**Produces:**
- `GpuThrottle.Push(DateTime now, float? load, float? temp, float? clockMhz) -> bool`. Pencere 2 dk; true dönerse "GPU ısıdan yavaşlıyor" yazılır.
- `BackgroundCpu.Pick(IReadOnlyDictionary<int,(string Name, TimeSpan Cpu)> before, IReadOnlyDictionary<int,(string Name, TimeSpan Cpu)> after, double seconds, int cores, ISet<string> exclude) -> Dictionary<string,double>`: isim → yüzde. Anahtar PID; yalnızca iki ölçümde de olan PID'ler sayılır.
- `BackgroundCpu.SampleAsync(string game) -> Task<(string Name, double Pct)?>`. 5 sn'de bir çağrılır; son 2 `Pick` sonucunun ortalaması %10 veya üstündeyse en yüksek olanı döndürür. `Reset()` oyun bitince çağrılır.
- [ ] Testler:
  - Yük 99, 85 °C, saat 2850 → 2500 → `true`
  - Yük 40 iken aynı düşüş → `false`
  - 80 °C → `false`
  - 3 dk önceki 2850 + şimdi 2500 (araya 2600'ler) → `false`
  - `Pick`: iki chrome PID'i 5 sn'de 1 sn + 0,6 sn, 16 çekirdek → chrome = 2 %; yeni PID sayılmaz; `exclude` uygulanır.
- [ ] `MainForm`: `GpuThrottle` her saniye beslenir (GPU "Load GPU Core", "Clock GPU Core"). `BackgroundCpu` yalnızca `_games.CurrentGame != null` iken 5 sn'de bir beklenmeden (fire-and-forget) çalışır ve sonucu `_background` alanına yazar.

### Task 3: Maç grafiği + karşılaştırma
**Files:** `GameReports.cs`, `ReportsForm.cs`, `MainForm.OnGameFinished`, test `updtest/Program.cs`
**Produces:**
- `GameReport` sonuna `float?[]? CpuTrace = null, float?[]? GpuTrace = null` eklenir; 30 sn kovalarında en yüksek değer tutulur, son yarım kova da dahil.
- `GameWatcher.Compare(GameReport r, IReadOnlyList<GameReport> all) -> string?`. Aynı oyunun `r`den önceki en fazla 10 maçı; 3'ten azsa `null`. Örnek çıktı: `"GPU ort. 66 °C (son 10 maça göre +4 °C) · CPU ort. 70 °C (−1 °C)"`
- [ ] Testler:
  - 65 saniyelik `Tick` → trace uzunluğu 3, içinde kova zirvesi
  - `Compare`, 2 önceki maçla `null` döner; 4 maçla doğru farkı verir
  - Trace'siz eski JSON yüklenince alan `null` olur
- [ ] `ReportsForm`: tablonun altında `S(220)` yüksekliğinde bir `TraceTile : Card` (CPU turkuaz, GPU mor çizgi) ve karşılaştırma satırı; seçim değişince güncellenir.
- [ ] Balon: `Describe` metnine `Compare` sonucu eklenir (null değilse).

### Son
- [ ] Release derlemesi 0 uyarı ile geçmeli, tüm testler GEÇTİ olmalı. README güncellenir, her görev ayrı commit'lenir.
