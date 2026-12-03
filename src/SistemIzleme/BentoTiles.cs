using System;
using System.Collections.Generic;
using System.Linq;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using static SistemIzleme.MainForm;

namespace SistemIzleme;

/// <summary>Last <see cref="Capacity"/> samples (1/s) plus min/max since start.</summary>
public sealed class Series
{
	public const int Capacity = 120;

	private readonly float?[] _buf = new float?[Capacity];

	private int _head;

	public int Count { get; private set; }

	public float? Min { get; private set; }

	public float? Max { get; private set; }

	public void Push(float? v)
	{
		_buf[_head] = v;
		_head = (_head + 1) % Capacity;
		Count = Math.Min(Count + 1, Capacity);
		if (v.HasValue)
		{
			Min = Min.HasValue ? Math.Min(Min.Value, v.Value) : v;
			Max = Max.HasValue ? Math.Max(Max.Value, v.Value) : v;
		}
	}

	/// <summary>0 = oldest kept sample.</summary>
	public float? this[int i] => _buf[(_head - Count + i + Capacity) % Capacity];
}

/// <summary>
/// One value at three resolutions, 120 points each: 2 min (1 s), 1 h (30 s), 24 h (12 min).
/// Temperatures keep the peak of each bucket so short spikes stay visible; power keeps the average.
/// </summary>
public sealed class History
{
	public static readonly string[] RangeLabels = { "2 dk", "1 sa", "24 sa" };

	private static readonly int[] SecondsPerPoint = { 1, 30, 720 };

	private readonly bool _peak;

	private readonly int[] _n = new int[3];

	private readonly int[] _count = new int[3];

	private readonly float[] _acc = new float[3];

	public Series[] Ranges { get; } = { new Series(), new Series(), new Series() };

	public History(bool peak)
	{
		_peak = peak;
	}

	/// <summary>One sample per second.</summary>
	public void Push(float? v)
	{
		for (int r = 0; r < 3; r++)
		{
			Add(r, v);
			if (++_n[r] >= SecondsPerPoint[r])
			{
				Flush(r);
			}
		}
	}

	private void Add(int r, float? v)
	{
		if (!v.HasValue)
		{
			return;
		}
		_acc[r] = _count[r] == 0 ? v.Value : _peak ? Math.Max(_acc[r], v.Value) : _acc[r] + v.Value;
		_count[r]++;
	}

	private void Flush(int r)
	{
		Ranges[r].Push(_count[r] == 0 ? null : _peak ? _acc[r] : _acc[r] / _count[r]);
		_n[r] = 0;
		_count[r] = 0;
		_acc[r] = 0;
	}

	/// <summary>
	/// Fills the 1 h and 24 h ranges from the per-minute log (oldest first, null = no data that minute),
	/// so the long charts survive restarts.
	/// </summary>
	public void SeedMinutes(IReadOnlyList<float?> minutes)
	{
		int skip = minutes.Count % 12; // align 12-minute buckets so the newest one ends now
		for (int i = skip; i + 12 <= minutes.Count; i += 12)
		{
			for (int j = 0; j < 12; j++)
			{
				Add(2, minutes[i + j]);
			}
			Flush(2);
		}
		for (int i = Math.Max(0, minutes.Count - 60); i < minutes.Count; i++)
		{
			Ranges[1].Push(minutes[i]); // one minute = two 30-second points
			Ranges[1].Push(minutes[i]);
		}
	}
}

/// <summary>Rounded dark card; subclasses draw their content in <see cref="Draw"/>.</summary>
public class Card : Panel
{
	protected static readonly Font Small = new Font("Segoe UI", 9.5f);

	protected static readonly Font Tiny = new Font("Segoe UI", 8.5f);

	protected static readonly Font Stat = new Font("Segoe UI", 12.5f);

	protected static readonly Font Huge = new Font("Segoe UI Semibold", 42f);

	protected static readonly Font Big = new Font("Segoe UI Semibold", 34f);

	protected static readonly Font Mid = new Font("Segoe UI Semibold", 20f);

	protected static readonly Font Unit = new Font("Segoe UI", 17f);

	protected static readonly Font UnitSmall = new Font("Segoe UI", 11f);

