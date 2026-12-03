using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using Microsoft.UI.Xaml;
using NekoVRC.Desktop;
using NekoVRC.WinUI.SteamVR;
using WinRT;
using WinRT.Neko_VRCVtableClasses;

namespace NekoVRC.WinUI;

[WinRTRuntimeClassName("Microsoft.UI.Xaml.Data.INotifyPropertyChanged")]
[WinRTExposedType(typeof(NekoVRC_WinUI_ChannelViewModelWinRTTypeDetails))]
public sealed class MainViewModel : Observable
{
	private readonly BackendClient _client;

	private readonly Func<string, JsonObject?, Task<JsonObject>> _call;

	private readonly SemaphoreSlim _applyGate = new SemaphoreSlim(1);

	private CancellationTokenSource? _applyDelay;

	private bool _applyRequested;

	private JsonObject _settings = new JsonObject();

	private JsonObject _basic = new JsonObject();

	private JsonObject _appliedSettings = new JsonObject();

	private JsonObject _appliedBasic = new JsonObject();

	private string _page = "general";

	private string _status = "连接后台…";

	private string _avatar = "尚未读取 Avatar";

	private string _logs = "";

	private bool _busy;

	private bool _ready;

	private string _parameterHint = "等待读取模型 OSC 参数";

	private bool _outputPaused;

	private bool _background;

	private bool _steamVR;

	private bool _chatbox;

	private bool _restoringSteamVR;

	private int _steamVRRevision;

	private bool _chatboxStrength = true;

	private bool _chatboxLimits = true;

	private bool _chatboxAlways;

	private bool _chatboxWaveform;

	private bool _chatboxPanelButtons;

	private string _theme = "system";

	private bool _readingPanelChatbox;

	private int _panelChatboxRevision;

	private bool _guideVisible;

	private int _guideStep;

	private string _guideKind = "coyote";

	private string _guideStatus = "";

	private JsonObject _guideSnapshot = new JsonObject();

	private bool _appliedSteamVR;

	private long _panelSnapshotAt;

	private string _panelError = "";

	public IReadOnlyList<Credit> Credits { get; } = new Credit[15]
	{
		new Credit("Neko-VRC", "https://github.com/NekoCitrus/Neko-VRC"),
		new Credit("Shocking-VRChat", "https://github.com/VRChatNext/Shocking-VRChat"),
		new Credit("DG-LAB", "https://github.com/dungeonlab-open"),
		new Credit("DG-LAB 协议", "https://github.com/dungeonlab-open/dglab-bluetooth-protocol"),
		new Credit("DG-LAB 波形 / SDK", "https://github.com/dungeonlab-open/dglab-kit"),
		new Credit("DG-LAB-VRCOSC", "https://github.com/ccvrc/DG-LAB-VRCOSC"),
		new Credit("OscGoesBrrr", "https://github.com/OscToys/OscGoesBrrr"),
		new Credit("osc.toys 源码", "https://github.com/OscToys/osc.toys"),
		new Credit("osc.toys", "https://osc.toys"),
		new Credit("WinUI 3", "https://github.com/microsoft/microsoft-ui-xaml"),
		new Credit("Windows Community Toolkit", "https://github.com/CommunityToolkit/Windows"),
		new Credit("WSL 设置界面参考", "https://github.com/microsoft/WSL/tree/master/src/windows/wslsettings"),
		new Credit("Bleak", "https://github.com/hbldh/bleak"),
		new Credit("Valve OpenVR", "https://github.com/ValveSoftware/openvr"),
		new Credit("Cymple（SteamVR 启动流程参考）", "https://github.com/Dominocs/Project_Cymple")
	};

	public Task PendingApplyTask { get; private set; } = Task.CompletedTask;

	public bool Busy
	{
		get
		{
			return _busy;
		}
		private set
		{
			Set(ref _busy, value, "Busy");
			Command.Requery();
		}
	}

	public bool Ready
	{
		get
		{
			return _ready;
		}
		private set
		{
			Set(ref _ready, value, "Ready");
		}
	}

	public string Status
	{
		get
		{
			return _status;
		}
		set
		{
			Set(ref _status, value, "Status");
			Changed("StatusLine");
		}
	}

	public string Avatar
	{
		get
		{
			return _avatar;
		}
		set
		{
			Set(ref _avatar, value, "Avatar");
			Changed("StatusLine");
		}
	}

	public string ParameterHint
	{
		get
		{
			return _parameterHint;
		}
		private set
		{
			Set(ref _parameterHint, value, "ParameterHint");
			Changed("StatusLine");
		}
	}

	public string StatusLine => string.Join(" · ", new string[3]
	{
		Status,
		ParameterHint,
		(string.IsNullOrWhiteSpace(Avatar) || Avatar == "尚未读取 Avatar") ? "" : Avatar
	}.Where((string part) => !string.IsNullOrWhiteSpace(part)));

	public bool OutputPaused
	{
		get
		{
			return _outputPaused;
		}
		private set
		{
			if (_outputPaused != value)
			{
				Set(ref _outputPaused, value, "OutputPaused");
				Changed("PauseResumeLabel");
				Changed("ServicePlaybackActive");
				Changed("PauseResumeGlyph");
				Command.Requery();
			}
		}
	}

	public string PauseResumeLabel
	{
		get
		{
			if (!OutputPaused)
			{
				return "暂停";
			}
			return "恢复";
		}
	}

	public string PauseResumeGlyph
	{
		get
		{
			if (!OutputPaused)
			{
				return "\ue769";
			}
			return "\ue768";
		}
	}

	public bool ServicePlaybackActive => !OutputPaused;

	public string Logs
	{
		get
		{
			return _logs;
		}
		set
		{
			Set(ref _logs, value, "Logs");
		}
	}

	public bool Background
	{
		get
		{
			return _background;
		}
		set
		{
			Set(ref _background, value, "Background");
		}
	}

