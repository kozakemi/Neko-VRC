namespace NekoVRC.WinUI.SteamVR;

internal sealed record PanelDevice(string Kind, string Name, bool Connected, string Status, bool SyncChannels, PanelChannel A, PanelChannel B, bool SocketDepthSplit = false)
{
	public bool BSettingsLocked
	{
		get
		{
			if (!SyncChannels)
			{
				return SocketDepthSplit;
			}
			return true;
		}
	}
}