	protected const TextFormatFlags NoPad = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine;

	public string? Title { get; set; }

	public Card()
	{
		SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, value: true);
		BackColor = Bg;
		Dock = DockStyle.Fill;
		Margin = new Padding(S(6));
	}

	protected float K => DeviceDpi / 96f;

	protected int Pad => (int)(18 * K);

	protected override void OnPaint(PaintEventArgs e)
	{
		Graphics g = e.Graphics;
		g.SmoothingMode = SmoothingMode.AntiAlias;
		g.Clear(BackColor);
		using (GraphicsPath path = Round(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), 16 * K))
		using (SolidBrush fill = new SolidBrush(Surface))
		using (Pen border = new Pen(CardBorder))
		{
			g.FillPath(fill, path);
			g.DrawPath(border, path);
		}
		if (Title != null)
		{
			TextRenderer.DrawText(g, Title, Small, new Point(Pad, Pad - (int)(4 * K)), TextDim, NoPad);
		}
		Draw(g);
	}

	protected virtual void Draw(Graphics g)
	{
	}

	public static GraphicsPath Round(RectangleF r, float radius)
	{
		float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
		GraphicsPath p = new GraphicsPath();
		p.AddArc(r.X, r.Y, d, d, 180, 90);
		p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
		p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
		p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
		p.CloseFigure();
		return p;
	}

	protected static int Level(float? t) => t < 60f ? 0 : t < 80f ? 1 : t.HasValue ? 2 : -1;

	protected static string LevelText(int level) => level switch { 0 => "İyi", 1 => "Ilık", 2 => "Sıcak", _ => "—" };

	public static (Color Bg, Color Fg) LevelColors(int level) => level switch
	{
		0 => (Color.FromArgb(18, 50, 31), Color.FromArgb(123, 224, 164)),
		1 => (Color.FromArgb(58, 44, 18), Color.FromArgb(245, 194, 107)),
		2 => (Color.FromArgb(58, 22, 22), Color.FromArgb(245, 154, 154)),
		_ => (SurfaceAlt, TextDim)
	};

	/// <summary>Pill right-aligned at <paramref name="right"/>; level 0 green, 1 amber, 2 red.</summary>
	public static void DrawChip(Graphics g, string text, int level, int right, int top, float k, Font font)
	{
		(Color bg, Color fg) = LevelColors(level);
		Size ts = TextRenderer.MeasureText(g, text, font, Size.Empty, NoPad);
		RectangleF r = new RectangleF(right - ts.Width - 20 * k, top, ts.Width + 20 * k, ts.Height + 6 * k);
		using (GraphicsPath p = Round(r, r.Height / 2))
		using (SolidBrush b = new SolidBrush(bg))
		{
			g.FillPath(b, p);
		}
		TextRenderer.DrawText(g, text, font, new Point((int)(r.X + 10 * k), (int)(r.Y + 3 * k)), fg, NoPad);
	}

	/// <summary>
	/// Temperature axis from the visible points, rounded out to 10 °C and at least 30 °C tall,
	/// so 1-2 °C of noise stays a gentle wave instead of filling the whole chart.
	/// </summary>
	public static (float Lo, float Hi) TempScale(Series s)
	{
		float lo = float.MaxValue, hi = float.MinValue;
		for (int i = 0; i < s.Count; i++)
		{
			if (s[i] is float v)
			{
				lo = Math.Min(lo, v);
				hi = Math.Max(hi, v);
			}
		}
		if (lo > hi)
		{
			return (30f, 60f);
		}
		lo = MathF.Floor((lo - 5f) / 10f) * 10f;
		hi = Math.Max(MathF.Ceiling((hi + 5f) / 10f) * 10f, lo + 30f);
		return (lo, hi);
	}

	/// <summary>Horizontal grid lines with value labels left of <paramref name="chart"/>.</summary>
	protected void DrawGrid(Graphics g, Rectangle chart, float lo, float hi, int lines)
	{
		using Pen grid = new Pen(SurfaceAlt);
		for (int i = 0; i <= lines; i++)
		{
			int gy = chart.Bottom - chart.Height * i / lines;
			g.DrawLine(grid, chart.Left, gy, chart.Right, gy);
			string l = (lo + (hi - lo) * i / lines).ToString("N0", Tr);
			Size ls = TextRenderer.MeasureText(g, l, Tiny, Size.Empty, NoPad);
			TextRenderer.DrawText(g, l, Tiny, new Point(chart.Left - ls.Width - (int)(6 * K), gy - ls.Height / 2), TextFaint, NoPad);
		}
	}

	/// <summary>
	/// Area + line of the series inside <paramref name="r"/>; newest sample at the right edge.
	/// Stretches without data (app closed) become a faint dotted bridge instead of an empty hole.
	/// </summary>
	protected void DrawSpark(Graphics g, Rectangle r, Series s, Color color, float lo, float hi)
	{
		if (r.Width < 10 || r.Height < 10)
		{
			return;
		}
		float step = r.Width / (float)(Series.Capacity - 1);
		int offset = Series.Capacity - s.Count;
		List<List<PointF>> runs = new List<List<PointF>>();
		List<PointF>? run = null;
		for (int i = 0; i < s.Count; i++)
		{
			if (s[i] is not float v)
			{
				run = null;
				continue;
			}
			if (run == null)
			{
				runs.Add(run = new List<PointF>());
			}
			float y = r.Bottom - Math.Clamp((v - lo) / (hi - lo), 0f, 1f) * r.Height;
			run.Add(new PointF(r.Left + (offset + i) * step, y));
		}
		if (runs.Sum(x => x.Count) < 2)
		{
			// a fresh 1 h / 24 h range has nothing to draw yet; say so instead of an empty box
			TextRenderer.DrawText(g, "Veri toplanıyor…", Tiny, r, TextFaint, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
			return;
		}
		using Pen pen = new Pen(color, 2f * K) { LineJoin = LineJoin.Round };
		using Pen bridge = new Pen(Color.FromArgb(110, color), 1.5f * K) { DashStyle = DashStyle.Dot };
		using LinearGradientBrush area = new LinearGradientBrush(new Rectangle(r.X, r.Y - 1, r.Width, r.Height + 2), Color.FromArgb(80, color), Color.FromArgb(0, color), 90f);
		using SolidBrush dot = new SolidBrush(color);
		for (int k = 0; k < runs.Count; k++)
		{
			List<PointF> p = runs[k];
			if (k > 0)
			{
				g.DrawLine(bridge, runs[k - 1][^1], p[0]);
			}
			if (p.Count == 1)
			{
				float d = 3f * K;
				g.FillEllipse(dot, p[0].X - d / 2, p[0].Y - d / 2, d, d);
				continue;
			}
			List<PointF> poly = new List<PointF>(p) { new PointF(p[^1].X, r.Bottom), new PointF(p[0].X, r.Bottom) };
			g.FillPolygon(area, poly.ToArray());
			g.DrawLines(pen, p.ToArray());
		}
	}

	protected int DrawValue(Graphics g, string number, string unit, Font numFont, Font unitFont, int x, int y, Color color)
	{
		Size ns = TextRenderer.MeasureText(g, number, numFont, Size.Empty, NoPad);
		TextRenderer.DrawText(g, number, numFont, new Point(x, y), color, NoPad);
		Size us = TextRenderer.MeasureText(g, unit, unitFont, Size.Empty, NoPad);
		TextRenderer.DrawText(g, unit, unitFont, new Point(x + ns.Width + (int)(4 * K), y + ns.Height - us.Height - (int)(2 * K)), TextDim, NoPad);
		return ns.Height;
	}
}