	public bool SteamVR
	{
		get
		{
			return _steamVR;
		}
		set
		{
			if (_steamVR != value)
			{
				_steamVRRevision++;
				Set(ref _steamVR, value, "SteamVR");
			}
		}
	}

	public bool Chatbox
	{
		get
		{
			return _chatbox;
		}
		set
		{
			Set(ref _chatbox, value, "Chatbox");
		}
	}

	public bool ChatboxPanelButtons
	{
		get
		{
			return _chatboxPanelButtons;
		}
		set
		{
			Set(ref _chatboxPanelButtons, value, "ChatboxPanelButtons");
		}
	}

	public bool ChatboxWaveform
	{
		get
		{
			return _chatboxWaveform;
		}
		set
		{
			Set(ref _chatboxWaveform, value, "ChatboxWaveform");
		}
	}

	public bool ChatboxAlways
	{
		get
		{
			return _chatboxAlways;
		}
		set
		{
			Set(ref _chatboxAlways, value, "ChatboxAlways");
		}
	}

	public bool ChatboxStrength
	{
		get
		{
			return _chatboxStrength;
		}
		set
		{
			Set(ref _chatboxStrength, value, "ChatboxStrength");
		}
	}

	public bool ChatboxLimits
	{
		get
		{
			return _chatboxLimits;
		}
		set
		{
			Set(ref _chatboxLimits, value, "ChatboxLimits");
		}
	}

	public IReadOnlyList<Zone> ThemeChoices { get; } = new Zone[3]
	{
		new Zone("system", "跟随系统"),
		new Zone("light", "浅色模式"),
		new Zone("dark", "深色模式")
	};

	public Task ThemeSaveTask { get; private set; } = Task.CompletedTask;

	public string Theme
	{
		get
		{
			return _theme;
		}
		set
		{
			if (!(_theme == value) && ThemeChoices.Any((Zone choice) => choice.Id == value))
			{
				Set(ref _theme, value, "Theme");
				if (Ready)
				{
					_settings["general"]["theme"] = value;
					ThemeSaveTask = PersistThemeAsync(ThemeSaveTask, value);
				}
			}
		}
	}

	public ObservableCollection<DeviceViewModel> Devices { get; } = new ObservableCollection<DeviceViewModel>();

	public DeviceViewModel? CurrentDevice => Devices.FirstOrDefault((DeviceViewModel d) => d.Kind == _page);

	public bool IsGeneral => _page == "general";

	public bool IsCoyote => _page == "coyote";

	public bool IsOpossum => _page == "opossum";

	public bool IsDevice
	{
		get
		{
			string page = _page;
			if (page == "coyote" || page == "opossum")
			{
				return true;
			}
			return false;
		}
	}

	public bool IsDebug => _page == "debug";

	public bool IsAbout => _page == "about";

	public string ConfigPath { get; private set; } = "";

	public ICommand PageCommand { get; }

	public ICommand StopCommand { get; }

	public ICommand ResumeCommand { get; }

	public ICommand PauseResumeCommand { get; }

	public ICommand WaveformsCommand { get; }

	public ICommand QrCommand { get; }

	public bool GuideVisible
	{
		get
		{
			return _guideVisible;
		}
		private set
		{
			Set(ref _guideVisible, value, "GuideVisible");
		}
	}

	public int GuideStep => _guideStep;

	public string GuideKind
	{
		get
		{
			return _guideKind;
		}
		set
		{
			bool flag = ((value == "coyote" || value == "opossum") ? true : false);
			if (flag && Set(ref _guideKind, value, "GuideKind"))
			{
				RefreshGuide();
				if (Ready && GuideVisible)
				{
					QueueGuideSave("pending");
				}
			}
		}
	}

	public string GuideTitle => $"新手引导 {_guideStep + 1}/5 · " + (new string[5] { "设备连接", "VRChat 参数", "通道设置", "观察计算", "Chatbox 与完成" })[_guideStep];

	public string GuideDescription => (new string[5] { "App：先在主页点击“App 扫码连接”并用手机扫码；蓝牙：进入对应设备设置，选择“蓝牙直连”→“扫描蓝牙”→在主机上强制配对→选中主机并点击“连接”。", "打开 VRChat 的 OSC，程序通过 OSCQuery 自动读取参数，无需 OSC 分流。", "设置通道上限、波形和触发部位；需要时再调整自身触发、同步及高级设置。", "在游戏中产生一次接触，观察计算值；计算值不代表设备回报或实际体感。", "可选开启 Chatbox；顶栏可随时暂停，关闭窗口后的行为由托盘设置决定。" })[_guideStep];

	public string GuideActionLabel
	{
		get
		{
			if (_guideStep != 4)
			{
				return "打开" + ((_guideKind == "coyote") ? "郊狼" : "负鼠") + "设置";
			}
			return "打开 Chatbox 设置";
		}
	}

	public string GuideStatus
	{
		get
		{
			return _guideStatus;
		}
		private set
		{
			Set(ref _guideStatus, value, "GuideStatus");
		}
	}

	public bool GuideCanGoBack => _guideStep > 0;

	public Visibility GuideConnectionVisibility
	{
		get
		{
			if (_guideStep != 0)
			{
				return Visibility.Collapsed;
			}
			return Visibility.Visible;
		}
	}

	public bool GuideHasAdvanced => _guideStep == 2;

	public Visibility GuideAdvancedVisibility
	{
		get
		{
			if (!GuideHasAdvanced)
			{
				return Visibility.Collapsed;
			}
			return Visibility.Visible;
		}
	}

	public string GuideNextLabel
	{
		get
		{
			if (_guideStep != 4)
			{
				return "下一步";
			}
			return "完成";
		}
	}

	public Task GuideSaveTask { get; private set; } = Task.CompletedTask;

