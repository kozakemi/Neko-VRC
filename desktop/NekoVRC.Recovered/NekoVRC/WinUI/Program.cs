using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.Windows.AppLifecycle;
using WinRT;

namespace NekoVRC.WinUI;

public static class Program
{
	private static DispatcherQueue? _dispatcher;

	private static int _pendingRestore;

	private static AppInstance? _instance;

	[STAThread]
	private static int Main(string[] args)
	{
		ComWrappersSupport.InitializeComWrappers();
		_instance = AppInstance.FindOrRegisterForKey(App.InstanceKey);
		if (!_instance.IsCurrent)
		{
			EventWaitHandle completed = new EventWaitHandle(initialState: false, EventResetMode.ManualReset);
			try
			{
				Exception failure = null;
				AppActivationArguments activation = AppInstance.GetCurrent().GetActivatedEventArgs();
				AppInstance target = _instance;
				Task.Run(async () =>
				{
					try
					{
						await target.RedirectActivationToAsync(activation);
					}
					catch (Exception ex)
					{
						failure = ex;
					}
					finally
					{
						completed.Set();
					}
				});
				uint index;
				return (CoWaitForMultipleObjects(0u, uint.MaxValue, 1u, new nint[1] { completed.SafeWaitHandle.DangerousGetHandle() }, out index) != 0 || failure != null) ? 1 : 0;
			}
			finally
			{
				if (completed != null)
				{
					((IDisposable)completed).Dispose();
				}
			}
		}
		_instance.Activated += (object? _, AppActivationArguments _) =>
		{
			if (_dispatcher == null || !_dispatcher.TryEnqueue(RequestRestore))
			{
				Interlocked.Exchange(ref _pendingRestore, 1);
			}
		};
		Application.Start((ApplicationInitializationCallbackParams parameters) =>
		{
			_dispatcher = DispatcherQueue.GetForCurrentThread();
			SynchronizationContext.SetSynchronizationContext(new DispatcherQueueSynchronizationContext(_dispatcher));
			new App();
		});
		_instance.UnregisterKey();
		return Environment.ExitCode;
	}

	private static void RequestRestore()
	{
		MainWindow currentWindow = App.CurrentWindow;
		if ((object)currentWindow != null)
		{
			currentWindow.Restore();
		}
		else
		{
			Interlocked.Exchange(ref _pendingRestore, 1);
		}
	}

	internal static void RestorePendingWindow()
	{
		if (Interlocked.Exchange(ref _pendingRestore, 0) != 0)
		{
			RequestRestore();
		}
	}

	[DllImport("ole32.dll")]
	private static extern uint CoWaitForMultipleObjects(uint flags, uint milliseconds, uint count, nint[] handles, out uint index);
}
