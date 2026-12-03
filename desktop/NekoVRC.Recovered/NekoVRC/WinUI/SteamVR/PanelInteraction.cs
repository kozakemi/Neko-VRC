using System;
using System.Drawing;

namespace NekoVRC.WinUI.SteamVR;

internal sealed class PanelInteraction
{
	private int _drag = -1;

	private int _lastValue = -1;

	private long _lastSent;

	public string Selected { get; private set; } = "coyote";

	public PointF Pointer { get; private set; } = new PointF(-100f, -100f);

	public event Action<PanelAction>? ActionRequested;

	public static PointF FromOpenVR(float x, float y)
	{
		return new PointF(x, 880f - y);
	}

	public void ResetPointer()
	{
		_drag = -1;
		Pointer = new PointF(-100f, -100f);
	}

	public void Handle(PanelInput input, PanelState state, long now)
	{
		PanelInputKind kind = input.Kind;
		if ((uint)(kind - 3) <= 1u)
		{
			ResetPointer();
			return;
		}
		Pointer = FromOpenVR(input.X, input.Y);
		if (input.Kind == PanelInputKind.Up)
		{
			if (_drag >= 0)
			{
				Drag(state, now, final: true);
			}
			_drag = -1;
		}
		else if (input.Kind == PanelInputKind.Move)
		{
			if (_drag >= 0)
			{
				Drag(state, now, final: false);
			}
		}
		else
		{
			if (input.Kind != PanelInputKind.Down)
			{
				return;
			}
			if (PanelRenderer.CoyoteTab.Contains(Pointer))
			{
				Selected = "coyote";
				_drag = -1;
				return;
			}
			if (PanelRenderer.OpossumTab.Contains(Pointer))
			{
				Selected = "opossum";
				_drag = -1;
				return;
			}
			bool flag = state.IsFresh(now);
			if (PanelRenderer.Playback.Contains(Pointer))
			{
				Send((state.Paused & flag) ? PanelActionKind.Resume : PanelActionKind.Pause);
			}
			else
			{
				if (!flag)
				{
					return;
				}
				PanelDevice panelDevice = state.Device(Selected);
				if (PanelRenderer.SyncToggle.Contains(Pointer))
				{
					Send(PanelActionKind.SyncChannels, 0, (!panelDevice.SyncChannels) ? 1 : 0);
					return;
				}
				if (PanelRenderer.ChatboxToggle.Contains(Pointer))
				{
					Send(PanelActionKind.Chatbox, 0, (!state.Chatbox) ? 1 : 0);
					return;
				}
				for (int i = 0; i < 2; i++)
				{
					if (i != 1 || !panelDevice.BSettingsLocked)
					{
						PanelChannel panelChannel = ((i == 0) ? panelDevice.A : panelDevice.B);
						if (PanelRenderer.EnableToggle(i).Contains(Pointer))
						{
							Send(PanelActionKind.ChannelEnabled, i, (!panelChannel.Enabled) ? 1 : 0);
							break;
						}
						if (PanelRenderer.Minus(i).Contains(Pointer))
						{
							Send(PanelActionKind.Limit, i, Math.Max(0, panelChannel.Limit - 1));
							break;
						}
						if (PanelRenderer.Plus(i).Contains(Pointer))
						{
							Send(PanelActionKind.Limit, i, Math.Min(200, panelChannel.Limit + 1));
							break;
						}
						if (PanelRenderer.Slider(i).Contains(Pointer))
						{
							_drag = i;
							_lastValue = -1;
							_lastSent = now - 100;
							Drag(state, now, final: true);
							break;
						}
					}
				}
			}
		}
	}

	private void Drag(PanelState state, long now, bool final)
	{
		if (!state.IsFresh(now) || (_drag == 1 && state.Device(Selected).BSettingsLocked))
		{
			_drag = -1;
			return;
		}
		RectangleF rectangleF = PanelRenderer.Slider(_drag);
		int num = Math.Clamp((int)Math.Round((Pointer.X - rectangleF.Left) / rectangleF.Width * 200f), 0, 200);
		if (num != _lastValue && (final || now - _lastSent >= 100))
		{
			_lastValue = num;
			_lastSent = now;
			Send(PanelActionKind.Limit, _drag, num);
		}
	}

	private void Send(PanelActionKind kind, int channel = 0, int value = 0)
	{
		ActionRequested?.Invoke(new PanelAction(kind, Selected, channel, value));
	}
}