	public ICommand StartGuideCommand { get; private set; }

	public ICommand GuideBackCommand { get; private set; }

	public ICommand GuideNextCommand { get; private set; }

	public ICommand SkipGuideCommand { get; private set; }

	public ICommand GuideActionCommand { get; private set; }

	public ICommand GuideAppCommand { get; private set; }

	public ICommand GuideAdvancedCommand { get; private set; }

	public bool AppliedSteamVR
	{
		get
		{
			return _appliedSteamVR;
		}
		private set
		{
			Set(ref _appliedSteamVR, value, "AppliedSteamVR");
		}
	}

	public event Action<JsonArray>? QrReady;

	public event Action<string>? OperationError;

	public event Action? WaveformsRequested;

	public event Action<string>? GuideNavigationRequested;

	private async Task PersistThemeAsync(Task previous, string theme)
	{
		await previous;
		try
		{
			await _call("set_theme", new JsonObject { ["theme"] = theme });
		}
		catch (Exception ex)
		{
			OperationError?.Invoke("主题保存失败：" + ex.Message);
		}
	}

	public MainViewModel(BackendClient client)
		: this(client, client.CallAsync)
	{
	}

	internal MainViewModel(BackendClient client, Func<string, JsonObject?, Task<JsonObject>> call)
	{
		_client = client;
		_call = call;
		InitializeGuideCommands();
		PageCommand = new Command((object? p) =>
		{
			SelectPage(p?.ToString() ?? "general");
		});
		StopCommand = new Command((object? _) =>
		{
			_client.EmergencyStop();
			Status = "正在暂停…";
		}, () => Ready);
		ResumeCommand = new Command((object? _) =>
		{
			Run(() => DeviceActionAsync("resume"));
		}, () => Ready && !Busy);
		PauseResumeCommand = new Command((object? _) =>
		{
			if (OutputPaused)
			{
				ResumeCommand.Execute(null);
			}
			else
			{
				StopCommand.Execute(null);
			}
		}, () => Ready && (!OutputPaused || !Busy));
		QrCommand = new Command((object? _) =>
		{
			Run(() => ShowQrAsync());
		}, () => Ready && !Busy);
		WaveformsCommand = new Command((object? _) =>
		{
			WaveformsRequested?.Invoke();
		}, () => Ready);
		PropertyChanged += (object? _, PropertyChangedEventArgs e) =>
		{
			string propertyName = e.PropertyName;
			if (propertyName != null)
			{
				int length = propertyName.Length;
				if (length <= 10)
				{
					if (length != 7)
					{
						if (length == 10 && propertyName == "Background")
						{
							goto IL_00f6;
						}
					}
					else
					{
						char c = propertyName[0];
						if (c != 'C')
						{
							if (c == 'S' && propertyName == "SteamVR")
							{
								goto IL_00f6;
							}
						}
						else if (propertyName == "Chatbox")
						{
							goto IL_00f6;
						}
					}
				}
				else if (length != 13)
				{
					if (length != 15)
					{
						if (length == 19 && propertyName == "ChatboxPanelButtons")
						{
							goto IL_00f6;
						}
					}
					else
					{
						char c = propertyName[7];
						if (c != 'S')
						{
							if (c == 'W' && propertyName == "ChatboxWaveform")
							{
								goto IL_00f6;
							}
						}
						else if (propertyName == "ChatboxStrength")
						{
							goto IL_00f6;
						}
					}
				}
				else
				{
					char c = propertyName[7];
					if (c != 'A')
					{
						if (c == 'L' && propertyName == "ChatboxLimits")
						{
							goto IL_00f6;
						}
					}
					else if (propertyName == "ChatboxAlways")
					{
						goto IL_00f6;
					}
				}
			}
			bool flag = false;
			goto IL_00fc;
			IL_00f6:
			flag = true;
			goto IL_00fc;
			IL_00fc:
			if (flag)
			{
				ScheduleApply();
			}
		};
	}

	public async Task ShowQrAsync(string? kind = null)
	{
		foreach (DeviceViewModel item in Devices.Where((DeviceViewModel d) => (kind != null) ? (d.Kind == kind) : (!d.HasBluetoothConnection)))
		{
			item.Mode = "app";
		}
		await SaveAsync();
		JsonObject jsonObject = await _call("qr", null);
		QrReady?.Invoke(jsonObject["data"]["matrix"].AsArray());
	}

	private void ScheduleApply()
	{
		if (!Ready || _restoringSteamVR || _readingPanelChatbox)
		{
			return;
		}
		_applyRequested = true;
		if (!PendingApplyTask.IsCompleted)
		{
			CancellationTokenSource applyDelay = _applyDelay;
			if (applyDelay != null && !applyDelay.IsCancellationRequested)
			{
				return;
			}
		}
		_applyDelay?.Dispose();
		_applyDelay = new CancellationTokenSource();
		PendingApplyTask = ApplyAfterEditAsync(_applyDelay.Token);
	}

	private async Task ApplyAfterEditAsync(CancellationToken token)
	{
		while (_applyRequested && !token.IsCancellationRequested)
		{
			try
			{
				await Task.Delay(120, token);
				_applyRequested = false;
				await SaveAsync();
				OperationError?.Invoke("");
			}
			catch (OperationCanceledException)
			{
				break;
			}
			catch (Exception ex2)
			{
				OperationError?.Invoke("未应用：" + ex2.Message);
			}
		}
	}

	public async Task FlushSettingsAsync()
	{
		_applyDelay?.Cancel();
		_applyRequested = false;
		await SaveAsync();
	}

	public void SelectPage(string page)
	{
		_page = page;
		string[] array = new string[7] { "IsGeneral", "IsCoyote", "IsOpossum", "IsDevice", "IsDebug", "IsAbout", "CurrentDevice" };
		foreach (string property in array)
		{
			Changed(property);
		}
	}

