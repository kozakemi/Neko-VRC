using System;

namespace NekoVRC.WinUI.SteamVR;

internal interface IDashboardBackend : IDisposable
{
	bool RuntimeRunning { get; }

	bool Visible { get; }

	void Open();

	bool Poll(out PanelInput input);

	void Submit(nint rgba);
}
