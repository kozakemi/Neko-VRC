using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace NekoVRC.WinUI;

public class Observable : INotifyPropertyChanged
{
	public event PropertyChangedEventHandler? PropertyChanged;

	protected void Changed([CallerMemberName] string? property = null)
	{
		PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property));
	}

	protected bool Set<T>(ref T field, T value, [CallerMemberName] string? property = null)
	{
		if (EqualityComparer<T>.Default.Equals(field, value))
		{
			return false;
		}
		field = value;
		Changed(property);
		return true;
	}
}