	public async Task InitializeAsync()
	{
		JsonObject jsonObject = (await _call("init", null))["data"].AsObject();
		_settings = (JsonObject)jsonObject["settings"].DeepClone();
		_basic = (JsonObject)jsonObject["basic"].DeepClone();
		_appliedSettings = (JsonObject)_settings.DeepClone();
		_appliedBasic = (JsonObject)_basic.DeepClone();
		Background = _settings["general"]["run_in_background"].GetValue<bool>();
		SteamVR = _settings["general"]["steamvr_auto_start"].GetValue<bool>();
		AppliedSteamVR = SteamVR;
		Chatbox = _settings["chatbox"]["enable"].GetValue<bool>();
		ChatboxStrength = _settings["chatbox"]["show_strength_animation"]?.GetValue<bool>() ?? true;
		ChatboxLimits = _settings["chatbox"]["show_channel_limits"]?.GetValue<bool>() ?? true;
		ChatboxWaveform = _settings["chatbox"]["show_waveform_name"]?.GetValue<bool>() ?? false;
		ChatboxPanelButtons = _settings["chatbox"]["show_panel_buttons"]?.GetValue<bool>() ?? false;
		ChatboxAlways = _settings["chatbox"]["show_when_idle"]?.GetValue<bool>() ?? false;
		Theme = _settings["general"]["theme"]?.GetValue<string>() ?? "system";
		LoadGuide(_settings["general"]?["onboarding"]);
		ConfigPath = jsonObject["config_path"].GetValue<string>();
		Changed("ConfigPath");
		string[] array = new string[2] { "coyote", "opossum" };
		foreach (string text in array)
		{
			DeviceViewModel deviceViewModel = new DeviceViewModel(text, this, _settings["connections"][text].AsObject());
			string[] array2 = new string[2] { "A", "B" };
			foreach (string text2 in array2)
			{
				string propertyName = "channel_" + text2.ToLowerInvariant();
				deviceViewModel.Channels.Add(new ChannelViewModel(text2, text, _basic["dglab3"][text][propertyName].AsObject(), _settings["dglab3"][text][propertyName].AsObject(), jsonObject["waveforms"][text].AsArray()));
			}
			deviceViewModel.InitializeChannelSync(_basic["dglab3"][text]["sync_channels"]?.GetValue<bool>() ?? false, _basic["dglab3"][text]["socket_depth_split"]?.GetValue<bool>() ?? false);
			Devices.Add(deviceViewModel);
		}
		UpdateWaveformCatalog(jsonObject["waveform_catalog"].AsObject());
		Status = "后台已连接";
		foreach (DeviceViewModel device in Devices)
		{
			device.PropertyChanged += (object? _, PropertyChangedEventArgs e) =>
			{
				bool flag;
				switch (e.PropertyName)
				{
				case "Mode":
				case "Address":
				case "Model":
				case "ChannelMode":
					flag = true;
					break;
				default:
					flag = false;
					break;
				}
				if (flag)
				{
					ScheduleApply();
				}
			};
			foreach (ChannelViewModel channel in device.Channels)
			{
				channel.PropertyChanged += (object? _, PropertyChangedEventArgs e) =>
				{
					if (!channel.IsUpdatingZones && ChannelViewModel.IsConfigurationProperty(e.PropertyName))
					{
						ScheduleApply();
					}
				};
			}
		}
		array = new string[4] { "Background", "SteamVR", "Chatbox", "CurrentDevice" };
		foreach (string property in array)
		{
			Changed(property);
		}
		Ready = true;
		Command.Requery();
		await SaveAsync();
	}

	public async void Run(Func<Task> action)
	{
		if (Busy)
		{
			return;
		}
		Busy = true;
		try
		{
			await action();
			OperationError?.Invoke("");
		}
		catch (Exception ex)
		{
			Status = ex.Message;
			OperationError?.Invoke(ex.Message);
		}
		finally
		{
			Busy = false;
		}
	}

	public async Task SaveAsync()
	{
		await ThemeSaveTask;
		try
		{
			await GuideSaveTask;
		}
		catch
		{
		}
		await _applyGate.WaitAsync();
		int steamVRRevision = _steamVRRevision;
		try
		{
			JsonObject settings = (JsonObject)_settings.DeepClone();
			JsonObject basic = (JsonObject)_basic.DeepClone();
			settings["general"]["run_in_background"] = Background;
			settings["general"]["steamvr_auto_start"] = SteamVR;
			settings["general"]["theme"] = Theme;
			settings["chatbox"]["enable"] = Chatbox;
			settings["chatbox"]["show_strength_animation"] = ChatboxStrength;
			settings["chatbox"]["show_channel_limits"] = ChatboxLimits;
			settings["chatbox"]["show_waveform_name"] = ChatboxWaveform;
			settings["chatbox"]["show_panel_buttons"] = ChatboxPanelButtons;
			settings["chatbox"]["show_when_idle"] = ChatboxAlways;
			foreach (DeviceViewModel device in Devices)
			{
				settings["connections"][device.Kind]["mode"] = device.Mode;
				settings["connections"][device.Kind]["address"] = device.Address;
				settings["connections"][device.Kind]["model"] = device.Model;
				basic["dglab3"][device.Kind]["sync_channels"] = device.SyncChannels;
				basic["dglab3"][device.Kind]["socket_depth_split"] = device.SocketDepthSplit;
				foreach (ChannelViewModel channel in device.Channels)
				{
					(JsonObject, JsonObject) tuple = channel.Export();
					basic["dglab3"][device.Kind][channel.Key] = tuple.Item1;
					settings["dglab3"][device.Kind][channel.Key] = tuple.Item2;
				}
			}
			if (!JsonNode.DeepEquals(settings, _appliedSettings) || !JsonNode.DeepEquals(basic, _appliedBasic))
			{
				await _call("save", new JsonObject
				{
					["settings"] = settings,
					["basic"] = basic
				});
			}
			_appliedSettings = (JsonObject)settings.DeepClone();
			_appliedBasic = (JsonObject)basic.DeepClone();
			AppliedSteamVR = settings["general"]["steamvr_auto_start"].GetValue<bool>();
			_settings = settings;
			_settings["general"]["theme"] = Theme;
			_basic = basic;
		}
		catch
		{
			if (steamVRRevision == _steamVRRevision)
			{
				_restoringSteamVR = true;
				try
				{
					SteamVR = _appliedSettings["general"]?["steamvr_auto_start"]?.GetValue<bool>() == true;
				}
				finally
				{
					_restoringSteamVR = false;
				}
			}
			throw;
		}
		finally
		{
			_applyGate.Release();
		}
	}