/// <summary>Big CPU/GPU tile: temperature, half gauge, three stats, 2-minute sparkline.</summary>
public sealed class HeroTile : Card
{
	private readonly Color _color;

	private readonly History _history = new History(peak: true);

	private int _range;

	private float? _temp;

	private string _device = "";

	private (string Label, string Value)[] _stats = Array.Empty<(string, string)>();

	public HeroTile(string title, Color color)
	{
		Title = title;
		_color = color;
	}

	public void Set(float? temp, string device, params (string, string)[] stats)
	{
		_temp = temp;
		_device = device;
		_stats = stats;
		_history.Push(temp);
		Invalidate();
	}

	public History History => _history;

	/// <summary>0 = 2 min, 1 = 1 h, 2 = 24 h.</summary>
	public int Range
	{
		get => _range;
		set
		{
			_range = value;
			Invalidate();
		}
	}

	protected override void Draw(Graphics g)
	{
		Series _series = _history.Ranges[_range];
		int pad = Pad;
		int level = Level(_temp);
		DrawChip(g, LevelText(level), level, Width - pad, pad - (int)(6 * K), K, Tiny);

		int y = pad + (int)(30 * K);
		string num = _temp.HasValue ? MathF.Round(_temp.Value).ToString(Tr) : "—";
		int h = DrawValue(g, num, "°C", Huge, Unit, pad, y, TextMain);
		y += h + (int)(6 * K);
		TextRenderer.DrawText(g, _device, Small, new Rectangle(pad, y, Width - 2 * pad - (int)(150 * K), Small.Height + 4), TextDim, NoPad | TextFormatFlags.EndEllipsis);
		y += Small.Height + (int)(16 * K);

		// half gauge, top-right
		float aw = 130 * K, sw = 11 * K;
		RectangleF arc = new RectangleF(Width - pad - aw + sw / 2, pad + 30 * K + sw / 2, aw - sw, aw - sw);
		using (Pen track = new Pen(SurfaceAlt, sw) { StartCap = LineCap.Round, EndCap = LineCap.Round })
		{
			g.DrawArc(track, arc, 180, 180);
		}
		if (_temp > 0f)
		{
			using Pen val = new Pen(_color, sw) { StartCap = LineCap.Round, EndCap = LineCap.Round };
			g.DrawArc(val, arc, 180, Math.Max(1f, 180f * Math.Clamp(_temp.Value / 100f, 0f, 1f)));
		}

		int x = pad;
		foreach ((string label, string value) in _stats)
		{
			TextRenderer.DrawText(g, label, Tiny, new Point(x, y), TextFaint, NoPad);
			TextRenderer.DrawText(g, value, Stat, new Point(x, y + Tiny.Height + (int)(3 * K)), TextMain, NoPad);
			int w = Math.Max(TextRenderer.MeasureText(g, label, Tiny, Size.Empty, NoPad).Width, TextRenderer.MeasureText(g, value, Stat, Size.Empty, NoPad).Width);
			x += w + (int)(28 * K);
		}
		y += Tiny.Height + Stat.Height + (int)(16 * K);

		int footer = Tiny.Height;
		int axis = TextRenderer.MeasureText(g, "888", Tiny, Size.Empty, NoPad).Width + (int)(8 * K);
		Rectangle spark = new Rectangle(pad + axis, y + Tiny.Height / 2, Width - 2 * pad - axis, Height - pad - footer - (int)(10 * K) - y - Tiny.Height / 2);
		(float lo, float hi) = TempScale(_series);
		int lines = (int)((hi - lo) / 10f);
		if (lines > 6)
		{
			lines = (lines + 1) / 2; // 20 °C steps keep the labels readable on a wide range
			hi = lo + lines * 20f;
		}
		DrawGrid(g, spark, lo, hi, lines);
		DrawSpark(g, spark, _series, _color, lo, hi);
		int fy = Height - pad - footer + (int)(2 * K);
		TextRenderer.DrawText(g, "−" + History.RangeLabels[_range], Tiny, new Point(pad, fy), TextFaint, NoPad);
		string mm = _series.Min.HasValue ? "min " + _series.Min.Value.ToString("N1", Tr) + " · maks " + _series.Max!.Value.ToString("N1", Tr) : "";
		Size ms = TextRenderer.MeasureText(g, mm, Tiny, Size.Empty, NoPad);
		TextRenderer.DrawText(g, mm, Tiny, new Point((Width - ms.Width) / 2, fy), TextFaint, NoPad);
		Size now = TextRenderer.MeasureText(g, "şimdi", Tiny, Size.Empty, NoPad);
		TextRenderer.DrawText(g, "şimdi", Tiny, new Point(Width - pad - now.Width, fy), TextFaint, NoPad);
	}
}

