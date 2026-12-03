using System;
using System.Collections.Generic;
using System.Windows.Input;

namespace NekoVRC.WinUI;

public sealed class Command : ICommand
{
	private static readonly List<WeakReference<Command>> Instances = new List<WeakReference<Command>>();

	private readonly Action<object?> _execute;

	private readonly Func<bool>? _canExecute;

	public event EventHandler? CanExecuteChanged;

	public Command(Action<object?> execute, Func<bool>? canExecute = null)
	{
		_execute = execute;
		_canExecute = canExecute;
		Instances.Add(new WeakReference<Command>(this));
	}

	public bool CanExecute(object? parameter)
	{
		return _canExecute?.Invoke() ?? true;
	}

	public void Execute(object? parameter)
	{
		_execute(parameter);
	}

	public static void Requery()
	{
		Instances.RemoveAll((WeakReference<Command> reference) => !reference.TryGetTarget(out Command _));
		WeakReference<Command>[] array = Instances.ToArray();
		for (int num = 0; num < array.Length; num++)
		{
			if (array[num].TryGetTarget(out var target))
			{
				target.CanExecuteChanged?.Invoke(target, EventArgs.Empty);
			}
		}
	}
}
