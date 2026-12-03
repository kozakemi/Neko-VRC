namespace NekoVRC.WinUI;

public sealed class PanelButtonViewModel : Observable
{
	private string _choice;

	public int Number { get; }

	public string Label => $"按钮 {Number}";

	public string Help => $"第 {(Number - 1) / 5 + 1} 排第 {(Number - 1) % 5 + 1} 列；SoundPad/Button/{Number}";

	public string Choice
	{
		get
		{
			return _choice;
		}
		set
		{
			if (!string.IsNullOrEmpty(value))
			{
				Set(ref _choice, value, "Choice");
			}
		}
	}

	public PanelButtonViewModel(int number, string choice)
	{
		Number = number;
		_choice = choice;
	}
}