/// <summary>Total CPU+GPU power, share bar and 2-minute chart.</summary>
public sealed class PowerTile : Card
{
	private readonly History _history = new History(peak: false);

	private int _range;

	private float? _cpu;

	private float? _gpu;

	private float? _total;

	public PowerTile()
	{
		Title = "Toplam güç (CPU + GPU)";
	}

	public void Set(float? cpu, float? gpu, float? total)
	{
		(_cpu, _gpu, _total) = (cpu, gpu, total);
		_history.Push(total);
		Invalidate();
	}

	public History History => _history;

	public int Range
	{
		get => _range;
		set
		{
			_range = value;
			Invalidate();
		}
	}

	protected override void Draw(Graphics g)
	{
		Series _series = _history.Ranges[_range];
		int pad = Pad;
		int y = pad + (int)(30 * K);
		y += DrawValue(g, Fmt(_total, "", 1), "W", Big, Unit, pad, y, TextMain) + (int)(18 * K);

		float c = _cpu ?? 0f, gp = _gpu ?? 0f, sum = c + gp;
		RectangleF bar = new RectangleF(pad, y, Width - 2 * pad, 10 * K);
		using (GraphicsPath path = Round(bar, bar.Height / 2))
		{
			Region old = g.Clip;
			g.SetClip(path);
			using (SolidBrush track = new SolidBrush(SurfaceAlt))
			{
				g.FillRectangle(track, bar);
			}
			if (sum > 0f)
			{
				float cw = bar.Width * c / sum;
				using SolidBrush cb = new SolidBrush(CpuColor);
				using SolidBrush gb = new SolidBrush(GpuColor);
				g.FillRectangle(cb, bar.X, bar.Y, cw, bar.Height);
				g.FillRectangle(gb, bar.X + cw, bar.Y, bar.Width - cw, bar.Height);
			}
			g.Clip = old;
		}
		y += (int)(20 * K);
		string pc = sum > 0f ? " · %" + MathF.Round(c / sum * 100f).ToString(Tr) : "";
		string pg = sum > 0f ? " · %" + MathF.Round(gp / sum * 100f).ToString(Tr) : "";
		Legend(g, CpuColor, "CPU " + Fmt(_cpu, "W", 1) + pc, pad, y, alignRight: false);
		Legend(g, GpuColor, "GPU " + Fmt(_gpu, "W", 1) + pg, Width - pad, y, alignRight: true);
		y += Small.Height + (int)(16 * K);

		float top = 40f;
		for (int i = 0; i < _series.Count; i++)
		{
			if (_series[i] > top)
			{
				top = _series[i]!.Value;
			}
		}
		top = MathF.Ceiling(top * 1.15f / 40f) * 40f;
		int axis = TextRenderer.MeasureText(g, "888", Tiny, Size.Empty, NoPad).Width + (int)(8 * K);
		Rectangle chart = new Rectangle(pad + axis, y + Tiny.Height / 2, Width - 2 * pad - axis, Height - pad - y - Tiny.Height);
		DrawGrid(g, chart, 0f, top, 2);
		DrawSpark(g, chart, _series, Accent, 0f, top);
	}

