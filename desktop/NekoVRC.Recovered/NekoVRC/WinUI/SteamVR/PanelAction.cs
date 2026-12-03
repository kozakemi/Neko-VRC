namespace NekoVRC.WinUI.SteamVR;

internal sealed record PanelAction(PanelActionKind Kind, string Device = "coyote", int Channel = 0, int Value = 0);