	public async Task DeviceActionAsync(string action, string? kind = null)
	{
		UpdateState((await _call(action, (kind == null) ? null : new JsonObject { ["kind"] = kind }))["data"].AsObject());
	}

	private void UpdateWaveformCatalog(JsonObject catalog)
	{
		foreach (DeviceViewModel device in Devices)
		{
			foreach (ChannelViewModel channel in device.Channels)
			{
				channel.UpdateWaveforms(catalog[device.Kind].AsObject());
			}
		}
	}

	public async Task<JsonObject> WaveformOperationAsync(string method, JsonObject? data = null)
	{
		await FlushSettingsAsync();
		await _applyGate.WaitAsync();
		try
		{
			JsonObject jsonObject = (await _call(method, data))["data"].AsObject();
			if (jsonObject["catalog"] is JsonObject catalog)
			{
				UpdateWaveformCatalog(catalog);
			}
			return jsonObject;
		}
		finally
		{
			_applyGate.Release();
		}
	}

	public Task ScanAsync(DeviceViewModel device)
	{
		return device.ScanAsync(async () => (await _call("scan", null))["data"].AsArray());
	}

	public async Task PlayWaveformAsync(ChannelViewModel channel, string id)
	{
		await FlushSettingsAsync();
		DeviceViewModel deviceViewModel = Devices.Single((DeviceViewModel d) => d.Channels.Contains(channel));
		JsonObject jsonObject = await _call("play_waveform", new JsonObject
		{
			["kind"] = deviceViewModel.Kind,
			["channel"] = channel.Name.Substring(0, 1),
			["id"] = id
		});
		channel.UpdatePlayback(jsonObject["data"]);
	}

	public async Task PollAsync()
	{
		if (Ready && !Busy)
		{
			UpdateState((await _call("snapshot", null))["data"].AsObject());
		}
	}