	private void Legend(Graphics g, Color color, string text, int x, int y, bool alignRight)
	{
		Size ts = TextRenderer.MeasureText(g, text, Small, Size.Empty, NoPad);
		int d = (int)(8 * K);
		int left = alignRight ? x - ts.Width - d - (int)(6 * K) : x;
		using (SolidBrush b = new SolidBrush(color))
		{
			g.FillEllipse(b, left, y + (ts.Height - d) / 2, d, d);
		}
		TextRenderer.DrawText(g, text, Small, new Point(left + d + (int)(6 * K), y), TextDim, NoPad);
	}
}

/// <summary>Small temperature tile with a level bar.</summary>
public sealed class SmallTile : Card
{
	private float? _value;

	public void Set(string title, float? value)
	{
		Title = title;
		_value = value;
		Invalidate();
	}

	protected override void Draw(Graphics g)
	{
		int pad = Pad;
		DrawValue(g, Fmt(_value, "", 1), "°C", Mid, UnitSmall, pad, pad + (int)(24 * K), TextMain);
		RectangleF bar = new RectangleF(pad, Height - pad - 5 * K, Width - 2 * pad, 5 * K);
		using (GraphicsPath track = Round(bar, bar.Height / 2))
		using (SolidBrush tb = new SolidBrush(SurfaceAlt))
		{
			g.FillPath(tb, track);
		}
		if (_value > 0f)
		{
			RectangleF fill = bar with { Width = Math.Max(bar.Height, bar.Width * Math.Clamp(_value.Value / 100f, 0f, 1f)) };
			using GraphicsPath fp = Round(fill, fill.Height / 2);
			using SolidBrush fb = new SolidBrush(TempColor(_value));
			g.FillPath(fb, fp);
		}
	}
}

