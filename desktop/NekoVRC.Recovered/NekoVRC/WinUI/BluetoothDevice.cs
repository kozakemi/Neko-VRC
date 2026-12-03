namespace NekoVRC.WinUI;

public sealed record BluetoothDevice(string Address, string Name, string Model, string Kind)
{
	public string Label => Name + "  ·  " + Address;

	public override string ToString()
	{
		return Label;
	}
}
