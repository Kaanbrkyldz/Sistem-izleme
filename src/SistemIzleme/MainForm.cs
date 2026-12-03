using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using LibreHardwareMonitor.Hardware;

namespace SistemIzleme;

public sealed class MainForm : Form
{
	internal static readonly Color Bg = Color.FromArgb(18, 18, 18);

	internal static readonly Color Surface = Color.FromArgb(29, 29, 31);

	internal static readonly Color SurfaceAlt = Color.FromArgb(42, 42, 45);

	internal static readonly Color CardBorder = Color.FromArgb(40, 40, 43);

	internal static readonly Color GroupAlt = Color.FromArgb(35, 35, 38);

	internal static readonly Color TextMain = Color.FromArgb(237, 237, 237);

	internal static readonly Color TextDim = Color.FromArgb(154, 154, 159);

	internal static readonly Color TextFaint = Color.FromArgb(115, 115, 120);

	internal static readonly Color Accent = Color.FromArgb(88, 166, 255);

	internal static readonly Color CpuColor = Color.FromArgb(45, 212, 191);

	internal static readonly Color GpuColor = Color.FromArgb(167, 139, 250);

	internal static readonly Color Good = Color.FromArgb(76, 201, 128);

	internal static readonly Color Warn = Color.FromArgb(240, 168, 60);

	internal static readonly Color Hot = Color.FromArgb(240, 85, 85);

	internal static readonly CultureInfo Tr = CultureInfo.GetCultureInfo("tr-TR");

	private static readonly Font GroupFont = new Font("Segoe UI Semibold", 10.5f);

	private static readonly float DpiScale = GetDpiScale();