/// <summary>RAM usage (in use / standby / free) with a "Temizle" button and an "Oto" switch.</summary>
public sealed class RamTile : Card
{
	private const double Gb = 1024.0 * 1024 * 1024;

	private MemoryCleaner.Status? _status;

	private string? _message;

	private DateTime _messageUntil;

	private bool _busy;

	private bool _auto;

	private Point _mouse = new Point(-1, -1);

	private Rectangle _buttonRect;

	private Rectangle _toggleRect;

	public event EventHandler? CleanClicked;

	public event EventHandler? AutoChanged;

	public RamTile()
	{
		Title = "RAM";
		SetStyle(ControlStyles.StandardDoubleClick, value: false);
	}

	public bool Auto
	{
		get => _auto;
		set
		{
			_auto = value;
			Invalidate();
		}
	}

	public bool Busy
	{
		get => _busy;
		set
		{
			_busy = value;
			Invalidate();
		}
	}

	public void Set(MemoryCleaner.Status status)
	{
		_status = status;
		Invalidate();
	}

	/// <summary>Shows a short result ("4,8 GB boşaltıldı") in place of the standby line for a few seconds.</summary>
	public void Flash(string message)
	{
		_message = message;
		_messageUntil = DateTime.Now.AddSeconds(6);
		Invalidate();
	}

	private static string GbText(double bytes) => (bytes / Gb).ToString("N1", Tr) + " GB";

	protected override void Draw(Graphics g)
	{
		int pad = (int)(16 * K);

		// "Oto" switch, top right
		float sw = 30 * K, sh = 16 * K;
		Size ot = TextRenderer.MeasureText(g, "Oto", Tiny, Size.Empty, NoPad);
		RectangleF track = new RectangleF(Width - pad - sw, pad - 4 * K, sw, sh);
		_toggleRect = Rectangle.Round(new RectangleF(track.X - ot.Width - 8 * K, track.Y - 4 * K, sw + ot.Width + 12 * K, sh + 8 * K));
		TextRenderer.DrawText(g, "Oto", Tiny, new Point((int)(track.X - ot.Width - 6 * K), (int)(track.Y + (sh - ot.Height) / 2)), _auto ? TextMain : TextDim, NoPad);
		using (GraphicsPath tp = Round(track, sh / 2))
		using (SolidBrush tb = new SolidBrush(_auto ? Accent : SurfaceAlt))
		{
			g.FillPath(tb, tp);
		}
		float d = sh - 6 * K;
		using (SolidBrush knob = new SolidBrush(_auto ? Color.White : TextDim))
		{
			g.FillEllipse(knob, _auto ? track.Right - d - 3 * K : track.X + 3 * K, track.Y + 3 * K, d, d);
		}

		if (_status is not MemoryCleaner.Status s || s.Total == 0)
		{
			return;
		}
		double usedPct = s.Used * 100.0 / s.Total;
		int y = pad + (int)(18 * K);
		int h = DrawValue(g, "%" + Math.Round(usedPct).ToString(Tr), GbText(s.Used) + " / " + GbText(s.Total), Mid, Tiny, pad, y, TextMain);
		y += h + (int)(8 * K);

		// bar: in use | standby | free
		RectangleF bar = new RectangleF(pad, y, Width - 2 * pad, 6 * K);
		using (GraphicsPath path = Round(bar, bar.Height / 2))
		{
			Region old = g.Clip;
			g.SetClip(path);
			using (SolidBrush track2 = new SolidBrush(SurfaceAlt))
			{
				g.FillRectangle(track2, bar);
			}
			float uw = bar.Width * (float)(s.Used / (double)s.Total);
			using (SolidBrush ub = new SolidBrush(usedPct < 70 ? Good : usedPct < 90 ? Warn : Hot))
			{
				g.FillRectangle(ub, bar.X, bar.Y, uw, bar.Height);
			}
			if (s.Standby is ulong standby)
			{
				using SolidBrush sb = new SolidBrush(Color.FromArgb(110, Accent));
				g.FillRectangle(sb, bar.X + uw, bar.Y, bar.Width * (float)(standby / (double)s.Total), bar.Height);
			}
			g.Clip = old;
		}
		y += (int)(14 * K);

		// bottom row: standby amount (or last result) + button
		string label = _busy ? "Temizleniyor…" : "Temizle";
		Size ls = TextRenderer.MeasureText(g, label, Tiny, Size.Empty, NoPad);
		_buttonRect = new Rectangle(Width - pad - ls.Width - (int)(20 * K), y, ls.Width + (int)(20 * K), ls.Height + (int)(8 * K));
		bool hover = _buttonRect.Contains(_mouse) && !_busy;
		using (GraphicsPath bp = Round(_buttonRect, _buttonRect.Height / 2f))
		using (SolidBrush bb = new SolidBrush(hover ? Color.FromArgb(56, 56, 60) : SurfaceAlt))
		{
			g.FillPath(bb, bp);
		}
		TextRenderer.DrawText(g, label, Tiny, new Point(_buttonRect.X + (int)(10 * K), _buttonRect.Y + (int)(4 * K)), _busy ? TextDim : TextMain, NoPad);

		string info = _message != null && DateTime.Now < _messageUntil ? _message : s.Standby is ulong st ? "Bekleme " + GbText(st) : "Boş " + GbText(s.Available);
		TextRenderer.DrawText(g, info, Tiny, new Rectangle(pad, y + (int)(4 * K), _buttonRect.X - pad - (int)(4 * K), Tiny.Height + 2), _message != null && DateTime.Now < _messageUntil ? Good : TextDim, NoPad | TextFormatFlags.EndEllipsis);
	}

