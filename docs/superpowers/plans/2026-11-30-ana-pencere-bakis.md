# Ana pencere bakış düzeni Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Ana pencerenin üstüne tam genişlikte durum şeridi koymak ve "Tüm sensörler" tablosunu katlanır yapmak.

**Architecture:** Şerit metni saf bir fonksiyondan gelir (`Alarms.Banner`), böylece test edilebilir. Çizimi, mevcut `StatusChip`in yerini alan `StatusBanner` kontrolü yapar. Katlama işi `MainForm` kök tablosundaki satır stillerini değiştirerek yapılır.

**Tech Stack:** .NET 8 WinForms, mevcut `Card`/`DrawChip` çizim yardımcıları.

**Spec:** `docs/superpowers/specs/2026-11-30-ana-pencere-bakis-design.md`

## Global Constraints
- Şeridin yüksekliği sabit kalır; metin değişince yerleşim değişmez.
- Yeni sensör okuması yapılmaz; şerit, `ApplyTrayAndAlarm` içindeki `level` ve `hot` değerlerini kullanır.
- Tablo kapalıyken `ApplyGrid` çalışmaz.
- `Settings.SensorsOpen` varsayılanı `false`.

## Review Focus
- Birden çok eşik aşımı → ilk sorun yazılır, sonuna "(+N)" eklenir. Test: Task 1.
- CPU okunamıyor (PawnIO yok) → turuncu "CPU okunamıyor". Test: Task 1.
- Sıcaklık değeri yok (null) → yeşil şeritte "—" çıkmamalı, "Her şey yolunda" yazmalı. Test: Task 1.
- Tablo kapalıyken açılınca satırlar eksik kalmamalı → açarken `_rowKeys.Clear()`. Elle kontrol: Task 2.
- Uzun metin dar pencerede taşmamalı → `EndEllipsis`. Elle kontrol: Task 2.

---

### Task 1: Şerit metni

**Files:**
- Modify: `src/SistemIzleme/Alarms.cs`
- Test: scratchpad `updtest/Program.cs`

**Interfaces:**
- Produces: `public static string Banner(int level, IReadOnlyList<string> hot, float? cpu, float? gpu, bool cpuUnread)`

- [ ] **Step 1: Testleri yaz**
  - `Banner(0, [], 60, 55, false) == "✓  Her şey yolunda"`
  - `Banner(2, ["GPU 88 °C"], 70, 88, false) == "⚠  Çok sıcak: GPU 88 °C"`
  - `Banner(2, ["GPU 88 °C", "SSD 72 °C", "VRM 106 °C"], …) == "⚠  Çok sıcak: GPU 88 °C  (+2)"`
  - `Banner(1, [], 82, 70, false) == "Sıcak: CPU 82 °C"`, ve GPU daha sıcaksa GPU yazılır.
  - `Banner(1, [], null, 60, true) == "CPU okunamıyor"`
  - `Banner(-1, …) == "Yükleniyor"`
- [ ] **Step 2: Uygula, derle, testleri çalıştır.** Hepsi GEÇTİ olmalı.

### Task 2: StatusBanner + katlanır tablo

**Files:**
- Modify: `src/SistemIzleme/BentoTiles.cs` (`StatusChip` → `StatusBanner`)
- Modify: `src/SistemIzleme/MainForm.cs` (`BuildLayout`, `BuildHeader`, `ApplyTrayAndAlarm`, `RefreshAsync`)
- Modify: `src/SistemIzleme/Settings.cs` (`public bool SensorsOpen { get; set; }`)

- [ ] `StatusBanner : Control`: `Dock.Fill`, sabit yükseklik `S(52)`, yuvarlak dolgu; renkler `DrawChip` ile aynı paletten gelir. Metin "Segoe UI Semibold" 15 pt, ortalanmış ve `EndEllipsis`; `Set(text, level)` yalnızca değişince `Invalidate` yapar.
- [ ] Kök tabloya 5. satır eklenir (sırası: başlık, şerit, uyarı, bento, liste). Başlıktaki `_chip` kaldırılır.
- [ ] Liste kartında başlığa (üst `S(40)`) tıklanınca açılıp kapanır. Başlık metni "Tüm sensörler ▾" (açık) / "Tüm sensörler ▸" (kapalı) olur. Kapalıyken: bento satırı `Percent 100`, liste satırı `Absolute S(52)`, `_grid.Visible = false`. Açıkken bugünkü ölçüler geçerli. Durum kaydedilir; açılırken `_rowKeys.Clear()` çağrılır.
- [ ] `RefreshAsync`: `_settings.SensorsOpen` false ise `ApplyGrid` atlanır.
- [ ] README'ye bir satır eklenir.
- [ ] Release derlemesi 0 uyarı ile geçmeli; testler yeniden çalıştırılır; değişiklikler commit'lenir.
