using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;

namespace NekoVRC.WinUI.SteamVR;

internal sealed class PanelRenderer : IDisposable
{
	public const int Width = 1280;

	public const int Height = 880;

	public static readonly RectangleF CoyoteTab = new RectangleF(40f, 132f, 590f, 72f);

	public static readonly RectangleF OpossumTab = new RectangleF(650f, 132f, 590f, 72f);

	public static readonly RectangleF SyncToggle = new RectangleF(932f, 228f, 308f, 64f);

	public static readonly RectangleF ChatboxToggle = new RectangleF(40f, 768f, 420f, 72f);

	public static readonly RectangleF Playback = new RectangleF(920f, 768f, 320f, 72f);

	private readonly Bitmap _bitmap = new Bitmap(1280, 880, PixelFormat.Format32bppArgb);

	private readonly byte[] _pixels = new byte[4505600];

	private readonly GCHandle _pin;

	private readonly Font _title = new Font("Microsoft YaHei UI", 30f, FontStyle.Bold, GraphicsUnit.Pixel);

	private readonly Font _text = new Font("Microsoft YaHei UI", 24f, FontStyle.Regular, GraphicsUnit.Pixel);

	private readonly Font _small = new Font("Microsoft YaHei UI", 20f, FontStyle.Regular, GraphicsUnit.Pixel);

	private readonly Font _number = new Font("Segoe UI", 84f, FontStyle.Regular, GraphicsUnit.Pixel);

	private static readonly Color Blue = Color.FromArgb(96, 205, 255);

	private static readonly Color White = Color.FromArgb(245, 245, 245);

	private static readonly Color Muted = Color.FromArgb(180, 180, 180);

	public nint Pixels => _pin.AddrOfPinnedObject();

	public static RectangleF EnableToggle(int index)
	{
		return new RectangleF(458 + index * 610, 332f, 132f, 56f);
	}

	public static RectangleF Slider(int index)
	{
		return new RectangleF(150 + index * 610, 600f, 370f, 76f);
	}

	public static RectangleF Minus(int index)
	{
		return new RectangleF(68 + index * 610, 604f, 68f, 68f);
	}

	public static RectangleF Plus(int index)
	{
		return new RectangleF(534 + index * 610, 604f, 68f, 68f);
	}

	public PanelRenderer()
	{
		_pin = GCHandle.Alloc(_pixels, GCHandleType.Pinned);
	}

