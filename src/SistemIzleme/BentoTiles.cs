using System;
using System.Collections.Generic;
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

	/// <summary>Pill right-aligned at <paramref name="right"/>; level 0 green, 1 amber, 2 red.</summary>
	public static void DrawChip(Graphics g, string text, int level, int right, int top, float k, Font font)
	{
		(Color bg, Color fg) = level switch
		{
			0 => (Color.FromArgb(18, 50, 31), Color.FromArgb(123, 224, 164)),
			1 => (Color.FromArgb(58, 44, 18), Color.FromArgb(245, 194, 107)),
			2 => (Color.FromArgb(58, 22, 22), Color.FromArgb(245, 154, 154)),
			_ => (SurfaceAlt, TextDim)
		};
		Size ts = TextRenderer.MeasureText(g, text, font, Size.Empty, NoPad);
		RectangleF r = new RectangleF(right - ts.Width - 20 * k, top, ts.Width + 20 * k, ts.Height + 6 * k);
		using (GraphicsPath p = Round(r, r.Height / 2))
		using (SolidBrush b = new SolidBrush(bg))
		{
			g.FillPath(b, p);
		}
		TextRenderer.DrawText(g, text, font, new Point((int)(r.X + 10 * k), (int)(r.Y + 3 * k)), fg, NoPad);
	}

	/// <summary>Area + line of the series inside <paramref name="r"/>; newest sample at the right edge.</summary>
	protected void DrawSpark(Graphics g, Rectangle r, Series s, Color color, float? lo = null, float? hi = null)
	{
		if (s.Count < 2 || r.Width < 10 || r.Height < 10)
		{
			return;
		}
		float min = lo ?? (s.Min ?? 0f) - 2f;
		float max = hi ?? (s.Max ?? 1f) + 2f;
		if (max - min < 4f)
		{
			max = min + 4f;
		}
		// shortcut: auto scale uses session min/max, so an old spike flattens the line until restart
		float step = r.Width / (float)(Series.Capacity - 1);
		int offset = Series.Capacity - s.Count;
		using Pen pen = new Pen(color, 2f * K) { LineJoin = LineJoin.Round };
		using SolidBrush area = new SolidBrush(Color.FromArgb(32, color));
		List<PointF> run = new List<PointF>();
		for (int i = 0; i <= s.Count; i++)
		{
			float? v = i < s.Count ? s[i] : null;
			if (v.HasValue)
			{
				float y = r.Bottom - Math.Clamp((v.Value - min) / (max - min), 0f, 1f) * r.Height;
				run.Add(new PointF(r.Left + (offset + i) * step, y));
				continue;
			}
			if (run.Count >= 2)
			{
				List<PointF> poly = new List<PointF>(run) { new PointF(run[^1].X, r.Bottom), new PointF(run[0].X, r.Bottom) };
				g.FillPolygon(area, poly.ToArray());
				g.DrawLines(pen, run.ToArray());
			}
			run.Clear();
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

	private readonly Series _series = new Series();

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
		_series.Push(temp);
		Invalidate();
	}

	protected override void Draw(Graphics g)
	{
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
		Rectangle spark = new Rectangle(pad, y, Width - 2 * pad, Height - pad - footer - (int)(6 * K) - y);
		DrawSpark(g, spark, _series, _color);
		int fy = Height - pad - footer + (int)(2 * K);
		TextRenderer.DrawText(g, "−2 dk", Tiny, new Point(pad, fy), TextFaint, NoPad);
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
	private readonly Series _series = new Series();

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
		_series.Push(total);
		Invalidate();
	}

	protected override void Draw(Graphics g)
	{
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
		using (Pen grid = new Pen(SurfaceAlt))
		{
			for (int i = 0; i <= 2; i++)
			{
				int gy = chart.Bottom - chart.Height * i / 2;
				g.DrawLine(grid, chart.Left, gy, chart.Right, gy);
				string l = (top * i / 2f).ToString("N0", Tr);
				Size ls = TextRenderer.MeasureText(g, l, Tiny, Size.Empty, NoPad);
				TextRenderer.DrawText(g, l, Tiny, new Point(chart.Left - ls.Width - (int)(6 * K), gy - ls.Height / 2), TextFaint, NoPad);
			}
		}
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

/// <summary>Header status pill.</summary>
public sealed class StatusChip : Control
{
	private string _text = "—";

	private int _level = -1;

	public StatusChip()
	{
		SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, value: true);
		Font = new Font("Segoe UI", 9f);
		BackColor = Bg;
	}

	public void Set(string text, int level)
	{
		if (text == _text && level == _level)
		{
			return;
		}
		(_text, _level) = (text, level);
		float k = DeviceDpi / 96f;
		Size ts = TextRenderer.MeasureText(text, Font, Size.Empty, TextFormatFlags.NoPadding);
		Size = new Size(ts.Width + (int)(22 * k), ts.Height + (int)(8 * k));
		Invalidate();
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
		e.Graphics.Clear(BackColor);
		float k = DeviceDpi / 96f;
		Card.DrawChip(e.Graphics, _text, _level, Width - 1, (int)(1 * k), k, Font);
	}
}