	public void UpdateState(JsonObject data)
	{
		JsonObject jsonObject = data["avatar"]?.AsObject();
		Avatar = jsonObject?["avatar_name"]?.GetValue<string>() ?? "尚未读取 Avatar";
		JsonNode jsonNode = jsonObject?["parameter_availability"];
		bool flag = jsonNode?["known"]?.GetValue<bool>() ?? (jsonObject?["sockets"] != null && jsonObject?["plugs"] != null);
		bool flag2 = jsonNode?["socket"]?.GetValue<bool>() ?? (jsonObject != null && jsonObject["sockets"]?.AsArray().Count > 0);
		bool flag3 = jsonNode?["plug"]?.GetValue<bool>() ?? (jsonObject != null && jsonObject["plugs"]?.AsArray().Count > 0);
		List<string> list = new List<string>();
		if (!flag2 && jsonNode != null && jsonNode["pcs"]?.GetValue<bool>() == true)
		{
			list.Add("PCS");
		}
		if (!flag3 && jsonNode != null && jsonNode["lms"]?.GetValue<bool>() == true)
		{
			list.Add("LMS");
		}
		MainViewModel mainViewModel = this;
		string parameterHint;
		if (flag)
		{
			if (list.Count > 0)
			{
				parameterHint = "推荐使用 " + string.Join("/", list) + " 触发";
			}
			else
			{
				parameterHint = ((!flag2 && !flag3) ? "无任何可用插座/插头参数" : "");
			}
		}
		else
		{
			parameterHint = "等待读取模型 OSC 参数";
		}
		mainViewModel.ParameterHint = parameterHint;
		JsonObject jsonObject2 = data["runtime"]?.AsObject();
		int valueOrDefault = (jsonObject2?["panel_chatbox_revision"]?.GetValue<int>()).GetValueOrDefault();
		if (valueOrDefault != _panelChatboxRevision)
		{
			_panelChatboxRevision = valueOrDefault;
			if (valueOrDefault > 0)
			{
				_readingPanelChatbox = true;
				try
				{
					Chatbox = jsonObject2["chatbox_enabled"].GetValue<bool>();
					_settings["chatbox"]["enable"] = Chatbox;
				}
				finally
				{
					_readingPanelChatbox = false;
				}
			}
		}
		bool flag4 = (OutputPaused = jsonObject2?["output_paused"]?.GetValue<bool>() == true);
		MainViewModel mainViewModel2 = this;
		string status;
		if (flag4)
		{
			status = "已暂停 · 点击恢复后重新接收触发";
		}
		else
		{
			status = ((data["service"]?.GetValue<string>() == "running") ? "服务运行中" : "服务已停止");
		}
		mainViewModel2.Status = status;
		if (data["service"]?.GetValue<string>() == "running" && jsonObject2 != null && jsonObject2["web_server"]?["fallback"]?.GetValue<bool>() == true)
		{
			Status = Status + " · 网页端口 " + jsonObject2["web_server"]["port"];
		}
		Logs = string.Join(Environment.NewLine, data["logs"]?.AsArray().Select((JsonNode x) => x.GetValue<string>()) ?? Array.Empty<string>());
		foreach (DeviceViewModel device in Devices)
		{
			JsonNode[] array = jsonObject2?["devices"]?.AsArray().Where((JsonNode x) => x?["device_kind"]?.GetValue<string>() == device.Kind).ToArray() ?? Array.Empty<JsonNode>();
			device.HasBluetoothConnection = array.Any((JsonNode x) => x?["transport"]?.GetValue<string>() == "bluetooth");
			device.Status = ((array.Length == 0) ? "未连接" : string.Join(" / ", array.Select((JsonNode x) => ((x?["transport"]?.GetValue<string>() == "bluetooth") ? "蓝牙" : "App") + " · " + x?["device_name"]?.GetValue<string>() + ((x?["battery"] != null) ? (" · 电量 " + x["battery"]?.ToString() + "%") : "") + " · " + FormatCommunicationLatency(x?["communication_latency"]))));
			JsonNode jsonNode2 = jsonObject2?["bluetooth"]?[device.Kind];
			if (array.Length == 0 && jsonNode2?["error"] != null)
			{
				device.Status = jsonNode2["error"].GetValue<string>();
			}
			IEnumerable<string> source = array.SelectMany((JsonNode host) => from channel in new string[2] { "A", "B" }
				where !string.IsNullOrEmpty(host?["output_feedback"]?[channel]?["fault"]?.GetValue<string>())
				select channel + " 通道输出保护");
			if (source.Any())
			{
				DeviceViewModel deviceViewModel = device;
				deviceViewModel.Status = deviceViewModel.Status + " · " + string.Join(" / ", source.Distinct());
			}
			foreach (ChannelViewModel channel in device.Channels)
			{
				string text = jsonObject?["avatar_name"]?.GetValue<string>() ?? "";
				bool flag5 = (jsonObject != null && jsonObject["found"]?.GetValue<bool>() == false) || text == jsonObject?["avatar_id"]?.GetValue<string>();
				if (!flag5)
				{
					bool flag6 = ((text == "当前 Avatar" || text == "尚未读取 Avatar") ? true : false);
					flag5 = flag6;
				}
				if (flag5)
				{
					text = "";
				}
				channel.UseAvatar(text);
				channel.UpdateZones(jsonObject?["sockets"]?.AsArray(), jsonObject?["plugs"]?.AsArray());
				JsonNode jsonNode3 = jsonObject2?["device_channels"]?[device.Kind]?[channel.Name.Substring(0, 1)];
				JsonNode state = jsonNode3?["waveform_playback"];
				channel.UpdatePlayback(state);
				channel.ParameterHint = (jsonNode3?["parameter_hint"]?.GetValue<string>() ?? "等待读取模型 OSC 参数").Replace("Socket", "插座深度").Replace("Plug", "插头深度");
				double valueOrDefault3 = (jsonNode3?["strength_percentage"]?.GetValue<double>()).GetValueOrDefault();
				string value = jsonNode3?["sent_strengths"]?.ToJsonString() ?? "[0,0,0,0]";
				string text2 = jsonNode3?["trigger_type"]?.GetValue<string>() ?? "—";
				string text3;
				if (text2 == "sps_socket")
				{
					text3 = "插座深度";
				}
				else
				{
					text3 = ((!(text2 == "sps_plug")) ? text2 : "插头深度");
				}
				text2 = text3;
				channel.CalculatedStrength = (jsonNode3?["calculated_strength"]?.GetValue<double>()).GetValueOrDefault();
				channel.OutputStrength = (jsonNode3?["output_strength"]?.GetValue<double>()).GetValueOrDefault();
				channel.TargetStrength = jsonNode3?["target_strength"]?.GetValue<double>() ?? channel.CalculatedStrength;
				double valueOrDefault4 = (jsonNode3?["motion_frequency"]?.GetValue<double>()).GetValueOrDefault();
				double valueOrDefault5 = (jsonNode3?["motion_stroke"]?.GetValue<double>()).GetValueOrDefault();
				double num = jsonNode3?["motion_gain"]?.GetValue<double>() ?? 1.0;
				channel.MotionSummary = $"往返 {valueOrDefault4:0.##} Hz · 行程 {valueOrDefault5:P0} · 加成 {num - 1.0:P0}";
				switch (text2)
				{
				case "extra":
					text3 = "自定义参数";
					break;
				case "ogb_contact":
					text3 = "触摸 / 摩擦";
					break;
				case "map":
					text3 = "地图事件";
					break;
				case "panel":
					text3 = "面板";
					break;
				case "pcs":
					text3 = "PCS 触发";
					break;
				case "lms":
					text3 = "LMS 触发";
					break;
				case "—":
				case "":
					text3 = "未触发";
					break;
				default:
					text3 = text2;
					break;
				}
				string text4 = text3;
				string text5 = jsonNode3?["parameter"]?.GetValue<string>() ?? "";
				if (text2 == "插头深度")
				{
					if (text5.EndsWith("/PenSelf", StringComparison.Ordinal))
					{
						text4 += "（自身）";
					}
					else if (text5.EndsWith("/PenOthers", StringComparison.Ordinal))
					{
						text4 += "（他人）";
					}
				}
				channel.TriggerLabel = (flag4 ? "已暂停" : $"计算 {channel.CalculatedStrength:0}");
				bool flag7 = !string.IsNullOrEmpty(jsonNode3?["feedback_fault"]?.GetValue<string>());
				channel.CurrentTrigger = (flag7 ? "输出保护 · 归零后暂停/恢复" : text4);
				channel.Debug = $"触发：{text4}\u3000比例：{valueOrDefault3:P0}\n参数：{text5}\n原始信号：{jsonNode3?["input_signals"]?.ToJsonString() ?? "{}"}\n已发送波形幅值：{value}\u3000有效上限：{jsonNode3?["upper_strength"] ?? JsonValue.Create(0)}\n设备反馈强度：{jsonNode3?["actual_strength"] ?? JsonValue.Create(0)}";
			}
		}
		_guideSnapshot = data;
		GuideStatus = DescribeGuideState(_guideStep, _guideKind, data);
		_panelSnapshotAt = Environment.TickCount64;
	}