	private static readonly Icon AppIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath) ?? SystemIcons.Application;

	private readonly HardwareService _service = new HardwareService();

	private readonly Timer _timer = new Timer
	{
		Interval = 1000
	};

	private bool _busy;

	private bool _closing;

	private readonly bool _isAdmin = HardwareService.IsAdministrator();

	private readonly HeroTile _cpuHero = new HeroTile("İşlemci", CpuColor);

	private readonly HeroTile _gpuHero = new HeroTile("Ekran kartı", GpuColor);

	private readonly PowerTile _powerTile = new PowerTile();

	private readonly SmallTile[] _small = Enumerable.Range(0, 5).Select(_ => new SmallTile()).ToArray();

	private readonly RamTile _ramTile = new RamTile();

	private readonly Settings _settings = Settings.Load();

	private DateTime _lastPurge = DateTime.MinValue;

	private readonly StatusBanner _banner = new StatusBanner();

	private readonly GpuThrottle _throttle = new GpuThrottle();

	private readonly BackgroundCpu _backgroundCpu = new BackgroundCpu();

	private (string Name, double Percent)? _background;

	private bool _backgroundBusy;

	private int _backgroundTick;

	private TableLayoutPanel _root = null!;

	private readonly Card _sensorCard = new Card();

	private readonly Label _status = new Label();

	private readonly Label _warning = new Label();

	private readonly Segmented _filter = new Segmented("Sıcaklık + Güç", "+ Fan + Yük", "Tüm sensörler");

	private readonly Toggle _topMost = new Toggle("Üstte tut");

	private readonly PillButton _miniButton = new PillButton("Mini mod");

	private readonly PillButton _checkUpdateButton = new PillButton("Güncellemeleri denetle", miniIcon: false);

	private bool _checkingUpdate;

	private readonly MiniForm _mini = new MiniForm(AppIcon);

	private readonly UpdateBadge _updateBadge = new UpdateBadge();

	private readonly Timer _updateTimer = new Timer
	{
		Interval = 6 * 60 * 60 * 1000
	};

	private UpdateInfo? _update;

	private bool _updating;

	private readonly Segmented _range = new Segmented(History.RangeLabels);

	private readonly TrayTemperature _trayTemp = new TrayTemperature();

	private readonly HistoryLog _log = new HistoryLog();

	private readonly GameWatcher _games = new GameWatcher();

	private readonly ToolStripMenuItem _clickThroughItem = new ToolStripMenuItem("Mini: tıklamayı geçir");

	private readonly ToolStripMenuItem _soundItem = new ToolStripMenuItem("Alarm sesi");

	private string? _trendWarning;

	private DateTime _trendChecked = DateTime.MinValue;

	private ReportsForm? _reports;

	/// <summary>The last balloon was a game report, so clicking it opens the reports window.</summary>
	private bool _balloonOpensReports;

	private const int HotkeyId = 1;

	private readonly DataGridView _grid = new DataGridView();

	private readonly NotifyIcon _tray = new NotifyIcon();

	private readonly Stepper _cpuAlarm = new Stepper("CPU ≥", 85, 40, 110);

	private readonly Stepper _gpuAlarm = new Stepper("GPU ≥", 83, 40, 110);

	private List<string> _rowKeys = new List<string>();

	private DateTime _lastAlarm = DateTime.MinValue;

	private readonly Toggle _autostart = new Toggle("Windows ile başlat");

	private bool _syncingAutostart;

	private bool _hiddenStartPending;

	private bool _started;

	/// <param name="startHidden">Started by the logon task: run in the tray without showing the window.</param>
	public MainForm(bool startHidden = false)
	{
		_hiddenStartPending = startHidden;
		Text = "Sistem İzleme — Sıcaklık ve Güç";
		BackColor = Bg;
		ForeColor = TextMain;
		Font = new Font("Segoe UI", 10f);
		base.StartPosition = FormStartPosition.CenterScreen;
		base.AutoScaleMode = AutoScaleMode.None;
		// fit smaller / high-scaling screens (e.g. 1366x768 or 1080p at 150 %)
		Rectangle work = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1920, 1040);
		base.Size = new Size(Math.Min(S(1440), work.Width), Math.Min(S(960), work.Height));
		MinimumSize = new Size(Math.Min(S(960), work.Width), Math.Min(S(680), work.Height));
		base.Icon = AppIcon;
		RestoreWindowBounds();
		BuildLayout();
		BuildTray();
		_mini.RestoreRequested += delegate
		{
			RestoreFromTray();
		};
		_mini.OpacityPercent = _settings.MiniOpacity;
		_mini.ClickThrough = _settings.MiniClickThrough;
		_clickThroughItem.Checked = _settings.MiniClickThrough;
		if (_settings.MiniLocation is { Length: 2 } ml && Screen.AllScreens.Any(sc => sc.WorkingArea.Contains(ml[0] + S(20), ml[1] + S(20))))
		{
			_mini.Location = new Point(ml[0], ml[1]);
		}
		_mini.SettingsChanged += delegate
		{
			SaveMiniSettings();
		};
		base.ResizeEnd += delegate
		{
			SaveWindowBounds();
		};
		_timer.Tick += async delegate
		{
			await RefreshAsync();
		};
		base.Shown += async delegate
		{
			await StartAsync();
		};
		_updateTimer.Tick += async delegate
		{
			await CheckUpdateAsync();
			await CheckTrendAsync();
		};
		base.FormClosing += delegate(object? _, FormClosingEventArgs e)
		{
			// the window's X only hides to the tray; tray "Çıkış", the updater and Windows shutdown really exit
			if (e.CloseReason == CloseReason.UserClosing && !_exiting)
			{
				e.Cancel = true;
				HideToTray();
				return;
			}
			_closing = true;
			_timer.Stop();
			_updateTimer.Stop();
			SaveWindowBounds();
			_log.Flush(); // the minute in progress
			if (_games.Stop() is GameReport running)
			{
				GameWatcher.Save(running); // game still open while the app exits (e.g. Windows shutdown)
			}
			UnregisterHotKey(Handle, HotkeyId);
			_tray.Visible = false;
			_tray.Dispose();
			_trayTemp.Dispose();
			_mini.Dispose();
			_service.Dispose();
		};
		base.Resize += delegate
		{
			if (base.WindowState == FormWindowState.Minimized)
			{
				HideToTray();
			}
		};
	}

	private bool _exiting;

	public const string ShowSignalName = "Local\\SistemIzleme.Goster";

	private readonly System.Threading.EventWaitHandle _showSignal = new System.Threading.EventWaitHandle(false, System.Threading.EventResetMode.AutoReset, ShowSignalName);

	/// <summary>Another launch of the exe sets the signal: bring this window back instead of a second copy.</summary>
	private void ListenForShowSignal()
	{
		System.Threading.Thread listener = new System.Threading.Thread(() =>
		{
			while (_showSignal.WaitOne() && !_closing)
			{
				try
				{
					BeginInvoke(RestoreFromTray);
				}
				catch (InvalidOperationException)
				{
					return; // window already gone
				}
			}
		})
		{
			IsBackground = true,
			Name = "Goster sinyali"
		};
		listener.Start();
	}

	private void HideToTray()
	{
		SaveWindowBounds();
		Hide();
		using (System.Diagnostics.Process self = System.Diagnostics.Process.GetCurrentProcess())
		{
			EmptyWorkingSet(self.Handle); // trim RAM while in tray
		}
		if (!_settings.TrayHintShown)
		{
			_settings.TrayHintShown = true;
			_settings.Save();
			ShowBalloon("Sistem İzleme", "Tepside çalışmaya devam ediyor. Açmak için simgeye çift tıklayın; kapatmak için sağ tık → Çıkış.", ToolTipIcon.Info);
		}
	}

	/// <summary>Really quits (tray "Çıkış", updater); the window's X only hides to the tray.</summary>
	private void ExitApp()
	{
		_exiting = true;
		Close();
	}

	[System.Runtime.InteropServices.DllImport("psapi.dll")]
	private static extern bool EmptyWorkingSet(IntPtr process);

	[System.Runtime.InteropServices.DllImport("dwmapi.dll")]
	private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

	[System.Runtime.InteropServices.DllImport("user32.dll")]
	private static extern bool RegisterHotKey(IntPtr hwnd, int id, uint modifiers, uint key);

	[System.Runtime.InteropServices.DllImport("user32.dll")]
	private static extern bool UnregisterHotKey(IntPtr hwnd, int id);

	protected override void OnHandleCreated(EventArgs e)
	{
		base.OnHandleCreated(e);
		// native title bar in the app's colors; keeps Windows' buttons, drag and snap.
		// Windows 10 1809+ gets the dark bar (20), Windows 11 also the exact colors (34-36); unsupported ones are ignored.
		ApplyDarkTitleBar(Handle);
		// Ctrl+Alt+M toggles the mini window from anywhere, also in games (Ctrl/Shift alone are common game keys).
		// Fails silently if another program owns the combination; the button and tray menu still work.
		RegisterHotKey(Handle, HotkeyId, 0x0002 | 0x0001 | 0x4000, (uint)Keys.M); // CONTROL | ALT | NOREPEAT
	}

	protected override void WndProc(ref Message m)
	{
		if (m.Msg == 0x0312 && m.WParam == (IntPtr)HotkeyId) // WM_HOTKEY
		{
			ToggleMini();
			return;
		}
		base.WndProc(ref m);
	}

	private void ToggleMini()
	{
		if (_mini.Visible)
		{
			_mini.Hide(); // main window stays as it was (usually in the tray while gaming)
		}
		else
		{
			EnterMini();
		}
	}

	private void RestoreWindowBounds()
	{
		if (_settings.Window is { Length: 4 } w)
		{
			Rectangle r = new Rectangle(w[0], w[1], Math.Max(w[2], MinimumSize.Width), Math.Max(w[3], MinimumSize.Height));
			// only if still on a connected screen (a second monitor may be gone)
			if (Screen.AllScreens.Any(sc => sc.WorkingArea.Contains(r.X + S(40), r.Y + S(20))))
			{
				base.StartPosition = FormStartPosition.Manual;
				base.Bounds = r;
			}
		}
		if (_settings.Maximized)
		{
			base.WindowState = FormWindowState.Maximized;
		}
	}

	private void SaveWindowBounds()
	{
		if (!base.IsHandleCreated || !_started)
		{
			return;
		}
		Rectangle r = base.WindowState == FormWindowState.Normal ? base.Bounds : base.RestoreBounds;
		_settings.Window = new[] { r.X, r.Y, r.Width, r.Height };
		if (base.WindowState != FormWindowState.Minimized)
		{
			_settings.Maximized = base.WindowState == FormWindowState.Maximized;
		}
		_settings.Save();
	}

	private void SaveMiniSettings()
	{
		_settings.MiniLocation = new[] { _mini.Location.X, _mini.Location.Y };
		_settings.MiniOpacity = _mini.OpacityPercent;
		_settings.MiniClickThrough = _mini.ClickThrough;
		_clickThroughItem.Checked = _mini.ClickThrough;
		_settings.Save();
	}

	/// <summary>Dark native title bar in the app's colors (also used by the reports window).</summary>
	internal static void ApplyDarkTitleBar(IntPtr handle)
	{
		int dark = 1;
		DwmSetWindowAttribute(handle, 20, ref dark, sizeof(int));
		int caption = ColorRef(Bg), text = ColorRef(TextMain), border = ColorRef(CardBorder);
		DwmSetWindowAttribute(handle, 35, ref caption, sizeof(int));
		DwmSetWindowAttribute(handle, 36, ref text, sizeof(int));
		DwmSetWindowAttribute(handle, 34, ref border, sizeof(int));
	}

	private static int ColorRef(Color c) => c.R | (c.G << 8) | (c.B << 16); // COLORREF is 0x00BBGGRR

	protected override void SetVisibleCore(bool value)
	{
		if (_hiddenStartPending && value)
		{
			// first show requested by Application.Run: create the window but stay in the tray
			_hiddenStartPending = false;
			if (!base.IsHandleCreated)
			{
				CreateHandle();
			}
			base.SetVisibleCore(false);
			BeginInvoke(async () => await StartAsync());
			return;
		}
		base.SetVisibleCore(value);
	}

	/// <summary>Runs once, from Shown or from a hidden (tray) start.</summary>
	private async Task StartAsync()
	{
		if (_started)
		{
			return;
		}
		_started = true;
		ListenForShowSignal();
		_status.Text = "Sensörler yükleniyor…";
		// long charts continue from the per-minute log instead of starting empty after every restart
		List<HistoryLog.Row> rows = await Task.Run(() =>
		{
			HistoryLog.DeleteOld();
			return HistoryLog.ReadRecent(TimeSpan.FromHours(24));
		});
		_cpuHero.History.SeedMinutes(HistoryLog.Minutes(rows, r => r.CpuTemp));
		_gpuHero.History.SeedMinutes(HistoryLog.Minutes(rows, r => r.GpuTemp));
		_powerTile.History.SeedMinutes(HistoryLog.Minutes(rows, r => r.TotalPower));
		await RefreshAsync();
		_timer.Start();
		_updateTimer.Start();
		await SyncAutostartAsync();
		await CheckUpdateAsync();
		await CheckTrendAsync();
		// the previous version may still have been exiting at startup; its .old is free a minute later
		string exe = Environment.ProcessPath ?? Application.ExecutablePath;
		_ = Task.Run(async () =>
		{
			await Task.Delay(TimeSpan.FromMinutes(1));
			Updater.CleanupOld(exe);
		});
	}

	/// <summary>Reflects the task's real state; re-points it here only if its exe was moved or deleted.</summary>
	private async Task SyncAutostartAsync()
	{
		string exe = Environment.ProcessPath ?? Application.ExecutablePath;
		bool on = await Task.Run(() =>
		{
			if (!Autostart.IsEnabled())
			{
				return false;
			}
			if (Autostart.NeedsRepoint(Autostart.RegisteredCommand(), exe))
			{
				Autostart.Enable(exe);
			}
			return true;
		});
		_syncingAutostart = true;
		_autostart.Checked = on;
		_syncingAutostart = false;
	}

	private async Task ToggleAutostartAsync()
	{
		if (_syncingAutostart)
		{
			return;
		}
		bool want = _autostart.Checked;
		string exe = Environment.ProcessPath ?? Application.ExecutablePath;
		bool ok = await Task.Run(() => want ? Autostart.Enable(exe) : Autostart.Disable());
		if (ok)
		{
			return;
		}
		_syncingAutostart = true;
		_autostart.Checked = !want;
		_syncingAutostart = false;
		MessageBox.Show(want ? "Windows ile başlatma açılamadı (Görev Zamanlayıcı görevi oluşturulamadı)." : "Windows ile başlatma kapatılamadı.", "Sistem İzleme", MessageBoxButtons.OK, MessageBoxIcon.Warning);
	}

	private static Label Lbl(string text, Padding margin, Font? font = null, Color? color = null)
	{
		return new Label
		{
			Text = text,
			AutoSize = true,
			ForeColor = color ?? TextDim,
			Margin = margin,
			Font = font
		};
	}

	private void BuildLayout()
	{
		TableLayoutPanel root = _root = new TableLayoutPanel
		{
			Dock = DockStyle.Fill,
			ColumnCount = 1,
			RowCount = 6,
			Padding = new Padding(S(12), S(10), S(12), S(12)),
			BackColor = Bg
		};
		// without an explicit style the single column auto-sizes to its widest child (the one-line header) and spills past the window
		root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
		root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
		root.RowStyles.Add(new RowStyle(SizeType.Absolute, S(56)));
		root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
		root.RowStyles.Add(new RowStyle(SizeType.Absolute, S(484)));
		root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
		root.RowStyles.Add(new RowStyle(SizeType.Absolute, 0f)); // empty filler below the collapsed table

		root.Controls.Add(BuildHeader(), 0, 0);
		_banner.Margin = new Padding(S(6), S(4), S(6), S(8));
		root.Controls.Add(_banner, 0, 1);

		_warning.AutoSize = true;
		_warning.ForeColor = Warn;
		_warning.Margin = new Padding(S(8), 0, S(8), S(6));
		_warning.Visible = false;
		_warning.MaximumSize = new Size(S(1600), 0);
		root.Controls.Add(_warning, 0, 2);

		TableLayoutPanel bento = new TableLayoutPanel
		{
			Dock = DockStyle.Fill,
			ColumnCount = 6,
			RowCount = 2,
			BackColor = Bg,
			Margin = new Padding(0)
		};
		for (int i = 0; i < 6; i++)
		{
			bento.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / 6f));
		}
		bento.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
		bento.RowStyles.Add(new RowStyle(SizeType.Absolute, S(146)));
		bento.Controls.Add(_cpuHero, 0, 0);
		bento.SetColumnSpan(_cpuHero, 2);
		bento.Controls.Add(_gpuHero, 2, 0);
		bento.SetColumnSpan(_gpuHero, 2);
		bento.Controls.Add(_powerTile, 4, 0);
		bento.SetColumnSpan(_powerTile, 2);
		int[] columns = { 0, 1, 2, 3, 5 }; // column 4 is the RAM tile
		for (int i = 0; i < _small.Length; i++)
		{
			bento.Controls.Add(_small[i], columns[i], 1);
		}
		bento.Controls.Add(_ramTile, 4, 1);
		_ramTile.Auto = _settings.RamAuto;
		_ramTile.AutoChanged += delegate
		{
			_settings.RamAuto = _ramTile.Auto;
			_settings.Save();
		};
		_ramTile.CleanClicked += async delegate
		{
			await PurgeStandbyAsync(automatic: false);
		};
		root.Controls.Add(bento, 0, 3);

		_sensorCard.Padding = new Padding(S(12), S(40), S(12), S(12));
		_sensorCard.Cursor = Cursors.Hand; // the grid keeps its own cursor; only the title strip is clickable
		_sensorCard.MouseClick += (_, e) =>
		{
			if (e.Y < S(40))
			{
				_settings.SensorsOpen = !_settings.SensorsOpen;
				_settings.Save();
				ApplySensorsOpen();
			}
		};
		ConfigureGrid();
		_sensorCard.Controls.Add(_grid);
		root.Controls.Add(_sensorCard, 0, 4);
		ApplySensorsOpen();
		base.Controls.Add(root);
	}

	/// <summary>Collapsed: the tiles grow into most of the freed space (not all, so the graphs stay compact), the table filter hides and the grid is not updated.</summary>
	private void ApplySensorsOpen()
	{
		bool open = _settings.SensorsOpen;
		_sensorCard.Title = open ? "Tüm sensörler  ▾" : "Tüm sensörler  ▸";
		_root.SuspendLayout();
		_root.RowStyles[3] = open ? new RowStyle(SizeType.Absolute, S(484)) : new RowStyle(SizeType.Percent, 80f);
		_root.RowStyles[4] = open ? new RowStyle(SizeType.Percent, 100f) : new RowStyle(SizeType.Absolute, S(52));
		_root.RowStyles[5] = open ? new RowStyle(SizeType.Absolute, 0f) : new RowStyle(SizeType.Percent, 20f);
		_filter.Visible = open; // it only filters the table
		_grid.Visible = open;
		_rowKeys.Clear(); // rows were not updated while collapsed
		_root.ResumeLayout();
		_sensorCard.Invalidate();
	}

	private Control BuildHeader()
	{
		TableLayoutPanel header = new TableLayoutPanel
		{
			Dock = DockStyle.Fill,
			AutoSize = true,
			ColumnCount = 2,
			RowCount = 2,
			BackColor = Bg,
			Margin = new Padding(S(6), 0, S(6), S(8))
		};
		header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
		header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
		header.RowStyles.Add(new RowStyle(SizeType.AutoSize));
		header.RowStyles.Add(new RowStyle(SizeType.AutoSize));

		FlowLayoutPanel left = new FlowLayoutPanel
		{
			AutoSize = true,
			WrapContents = false,
			BackColor = Bg,
			Margin = new Padding(0)
		};
		left.Controls.Add(Lbl("Sistem İzleme", new Padding(0, 0, S(12), 0), new Font("Segoe UI Semibold", 15f), TextMain));
		_status.AutoSize = true;
		_status.ForeColor = TextDim;
		_status.Margin = new Padding(0, S(9), 0, 0);
		left.Controls.Add(_status);
		_updateBadge.Margin = new Padding(S(16), S(2), 0, 0);
		_updateBadge.Click += async delegate
		{
			await InstallUpdateAsync();
		};
		left.Controls.Add(_updateBadge);
		header.Controls.Add(left, 0, 0);

		FlowLayoutPanel right = new FlowLayoutPanel
		{
			AutoSize = true,
			WrapContents = false,
			BackColor = Bg,
			Margin = new Padding(0),
			Anchor = AnchorStyles.Right
		};
		// saved values first, handlers after, so restoring them does not trigger saves or refreshes
		_range.SelectedIndex = Math.Clamp(_settings.HistoryRange, 0, 2);
		ApplyRange();
		_filter.SelectedIndex = Math.Clamp(_settings.Filter, 0, 2);
		_cpuAlarm.Value = _settings.CpuAlarm;
		_gpuAlarm.Value = _settings.GpuAlarm;
		_topMost.Checked = _settings.TopMost;
		base.TopMost = _settings.TopMost;

		_range.Margin = new Padding(0, S(2), S(12), 0);
		_range.SelectedIndexChanged += delegate
		{
			ApplyRange();
			_settings.HistoryRange = _range.SelectedIndex;
			_settings.Save();
		};
		right.Controls.Add(_range);
		_filter.Margin = new Padding(0, S(2), S(12), 0);
		_filter.SelectedIndexChanged += async delegate
		{
			_settings.Filter = _filter.SelectedIndex;
			_settings.Save();
			_rowKeys.Clear();
			await RefreshAsync();
		};
		right.Controls.Add(_filter);
		right.Controls.Add(Lbl("Alarm", new Padding(0, S(9), S(8), 0)));
		_cpuAlarm.Margin = new Padding(0, S(2), S(6), 0);
		_gpuAlarm.Margin = new Padding(0, S(2), S(12), 0);
		_cpuAlarm.ValueChanged += delegate
		{
			_settings.CpuAlarm = _cpuAlarm.Value;
			_settings.Save();
		};
		_gpuAlarm.ValueChanged += delegate
		{
			_settings.GpuAlarm = _gpuAlarm.Value;
			_settings.Save();
		};
		right.Controls.Add(_cpuAlarm);
		right.Controls.Add(_gpuAlarm);
		_topMost.Margin = new Padding(0, S(2), S(12), 0);
		_topMost.CheckedChanged += delegate
		{
			base.TopMost = _topMost.Checked;
			_settings.TopMost = _topMost.Checked;
			_settings.Save();
		};
		right.Controls.Add(_topMost);
		_autostart.Margin = new Padding(0, S(2), S(12), 0);
		_autostart.CheckedChanged += async delegate
		{
			await ToggleAutostartAsync();
		};
		right.Controls.Add(_autostart);
		_checkUpdateButton.Margin = new Padding(0, S(2), S(12), 0);
		_checkUpdateButton.Click += async delegate
		{
			if (_checkingUpdate)
			{
				return; // a slow network should not stack up answers
			}
			_checkingUpdate = true;
			try
			{
				await CheckUpdateAsync(manual: true);
			}
			finally
			{
				_checkingUpdate = false;
			}
		};
		right.Controls.Add(_checkUpdateButton);
		_miniButton.Margin = new Padding(0, S(2), 0, 0);
		_miniButton.Click += delegate
		{
			EnterMini();
		};
		right.Controls.Add(_miniButton);
		header.Controls.Add(right, 1, 0);
		// not enough width for both groups (narrow window, high scaling, update badge): controls go to a second row
		bool wrapped = false;
		int maxWidth = 0;
		void Relayout()
		{
			// natural one-line width of the controls (PreferredSize would follow the wrapped width and oscillate)
			int natural = 0;
			foreach (Control c in right.Controls)
			{
				natural += c.Visible ? c.Width + c.Margin.Horizontal : 0;
			}
			bool wrap = left.PreferredSize.Width + natural + S(24) > header.ClientSize.Width;
			int max = wrap ? Math.Max(S(200), header.ClientSize.Width - S(4)) : 0;
			if (wrap == wrapped && max == maxWidth)
			{
				return;
			}
			(wrapped, maxWidth) = (wrap, max);
			header.SuspendLayout();
			header.SetCellPosition(right, wrap ? new TableLayoutPanelCellPosition(0, 1) : new TableLayoutPanelCellPosition(1, 0));
			header.SetColumnSpan(right, wrap ? 2 : 1);
			right.Anchor = wrap ? AnchorStyles.Left : AnchorStyles.Right;
			right.Margin = wrap ? new Padding(0, S(8), 0, 0) : new Padding(0);
			right.WrapContents = wrap; // still too narrow on the second row: continue on a third
			right.MaximumSize = new Size(max, 0);
			header.ResumeLayout();
			// may run inside the parent's layout pass, which then misses the new header height: redo it afterwards
			if (header.IsHandleCreated)
			{
				header.BeginInvoke(() => header.Parent?.PerformLayout());
			}
		}
		header.Resize += delegate
		{
			Relayout();
		};
		_updateBadge.VisibleChanged += delegate
		{
			Relayout();
		};
		_filter.VisibleChanged += delegate
		{
			Relayout();
		};
		_status.SizeChanged += delegate
		{
			Relayout(); // the clock text arrives after the first layout and widens the left group
		};
		_updateBadge.Resize += delegate
		{
			Relayout();
		};
		return header;
	}

	private void ApplyRange()
	{
		_cpuHero.Range = _gpuHero.Range = _powerTile.Range = _range.SelectedIndex;
	}

	private void BuildTray()
	{
		_tray.Icon = AppIcon;
		_tray.Text = "Sistem İzleme";
		_tray.Visible = true;
		ContextMenuStrip menu = new ContextMenuStrip();
		menu.Items.Add("Göster", null, delegate
		{
			RestoreFromTray();
		});
		menu.Items.Add("Mini mod  (Ctrl+Alt+M)", null, delegate
		{
			ToggleMini();
		});
		_clickThroughItem.Click += delegate
		{
			_mini.ClickThrough = !_mini.ClickThrough; // the only way back once clicks pass through the mini window
			SaveMiniSettings();
		};
		menu.Items.Add(_clickThroughItem);
		_soundItem.Checked = _settings.AlarmSound;
		_soundItem.Click += delegate
		{
			_settings.AlarmSound = _soundItem.Checked = !_settings.AlarmSound;
			_settings.Save();
		};
		menu.Items.Add(_soundItem);
		menu.Items.Add(new ToolStripSeparator());
		menu.Items.Add("Oyun raporları", null, delegate
		{
			ShowReports();
		});
		menu.Items.Add("Geçmiş kayıtları (CSV)", null, delegate
		{
			System.IO.Directory.CreateDirectory(HistoryLog.Folder);
			System.Diagnostics.Process.Start("explorer.exe", "\"" + HistoryLog.Folder + "\"");
		});
		menu.Items.Add("Güncellemeleri denetle", null, async delegate
		{
			await CheckUpdateAsync(manual: true);
		});
		menu.Items.Add(new ToolStripSeparator());
		menu.Items.Add("Çıkış", null, delegate
		{
			ExitApp();
		});
		_tray.ContextMenuStrip = menu;
		_tray.DoubleClick += delegate
		{
			RestoreFromTray();
		};
		_tray.BalloonTipClicked += delegate
		{
			if (_balloonOpensReports)
			{
				ShowReports();
			}
		};
	}

	private void ShowReports()
	{
		_reports?.Close(); // rebuilt each time so it always lists the latest report
		_reports = new ReportsForm(AppIcon);
		_reports.Show();
		_reports.Activate();
	}

	private void ShowBalloon(string title, string text, ToolTipIcon icon, bool opensReports = false)
	{
		_balloonOpensReports = opensReports;
		_tray.ShowBalloonTip(5000, title, text, icon);
	}

	private void OnGameFinished(GameReport report)
	{
		GameWatcher.Save(report);
		string? compare = GameWatcher.Compare(report, GameWatcher.Load());
		ShowBalloon("Oyun raporu", GameWatcher.Describe(report) + (compare != null ? "\n" + compare : ""), ToolTipIcon.Info, opensReports: true);
	}

	/// <summary>Automatic check (silent when up to date or offline), or the tray menu's manual check which always answers.</summary>
	private async Task CheckUpdateAsync(bool manual = false)
	{
		if (_updating || _closing)
		{
			return;
		}
		string exe = Environment.ProcessPath ?? Application.ExecutablePath;
		_ = Task.Run(() => Updater.CleanupOld(exe)); // retry leftovers that were locked at startup
		UpdateInfo? update;
		try
		{
			update = await Updater.CheckAsync(Updater.Current, quiet: !manual);
		}
		catch
		{
			ShowBalloon("Sistem İzleme", "Güncelleme denetlenemedi. İnternet bağlantını kontrol edip tekrar dene.", ToolTipIcon.Warning);
			return;
		}
		if (manual && update == null)
		{
			ShowBalloon("Sistem İzleme", "En son sürümü kullanıyorsun (v" + Updater.Current + ").", ToolTipIcon.Info);
			return;
		}
		if (manual && update != null)
		{
			_update = update;
			_updateBadge.SetText("Güncelleme var · v" + update.Version);
			_updateBadge.Visible = true;
			await InstallUpdateAsync(); // asks before downloading
			return;
		}
		if (update == null || _closing || update.Version == _update?.Version)
		{
			return;
		}
		_update = update;
		_updateBadge.SetText("Güncelleme var · v" + update.Version);
		_updateBadge.Visible = true;
		ShowBalloon("Sistem İzleme", "Yeni sürüm hazır: v" + update.Version + ". Güncellemek için uygulamadaki mavi düğmeye tıklayın.", ToolTipIcon.Info);
	}

	private async Task InstallUpdateAsync()
	{
		UpdateInfo? u = _update;
		if (u == null || _updating)
		{
			return;
		}
		string notes = u.Notes.Trim();
		if (notes.Length > 700)
		{
			notes = notes.Substring(0, 700) + "…";
		}
		DialogResult answer = MessageBox.Show(
			"Yeni sürüm: v" + u.Version + "   (şu an: v" + Updater.Current + ")\n\n" + notes + "\n\nŞimdi indirilip kurulsun mu? Uygulama kendini yeniden başlatacak.",
			"Sistem İzleme — Güncelleme", MessageBoxButtons.YesNo, MessageBoxIcon.Information);
		if (answer != DialogResult.Yes)
		{
			return;
		}
		_updating = true;
		_updateBadge.SetText("İndiriliyor…");
		string exe = Environment.ProcessPath ?? Application.ExecutablePath;
		try
		{
			string file = await Updater.DownloadAsync(u, exe, new Progress<int>(p => _updateBadge.SetText("İndiriliyor… %" + p)));
			_updateBadge.SetText("Kuruluyor…");
			Updater.Swap(exe, file);
			Updater.Restart(exe);
			ExitApp();
		}
		catch (Exception ex)
		{
			_updating = false;
			_updateBadge.SetText("Güncelleme var · v" + u.Version);
			MessageBox.Show("Güncelleme yapılamadı: " + ex.Message + "\n\nElle indirmek için:\n" + u.PageUrl, "Sistem İzleme — Güncelleme", MessageBoxButtons.OK, MessageBoxIcon.Warning);
		}
	}

	/// <summary>Updates the RAM tile and runs the automatic mode; called every second, also while in the tray.</summary>
	private MemoryCleaner.Status ApplyMemory()
	{
		MemoryCleaner.Status m = MemoryCleaner.Get();
		_ramTile.Set(m);
		if (_ramTile.Auto && !_ramTile.Busy && DateTime.Now - _lastPurge >= TimeSpan.FromMinutes(1) && MemoryCleaner.ShouldAutoPurge(m))
		{
			_ = PurgeStandbyAsync(automatic: true);
		}
		return m;
	}

	private async Task PurgeStandbyAsync(bool automatic)
	{
		if (_ramTile.Busy)
		{
			return;
		}
		_ramTile.Busy = true;
		_lastPurge = DateTime.Now;
		try
		{
			ulong before = MemoryCleaner.Get().Standby ?? 0;
			bool ok = await Task.Run(MemoryCleaner.PurgeStandby);
			MemoryCleaner.Status after = MemoryCleaner.Get();
			_ramTile.Set(after);
			double freed = (before > (after.Standby ?? 0) ? before - (after.Standby ?? 0) : 0) / (1024.0 * 1024 * 1024);
			_ramTile.Flash(ok ? (automatic ? "Oto: " : "") + freed.ToString("N1", Tr) + " GB boşaltıldı" : "Temizlenemedi");
		}
		finally
		{
			_ramTile.Busy = false;
		}
	}

	private Summary? _last;

	private void UpdateMini(Summary s)
	{
		_mini.Set(new MiniForm.Row("CPU", s.CpuTemp, "°C"), new MiniForm.Row("GPU", s.GpuTemp, "°C"), new MiniForm.Row("CPU güç", s.CpuPower, "W"), new MiniForm.Row("GPU güç", s.GpuPower, "W"), new MiniForm.Row("Toplam", s.TotalPower, "W"));
	}

	private void EnterMini()
	{
		if (_last != null)
		{
			UpdateMini(_last); // fill before showing so it never appears empty
		}
		_mini.Show();
		Hide(); // main window hidden like in tray: grid work is skipped, tiles keep their history
	}

	private void RestoreFromTray()
	{
		_mini.Hide();
		Show();
		base.WindowState = FormWindowState.Normal;
		Activate();
		_rowKeys.Clear(); // grid was not updated while hidden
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
		_grid.CellBorderStyle = DataGridViewCellBorderStyle.None; // per-component background replaces row lines
		_grid.BackgroundColor = Surface;
		_grid.EnableHeadersVisualStyles = false;
		_grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
		_grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
		_grid.ColumnHeadersHeight = S(32);
		_grid.RowTemplate.Height = S(30);
		_grid.ColumnHeadersDefaultCellStyle.BackColor = Surface;
		_grid.ColumnHeadersDefaultCellStyle.ForeColor = TextFaint;
		_grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = Surface;
		_grid.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 9f);
		_grid.DefaultCellStyle.BackColor = Surface;
		_grid.DefaultCellStyle.ForeColor = TextMain;
		_grid.DefaultCellStyle.SelectionForeColor = TextMain;
		_grid.DefaultCellStyle.Font = new Font("Segoe UI", 10.5f);
		_grid.DefaultCellStyle.Padding = new Padding(6, 0, 6, 0);
		_grid.Columns.Add(Col("Bileşen", 30f));
		_grid.Columns.Add(Col("Sensör", 26f));
		_grid.Columns.Add(Col("Tür", 12f));
		_grid.Columns.Add(Col("Anlık", 11f, right: true));
		_grid.Columns.Add(Col("Min", 10f, right: true));
		_grid.Columns.Add(Col("Maks", 10f, right: true));
	}

	private static DataGridViewTextBoxColumn Col(string header, float weight, bool right = false)
	{
		DataGridViewTextBoxColumn column = new DataGridViewTextBoxColumn
		{
			HeaderText = header,
			FillWeight = weight,
			SortMode = DataGridViewColumnSortMode.NotSortable
		};
		if (right)
		{
			column.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
			column.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleRight;
		}
		return column;
	}

	private async Task RefreshAsync()
	{
		if (_busy || _closing)
		{
			return;
		}
		_busy = true;
		try
		{
			Snapshot snapshot;
			try
			{
				snapshot = await Task.Run((Func<Snapshot>)_service.Read);
			}
			catch (Exception ex)
			{
				if (!_closing && !base.IsDisposed)
				{
					_status.Text = "Okuma hatası: " + ex.Message;
				}
				return;
			}
			if (!(snapshot == null) && !_closing && !base.IsDisposed)
			{
				Summary s = snapshot.Summary;
				ApplySummary(s, snapshot.Readings); // also feeds tile history, so it runs while in tray
				MemoryCleaner.Status mem = ApplyMemory();
				_log.Add(s, mem.Total > 0 ? (float)(mem.Used * 100.0 / mem.Total) : null);
				if (_games.Tick(s, _settings.Games) is GameReport finished)
				{
					OnGameFinished(finished);
				}
				_service.Gaming = _games.CurrentGame != null;
				WatchBackground();
				ApplyTrayAndAlarm(s, snapshot.Readings);
				if (!base.Visible)
				{
					return; // in tray: skip grid work
				}
				if (_settings.SensorsOpen)
				{
					ApplyGrid(snapshot.Readings);
				}
				_status.Text = DateTime.Now.ToString("HH:mm:ss", Tr) + "  ·  her 1 sn";
			}
		}
		finally
		{
			_busy = false;
		}
	}

	private void ApplySummary(Summary s, IReadOnlyList<SensorReading> readings)
	{
		SensorReading? Find(Func<SensorReading, bool> p) => readings.FirstOrDefault(r => r.Value.HasValue && p(r));

		SensorReading? ccd = Find(r => r.HardwareType == HardwareType.Cpu && r.SensorType == SensorType.Temperature && r.Name.StartsWith("CCD", StringComparison.OrdinalIgnoreCase));
		SensorReading? pkg = Find(r => r.HardwareType == HardwareType.Cpu && r.SensorType == SensorType.Power && r.Name.Contains("Package", StringComparison.OrdinalIgnoreCase));
		_cpuHero.Set(s.CpuTemp, s.CpuName ?? "CPU bulunamadı", ("Güç", Fmt(s.CpuPower, "W", 1)), (ccd?.Name.Replace(" (Tdie)", "") ?? "Çekirdek", Fmt(ccd?.Value, "°C", 1)), ("Paket maks", Fmt(pkg?.Max, "W", 1)));

		SensorReading? mem = Find(r => r.HardwareName == s.GpuName && r.SensorType == SensorType.Temperature && r.Name.Contains("Memory", StringComparison.OrdinalIgnoreCase));
		SensorReading? gpow = Find(r => r.HardwareName == s.GpuName && r.SensorType == SensorType.Power && r.Value == s.GpuPower);
		_gpuHero.Set(s.GpuTemp, s.GpuName ?? "GPU bulunamadı", ("Güç", Fmt(s.GpuPower, "W", 1)), ("Bellek", Fmt(mem?.Value, "°C", 1)), Alarms.Vram(readings, s.GpuName) is { } vram ? ("VRAM", Alarms.VramText(vram)) : ("Güç maks", Fmt(gpow?.Max, "W", 1)));

		_powerTile.Set(s.CpuPower, s.GpuPower, s.TotalPower);
		_last = s;
		if (_mini.Visible)
		{
			UpdateMini(s);
		}

		List<(string Title, float? Value)> tiles = SmallTiles(readings, s);
		for (int i = 0; i < _small.Length; i++)
		{
			(string title, float? value) = i < tiles.Count ? tiles[i] : ("—", null);
			_small[i].Set(title, value);
		}

		List<string> list = new List<string>();
		if (!_isAdmin)
		{
			list.Add("⚠ Uygulama yönetici olarak çalışmıyor; bazı sensörler okunamaz. Sağ tık → \"Yönetici olarak çalıştır\".");
		}
		if (s.CpuHasNoTemperature)
		{
			list.Add("⚠ CPU sıcaklığı okunamıyor. PawnIO sürücüsünü kurup uygulamayı yeniden başlatın: https://pawnio.eu");
		}
		if (_trendWarning != null)
		{
			list.Add("⚠ " + _trendWarning);
		}
		_warning.Text = string.Join(Environment.NewLine, list);
		_warning.Visible = list.Count > 0;
	}

	/// <summary>Up to 5 secondary temperatures: VRM, chipset, each drive, case.</summary>
	private static List<(string, float?)> SmallTiles(IReadOnlyList<SensorReading> readings, Summary s)
	{
		List<(string, float?)> list = new List<(string, float?)>();
		List<SensorReading> temps = readings.Where(r => r.SensorType == SensorType.Temperature && r.Value.HasValue && !HardwareService.IsThreshold(r)).ToList();
		void Add(string title, SensorReading? r)
		{
			if (r != null && list.Count < 5)
			{
				list.Add((title, r.Value));
			}
		}
		Add("VRM", temps.FirstOrDefault(r => r.HardwareType == HardwareType.Motherboard && r.Name.Contains("VRM", StringComparison.OrdinalIgnoreCase)));
		Add("Yonga seti", temps.FirstOrDefault(r => r.HardwareType == HardwareType.Motherboard && r.Name.Contains("Chipset", StringComparison.OrdinalIgnoreCase)));
		foreach (IGrouping<string, SensorReading> drive in temps.Where(r => r.HardwareType == HardwareType.Storage).GroupBy(r => r.HardwareName))
		{
			Add("SSD · " + drive.Key.Split(' ')[0], drive.FirstOrDefault(r => r.Name.StartsWith("Composite", StringComparison.OrdinalIgnoreCase)) ?? drive.First());
		}
		// integrated GPU is not a tile any more (its slot shows RAM); it stays in the sensor table
		Add("Kasa", temps.FirstOrDefault(r => r.HardwareType == HardwareType.Motherboard && r.Name.Equals("System", StringComparison.OrdinalIgnoreCase)));
		return list;
	}

	/// <summary>Every 5 s while a game runs, off the UI thread; forgotten as soon as the game closes.</summary>
	private void WatchBackground()
	{
		if (_games.CurrentGame is not string game)
		{
			if (_backgroundTick != 0)
			{
				_backgroundTick = 0;
				_background = null;
				_backgroundCpu.Reset();
			}
			return;
		}
		if (++_backgroundTick % 5 != 0 || _backgroundBusy)
		{
			return;
		}
		_backgroundBusy = true;
		_ = SampleBackgroundAsync(game);
	}

	private async Task SampleBackgroundAsync(string game)
	{
		try
		{
			(string Name, double Percent)? top = await _backgroundCpu.SampleAsync(game);
			if (_games.CurrentGame == game)
			{
				_background = top;
			}
		}
		catch
		{
		}
		finally
		{
			_backgroundBusy = false;
		}
	}

	private void ApplyTrayAndAlarm(Summary s, IReadOnlyList<SensorReading> readings)
	{
		string text = "CPU " + Fmt(s.CpuTemp, "°C", 0) + "  •  GPU " + Fmt(s.GpuTemp, "°C", 0) + "  •  " + Fmt(s.TotalPower, "W", 0);
		_tray.Text = text.Length > 127 ? text.Substring(0, 127) : text;
		Icon icon = _trayTemp.For(s.CpuTemp) ?? AppIcon; // same instance while the temperature is unchanged
		if (!ReferenceEquals(_tray.Icon, icon))
		{
			_tray.Icon = icon;
		}
		List<string> hot = new List<string>();
		if (s.CpuTemp >= (float)_cpuAlarm.Value)
		{
			hot.Add("CPU " + Fmt(s.CpuTemp, "°C", 0));
		}
		if (s.GpuTemp >= (float)_gpuAlarm.Value)
		{
			hot.Add("GPU " + Fmt(s.GpuTemp, "°C", 0));
		}
		hot.AddRange(Alarms.Extra(readings, s.GpuName, _settings));

		List<string> warn = new List<string>();
		if (s.CpuHasNoTemperature)
		{
			warn.Add("CPU okunamıyor");
		}
		float hottest = Math.Max(s.CpuTemp ?? 0f, s.GpuTemp ?? 0f);
		if (hottest >= 80f)
		{
			warn.Add("Sıcak: " + (s.GpuTemp >= (s.CpuTemp ?? 0f) ? "GPU " : "CPU ") + Fmt(hottest, "°C", 0));
		}
		if (Alarms.Vram(readings, s.GpuName) is { } vram && vram.UsedMb >= vram.TotalMb * 0.95f)
		{
			warn.Add("VRAM dolu: " + Alarms.VramText(vram));
		}
		float? GpuCore(SensorType type) => readings.FirstOrDefault(r => r.HardwareName == s.GpuName && r.SensorType == type && r.Name == "GPU Core")?.Value;
		if (_throttle.Push(DateTime.Now, GpuCore(SensorType.Load), s.GpuTemp, GpuCore(SensorType.Clock)))
		{
			warn.Add("GPU ısıdan yavaşlıyor");
		}
		if (_background is { } bg)
		{
			warn.Add("Arka planda: " + bg.Name + " %" + Math.Round(bg.Percent).ToString(Tr));
		}
		(string bannerText, int level) = Alarms.Banner(hot, warn, loading: false);
		_banner.Set(bannerText, level);

		// one balloon per minute at most; Windows itself mutes it during full-screen games, the sound is not muted
		if (hot.Count > 0 && DateTime.Now - _lastAlarm >= TimeSpan.FromMinutes(1))
		{
			_lastAlarm = DateTime.Now;
			ShowBalloon("Sıcaklık alarmı", string.Join("  •  ", hot) + " — eşik aşıldı", ToolTipIcon.Warning);
			if (_settings.AlarmSound)
			{
				System.Media.SystemSounds.Exclamation.Play();
			}
		}
	}

	/// <summary>Daily look at the 30-day log; the balloon repeats at most weekly, the window line stays while it holds.</summary>
	private async Task CheckTrendAsync()
	{
		if (DateTime.Now - _trendChecked < TimeSpan.FromHours(20))
		{
			return;
		}
		_trendChecked = DateTime.Now;
		string? warning = await Task.Run(() => ThermalTrend.Warning(HistoryLog.ReadRecent(TimeSpan.FromDays(30)), DateTime.Now));
		_trendWarning = warning;
		if (warning != null && !_closing && (_settings.TrendWarned is not DateTime last || DateTime.Now - last >= TimeSpan.FromDays(7)))
		{
			_settings.TrendWarned = DateTime.Now;
			_settings.Save();
			ShowBalloon("Sistem İzleme", warning, ToolTipIcon.Warning);
		}
	}

	private bool PassesFilter(SensorReading r)
	{
		return _filter.SelectedIndex switch
		{
			0 => r.SensorType == SensorType.Power || r.SensorType == SensorType.Temperature,
			1 => r.SensorType is SensorType.Power or SensorType.Temperature or SensorType.Load or SensorType.Fan,
			_ => true
		};
	}

	private void ApplyGrid(IReadOnlyList<SensorReading> readings)
	{
		List<SensorReading> list = (from r in readings.Where(PassesFilter)
			where _filter.SelectedIndex == 2 || (!r.Name.Contains("Distance", StringComparison.OrdinalIgnoreCase) && !HardwareService.IsThreshold(r))
			// per-core power (8 rows) only in the wider views; Package already shows the total
			where _filter.SelectedIndex != 0 || !(r.HardwareType == HardwareType.Cpu && r.SensorType == SensorType.Power && r.Name.StartsWith("Core #", StringComparison.Ordinal))
			orderby HardwareOrder(r.HardwareType)
			select r).ThenBy(r => r.HardwareName, StringComparer.CurrentCulture).ThenBy(r => TypeOrder(r.SensorType)).ToList();
		List<string> keys = list.Select(r => r.Key).ToList();
		if (!keys.SequenceEqual(_rowKeys))
		{
			int scroll = _grid.FirstDisplayedScrollingRowIndex;
			_grid.SuspendLayout();
			_grid.Rows.Clear();
			int group = 0;
			foreach (SensorReading item in list)
			{
				// name only on the first row of each component; alternate background per component
				bool first = _grid.Rows.Count == 0 || (string)_grid.Rows[_grid.Rows.Count - 1].Tag != item.HardwareName;
				if (first)
				{
					group++;
				}
				int idx = _grid.Rows.Add(first ? item.HardwareName : "", item.Name, TypeName(item.SensorType), "", "", "");
				DataGridViewRow row = _grid.Rows[idx];
				row.Tag = item.HardwareName;
				row.DefaultCellStyle.BackColor = group % 2 == 0 ? Surface : GroupAlt;
				row.DefaultCellStyle.SelectionBackColor = row.DefaultCellStyle.BackColor;
				if (first)
				{
					row.Cells[0].Style.Font = GroupFont;
				}
			}
			_rowKeys = keys;
			if (scroll >= 0 && scroll < _grid.Rows.Count)
			{
				try
				{
					_grid.FirstDisplayedScrollingRowIndex = scroll;
				}
				catch (InvalidOperationException)
				{
				}
			}
			_grid.ResumeLayout();
			_grid.ClearSelection(); // a selected row hid its temperature color
		}
		for (int i = 0; i < list.Count; i++)
		{
			SensorReading r = list[i];
			DataGridViewCellCollection cells = _grid.Rows[i].Cells;
			var (unit, decimals) = UnitOf(r.SensorType);
			SetCell(cells[3], Fmt(r.Value, unit, decimals), (r.SensorType == SensorType.Temperature && !HardwareService.IsThreshold(r)) ? TempColor(r.Value) : TextMain);
			SetCell(cells[4], Fmt(r.Min, unit, decimals), TextDim);
			SetCell(cells[5], Fmt(r.Max, unit, decimals), TextDim);
		}
	}

	// only touch cells that changed: every assignment repaints the cell
	private static void SetCell(DataGridViewCell cell, string text, Color color)
	{
		if (!Equals(cell.Value, text))
		{
			cell.Value = text;
		}
		if (cell.Style.ForeColor != color)
		{
			cell.Style.ForeColor = color;
		}
	}

	internal static int S(int px)
	{
		return (int)Math.Round(px * DpiScale);
	}

	private static float GetDpiScale()
	{
		try
		{
			using Graphics graphics = Graphics.FromHwnd(IntPtr.Zero);
			return Math.Max(1f, graphics.DpiX / 96f);
		}
		catch
		{
			return 1f;
		}
	}

	internal static string Fmt(float? v, string unit, int decimals)
	{
		if (!v.HasValue)
		{
			return "—";
		}
		string text = v.Value.ToString("N" + decimals, Tr);
		return unit.Length != 0 ? text + " " + unit : text;
	}

	internal static Color TempColor(float? t)
	{
		if (!t.HasValue)
		{
			return TextDim;
		}
		return t.Value < 60f ? Good : t.Value < 80f ? Warn : Hot;
	}

	private static (string unit, int decimals) UnitOf(SensorType t)
	{
		return t switch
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
			_ => ("", 2)
		};
	}

	private static string TypeName(SensorType t)
	{
		return t switch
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
			_ => t.ToString()
		};
	}

	private static int TypeOrder(SensorType t)
	{
		return t switch
		{
			SensorType.Temperature => 0,
			SensorType.Power => 1,
			SensorType.Load => 2,
			SensorType.Fan => 3,
			_ => (int)(4 + t)
		};
	}

	private static int HardwareOrder(HardwareType t)
	{
		return t switch
		{
			HardwareType.Cpu => 0,
			HardwareType.GpuNvidia or HardwareType.GpuAmd or HardwareType.GpuIntel => 1,
			HardwareType.Motherboard or HardwareType.SuperIO => 2,
			HardwareType.Memory => 3,
			HardwareType.Storage => 4,
			HardwareType.Psu => 5,
			_ => 6
		};
	}
}
