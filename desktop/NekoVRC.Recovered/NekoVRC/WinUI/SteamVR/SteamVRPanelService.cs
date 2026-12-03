using System;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;

namespace NekoVRC.WinUI.SteamVR;

internal sealed class SteamVRPanelService : IAsyncDisposable
{
	private readonly record struct FrameKey(PanelDevice Device, bool Fresh, bool Paused, bool Chatbox, string Status, string Avatar, string Error, string Selected, PointF Pointer);

	private readonly Func<IDashboardBackend> _factory;

	private readonly CancellationTokenSource _stop = new CancellationTokenSource();

	private readonly AutoResetEvent _wake = new AutoResetEvent(initialState: false);

	private readonly Task _worker;

	private PanelState _state = PanelState.Empty;

	private volatile bool _enabled;

	private readonly object _lifecycle = new object();

	private Task? _disposeTask;

	public event Action<PanelAction>? ActionRequested;

	public event Action<string>? StatusChanged;

	public SteamVRPanelService(Func<IDashboardBackend>? factory = null)
	{
		_factory = factory ?? ((Func<IDashboardBackend>)(() => new OpenVRDashboardBackend()));
		_worker = Task.Factory.StartNew(Run, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
	}

	public void Publish(PanelState state)
	{
		Volatile.Write(ref _state, state);
	}

	public void SetEnabled(bool enabled)
	{
		lock (_lifecycle)
		{
			if (_disposeTask == null && _enabled != enabled)
			{
				_enabled = enabled;
				_wake.Set();
			}
		}
	}

	private void Run()
	{
		IDashboardBackend backend = null;
		PanelRenderer renderer = null;
		PanelInteraction interaction = new PanelInteraction();
		interaction.ActionRequested += (PanelAction action) =>
		{
			if (_enabled && !_stop.IsCancellationRequested)
			{
				ActionRequested?.Invoke(action);
			}
		};
		string lastStatus = "";
		FrameKey? lastVisual = null;
		long num = 0L;
		long num2 = 0L;
		try
		{
			while (!_stop.IsCancellationRequested)
			{
				_wake.Reset();
				if (!_enabled)
				{
					Close();
					Wait(1000);
					continue;
				}
				try
				{
					if (backend != null)
					{
						goto IL_00f5;
					}
					IDashboardBackend dashboardBackend = _factory();
					if (!dashboardBackend.RuntimeRunning)
					{
						dashboardBackend.Dispose();
						Status("等待 SteamVR");
						Wait(2000);
						continue;
					}
					backend = dashboardBackend;
					backend.Open();
					renderer = new PanelRenderer();
					Status("SteamVR 面板已就绪");
					goto IL_00f5;
					IL_00f5:
					bool flag = false;
					bool visible = backend.Visible;
					for (int num3 = 0; num3 < 128; num3++)
					{
						if (!backend.Poll(out var input))
						{
							break;
						}
						if (input.Kind == PanelInputKind.Quit)
						{
							flag = true;
							break;
						}
						if (!float.IsNaN(input.X) && (visible || input.Kind == PanelInputKind.Leave))
						{
							interaction.Handle(input, Volatile.Read(in _state), Environment.TickCount64);
						}
					}
					bool flag2 = false;
					if (Environment.TickCount64 - num2 >= 1000)
					{
						num2 = Environment.TickCount64;
						flag2 = !backend.RuntimeRunning;
					}
					if (flag | flag2)
					{
						Close();
						Status("等待 SteamVR");
						Wait(2000);
						continue;
					}
					PanelState panelState = Volatile.Read(in _state);
					long tickCount = Environment.TickCount64;
					if ((visible || !lastVisual.HasValue) && tickCount - num >= 100)
					{
						FrameKey frameKey = new FrameKey(panelState.Device(interaction.Selected), panelState.IsFresh(tickCount), panelState.Paused, panelState.Chatbox, panelState.Status, panelState.Avatar, panelState.Error, interaction.Selected, interaction.Pointer);
						FrameKey value = frameKey;
						FrameKey? frameKey2 = lastVisual;
						if (value != frameKey2)
						{
							renderer.Render(panelState, interaction.Selected, tickCount, interaction.Pointer);
							backend.Submit(renderer.Pixels);
							num = tickCount;
							lastVisual = frameKey;
						}
					}
					if (!visible)
					{
						interaction.ResetPointer();
					}
					Wait(33);
				}
				catch (Exception ex)
				{
					Close();
					Status("SteamVR 面板暂不可用：" + ex.Message);
					Wait(3000);
				}
			}
		}
		finally
		{
			Close();
		}
		void Close()
		{
			try
			{
				backend?.Dispose();
			}
			catch (Exception ex2)
			{
				Status("SteamVR 面板清理：" + ex2.Message);
			}
			backend = null;
			renderer?.Dispose();
			renderer = null;
			interaction.ResetPointer();
			lastVisual = null;
		}
		void Status(string text)
		{
			if (lastStatus != text)
			{
				lastStatus = text;
				StatusChanged?.Invoke(text);
			}
		}
		void Wait(int ms)
		{
			WaitHandle.WaitAny(new WaitHandle[2]
			{
				_stop.Token.WaitHandle,
				_wake
			}, ms);
		}
	}

	public ValueTask DisposeAsync()
	{
		lock (_lifecycle)
		{
			return new ValueTask(_disposeTask ?? (_disposeTask = StopAsync()));
		}
	}

	private async Task StopAsync()
	{
		_enabled = false;
		_stop.Cancel();
		_wake.Set();
		await Task.WhenAny(_worker, Task.Delay(1500));
		if (_worker.IsCompleted)
		{
			_stop.Dispose();
			_wake.Dispose();
		}
	}
}
