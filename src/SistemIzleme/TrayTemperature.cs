using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace SistemIzleme;

/// <summary>Tray icon showing the CPU temperature as a number on a colored badge (green / amber / red).</summary>
public sealed class TrayTemperature : IDisposable
{
	private Icon? _icon;

	private int _shown = int.MinValue;

	[DllImport("user32.dll")]
	private static extern bool DestroyIcon(IntPtr handle);

	/// <summary>Icon for <paramref name="temp"/>, or null to fall back to the app icon. Re-rendered only on change.</summary>
	public Icon? For(float? temp)
	{
		if (!temp.HasValue)
		{
			return null;
		}
		int t = (int)MathF.Round(temp.Value);
		if (t == _shown && _icon != null)
		{
			return _icon;
		}
		_shown = t;
		Size size = SystemInformation.SmallIconSize; // 16 px at 100 %, 24 px at 150 % ...
		using Bitmap bmp = new Bitmap(size.Width, size.Height);
		using (Graphics g = Graphics.FromImage(bmp))
		{
			g.SmoothingMode = SmoothingMode.AntiAlias;
			g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
			Color back = t < 60 ? MainForm.Good : t < 80 ? MainForm.Warn : MainForm.Hot;
			using (GraphicsPath p = Card.Round(new RectangleF(0, 0, size.Width - 0.5f, size.Height - 0.5f), size.Width / 4f))
			using (SolidBrush b = new SolidBrush(back))
			{
				g.FillPath(b, p);
			}
			string text = t > 99 ? "99" : t < 0 ? "0" : t.ToString(MainForm.Tr);
			// largest bold font whose two digits fit the icon
			for (float em = size.Height * 0.95f; em > 4; em -= 0.5f)
			{
				using Font font = new Font("Segoe UI", em, FontStyle.Bold, GraphicsUnit.Pixel);
				SizeF ts = g.MeasureString(text, font, PointF.Empty, StringFormat.GenericTypographic);
				if (ts.Width <= size.Width - 1 && ts.Height <= size.Height + 2)
				{
					using SolidBrush ink = new SolidBrush(Color.FromArgb(18, 18, 18));
					g.DrawString(text, font, ink, (size.Width - ts.Width) / 2f, (size.Height - ts.Height) / 2f, StringFormat.GenericTypographic);
					break;
				}
			}
		}
		IntPtr handle = bmp.GetHicon();
		Icon fresh = (Icon)Icon.FromHandle(handle).Clone(); // own copy so the GDI handle can be freed now
		DestroyIcon(handle);
		_icon?.Dispose();
		_icon = fresh;
		return _icon;
	}

	public void Dispose()
	{
		_icon?.Dispose();
	}
}