	protected override void OnMouseMove(MouseEventArgs e)
	{
		_mouse = e.Location;
		Cursor = _buttonRect.Contains(e.Location) || _toggleRect.Contains(e.Location) ? Cursors.Hand : Cursors.Default;
		Invalidate();
		base.OnMouseMove(e);
	}

	protected override void OnMouseLeave(EventArgs e)
	{
		_mouse = new Point(-1, -1);
		Invalidate();
		base.OnMouseLeave(e);
	}

	protected override void OnMouseClick(MouseEventArgs e)
	{
		if (_toggleRect.Contains(e.Location))
		{
			Auto = !Auto;
			AutoChanged?.Invoke(this, EventArgs.Empty);
		}
		else if (_buttonRect.Contains(e.Location) && !_busy)
		{
			CleanClicked?.Invoke(this, EventArgs.Empty);
		}
		base.OnMouseClick(e);
	}
}

/// <summary>Full-width status banner at the top of the main window; fixed height so text changes never move the layout.</summary>
public sealed class StatusBanner : Control
{
	private string _text = "Yükleniyor";

	private int _level = -1;

	public StatusBanner()
	{
		SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, value: true);
		Font = new Font("Segoe UI Semibold", 15f);
		BackColor = Bg;
		Dock = DockStyle.Fill;
	}

	public void Set(string text, int level)
	{
		if (text == _text && level == _level)
		{
			return;
		}
		(_text, _level) = (text, level);
		Invalidate();
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		Graphics g = e.Graphics;
		g.SmoothingMode = SmoothingMode.AntiAlias;
		g.Clear(BackColor);
		(Color bg, Color fg) = Card.LevelColors(_level);
		float k = DeviceDpi / 96f;
		using (GraphicsPath p = Card.Round(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), 12 * k))
		using (SolidBrush b = new SolidBrush(bg))
		{
			g.FillPath(b, p);
		}
		TextRenderer.DrawText(g, _text, Font, ClientRectangle, fg, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
	}
}

/// <summary>A finished game session: CPU and GPU temperature over the whole match, plus a comparison line.</summary>
public sealed class TraceTile : Card
{
	private GameReport? _report;