	internal static string FormatCommunicationLatency(JsonNode? latency)
	{
		if (!(latency?["milliseconds"] is JsonValue jsonValue) || !jsonValue.TryGetValue<double>(out var value) || !double.IsFinite(value) || value < 0.0)
		{
			return "通信延迟：暂无数据";
		}
		string text = latency["kind"]?.GetValue<string>() switch
		{
			"app_ack" => "App 确认往返", 
			"app_ping" => "App 往返", 
			"ble_write_response" => "蓝牙写入", 
			"ble_write_enqueue" => "蓝牙入队", 
			_ => null, 
		};
		if (text != null)
		{
			return $"{text} {value:0.##} ms";
		}
		return "通信延迟：暂无数据";
	}

	public void PrepareSmokePorts(int ws, int web, int query, int osc)
	{
		_settings["ws"]["listen_port"] = ws;
		_settings["web_server"]["listen_port"] = web;
		_settings["oscquery"]["listen_port"] = query;
		_settings["osc"]["listen_port"] = osc;
		Chatbox = false;
		_settings["chatbox"]["osc_host"] = "127.0.0.1";
		_settings["chatbox"]["osc_port"] = osc;
		_settings["chatbox"]["set_avatar_parameter"] = false;
	}

	private void InitializeGuideCommands()
	{
		StartGuideCommand = new Command((object? _) =>
		{
			Run(async () =>
			{
				_guideStep = 0;
				GuideVisible = true;
				RefreshGuide();
				QueueGuideSave("pending");
				await GuideSaveTask;
			});
		}, () => Ready && !Busy);
		GuideBackCommand = new Command((object? _) =>
		{
			Run(() => MoveGuideAsync(-1));
		}, () => Ready && !Busy && GuideCanGoBack);
		GuideNextCommand = new Command((object? _) =>
		{
			Run(() => MoveGuideAsync(1));
		}, () => Ready && !Busy);
		SkipGuideCommand = new Command((object? _) =>
		{
			Run(() => FinishGuideAsync("skipped"));
		}, () => Ready && !Busy);
		GuideActionCommand = new Command((object? _) =>
		{
			GuideNavigationRequested?.Invoke((_guideStep == 4) ? "general" : _guideKind);
		}, () => Ready && !Busy);
		GuideAppCommand = new Command((object? _) =>
		{
			GuideNavigationRequested?.Invoke("general:qr");
		}, () => Ready && !Busy);
		GuideAdvancedCommand = new Command((object? _) =>
		{
			GuideNavigationRequested?.Invoke("curve:" + _guideKind);
		}, () => Ready && !Busy && GuideHasAdvanced);
	}

	private void LoadGuide(JsonNode? node)
	{
		_guideStep = Math.Clamp((node?["step"]?.GetValue<int>()).GetValueOrDefault(), 0, 4);
		_guideKind = ((node?["device"]?.GetValue<string>() == "opossum") ? "opossum" : "coyote");
		GuideVisible = node?["status"]?.GetValue<string>() == "pending";
		Changed("GuideKind");
		RefreshGuide();
	}

	internal async Task MoveGuideAsync(int direction)
	{
		if (direction > 0 && _guideStep == 4)
		{
			await FinishGuideAsync("completed");
			return;
		}
		_guideStep = Math.Clamp(_guideStep + direction, 0, 4);
		RefreshGuide();
		QueueGuideSave("pending");
		await GuideSaveTask;
	}

	internal async Task FinishGuideAsync(string status)
	{
		QueueGuideSave(status);
		await GuideSaveTask;
		GuideVisible = false;
	}

	private void QueueGuideSave(string status)
	{
		JsonObject state = new JsonObject
		{
			["status"] = status,
			["step"] = _guideStep,
			["device"] = _guideKind
		};
		GuideSaveTask = PersistGuideAsync(GuideSaveTask, state);
		ReportGuideFailureAsync(GuideSaveTask);
	}

	private async Task ReportGuideFailureAsync(Task task)
	{
		try
		{
			await task;
		}
		catch (Exception ex)
		{
			OperationError?.Invoke("引导进度未保存：" + ex.Message);
		}
	}

	private async Task PersistGuideAsync(Task previous, JsonObject state)
	{
		try
		{
			await previous;
		}
		catch
		{
		}
		await ThemeSaveTask;
		await _applyGate.WaitAsync();
		try
		{
			await _call("set_onboarding", state);
			_settings["general"]["onboarding"] = state.DeepClone();
			_appliedSettings["general"]["onboarding"] = state.DeepClone();
		}
		finally
		{
			_applyGate.Release();
		}
	}

	private void RefreshGuide()
	{
		string[] array = new string[9] { "GuideTitle", "GuideDescription", "GuideActionLabel", "GuideCanGoBack", "GuideHasAdvanced", "GuideConnectionVisibility", "GuideAdvancedVisibility", "GuideNextLabel", "GuideStep" };
		foreach (string property in array)
		{
			Changed(property);
		}
		GuideStatus = DescribeGuideState(_guideStep, _guideKind, _guideSnapshot);
		Command.Requery();
	}

