using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using static SistemIzleme.MainForm;

namespace SistemIzleme;

/// <summary>Small borderless always-on-top window with the key values; drag anywhere to move.</summary>
public sealed class MiniForm : Form
{
	public readonly record struct Row(string Label, float? Value, string Unit);

	private static readonly Font LabelFont = new Font("Segoe UI", 9.5f);

	private static readonly Font ValueFont = new Font("Segoe UI Semibold", 11f);

	private const TextFormatFlags NoPad = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine;

	private readonly Dictionary<string, float> _peak = new Dictionary<string, float>();

	private Row[] _rows = Array.Empty<Row>();

	private bool _hoverButton;

	public event EventHandler? RestoreRequested;

	/// <summary>Location, opacity or click-through changed by the user.</summary>
	public event EventHandler? SettingsChanged;

	private bool _clickThrough;

	private int _opacity = 100;

	private readonly ToolStripMenuItem _clickThroughItem = new ToolStripMenuItem("Tıklamayı geçir (oyuna gitsin)");

	/// <summary>Mouse goes through the window to the game; turn off from the tray menu or hide with Ctrl+Alt+M.</summary>
	public bool ClickThrough
	{
		get => _clickThrough;
		set
		{
			_clickThrough = value;
			_clickThroughItem.Checked = value;
			ApplyOpacity();
			if (IsHandleCreated)
			{
				UpdateStyles(); // re-applies CreateParams (WS_EX_TRANSPARENT)
			}
		}
	}

	/// <summary>40-100 %.</summary>
	public int OpacityPercent
	{
		get => _opacity;
		set
		{
			_opacity = Math.Clamp(value, 40, 100);
			ApplyOpacity();
		}
	}

	// click-through needs a layered window; WinForms only makes it layered below 100 % opacity
	private void ApplyOpacity() => Opacity = Math.Min(_opacity / 100.0, _clickThrough ? 0.99 : 1.0);

	private void BuildMenu()
	{
		ContextMenuStrip menu = new ContextMenuStrip();
		ToolStripMenuItem opacity = new ToolStripMenuItem("Saydamlık");
		foreach (int p in new[] { 100, 85, 70, 55 })
		{
			ToolStripMenuItem item = new ToolStripMenuItem("%" + p);
			item.Click += delegate
			{
				OpacityPercent = p;
				SettingsChanged?.Invoke(this, EventArgs.Empty);
			};
			opacity.DropDownItems.Add(item);
		}
		opacity.DropDownOpening += delegate
		{
			foreach (ToolStripMenuItem i in opacity.DropDownItems)
			{
				i.Checked = i.Text == "%" + _opacity;
			}
		};
		menu.Items.Add(opacity);
		_clickThroughItem.Click += delegate
		{
			ClickThrough = !ClickThrough;
			SettingsChanged?.Invoke(this, EventArgs.Empty);
		};
		menu.Items.Add(_clickThroughItem);
		menu.Items.Add(new ToolStripSeparator());
		menu.Items.Add("Ana pencereyi aç", null, delegate
		{
			RestoreRequested?.Invoke(this, EventArgs.Empty);
		});
		ContextMenuStrip = menu;
		ResizeEnd += delegate
		{
			SettingsChanged?.Invoke(this, EventArgs.Empty); // end of a drag
		};
	}

