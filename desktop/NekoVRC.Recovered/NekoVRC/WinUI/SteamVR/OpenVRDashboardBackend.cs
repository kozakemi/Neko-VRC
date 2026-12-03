using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using Valve.VR;

namespace NekoVRC.WinUI.SteamVR;

internal sealed class OpenVRDashboardBackend : IDashboardBackend, IDisposable
{
	private CVROverlay? _overlay;

	private CVRSystem? _system;

	private D3D11OverlayTexture? _texture;

	private ulong _main;

	private ulong _thumbnail;

	private bool _initialized;

	public bool RuntimeRunning
	{
		get
		{
			Process[] processesByName = Process.GetProcessesByName("vrserver");
			try
			{
				return processesByName.Length != 0;
			}
			finally
			{
				Process[] array = processesByName;
				for (int i = 0; i < array.Length; i++)
				{
					array[i].Dispose();
				}
			}
		}
	}

	public bool Visible => _overlay?.IsOverlayVisible(_main) ?? false;

	public void Open()
	{
		try
		{
			EVRInitError peError = EVRInitError.None;
			_system = OpenVR.Init(ref peError, EVRApplicationType.VRApplication_Overlay);
			if (peError != EVRInitError.None || _system == null)
			{
				throw new InvalidOperationException("OpenVR 初始化：" + peError);
			}
			_initialized = true;
			_overlay = OpenVR.Overlay ?? throw new InvalidOperationException("OpenVR 覆盖层接口不可用");
			Check(_overlay.CreateDashboardOverlay("org.neko-vrc.dashboard", "Neko-VRC", ref _main, ref _thumbnail));
			Check(_overlay.SetOverlayWidthInMeters(_main, 1.8f));
			Check(_overlay.SetOverlayInputMethod(_main, VROverlayInputMethod.Mouse));
			HmdVector2_t pvecMouseScale = new HmdVector2_t
			{
				v0 = 1280f,
				v1 = 880f
			};
			Check(_overlay.SetOverlayMouseScale(_main, ref pvecMouseScale));
			ulong pnDevice = 0uL;
			_system.GetOutputDevice(ref pnDevice, ETextureType.DirectX, IntPtr.Zero);
			int pnAdapterIndex = -1;
			if (pnDevice == 0L)
			{
				_system.GetDXGIOutputInfo(ref pnAdapterIndex);
			}
			_texture = new D3D11OverlayTexture(1280, 880, pnDevice, pnAdapterIndex);
			string text = Path.Combine(AppContext.BaseDirectory, "Assets", "neko-vrc.png");
			if (File.Exists(text))
			{
				Check(_overlay.SetOverlayFromFile(_thumbnail, text));
			}
		}
		catch
		{
			Dispose();
			throw;
		}
	}

	public bool Poll(out PanelInput input)
	{
		input = default;
		VREvent_t pEvent = default;
		uint uncbVREvent = (uint)Marshal.SizeOf<VREvent_t>();
		CVRSystem? system = _system;
		if (system == null || !system.PollNextEvent(ref pEvent, uncbVREvent))
		{
			CVROverlay? overlay = _overlay;
			if (overlay == null || !overlay.PollNextOverlayEvent(_main, ref pEvent, uncbVREvent))
			{
				return false;
			}
		}
		EVREventType eventType = (EVREventType)pEvent.eventType;
		if (((uint)(eventType - 700) <= 1u || eventType == EVREventType.VREvent_DriverRequestedQuit) ? true : false)
		{
			_system?.AcknowledgeQuit_Exiting();
			input = new PanelInput(PanelInputKind.Quit);
			return true;
		}
		if ((eventType == EVREventType.VREvent_FocusLeave || eventType == EVREventType.VREvent_OverlayHidden) ? true : false)
		{
			input = new PanelInput(PanelInputKind.Leave);
			return true;
		}
		VREvent_Mouse_t mouse = pEvent.data.mouse;
		if (eventType == EVREventType.VREvent_MouseMove)
		{
			input = new PanelInput(PanelInputKind.Move, mouse.x, mouse.y);
		}
		else if ((mouse.button & 1) != 0 && eventType == EVREventType.VREvent_MouseButtonDown)
		{
			input = new PanelInput(PanelInputKind.Down, mouse.x, mouse.y);
		}
		else if ((mouse.button & 1) != 0 && eventType == EVREventType.VREvent_MouseButtonUp)
		{
			input = new PanelInput(PanelInputKind.Up, mouse.x, mouse.y);
		}
		else
		{
			input = new PanelInput(PanelInputKind.Move, float.NaN, float.NaN);
		}
		return true;
	}

	public void Submit(nint rgba)
	{
		_texture.Upload(rgba);
		Texture_t pTexture = new Texture_t
		{
			handle = _texture.Handle,
			eType = ETextureType.DirectX,
			eColorSpace = EColorSpace.Gamma
		};
		Check(_overlay.SetOverlayTexture(_main, ref pTexture));
		_texture.Flush();
	}

	private static void Check(EVROverlayError error)
	{
		if (error != EVROverlayError.None)
		{
			throw new InvalidOperationException("OpenVR 面板：" + error);
		}
	}

	public void Dispose()
	{
		try
		{
			if (_overlay != null)
			{
				if (_thumbnail != 0L)
				{
					_overlay.DestroyOverlay(_thumbnail);
				}
				if (_main != 0L)
				{
					_overlay.ClearOverlayTexture(_main);
					_overlay.DestroyOverlay(_main);
				}
			}
		}
		finally
		{
			_main = (_thumbnail = 0uL);
			_overlay = null;
			_system = null;
			try
			{
				_texture?.Dispose();
			}
			finally
			{
				_texture = null;
				if (_initialized)
				{
					_initialized = false;
					OpenVR.Shutdown();
				}
			}
		}
	}
}
