namespace NekoVRC.WinUI.Views;

public sealed record WaveformItem(string Id, string Name, bool Builtin, double Duration)
{
	public string Detail => $"{(Builtin ? "内置" : "导入")} · {Duration:0.###} 秒";
}
