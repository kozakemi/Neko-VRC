namespace NekoVRC.WinUI;

public sealed record Zone(string Id, string Name)
{
	public override string ToString()
	{
		return Name;
	}
}
