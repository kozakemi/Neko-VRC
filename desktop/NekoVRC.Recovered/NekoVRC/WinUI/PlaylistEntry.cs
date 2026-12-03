namespace NekoVRC.WinUI;

public sealed class PlaylistEntry : Observable
{
	private string _name;

	private bool _isCurrent;

	public string Id { get; }

	public string Name
	{
		get
		{
			return _name;
		}
		set
		{
			Set(ref _name, value, "Name");
		}
	}

	public bool IsCurrent
	{
		get
		{
			return _isCurrent;
		}
		set
		{
			if (Set(ref _isCurrent, value, "IsCurrent"))
			{
				Changed("Marker");
			}
		}
	}

	public string Marker
	{
		get
		{
			if (!IsCurrent)
			{
				return "\ue8d6";
			}
			return "\ue768";
		}
	}

	public PlaylistEntry(string id, string name)
	{
		Id = id;
		_name = name;
	}
}
