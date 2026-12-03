using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using System.Windows.Input;
using Microsoft.UI.Xaml;

namespace NekoVRC.WinUI;

public sealed class DeviceViewModel : Observable
{
	private string _mode = "bluetooth";

	private string _address = "";

	private string _model = "";

	private bool _syncChannels;

	private bool _socketDepthSplit;

	private bool _synchronizing;

	private BluetoothDevice? _selected;

	private string _status = "未连接";

	private string _scanStatus = "";

	public string Kind { get; }

	public string Name { get; }

	public IReadOnlyList<ConnectionMode> ConnectionModes { get; } = new ConnectionMode[2]
	{
		new ConnectionMode("bluetooth", "蓝牙直连"),
		new ConnectionMode("app", "App")
	};

	public string Mode
	{
		get
		{
			return _mode;
		}
		set
		{
			if (ConnectionModes.Any((ConnectionMode mode) => mode.Id == value))
			{
				Set(ref _mode, value, "Mode");
			}
		}
	}

	public string Address
	{
		get
		{
			return _address;
		}
		set
		{
			Set(ref _address, value, "Address");
		}
	}

	public string Model
	{
		get
		{
			return _model;
		}
		set
		{
			Set(ref _model, value, "Model");
		}
	}

	public bool HasBluetoothConnection { get; set; }

	public ObservableCollection<BluetoothDevice> Devices { get; } = new ObservableCollection<BluetoothDevice>();

	public ObservableCollection<ChannelViewModel> Channels { get; } = new ObservableCollection<ChannelViewModel>();

	public Visibility SyncSwitchVisibility
	{
		get
		{
			if (!(Kind == "opossum"))
			{
				return Visibility.Visible;
			}
			return Visibility.Collapsed;
		}
	}

	public Visibility ChannelModeVisibility
	{
		get
		{
			if (!(Kind == "opossum"))
			{
				return Visibility.Collapsed;
			}
			return Visibility.Visible;
		}
	}

	public IReadOnlyList<ConnectionMode> ChannelModes { get; } = new ConnectionMode[3]
	{
		new ConnectionMode("independent", "独立"),
		new ConnectionMode("synchronized", "A/B 同步"),
		new ConnectionMode("socket_depth_split", "插座深度分段")
	};

	public bool SyncChannels
	{
		get
		{
			return _syncChannels;
		}
		set
		{
			DeviceViewModel deviceViewModel = this;
			string channelMode;
			if (value)
			{
				channelMode = "synchronized";
			}
			else
			{
				channelMode = (_socketDepthSplit ? "socket_depth_split" : "independent");
			}
			deviceViewModel.ChannelMode = channelMode;
		}
	}

	public bool SocketDepthSplit => _socketDepthSplit;

	public bool ChannelsShareSettings
	{
		get
		{
			if (!SyncChannels)
			{
				return SocketDepthSplit;
			}
			return true;
		}
	}

	public string ChannelMode
	{
		get
		{
			if (!_socketDepthSplit)
			{
				if (!_syncChannels)
				{
					return "independent";
				}
				return "synchronized";
			}
			return "socket_depth_split";
		}
		set
		{
			if (ChannelModes.Any((ConnectionMode mode) => mode.Id == value) && (!(value == "socket_depth_split") || !(Kind != "opossum")))
			{
				bool flag = value == "synchronized";
				bool flag2 = value == "socket_depth_split";
				if (_syncChannels != flag || _socketDepthSplit != flag2)
				{
					_syncChannels = flag;
					_socketDepthSplit = flag2;
					ApplyChannelSync();
					Changed("SyncChannels");
					Changed("SocketDepthSplit");
					Changed("ChannelsShareSettings");
					Changed("ChannelMode");
				}
			}
		}
	}

	public BluetoothDevice? SelectedDevice
	{
		get
		{
			return _selected;
		}
		set
		{
			if (!(value == null) || !(_selected != null) || !Devices.Contains(_selected))
			{
				_selected = value;
				if (value != null)
				{
					Address = value.Address;
					Model = value.Model;
				}
				Changed("SelectedDevice");
			}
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
		}
	}

