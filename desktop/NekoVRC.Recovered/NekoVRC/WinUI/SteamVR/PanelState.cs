namespace NekoVRC.WinUI.SteamVR;

internal sealed record PanelState(long UpdatedAt, bool Ready, bool Paused, bool Chatbox, string Status, string Avatar, string Error, PanelDevice Coyote, PanelDevice Opossum)
{
	public static PanelState Empty { get; } = new PanelState(0L, Ready: false, Paused: false, Chatbox: false, "等待后台", "", "", new PanelDevice("coyote", "郊狼", Connected: false, "未连接", SyncChannels: false, new PanelChannel(Enabled: true, 100, 0, "未触发"), new PanelChannel(Enabled: true, 100, 0, "未触发")), new PanelDevice("opossum", "负鼠", Connected: false, "未连接", SyncChannels: false, new PanelChannel(Enabled: true, 100, 0, "未触发"), new PanelChannel(Enabled: true, 100, 0, "未触发")));

	public bool IsFresh(long now)
	{
		if (Ready && UpdatedAt > 0)
		{
			long num = now - UpdatedAt;
			if (num >= 0)
			{
				return num < 2500;
			}
			return false;
		}
		return false;
	}

	public PanelDevice Device(string kind)
	{
		if (!(kind == "opossum"))
		{
			return Coyote;
		}
		return Opossum;
	}
}
