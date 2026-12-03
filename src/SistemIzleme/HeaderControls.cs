using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using static SistemIzleme.MainForm;

namespace SistemIzleme;

/// <summary>Owner-drawn dark control base: double buffered, hover tracking, hand cursor.</summary>
public abstract class FlatControl : Control
{
	protected static readonly Color Field = Color.FromArgb(34, 34, 37);

	protected static readonly Color FieldHover = Color.FromArgb(46, 46, 50);

	protected const TextFormatFlags Center = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter;

	protected Point Mouse = new Point(-1, -1);

	protected FlatControl()
	{
		SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, value: true);
		SetStyle(ControlStyles.StandardDoubleClick, value: false); // fast repeated clicks must each count as a click
		BackColor = Bg;
		ForeColor = TextMain;
		Font = new Font("Segoe UI", 9.5f);
		Cursor = Cursors.Hand;
	}

	protected float K => DeviceDpi / 96f;

	protected int FieldHeight => Font.Height + (int)(14 * K);

	protected override void OnMouseMove(MouseEventArgs e)
	{
		Mouse = e.Location;
		Invalidate();
		base.OnMouseMove(e);
	}

	protected override void OnMouseLeave(EventArgs e)
	{
		Mouse = new Point(-1, -1);
		Invalidate();
		base.OnMouseLeave(e);
	}

	protected Graphics Begin(PaintEventArgs e)
	{
		e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
		e.Graphics.Clear(BackColor);
		return e.Graphics;
	}

	protected void FillRound(Graphics g, RectangleF r, Color fill, Color? border = null)
	{
		using GraphicsPath p = Card.Round(r, r.Height / 2);
		using (SolidBrush b = new SolidBrush(fill))
		{
			g.FillPath(b, p);
		}
		if (border.HasValue)
		{
			using Pen pen = new Pen(border.Value);
			g.DrawPath(pen, p);
		}
	}

	protected int TextWidth(string text, Font? font = null)
	{
		return TextRenderer.MeasureText(text, font ?? Font, Size.Empty, TextFormatFlags.NoPadding).Width;
	}
}

/// <summary>Pill-shaped option switch; replaces the white system ComboBox.</summary>
public sealed class Segmented : FlatControl
{
	private readonly string[] _options;

	private int _selected;

	public event EventHandler? SelectedIndexChanged;

	public Segmented(params string[] options)
	{
		_options = options;
		int w = (int)(6 * K);
		foreach (string o in options)
		{
			w += TextWidth(o) + (int)(26 * K);
		}
		Size = new Size(w, FieldHeight);
	}

	public int SelectedIndex
	{
		get => _selected;
		set
		{
			if (value != _selected)
			{
				_selected = value;
				Invalidate();
				SelectedIndexChanged?.Invoke(this, EventArgs.Empty);
			}
		}
	}

	private RectangleF Segment(int i)
	{
		float x = 3 * K;
		for (int j = 0; j < i; j++)
		{
			x += TextWidth(_options[j]) + 26 * K;
		}
		return new RectangleF(x, 3 * K, TextWidth(_options[i]) + 26 * K, Height - 6 * K - 1);
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		Graphics g = Begin(e);
		FillRound(g, new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), Field, CardBorder);
		for (int i = 0; i < _options.Length; i++)
		{
			RectangleF r = Segment(i);
			bool hover = r.Contains(Mouse);
			if (i == _selected)
			{
				FillRound(g, r, SurfaceAlt);
			}
			TextRenderer.DrawText(g, _options[i], Font, Rectangle.Round(r), i == _selected || hover ? TextMain : TextDim, Center);
		}
	}

	protected override void OnMouseClick(MouseEventArgs e)
	{
		for (int i = 0; i < _options.Length; i++)
		{
			if (Segment(i).Contains(e.Location))
			{
				SelectedIndex = i;
			}
		}
		base.OnMouseClick(e);
	}
}

/// <summary>"− CPU ≥ 85 °C +" pill; click the sides or use the mouse wheel.</summary>
public sealed class Stepper : FlatControl
{
	private readonly string _label;

	private readonly int _min;

	private readonly int _max;

	private int _value;

	public event EventHandler? ValueChanged;

	public Stepper(string label, int value, int min, int max)
	{
		(_label, _value, _min, _max) = (label, value, min, max);
		Size = new Size(TextWidth(label + " 888 °C") + (int)(70 * K), FieldHeight);
	}

	public int Value
	{
		get => _value;
		set
		{
			int v = Math.Clamp(value, _min, _max);
			if (v != _value)
			{
				_value = v;
				Invalidate();
				ValueChanged?.Invoke(this, EventArgs.Empty);
			}
		}
	}

	private int Zone => (int)(28 * K);