	internal static string DescribeGuideState(int step, string kind, JsonObject snapshot)
	{
		JsonNode runtime = snapshot["runtime"];
		JsonNode jsonNode = snapshot["avatar"];
		JsonArray obj = runtime?["devices"] as JsonArray;
		int num = ((obj != null) ? Enumerable.Count(obj, (JsonNode h) => h?["device_kind"]?.GetValue<string>() == kind) : 0);
		switch (step)
		{
		case 0:
			if (num > 0)
			{
				return $"已连接 {num} 台{((kind == "coyote") ? "郊狼" : "负鼠")}。";
			}
			return "尚未连接；" + (runtime?["bluetooth"]?[kind]?["error"]?.GetValue<string>() ?? "请在设备页面选择连接方式并连接。");
		case 1:
		{
			JsonNode available = jsonNode?["parameter_availability"];
			if (jsonNode != null)
			{
				JsonNode? jsonNode3 = jsonNode["found"];
				if (jsonNode3 == null || jsonNode3.GetValue<bool>())
				{
					bool? flag = available?["known"]?.GetValue<bool>();
					bool num2;
					if (!flag.HasValue)
					{
						if (!(jsonNode["sockets"] is JsonArray))
						{
							goto IL_01e6;
						}
						num2 = jsonNode["plugs"] is JsonArray;
					}
					else
					{
						num2 = flag == true;
					}
					if (num2)
					{
						int num3 = (jsonNode["sockets"] as JsonArray)?.Count ?? 0;
						int num4 = (jsonNode["plugs"] as JsonArray)?.Count ?? 0;
						if (num3 + num4 > 0)
						{
							return $"{jsonNode["avatar_name"]}：可计算深度的插座 {num3}，插头 {num4}。";
						}
						string[] array = (from key in new string[2] { "pcs", "lms" }.Where((string key) =>
							{
								JsonNode jsonNode4 = available;
								return jsonNode4 != null && jsonNode4[key]?.GetValue<bool>() == true;
							})
							select key.ToUpperInvariant()).ToArray();
						if (array.Length == 0)
						{
							return "没有可用的插座、插头或 PCS/LMS 参数。";
						}
						return "没有深度参数；可在自定义参数中选择 " + string.Join(" / ", array) + " 触发。";
					}
				}
			}
			goto IL_01e6;
		}
		case 3:
		{
			string text = string.Join(" · ", new string[2] { "A", "B" }.Select((string c) => c + " " + Integer(runtime?["device_channels"]?[kind]?[c]?["calculated_strength"])));
			if (num != 0)
			{
				JsonNode jsonNode2 = runtime;
				if (jsonNode2 == null || jsonNode2["output_paused"]?.GetValue<bool>() != true)
				{
					return "当前计算：" + text + "；设备反馈请查看运行调试。";
				}
				return "输出已暂停。";
			}
			return "未连接设备，当前没有确认的控制输出。";
		}
		default:
			return "可随时跳过，并从主页重新打开引导。";
		case 2:
			{
				return "修改立即保存；引导不会自动调整上限、启用加成或发送测试波形。";
			}
			IL_01e6:
			return "等待读取模型参数；请确认 VRChat 已启动并开启 OSC。";
		}
		static string Integer(JsonNode? value)
		{
			if (!double.TryParse(value?.ToString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var result) || !double.IsFinite(result))
			{
				return "0";
			}
			return result.ToString("0", CultureInfo.InvariantCulture);
		}
	}

	internal PanelState CapturePanelState()
	{
		if (Devices.Count != 2)
		{
			return PanelState.Empty;
		}
		return new PanelState(_panelSnapshotAt, Ready, OutputPaused, Chatbox, Status, Avatar, _panelError, Device(Devices[0]), Device(Devices[1]));
		static PanelChannel Channel(ChannelViewModel c)
		{
			return new PanelChannel(c.Enabled, (int)c.LimitValue, double.IsFinite(c.CalculatedStrength) ? Math.Max(0, (int)Math.Round(c.CalculatedStrength)) : 0, c.CurrentTrigger);
		}
		PanelDevice Device(DeviceViewModel d)
		{
			bool valueOrDefault = _guideSnapshot?["runtime"]?["devices"]?.AsArray().Any((JsonNode x) => x?["device_kind"]?.GetValue<string>() == d.Kind) == true;
			return new PanelDevice(d.Kind, d.Name, valueOrDefault, d.Status, d.SyncChannels, Channel(d.Channels[0]), Channel(d.Channels[1]), d.SocketDepthSplit);
		}
	}

	internal async Task ApplyPanelActionAsync(PanelAction action)
	{
		if (!Ready || !CapturePanelState().IsFresh(Environment.TickCount64))
		{
			throw new InvalidOperationException("后台状态尚未更新");
		}
		if (action.Kind == PanelActionKind.Resume)
		{
			if (Busy)
			{
				throw new InvalidOperationException("请等待当前操作完成");
			}
			if (OutputPaused)
			{
				await DeviceActionAsync("resume");
			}
			return;
		}
		if (action.Kind == PanelActionKind.Chatbox)
		{
			Chatbox = action.Value != 0;
		}
		else
		{
			DeviceViewModel deviceViewModel = Devices.Single((DeviceViewModel d) => d.Kind == action.Device);
			if (action.Kind == PanelActionKind.SyncChannels)
			{
				deviceViewModel.SyncChannels = action.Value != 0;
			}
			else
			{
				int channel = action.Channel;
				if ((channel < 0 || channel > 1) ? true : false)
				{
					throw new ArgumentOutOfRangeException("Channel");
				}
				if (deviceViewModel.ChannelsShareSettings && action.Channel == 1)
				{
					throw new InvalidOperationException("B 通道设置跟随 A 通道");
				}
				ChannelViewModel channelViewModel = deviceViewModel.Channels[action.Channel];
				if (action.Kind == PanelActionKind.Limit)
				{
					channelViewModel.LimitValue = Math.Clamp(action.Value, 0, 200);
				}
				else
				{
					if (action.Kind != PanelActionKind.ChannelEnabled)
					{
						throw new InvalidOperationException("未知面板操作");
					}
					channelViewModel.Enabled = action.Value != 0;
				}
			}
		}
		await SaveAsync();
	}

	internal void SetPanelError(string message)
	{
		_panelError = message;
	}
}