	public MiniForm(Icon icon)
	{
		FormBorderStyle = FormBorderStyle.None;
		MaximizeBox = false; // drag uses the caption hit-test; a caption double-click would otherwise maximize
		MinimizeBox = false;
		ShowInTaskbar = false;
		TopMost = true;
		StartPosition = FormStartPosition.Manual;
		BackColor = Surface;
		Icon = icon;
		Text = "Sistem İzleme — mini";
		DoubleBuffered = true;
		Size = new Size(S(280), S(60));
		Rectangle wa = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1920, 1040);
		Location = new Point(wa.Right - Width - S(16), wa.Top + S(16));
		BuildMenu();
	}

	protected override CreateParams CreateParams
	{
		get
		{
			CreateParams cp = base.CreateParams;
			cp.ExStyle |= 0x80; // WS_EX_TOOLWINDOW: keep out of Alt+Tab
			if (_clickThrough)
			{
				cp.ExStyle |= 0x20; // WS_EX_TRANSPARENT: clicks fall through to the window below
			}
			return cp;
		}
	}

	[DllImport("dwmapi.dll")]
	private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

	[DllImport("user32.dll")]
	private static extern bool ReleaseCapture();

	[DllImport("user32.dll")]
	private static extern IntPtr SendMessage(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam);

	protected override void OnHandleCreated(EventArgs e)
	{
		base.OnHandleCreated(e);
		int round = 2; // DWMWA_WINDOW_CORNER_PREFERENCE = DWMWCP_ROUND; ignored before Windows 11
		DwmSetWindowAttribute(Handle, 33, ref round, sizeof(int));
		int dark = 1, border = CardBorder.R | (CardBorder.G << 8) | (CardBorder.B << 16);
		DwmSetWindowAttribute(Handle, 20, ref dark, sizeof(int)); // dark frame, same as the main window
		DwmSetWindowAttribute(Handle, 34, ref border, sizeof(int)); // Windows 11 outline in the card border color
	}

	private float K => DeviceDpi / 96f;

	private int RowHeight => (int)(30 * K);

	private int HeaderHeight => (int)(36 * K);

	private Rectangle Button => new Rectangle(Width - (int)(34 * K), (int)(6 * K), (int)(26 * K), (int)(24 * K));

	public void Set(params Row[] rows)
	{
		_rows = rows;
		foreach (Row r in rows)
		{
			if (r.Value.HasValue)
			{
				_peak[r.Label] = Math.Max(_peak.GetValueOrDefault(r.Label), r.Value.Value);
			}
		}
		int h = HeaderHeight + rows.Length * RowHeight + (int)(10 * K);
		if (Height != h)
		{
			Height = h;
		}
		Invalidate();
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		Graphics g = e.Graphics;
		g.SmoothingMode = SmoothingMode.AntiAlias;
		g.Clear(Surface);
		// header strip in the main window's title bar color
		using (SolidBrush head = new SolidBrush(Bg))
		{
			g.FillRectangle(head, 0, 0, Width, HeaderHeight - (int)(4 * K));
		}
		using (Pen border = new Pen(CardBorder))
		{
			g.DrawLine(border, 0, HeaderHeight - (int)(4 * K), Width, HeaderHeight - (int)(4 * K));
			g.DrawRectangle(border, 0, 0, Width - 1, Height - 1);
		}
		int pad = (int)(14 * K);
		TextRenderer.DrawText(g, "Sistem İzleme", LabelFont, new Point(pad, (int)(11 * K)), TextDim, NoPad);

		Rectangle b = Button;
		if (_hoverButton)
		{
			using GraphicsPath hp = Card.Round(b, 6 * K);
			using SolidBrush hb = new SolidBrush(SurfaceAlt);
			g.FillPath(hb, hp);
		}
		float s = 11 * K;
		using (Pen pen = new Pen(TextMain, 1.3f * K))
		{
			g.DrawRectangle(pen, b.X + (b.Width - s) / 2, b.Y + (b.Height - s) / 2, s, s);
		}

		int y = HeaderHeight;
		int labelW = (int)(62 * K), valueW = (int)(76 * K);
		foreach (Row r in _rows)
		{
			int mid = y + RowHeight / 2;
			TextRenderer.DrawText(g, r.Label, LabelFont, new Point(pad, mid - LabelFont.Height / 2), TextDim, NoPad);
			bool temp = r.Unit == "°C";
			string text = Fmt(r.Value, r.Unit, 0);
			Size ts = TextRenderer.MeasureText(g, text, ValueFont, Size.Empty, NoPad);
			TextRenderer.DrawText(g, text, ValueFont, new Point(Width - pad - ts.Width, mid - ts.Height / 2), temp ? TempColor(r.Value) : TextMain, NoPad);

			float scale = temp ? 100f : Math.Max(50f, _peak.GetValueOrDefault(r.Label) * 1.1f);
			RectangleF track = new RectangleF(pad + labelW, mid - 3 * K, Width - 2 * pad - labelW - valueW, 6 * K);
			using (GraphicsPath tp = Card.Round(track, 3 * K))
			using (SolidBrush tb = new SolidBrush(SurfaceAlt))
			{
				g.FillPath(tb, tp);
			}
			if (r.Value > 0f)
			{
				RectangleF fill = track with { Width = Math.Max(track.Height, track.Width * Math.Clamp(r.Value.Value / scale, 0f, 1f)) };
				using GraphicsPath fp = Card.Round(fill, 3 * K);
				using SolidBrush fb = new SolidBrush(temp ? TempColor(r.Value) : Accent);
				g.FillPath(fb, fp);
			}
			y += RowHeight;
		}
	}

	protected override void OnMouseMove(MouseEventArgs e)
	{
		bool hover = Button.Contains(e.Location);
		if (hover != _hoverButton)
		{
			_hoverButton = hover;
			Cursor = hover ? Cursors.Hand : Cursors.Default;
			Invalidate();
		}
		base.OnMouseMove(e);
	}

	protected override void OnMouseDown(MouseEventArgs e)
	{
		if (e.Button == MouseButtons.Left && !Button.Contains(e.Location))
		{
			ReleaseCapture();
			SendMessage(Handle, 0xA1, (IntPtr)2, IntPtr.Zero); // WM_NCLBUTTONDOWN on caption = native drag
		}
		base.OnMouseDown(e);
	}

	protected override void OnMouseUp(MouseEventArgs e)
	{
		if (e.Button == MouseButtons.Left && Button.Contains(e.Location))
		{
			RestoreRequested?.Invoke(this, EventArgs.Empty);
		}
		base.OnMouseUp(e);
	}

	protected override void WndProc(ref Message m)
	{
		// after the native drag starts, the second click of a double-click arrives as a caption double-click
		if (m.Msg == 0xA3) // WM_NCLBUTTONDBLCLK
		{
			RestoreRequested?.Invoke(this, EventArgs.Empty);
			return;
		}
		base.WndProc(ref m);
	}
}