	protected override void OnPaint(PaintEventArgs e)
	{
		Graphics g = Begin(e);
		FillRound(g, new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), Field, CardBorder);
		Rectangle minus = new Rectangle(0, 0, Zone, Height);
		Rectangle plus = new Rectangle(Width - Zone, 0, Zone, Height);
		if (minus.Contains(Mouse) || plus.Contains(Mouse))
		{
			RectangleF h = minus.Contains(Mouse) ? new RectangleF(3 * K, 3 * K, Zone - 3 * K, Height - 6 * K - 1) : new RectangleF(Width - Zone, 3 * K, Zone - 3 * K, Height - 6 * K - 1);
			FillRound(g, h, FieldHover);
		}
		TextRenderer.DrawText(g, "−", Font, minus, _value > _min ? TextMain : TextFaint, Center);
		TextRenderer.DrawText(g, "+", Font, plus, _value < _max ? TextMain : TextFaint, Center);
		string value = _value + " °C";
		int lw = TextWidth(_label + " ");
		int x = (Width - lw - TextWidth(value)) / 2;
		TextRenderer.DrawText(g, _label + " ", Font, new Point(x, (Height - Font.Height) / 2), TextDim, TextFormatFlags.NoPadding);
		TextRenderer.DrawText(g, value, Font, new Point(x + lw, (Height - Font.Height) / 2), TextMain, TextFormatFlags.NoPadding);
	}

	protected override void OnMouseClick(MouseEventArgs e)
	{
		if (e.X < Zone)
		{
			Value--;
		}
		else if (e.X > Width - Zone)
		{
			Value++;
		}
		base.OnMouseClick(e);
	}

	protected override void OnMouseWheel(MouseEventArgs e)
	{
		Value += Math.Sign(e.Delta);
		base.OnMouseWheel(e);
	}
}

/// <summary>Label + on/off switch; replaces the system CheckBox.</summary>
public sealed class Toggle : FlatControl
{
	private readonly string _text;

	private bool _checked;

	public event EventHandler? CheckedChanged;

	public Toggle(string text)
	{
		_text = text;
		Size = new Size(TextWidth(text) + (int)(50 * K), FieldHeight);
	}

	public bool Checked
	{
		get => _checked;
		set
		{
			if (value != _checked)
			{
				_checked = value;
				Invalidate();
				CheckedChanged?.Invoke(this, EventArgs.Empty);
			}
		}
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		Graphics g = Begin(e);
		bool hover = ClientRectangle.Contains(Mouse);
		TextRenderer.DrawText(g, _text, Font, new Point(0, (Height - Font.Height) / 2), hover ? TextMain : TextDim, TextFormatFlags.NoPadding);
		float sw = 36 * K, sh = 20 * K;
		RectangleF track = new RectangleF(Width - sw - 1, (Height - sh) / 2, sw, sh);
		FillRound(g, track, _checked ? Accent : SurfaceAlt);
		float d = sh - 6 * K;
		using SolidBrush knob = new SolidBrush(_checked ? Color.White : TextDim);
		g.FillEllipse(knob, _checked ? track.Right - d - 3 * K : track.X + 3 * K, track.Y + 3 * K, d, d);
	}

	protected override void OnMouseClick(MouseEventArgs e)
	{
		Checked = !Checked;
		base.OnMouseClick(e);
	}
}

/// <summary>Blue "update available" pill with a dot; text changes while downloading.</summary>
public sealed class UpdateBadge : FlatControl
{
	private static readonly Color Fill = Color.FromArgb(16, 40, 68);

	private static readonly Color FillHover = Color.FromArgb(22, 54, 92);

	private string _text = "";

	public UpdateBadge()
	{
		Visible = false;
	}

	public void SetText(string text)
	{
		if (text == _text)
		{
			return;
		}
		_text = text;
		Size = new Size(TextWidth(text) + (int)(40 * K), FieldHeight);
		Invalidate();
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		Graphics g = Begin(e);
		bool hover = ClientRectangle.Contains(Mouse);
		FillRound(g, new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), hover ? FillHover : Fill, Color.FromArgb(40, 88, 140));
		float d = 8 * K;
		using (SolidBrush dot = new SolidBrush(Accent))
		{
			g.FillEllipse(dot, 13 * K, (Height - d) / 2, d, d);
		}
		TextRenderer.DrawText(g, _text, Font, new Point((int)(28 * K), (Height - Font.Height) / 2), Color.FromArgb(150, 200, 255), TextFormatFlags.NoPadding);
	}
}

/// <summary>Outlined pill button with a small "window in corner" icon.</summary>
public sealed class PillButton : FlatControl
{
	private readonly string _text;

	private readonly bool _miniIcon;

	public PillButton(string text, bool miniIcon = true)
	{
		_text = text;
		_miniIcon = miniIcon;
		Size = new Size(TextWidth(text) + (int)((miniIcon ? 48 : 30) * K), FieldHeight);
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		Graphics g = Begin(e);
		bool hover = ClientRectangle.Contains(Mouse);
		FillRound(g, new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), hover ? FieldHover : Field, CardBorder);
		if (!_miniIcon)
		{
			TextRenderer.DrawText(g, _text, Font, new Point((int)(15 * K), (Height - Font.Height) / 2), TextMain, TextFormatFlags.NoPadding);
			return;
		}
		float s = 12 * K, x = 13 * K, y = (Height - s) / 2;
		using (Pen pen = new Pen(TextMain, 1.3f * K))
		{
			g.DrawRectangle(pen, x, y, s, s);
		}
		using (SolidBrush b = new SolidBrush(TextMain))
		{
			g.FillRectangle(b, x + s * 0.5f, y + s * 0.5f, s * 0.5f, s * 0.5f);
		}
		TextRenderer.DrawText(g, _text, Font, new Point((int)(x + s + 8 * K), (Height - Font.Height) / 2), TextMain, TextFormatFlags.NoPadding);
	}
}