	public string ScanStatus
	{
		get
		{
			return _scanStatus;
		}
		private set
		{
			Set(ref _scanStatus, value, "ScanStatus");
		}
	}

	public ICommand ScanCommand { get; }

	public ICommand ConnectCommand { get; }

	public ICommand DisconnectCommand { get; }

	public ICommand QrCommand { get; }

	public void InitializeChannelSync(bool enabled, bool socketDepthSplit = false)
	{
		Channels[0].PropertyChanged += (object? _, PropertyChangedEventArgs e) =>
		{
			if (ChannelViewModel.IsConfigurationProperty(e.PropertyName))
			{
				ApplyChannelSync();
			}
		};
		DeviceViewModel deviceViewModel = this;
		string channelMode;
		if (socketDepthSplit)
		{
			channelMode = "socket_depth_split";
		}
		else
		{
			channelMode = (enabled ? "synchronized" : "independent");
		}
		deviceViewModel.ChannelMode = channelMode;
		ApplyChannelSync();
	}

	private void ApplyChannelSync()
	{
		if (_synchronizing || Channels.Count != 2)
		{
			return;
		}
		Channels[1].ConfigurationEditable = !ChannelsShareSettings;
		if (!ChannelsShareSettings)
		{
			return;
		}
		_synchronizing = true;
		try
		{
			Channels[1].CopySettingsFrom(Channels[0]);
		}
		finally
		{
			_synchronizing = false;
		}
	}

	public DeviceViewModel(string kind, MainViewModel owner, JsonObject config)
	{
		DeviceViewModel deviceViewModel = this;
		Kind = kind;
		Name = ((kind == "coyote") ? "郊狼" : "负鼠");
		QrCommand = new Command((object? _) =>
		{
			owner.Run(() => owner.ShowQrAsync(deviceViewModel.Kind));
		}, () => owner.Ready && !owner.Busy);
		Mode = config["mode"]?.GetValue<string>() ?? "bluetooth";
		Address = config["address"].GetValue<string>();
		Model = config["model"].GetValue<string>();
		ScanCommand = new Command((object? _) =>
		{
			owner.Run(() => owner.ScanAsync(deviceViewModel));
		}, () => !owner.Busy);
		ConnectCommand = new Command((object? _) =>
		{
			owner.Run(async () =>
			{
				if (deviceViewModel.Mode != "bluetooth")
				{
					throw new InvalidOperationException("App 模式请扫码连接。");
				}
				await owner.SaveAsync();
				await owner.DeviceActionAsync("connect", deviceViewModel.Kind);
			});
		}, () => !owner.Busy);
		DisconnectCommand = new Command((object? _) =>
		{
			owner.Run(() => owner.DeviceActionAsync("disconnect", deviceViewModel.Kind));
		}, () => !owner.Busy);
	}

	public async Task ScanAsync(Func<Task<JsonArray>> discover)
	{
		ScanStatus = "扫描蓝牙设备…";
		try
		{
			JsonArray jsonArray = await discover();
			Devices.Clear();
			foreach (JsonNode item in jsonArray)
			{
				if (item["device_kind"].GetValue<string>() == Kind)
				{
					Devices.Add(new BluetoothDevice(item["address"].GetValue<string>(), item["name"].GetValue<string>(), item["model"].GetValue<string>(), Kind));
				}
			}
			if (HasBluetoothConnection && Devices.All((BluetoothDevice d) => d.Address != Address))
			{
				Devices.Insert(0, new BluetoothDevice(Address, "已连接设备", Model, Kind));
			}
			SelectedDevice = Devices.FirstOrDefault((BluetoothDevice d) => d.Address == Address) ?? Devices.FirstOrDefault();
			ScanStatus = ((Devices.Count == 0) ? "未找到设备，请释放手机蓝牙连接并开启广播。" : $"扫描完成，找到 {Devices.Count} 台设备");
		}
		catch (Exception ex)
		{
			ScanStatus = "扫描失败：" + ex.Message;
		}
	}
}
