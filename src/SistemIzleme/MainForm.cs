using System.Globalization;
using LibreHardwareMonitor.Hardware;

namespace SistemIzleme;

public sealed class MainForm : Form
{
    // ---- Renkler (koyu tema) ----
    private static readonly Color Bg = Color.FromArgb(18, 20, 26);
    private static readonly Color Surface = Color.FromArgb(28, 31, 40);
    private static readonly Color SurfaceAlt = Color.FromArgb(34, 38, 48);
    private static readonly Color TextMain = Color.FromArgb(232, 234, 240);
    private static readonly Color TextDim = Color.FromArgb(150, 156, 172);
    private static readonly Color Accent = Color.FromArgb(88, 166, 255);
    private static readonly Color Good = Color.FromArgb(76, 201, 128);
    private static readonly Color Warn = Color.FromArgb(240, 170, 60);
    private static readonly Color Hot = Color.FromArgb(240, 85, 85);

    private static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

    private readonly HardwareService _service = new();
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 1000 };
    private bool _busy;
    private bool _closing;
    private readonly bool _isAdmin = HardwareService.IsAdministrator();

    private readonly Tile _cpuTempTile = new("CPU Sıcaklık");
    private readonly Tile _cpuPowerTile = new("CPU Güç");
    private readonly Tile _gpuTempTile = new("GPU Sıcaklık");
    private readonly Tile _gpuPowerTile = new("GPU Güç");
    private readonly Tile _totalTile = new("Toplam Güç (CPU+GPU)");

    private readonly Label _status = new();
    private readonly Label _warning = new();
    private readonly ComboBox _filter = new();
    private readonly CheckBox _topMost = new();
    private readonly DataGridView _grid = new();

    private List<string> _rowKeys = new();

    public MainForm()
    {
        Text = "Sistem İzleme — Sıcaklık ve Güç";
        BackColor = Bg;
        ForeColor = TextMain;
        Font = new Font("Segoe UI", 10f);
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.None; // ölçeklemeyi S() ile kendimiz yapıyoruz
        Size = new Size(S(1100), S(760));
        MinimumSize = new Size(S(760), S(480));

        BuildLayout();

        _timer.Tick += async (_, _) => await RefreshAsync();
        Shown += async (_, _) =>
        {
            _status.Text = "Sensörler yükleniyor…";
            await RefreshAsync();
            _timer.Start();
        };
        FormClosing += (_, _) =>
        {
            _closing = true;
            _timer.Stop();
            _service.Dispose();
        };
    }

    // ------------------------------------------------------------------
    // Arayüz
    // ------------------------------------------------------------------

    private void BuildLayout()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 4,
            Padding = new Padding(16),
            BackColor = Bg,
        };
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, S(130))); // kutular
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));      // uyarı
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));      // araç çubuğu
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));  // tablo

        // Özet kutuları
        var tiles = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 5,
            RowCount = 1,
            BackColor = Bg,
            Margin = new Padding(0),
        };
        for (int i = 0; i < 5; i++) tiles.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 20));
        tiles.Controls.Add(_cpuTempTile, 0, 0);
        tiles.Controls.Add(_cpuPowerTile, 1, 0);
        tiles.Controls.Add(_gpuTempTile, 2, 0);
        tiles.Controls.Add(_gpuPowerTile, 3, 0);
        tiles.Controls.Add(_totalTile, 4, 0);
        root.Controls.Add(tiles, 0, 0);

        // Uyarı satırı
        _warning.AutoSize = true;
        _warning.ForeColor = Warn;
        _warning.Margin = new Padding(4, 10, 4, 0);
        _warning.Visible = false;
        _warning.MaximumSize = new Size(1600, 0);
        root.Controls.Add(_warning, 0, 1);

        // Araç çubuğu
        var bar = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            WrapContents = true,
            BackColor = Bg,
            Margin = new Padding(0, 10, 0, 8),
        };
        var filterLabel = new Label { Text = "Göster:", AutoSize = true, ForeColor = TextDim, Margin = new Padding(4, 7, 4, 0) };
        _filter.DropDownStyle = ComboBoxStyle.DropDownList;
        _filter.Width = S(230);
        _filter.BackColor = SurfaceAlt;
        _filter.ForeColor = TextMain;
        _filter.FlatStyle = FlatStyle.Flat;
        _filter.Items.AddRange(new object[] { "Sıcaklık + Güç (Watt)", "Sıcaklık + Güç + Fan + Yük", "Tüm sensörler" });
        _filter.SelectedIndex = 0;
        _filter.SelectedIndexChanged += async (_, _) => { _rowKeys.Clear(); await RefreshAsync(); };

        _topMost.Text = "Her zaman üstte";
        _topMost.AutoSize = true;
        _topMost.ForeColor = TextDim;
        _topMost.Margin = new Padding(20, 6, 4, 0);
        _topMost.CheckedChanged += (_, _) => TopMost = _topMost.Checked;

        _status.AutoSize = true;
        _status.ForeColor = TextDim;
        _status.Margin = new Padding(20, 7, 4, 0);

        bar.Controls.Add(filterLabel);
        bar.Controls.Add(_filter);
        bar.Controls.Add(_topMost);
        bar.Controls.Add(_status);
        root.Controls.Add(bar, 0, 2);

        // Sensör tablosu
        ConfigureGrid();
        root.Controls.Add(_grid, 0, 3);

        Controls.Add(root);
    }

    private void ConfigureGrid()
    {
        _grid.Dock = DockStyle.Fill;
        _grid.ReadOnly = true;
        _grid.AllowUserToAddRows = false;
        _grid.AllowUserToDeleteRows = false;
        _grid.AllowUserToResizeRows = false;
        _grid.RowHeadersVisible = false;
        _grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        _grid.MultiSelect = false;
        _grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        _grid.BorderStyle = BorderStyle.None;
        _grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        _grid.GridColor = SurfaceAlt;
        _grid.BackgroundColor = Surface;
        _grid.EnableHeadersVisualStyles = false;
        _grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
        _grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        _grid.ColumnHeadersHeight = S(36);
        _grid.RowTemplate.Height = S(30);
        _grid.ColumnHeadersDefaultCellStyle.BackColor = SurfaceAlt;
        _grid.ColumnHeadersDefaultCellStyle.ForeColor = TextDim;
        _grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = SurfaceAlt;
        _grid.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI Semibold", 9.5f);
        _grid.DefaultCellStyle.BackColor = Surface;
        _grid.DefaultCellStyle.ForeColor = TextMain;
        _grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(45, 60, 85);
        _grid.DefaultCellStyle.SelectionForeColor = TextMain;
        _grid.DefaultCellStyle.Padding = new Padding(6, 0, 6, 0);

        _grid.Columns.Add(Col("Bileşen", 30));
        _grid.Columns.Add(Col("Sensör", 26));
        _grid.Columns.Add(Col("Tür", 12));
        _grid.Columns.Add(Col("Anlık", 11, right: true));
        _grid.Columns.Add(Col("Min", 10, right: true));
        _grid.Columns.Add(Col("Maks", 10, right: true));
    }

    private static DataGridViewTextBoxColumn Col(string header, float weight, bool right = false)
    {
        var c = new DataGridViewTextBoxColumn
        {
            HeaderText = header,
            FillWeight = weight,
            SortMode = DataGridViewColumnSortMode.NotSortable,
        };
        if (right)
        {
            c.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            c.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleRight;
        }
        return c;
    }

    // ------------------------------------------------------------------
    // Yenileme
    // ------------------------------------------------------------------

    private async Task RefreshAsync()
    {
        if (_busy || _closing) return;
        _busy = true;
        try
        {
            Snapshot? snap;
            try
            {
                snap = await Task.Run(_service.Read);
            }
            catch (Exception ex)
            {
                if (_closing || IsDisposed) return;
                _status.Text = "Okuma hatası: " + ex.Message;
                return;
            }

            if (snap == null || _closing || IsDisposed) return;
            ApplySummary(snap.Summary);
            ApplyGrid(snap.Readings);
            _status.Text = "Son güncelleme: " + DateTime.Now.ToString("HH:mm:ss", Tr) + "  •  her 1 sn";
        }
        finally
        {
            _busy = false;
        }
    }

    private void ApplySummary(Summary s)
    {
        _cpuTempTile.Set(Fmt(s.CpuTemp, "°C", 0), s.CpuName ?? "CPU bulunamadı", TempColor(s.CpuTemp));
        _cpuPowerTile.Set(Fmt(s.CpuPower, "W", 1), s.CpuName ?? "CPU bulunamadı", Accent);
        _gpuTempTile.Set(Fmt(s.GpuTemp, "°C", 0), s.GpuName ?? "GPU bulunamadı", TempColor(s.GpuTemp));
        _gpuPowerTile.Set(Fmt(s.GpuPower, "W", 1), s.GpuName ?? "GPU bulunamadı", Accent);
        _totalTile.Set(Fmt(s.TotalPower, "W", 1), "Tahmini, tüm sistem değil", Accent);

        var warnings = new List<string>();
        if (!_isAdmin)
            warnings.Add("⚠ Uygulama yönetici olarak çalışmıyor; bazı sensörler okunamaz. Sağ tık → \"Yönetici olarak çalıştır\".");
        if (s.CpuHasNoTemperature)
            warnings.Add("⚠ CPU sıcaklığı okunamıyor. PawnIO sürücüsünü kurup uygulamayı yeniden başlatın: https://pawnio.eu");
        _warning.Text = string.Join(Environment.NewLine, warnings);
        _warning.Visible = warnings.Count > 0;
    }

    private bool PassesFilter(SensorReading r) => _filter.SelectedIndex switch
    {
        0 => r.SensorType is SensorType.Temperature or SensorType.Power,
        1 => r.SensorType is SensorType.Temperature or SensorType.Power or SensorType.Fan or SensorType.Load,
        _ => true,
    };

    private void ApplyGrid(IReadOnlyList<SensorReading> readings)
    {
        var rows = readings
            .Where(PassesFilter)
            // Intel "Distance to TjMax" değerleri sıcaklık değil; kafa karıştırmasın diye sadece "Tüm sensörler"de göster.
            .Where(r => _filter.SelectedIndex == 2 || !r.Name.Contains("Distance", StringComparison.OrdinalIgnoreCase))
            .OrderBy(r => HardwareOrder(r.HardwareType))
            .ThenBy(r => r.HardwareName, StringComparer.CurrentCulture)
            .ThenBy(r => TypeOrder(r.SensorType))
            .ToList();

        var keys = rows.Select(r => r.Key).ToList();
        bool structureChanged = !keys.SequenceEqual(_rowKeys);

        if (structureChanged)
        {
            int firstVisible = _grid.FirstDisplayedScrollingRowIndex;
            _grid.SuspendLayout();
            _grid.Rows.Clear();
            foreach (var r in rows)
                _grid.Rows.Add(r.HardwareName, r.Name, TypeName(r.SensorType), "", "", "");
            _rowKeys = keys;
            if (firstVisible >= 0 && firstVisible < _grid.Rows.Count)
            {
                try { _grid.FirstDisplayedScrollingRowIndex = firstVisible; }
                catch (InvalidOperationException) { /* pencere küçültülmüşse kaydırma yapılamaz */ }
            }
            _grid.ResumeLayout();
        }

        for (int i = 0; i < rows.Count; i++)
        {
            var r = rows[i];
            var cells = _grid.Rows[i].Cells;
            var (unit, dec) = UnitOf(r.SensorType);
            cells[3].Value = Fmt(r.Value, unit, dec);
            cells[4].Value = Fmt(r.Min, unit, dec);
            cells[5].Value = Fmt(r.Max, unit, dec);
            cells[3].Style.ForeColor = r.SensorType == SensorType.Temperature ? TempColor(r.Value) : TextMain;
        }
    }

    // ------------------------------------------------------------------
    // Yardımcılar
    // ------------------------------------------------------------------

    /// <summary>96 DPI'ye göre verilen pikseli ekran ölçeğine çevirir (%125, %150 vb.).</summary>
    private static int S(int px) => (int)Math.Round(px * DpiScale);

    private static readonly float DpiScale = GetDpiScale();

    private static float GetDpiScale()
    {
        try
        {
            using var g = Graphics.FromHwnd(IntPtr.Zero);
            return Math.Max(1f, g.DpiX / 96f);
        }
        catch
        {
            return 1f;
        }
    }

    private static string Fmt(float? v, string unit, int decimals)
    {
        if (!v.HasValue) return "—";
        var n = v.Value.ToString("N" + decimals, Tr);
        return unit.Length == 0 ? n : n + " " + unit;
    }

    private static Color TempColor(float? t) => t switch
    {
        null => TextDim,
        < 60 => Good,
        < 80 => Warn,
        _ => Hot,
    };

    private static (string unit, int decimals) UnitOf(SensorType t) => t switch
    {
        SensorType.Temperature => ("°C", 1),
        SensorType.Power => ("W", 1),
        SensorType.Load => ("%", 1),
        SensorType.Fan => ("RPM", 0),
        SensorType.Clock => ("MHz", 0),
        SensorType.Voltage => ("V", 3),
        SensorType.Current => ("A", 2),
        SensorType.Control => ("%", 1),
        SensorType.Level => ("%", 1),
        SensorType.Humidity => ("%", 1),
        SensorType.Data => ("GB", 1),
        SensorType.SmallData => ("MB", 0),
        SensorType.Throughput => ("B/s", 0),
        SensorType.Frequency => ("Hz", 0),
        SensorType.Energy => ("mWh", 0),
        SensorType.Flow => ("L/h", 1),
        SensorType.Noise => ("dBA", 0),
        _ => ("", 2),
    };

    private static string TypeName(SensorType t) => t switch
    {
        SensorType.Temperature => "Sıcaklık",
        SensorType.Power => "Güç",
        SensorType.Load => "Yük",
        SensorType.Fan => "Fan",
        SensorType.Clock => "Saat hızı",
        SensorType.Voltage => "Voltaj",
        SensorType.Current => "Akım",
        SensorType.Control => "Fan kontrol",
        SensorType.Data => "Veri",
        SensorType.SmallData => "Veri",
        SensorType.Throughput => "Aktarım",
        SensorType.Level => "Seviye",
        _ => t.ToString(),
    };

    private static int TypeOrder(SensorType t) => t switch
    {
        SensorType.Temperature => 0,
        SensorType.Power => 1,
        SensorType.Load => 2,
        SensorType.Fan => 3,
        _ => 4 + (int)t,
    };

    private static int HardwareOrder(HardwareType t) => t switch
    {
        HardwareType.Cpu => 0,
        HardwareType.GpuNvidia or HardwareType.GpuAmd or HardwareType.GpuIntel => 1,
        HardwareType.Motherboard or HardwareType.SuperIO => 2,
        HardwareType.Memory => 3,
        HardwareType.Storage => 4,
        HardwareType.Psu => 5,
        _ => 6,
    };

    // ------------------------------------------------------------------
    // Özet kutusu
    // ------------------------------------------------------------------

    private sealed class Tile : Panel
    {
        private readonly Label _title = new();
        private readonly Label _value = new();
        private readonly Label _sub = new();

        public Tile(string title)
        {
            Dock = DockStyle.Fill;
            Margin = new Padding(6);
            Padding = new Padding(14, 10, 14, 10);
            BackColor = Surface;

            _title.Text = title;
            _title.Dock = DockStyle.Top;
            _title.Height = S(24);
            _title.ForeColor = TextDim;
            _title.Font = new Font("Segoe UI", 9.5f);

            _value.Text = "—";
            _value.Dock = DockStyle.Fill;
            _value.ForeColor = TextMain;
            _value.Font = new Font("Segoe UI Semibold", 22f);
            _value.TextAlign = ContentAlignment.MiddleLeft;

            _sub.Dock = DockStyle.Bottom;
            _sub.Height = S(20);
            _sub.ForeColor = TextDim;
            _sub.Font = new Font("Segoe UI", 8.5f);
            _sub.AutoEllipsis = true;

            // Dock sırası: önce Fill, sonra Top/Bottom eklenmeli.
            Controls.Add(_value);
            Controls.Add(_sub);
            Controls.Add(_title);
        }

        public void Set(string value, string sub, Color color)
        {
            _value.Text = value;
            _value.ForeColor = color;
            _sub.Text = sub;
        }
    }
}