	private string? _note;

	public void Set(GameReport? report, string? note)
	{
		(_report, _note) = (report, note);
		Title = report == null ? "Maç grafiği" : "Maç grafiği · " + GameWatcher.DisplayName(report.Game) + " · " + report.Start.ToString("d MMM HH:mm", Tr);
		Invalidate();
	}

	protected override void Draw(Graphics g)
	{
		int pad = Pad;
		Rectangle plot = new Rectangle(pad + (int)(34 * K), pad + (int)(26 * K), Width - 2 * pad - (int)(34 * K), Height - 2 * pad - (int)(62 * K));
		float?[]? cpu = _report?.CpuTrace, gpu = _report?.GpuTrace;
		List<float> all = new List<float>();
		foreach (float?[]? t in new[] { cpu, gpu })
		{
			foreach (float? v in t ?? Array.Empty<float?>())
			{
				if (v is float f)
				{
					all.Add(f);
				}
			}
		}
		if (all.Count < 2 || plot.Width < 20 || plot.Height < 20)
		{
			string why = _report == null ? "Bir maç seçin." : "Bu maç için grafik yok (grafik kaydı v1.0.10 ile başladı).";
			TextRenderer.DrawText(g, why, Small, plot, TextFaint, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
			return;
		}
		float min = MathF.Floor((all.Min() - 3) / 5) * 5, max = MathF.Ceiling((all.Max() + 3) / 5) * 5;
		int n = Math.Max(cpu?.Length ?? 0, gpu?.Length ?? 0);
		using (Pen grid = new Pen(CardBorder))
		{
			foreach (float v in new[] { min, (min + max) / 2, max })
			{
				int y = (int)(plot.Bottom - (v - min) / (max - min) * plot.Height);
				g.DrawLine(grid, plot.Left, y, plot.Right, y);
				TextRenderer.DrawText(g, MathF.Round(v).ToString(Tr) + "°", Tiny, new Point(pad, y - (int)(8 * K)), TextFaint, NoPad);
			}
		}
		void Line(float?[]? t, Color color)
		{
			if (t == null)
			{
				return;
			}
			using Pen pen = new Pen(color, 2f * K) { LineJoin = LineJoin.Round };
			List<PointF> run = new List<PointF>();
			for (int i = 0; i <= t.Length; i++)
			{
				if (i < t.Length && t[i] is float v)
				{
					run.Add(new PointF(plot.Left + (n == 1 ? 0 : i * plot.Width / (float)(n - 1)), plot.Bottom - (v - min) / (max - min) * plot.Height));
				}
				else
				{
					if (run.Count >= 2)
					{
						g.DrawLines(pen, run.ToArray());
					}
					run.Clear();
				}
			}
		}
		Line(cpu, CpuColor);
		Line(gpu, GpuColor);
		int bottom = plot.Bottom + (int)(6 * K);
		TextRenderer.DrawText(g, "0 dk", Tiny, new Point(plot.Left, bottom), TextFaint, NoPad);
		string end = (int)_report!.Duration.TotalMinutes + " dk";
		TextRenderer.DrawText(g, end, Tiny, new Point(plot.Right - TextRenderer.MeasureText(end, Tiny).Width, bottom), TextFaint, NoPad);
		using (SolidBrush cb = new SolidBrush(CpuColor), gb = new SolidBrush(GpuColor))
		{
			int ly = bottom + (int)(20 * K), d = (int)(8 * K);
			g.FillEllipse(cb, plot.Left, ly + d / 2, d, d);
			TextRenderer.DrawText(g, "CPU", Tiny, new Point(plot.Left + 2 * d, ly), TextDim, NoPad);
			g.FillEllipse(gb, plot.Left + 7 * d, ly + d / 2, d, d);
			TextRenderer.DrawText(g, "GPU", Tiny, new Point(plot.Left + 9 * d, ly), TextDim, NoPad);
			if (_note != null)
			{
				TextRenderer.DrawText(g, _note, Small, new Rectangle(plot.Left + 15 * d, ly - (int)(2 * K), plot.Right - plot.Left - 15 * d, (int)(22 * K)), TextMain, NoPad | TextFormatFlags.EndEllipsis);
			}
		}
	}
}
