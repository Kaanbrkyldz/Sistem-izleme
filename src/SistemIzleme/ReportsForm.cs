using System;
using System.Drawing;
using System.Windows.Forms;
using static SistemIzleme.MainForm;

namespace SistemIzleme;

/// <summary>List of game session reports, newest first.</summary>
public sealed class ReportsForm : Form
{
	public ReportsForm(Icon icon)
	{
		Text = "Sistem İzleme — Oyun raporları";
		Icon = icon;
		BackColor = Bg;
		ForeColor = TextMain;
		Font = new Font("Segoe UI", 10f);
		StartPosition = FormStartPosition.CenterScreen;
		AutoScaleMode = AutoScaleMode.None;
		Size = new Size(S(980), S(520));
		MinimumSize = new Size(S(700), S(320));
		Padding = new Padding(S(12));

		DataGridView grid = new DataGridView
		{
			Dock = DockStyle.Fill,
			ReadOnly = true,
			AllowUserToAddRows = false,
			AllowUserToDeleteRows = false,
			AllowUserToResizeRows = false,
			RowHeadersVisible = false,
			SelectionMode = DataGridViewSelectionMode.FullRowSelect,
			AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
			BorderStyle = BorderStyle.None,
			CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
			GridColor = CardBorder,
			BackgroundColor = Surface,
			EnableHeadersVisualStyles = false,
			ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None,
			ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
			ColumnHeadersHeight = S(34)
		};
		grid.RowTemplate.Height = S(30);
		grid.ColumnHeadersDefaultCellStyle.BackColor = Surface;
		grid.ColumnHeadersDefaultCellStyle.ForeColor = TextFaint;
		grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = Surface;
		grid.DefaultCellStyle.BackColor = Surface;
		grid.DefaultCellStyle.ForeColor = TextMain;
		grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(50, 50, 56);
		grid.DefaultCellStyle.SelectionForeColor = TextMain;
		grid.DefaultCellStyle.Padding = new Padding(6, 0, 6, 0);
		foreach ((string name, float weight) in new[] { ("Oyun", 22f), ("Başlangıç", 18f), ("Süre", 9f), ("CPU maks", 10f), ("GPU maks", 10f), ("CPU ort.", 10f), ("GPU ort.", 10f), ("Ort. güç", 10f), ("Enerji", 10f) })
		{
			grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = name, FillWeight = weight, SortMode = DataGridViewColumnSortMode.NotSortable });
		}

		string F(float? v, string unit) => v.HasValue ? MathF.Round(v.Value).ToString(Tr) + " " + unit : "—";
		foreach (GameReport r in GameWatcher.Load())
		{
			int i = grid.Rows.Add(GameWatcher.DisplayName(r.Game), r.Start.ToString("d MMM yyyy HH:mm", Tr), (int)r.Duration.TotalMinutes + " dk",
				F(r.CpuMax, "°C"), F(r.GpuMax, "°C"), F(r.CpuAvg, "°C"), F(r.GpuAvg, "°C"), F(r.PowerAvg, "W"), (r.EnergyWh / 1000).ToString("0.00", Tr) + " kWh");
			grid.Rows[i].Cells[3].Style.ForeColor = TempColor(r.CpuMax);
			grid.Rows[i].Cells[4].Style.ForeColor = TempColor(r.GpuMax);
		}

		Label empty = new Label
		{
			Dock = DockStyle.Fill,
			TextAlign = ContentAlignment.MiddleCenter,
			ForeColor = TextDim,
			Text = "Henüz rapor yok.\n\nDesteklenen bir oyunu en az 2 dakika oynayınca burada özeti görünür.\nOyun listesi: %AppData%\\SistemIzleme\\ayarlar.json → \"Games\"",
			Visible = grid.Rows.Count == 0
		};
		Controls.Add(empty);
		Controls.Add(grid);
		grid.Visible = grid.Rows.Count > 0;
		grid.ClearSelection();
	}

	protected override void OnHandleCreated(EventArgs e)
	{
		base.OnHandleCreated(e);
		MainForm.ApplyDarkTitleBar(Handle);
	}
}