	public void Render(PanelState state, string selected, long now, PointF pointer)
	{
		using Graphics graphics = Graphics.FromImage(_bitmap);
		graphics.SmoothingMode = SmoothingMode.AntiAlias;
		graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
		graphics.Clear(Color.FromArgb(32, 32, 32));
		bool flag = state.IsFresh(now);
		Text(graphics, "Neko-VRC", _title, White, new RectangleF(40f, 30f, 340f, 48f));
		Text(graphics, flag ? state.Status : "等待后台更新…", _small, Muted, new RectangleF(400f, 36f, 840f, 36f), right: true);
		Text(graphics, state.Avatar, _text, Muted, new RectangleF(40f, 82f, 1200f, 38f));
		Tab(graphics, CoyoteTab, "郊狼", selected == "coyote", pointer);
		Tab(graphics, OpossumTab, "负鼠", selected == "opossum", pointer);
		PanelDevice panelDevice = state.Device(selected);
		Text(graphics, flag ? panelDevice.Status : "连接状态待更新", _small, Muted, new RectangleF(40f, 240f, 865f, 44f));
		Switch(graphics, SyncToggle, "A/B 同步", panelDevice.SyncChannels, flag, pointer);
		for (int i = 0; i < 2; i++)
		{
			PanelChannel panelChannel = ((i == 0) ? panelDevice.A : panelDevice.B);
			bool flag2 = i == 1 && panelDevice.BSettingsLocked;
			bool flag3 = flag && !flag2;
			float num = 40 + i * 610;
			Fill(graphics, new RectangleF(num, 316f, 590f, 426f), Color.FromArgb(44, 44, 44), 16f);
			Text(graphics, (i == 0) ? "A 通道" : "B 通道", _title, White, new RectangleF(num + 28f, 339f, 280f, 46f));
			Switch(graphics, EnableToggle(i), "", panelChannel.Enabled, flag3, pointer);
			int num2 = ((flag && panelDevice.Connected && panelChannel.Enabled && !state.Paused) ? panelChannel.Calculated : 0);
			Text(graphics, num2.ToString(), _number, panelChannel.Enabled ? White : Muted, new RectangleF(num + 28f, 405f, 300f, 110f));
			Text(graphics, "计算强度", _small, Muted, new RectangleF(num + 30f, 517f, 250f, 34f));
			Graphics g = graphics;
			string text;
			if (flag2)
			{
				text = "设置跟随 A";
			}
			else
			{
				text = (flag ? panelChannel.Source : "等待更新");
			}
			Text(g, text, _small, Muted, new RectangleF(num + 272f, 466f, 290f, 42f), right: true);
			Text(graphics, "强度上限", _text, Muted, new RectangleF(num + 28f, 560f, 360f, 38f));
			Text(graphics, panelChannel.Limit.ToString(), _text, flag3 ? White : Muted, new RectangleF(num + 425f, 560f, 135f, 38f), right: true);
			Button(graphics, Minus(i), "−", flag3, pointer);
			Button(graphics, Plus(i), "+", flag3, pointer);
			RectangleF rectangleF = Slider(i);
			float num3 = rectangleF.Top + rectangleF.Height / 2f;
			using Pen pen = new Pen(Color.FromArgb(115, 115, 115), 6f)
			{
				StartCap = LineCap.Round,
				EndCap = LineCap.Round
			};
			using Pen pen2 = new Pen(flag3 ? Blue : Muted, 6f);
			using Pen pen3 = new Pen(Blue, 13f);
			graphics.DrawLine(pen, rectangleF.Left, num3, rectangleF.Right, num3);
			float num4 = rectangleF.Left + rectangleF.Width * (float)panelChannel.Limit / 200f;
			graphics.DrawLine(pen2, rectangleF.Left, num3, num4, num3);
			if (num2 > 0)
			{
				graphics.DrawLine(pen3, rectangleF.Left, num3, rectangleF.Left + rectangleF.Width * (float)Math.Clamp(num2, 0, 200) / 200f, num3);
			}
			using SolidBrush brush = new SolidBrush(White);
			using SolidBrush brush2 = new SolidBrush(flag3 ? Blue : Muted);
			graphics.FillEllipse(brush, num4 - 15f, num3 - 15f, 30f, 30f);
			graphics.FillEllipse(brush2, num4 - 10f, num3 - 10f, 20f, 20f);
		}
		Switch(graphics, ChatboxToggle, "Chatbox", state.Chatbox, flag, pointer);
		Button(graphics, Playback, (state.Paused & flag) ? "▶  恢复" : "Ⅱ  暂停", enabled: true, pointer);
		Text(graphics, state.Error, _small, Color.FromArgb(255, 185, 185), new RectangleF(480f, 777f, 415f, 56f));
		BitmapData bitmapData = _bitmap.LockBits(new Rectangle(0, 0, 1280, 880), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
		try
		{
			Marshal.Copy(bitmapData.Scan0, _pixels, 0, _pixels.Length);
		}
		finally
		{
			_bitmap.UnlockBits(bitmapData);
		}
		for (int j = 0; j < _pixels.Length; j += 4)
		{
			ref byte reference = ref _pixels[j];
			ref byte reference2 = ref _pixels[j + 2];
			byte b = _pixels[j + 2];
			byte b2 = _pixels[j];
			reference = b;
			reference2 = b2;
		}
	}

	internal void SavePng(string path)
	{
		_bitmap.Save(path, ImageFormat.Png);
	}

	private static void Fill(Graphics g, RectangleF r, Color color, float radius)
	{
		using GraphicsPath graphicsPath = new GraphicsPath();
		float num = radius * 2f;
		graphicsPath.AddArc(r.Left, r.Top, num, num, 180f, 90f);
		graphicsPath.AddArc(r.Right - num, r.Top, num, num, 270f, 90f);
		graphicsPath.AddArc(r.Right - num, r.Bottom - num, num, num, 0f, 90f);
		graphicsPath.AddArc(r.Left, r.Bottom - num, num, num, 90f, 90f);
		graphicsPath.CloseFigure();
		using SolidBrush brush = new SolidBrush(color);
		g.FillPath(brush, graphicsPath);
	}

	private static void Text(Graphics g, string text, Font font, Color color, RectangleF r, bool right = false)
	{
		using SolidBrush brush = new SolidBrush(color);
		using StringFormat format = new StringFormat
		{
			Alignment = (right ? StringAlignment.Far : StringAlignment.Near),
			LineAlignment = StringAlignment.Center,
			Trimming = StringTrimming.EllipsisCharacter,
			FormatFlags = StringFormatFlags.NoWrap
		};
		g.DrawString(text, font, brush, r, format);
	}

	private void Tab(Graphics g, RectangleF r, string name, bool selected, PointF pointer)
	{
		Fill(g, r, selected ? Color.FromArgb(57, 73, 81) : Color.FromArgb(r.Contains(pointer) ? 65 : 44, r.Contains(pointer) ? 65 : 44, r.Contains(pointer) ? 65 : 44), 12f);
		Text(g, name, _title, selected ? Blue : White, new RectangleF(r.X + 28f, r.Y, r.Width - 56f, r.Height));
	}

	private void Switch(Graphics g, RectangleF r, string label, bool on, bool enabled, PointF pointer)
	{
		if (enabled && r.Contains(pointer))
		{
			Fill(g, r, Color.FromArgb(60, 60, 60), 10f);
		}
		Text(g, label, _text, enabled ? White : Muted, new RectangleF(r.X + 10f, r.Y, r.Width - 100f, r.Height));
		RectangleF rectangleF = new RectangleF(r.Right - 80f, r.Y + (r.Height - 34f) / 2f, 66f, 34f);
		Graphics g2 = g;
		RectangleF r2 = rectangleF;
		Color color;
		if (on)
		{
			color = (enabled ? Blue : Color.FromArgb(100, 135, 150));
		}
		else
		{
			color = Color.FromArgb(100, 100, 100);
		}
		Fill(g2, r2, color, 17f);
		using SolidBrush brush = new SolidBrush(on ? Color.FromArgb(32, 32, 32) : White);
		g.FillEllipse(brush, rectangleF.X + (float)(on ? 37 : 5), rectangleF.Y + 5f, 24f, 24f);
	}

	private void Button(Graphics g, RectangleF r, string label, bool enabled, PointF pointer)
	{
		Fill(g, r, (enabled && r.Contains(pointer)) ? Color.FromArgb(77, 77, 77) : Color.FromArgb(58, 58, 58), 12f);
		using SolidBrush brush = new SolidBrush(enabled ? White : Color.FromArgb(125, 125, 125));
		using StringFormat format = new StringFormat
		{
			Alignment = StringAlignment.Center,
			LineAlignment = StringAlignment.Center
		};
		g.DrawString(label, _title, brush, r, format);
	}

	public void Dispose()
	{
		_pin.Free();
		_bitmap.Dispose();
		_title.Dispose();
		_text.Dispose();
		_small.Dispose();
		_number.Dispose();
	}
}
