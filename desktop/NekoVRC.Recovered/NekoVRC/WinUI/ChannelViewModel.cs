using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WinRT;
using WinRT.Neko_VRCVtableClasses;

namespace NekoVRC.WinUI;

[WinRTRuntimeClassName("Microsoft.UI.Xaml.Data.INotifyPropertyChanged")]
[WinRTExposedType(typeof(NekoVRC_WinUI_ChannelViewModelWinRTTypeDetails))]
public sealed class ChannelViewModel : Observable
{
	private bool _selfEnabled = true;

	private double _depthWeight = 100.0;

	private bool _randomEnabled;

	private double _randomAmountMin = 5.0;

	private double _randomAmountMax = 10.0;

	private double _randomIntervalMin = 30.0;

	private double _randomIntervalMax = 60.0;

	private double _randomDurationMin = 30.0;

	private double _randomDurationMax = 60.0;

	private bool _incrementEnabled;

	private double _incrementLimit = 20.0;

	private double _incrementIntervalMin = 30.0;

	private double _incrementIntervalMax = 60.0;

	private double _restoreSeconds = 60.0;

	private bool _configurationEditable = true;

	private static readonly HashSet<string> ConfigurationProperties = new HashSet<string>
	{
		"Enabled", "MapEnabled", "PanelEnabled", "SocketEnabled", "PlugEnabled", "PcsEnabled", "LmsEnabled", "ExtraEnabled", "ContactsEnabled", "SocketZone",
		"PlugZone", "Limit", "Waveform", "ExtraPaths", "RiseTime", "FallTime", "BoostPercent", "FrequencyStart", "FrequencyFull", "StrokeStart",
		"StrokeFull", "SelfEnabled", "DepthWeight", "RandomEnabled", "RandomAmountMin", "RandomAmountMax", "RandomIntervalMin", "RandomIntervalMax", "RandomDurationMin", "RandomDurationMax",
		"IncrementEnabled", "IncrementLimit", "IncrementIntervalMin", "IncrementIntervalMax", "RestoreSeconds", "ContactLimit", "DepthCurve", "ZoneProfileRevision"
	};

	private int _panelRevision;

	private static readonly string[] PanelPresetNames = new string[9] { "呼吸", "潮汐", "连击", "快速按捏", "按捏渐强", "心跳节奏", "压缩", "节奏步伐", "颗粒摩擦" };

	private bool _playlistInitialized;

	private bool _copyingPlayback;

	private int _playlistRevision;

	private double _playlistDuration = 30.0;

	private double _playbackElapsed;

	private string? _playingId;

	private string _playbackMode = "fixed";

	private string _playbackOrder = "sequential";

	private string _playbackStatus = "未播放";

	private readonly JsonObject _basic;

	private readonly JsonObject _runtime;

	private bool _enabled = true;

	private bool _mapEnabled = true;

	private bool _panelEnabled;

	private bool _socketEnabled;

	private bool _plugEnabled;

	private bool _pcsEnabled;

	private bool _lmsEnabled;

	private bool _extraEnabled;

	private bool _contactsEnabled;

	private double _contactPercent = 50.0;

	private bool _updatingLimit;

	private string _avatarName = "";

	private bool _changingAvatar;

	private readonly JsonObject _zoneProfiles;

	private int _zoneProfileRevision;

	private string _socketZone = "*";

	private string _plugZone = "*";

	private string _limit = "";

	private double _limitValue = 100.0;

	private string _waveform = "";

	private string _extraPaths = "";

	private double[] _depthCurve = new double[6] { 0.0, 20.0, 40.0, 60.0, 80.0, 100.0 };

	private double _riseTime = 0.3;

	private double _fallTime = 0.3;

	private double _boostPercent = 10.0;

	private double _frequencyStart = 1.0;

	private double _frequencyFull = 2.0;

	private double _strokeStart = 10.0;

	private double _strokeFull = 40.0;

	private double _outputStrength;

	private double _targetStrength;

	private string _motionSummary = "往返 0 Hz · 行程 0% · 加成 0%";

	private string _debug = "无输出";

	private string _parameterHint = "等待读取模型 OSC 参数";

	private double _calculatedStrength;

	private string _triggerLabel = "未触发";

	public bool SelfEnabled
	{
		get
		{
			return _selfEnabled;
		}
		set
		{
			if (Set(ref _selfEnabled, value, "SelfEnabled"))
			{
				FeatureLabelsChanged();
			}
		}
	}

	public double DepthWeight
	{
		get
		{
			return _depthWeight;
		}
		set
		{
			if (double.IsFinite(value) && Set(ref _depthWeight, Math.Round(Math.Clamp(value, 0.0, 100.0)), "DepthWeight"))
			{
				FeatureLabelsChanged();
			}
		}
	}

	public bool RandomEnabled
	{
		get
		{
			return _randomEnabled;
		}
		set
		{
			if (Set(ref _randomEnabled, value, "RandomEnabled"))
			{
				FeatureLabelsChanged();
			}
		}
	}

	public double RandomAmountMin
	{
		get
		{
			return _randomAmountMin;
		}
		set
		{
			if (double.IsFinite(value) && Set(ref _randomAmountMin, Math.Round(Math.Clamp(value, 0.0, 50.0)), "RandomAmountMin"))
			{
				FeatureLabelsChanged();
			}
		}
	}

	public double RandomAmountMax
	{
		get
		{
			return _randomAmountMax;
		}
		set
		{
			if (double.IsFinite(value) && Set(ref _randomAmountMax, Math.Round(Math.Clamp(value, 0.0, 50.0)), "RandomAmountMax"))
			{
				FeatureLabelsChanged();
			}
		}
	}

	public double RandomIntervalMin
	{
		get
		{
			return _randomIntervalMin;
		}
		set
		{
			if (double.IsFinite(value) && Set(ref _randomIntervalMin, Math.Round(Math.Clamp(value, 0.0, 300.0)), "RandomIntervalMin"))
			{
				FeatureLabelsChanged();
			}
		}
	}

	public double RandomIntervalMax
	{
		get
		{
			return _randomIntervalMax;
		}
		set
		{
			if (double.IsFinite(value) && Set(ref _randomIntervalMax, Math.Round(Math.Clamp(value, 0.0, 300.0)), "RandomIntervalMax"))
			{
				FeatureLabelsChanged();
			}
		}
	}

	public double RandomDurationMin
	{
		get
		{
			return _randomDurationMin;
		}
		set
		{
			if (double.IsFinite(value) && Set(ref _randomDurationMin, Math.Round(Math.Clamp(value, 0.0, 60.0)), "RandomDurationMin"))
			{
				FeatureLabelsChanged();
			}
		}
	}

	public double RandomDurationMax
	{
		get
		{
			return _randomDurationMax;
		}
		set
		{
			if (double.IsFinite(value) && Set(ref _randomDurationMax, Math.Round(Math.Clamp(value, 0.0, 60.0)), "RandomDurationMax"))
			{
				FeatureLabelsChanged();
			}
		}
	}

	public bool IncrementEnabled
	{
		get
		{
			return _incrementEnabled;
		}
		set
		{
			if (Set(ref _incrementEnabled, value, "IncrementEnabled"))
			{
				FeatureLabelsChanged();
			}
		}
	}

	public double IncrementLimit
	{
		get
		{
			return _incrementLimit;
		}
		set
		{
			if (double.IsFinite(value) && Set(ref _incrementLimit, Math.Round(Math.Clamp(value, 0.0, 50.0)), "IncrementLimit"))
			{
				FeatureLabelsChanged();
			}
		}
	}

	public double IncrementIntervalMin
	{
		get
		{
			return _incrementIntervalMin;
		}
		set
		{
			if (double.IsFinite(value) && Set(ref _incrementIntervalMin, Math.Round(Math.Clamp(value, 0.0, 600.0)), "IncrementIntervalMin"))
			{
				FeatureLabelsChanged();
			}
		}
	}

	public double IncrementIntervalMax
	{
		get
		{
			return _incrementIntervalMax;
		}
		set
		{
			if (double.IsFinite(value) && Set(ref _incrementIntervalMax, Math.Round(Math.Clamp(value, 0.0, 600.0)), "IncrementIntervalMax"))
			{
				FeatureLabelsChanged();
			}
		}
	}

	public double RestoreSeconds
	{
		get
		{
			return _restoreSeconds;
		}
		set
		{
			if (double.IsFinite(value) && Set(ref _restoreSeconds, Math.Round(Math.Clamp(value, 0.0, 600.0)), "RestoreSeconds"))
			{
				FeatureLabelsChanged();
			}
		}
	}

	public bool ConfigurationEditable
	{
		get
		{
			return _configurationEditable;
		}
		set
		{
			if (Set(ref _configurationEditable, value, "ConfigurationEditable"))
			{
				Changed("CanEdit");
			}
		}
	}

	public bool CanEdit
	{
		get
		{
			if (Enabled)
			{
				return ConfigurationEditable;
			}
			return false;
		}
	}

	public string DepthMixLabel => $"深度 {DepthWeight:0}% · 速度 {100.0 - DepthWeight:0}%";

	public string RandomAmountLabel => $"{RandomAmountMin:0}～{RandomAmountMax:0} 点";

	public string RandomIntervalLabel => TimeRange(RandomIntervalMin, RandomIntervalMax);

	public string RandomDurationLabel => TimeRange(RandomDurationMin, RandomDurationMax);

	public string IncrementIntervalLabel => TimeRange(IncrementIntervalMin, IncrementIntervalMax);

	public string RestoreLabel => TimeText(RestoreSeconds);

	public ObservableCollection<PanelButtonViewModel> PanelButtons { get; } = new ObservableCollection<PanelButtonViewModel>();

	public IReadOnlyList<Zone> PanelButtonChoices { get; private set; } = Array.Empty<Zone>();

	public int PanelRevision => _panelRevision;

	public IReadOnlyList<Zone> PlaybackModes { get; } = new Zone[2]
	{
		new Zone("fixed", "固定波形"),
		new Zone("playlist", "播放列表")
	};

	public IReadOnlyList<Zone> PlaybackOrders { get; } = new Zone[2]
	{
		new Zone("sequential", "顺序播放"),
		new Zone("random", "随机播放")
	};

	public ObservableCollection<PlaylistEntry> Playlist { get; } = new ObservableCollection<PlaylistEntry>();

	public int PlaylistRevision => _playlistRevision;

	public double PlaylistDuration
	{
		get
		{
			return _playlistDuration;
		}
		set
		{
			if (double.IsFinite(value) && Set(ref _playlistDuration, Math.Round(Math.Clamp(value, 10.0, 300.0)), "PlaylistDuration"))
			{
				PlaybackViewChanged();
			}
		}
	}

	public string PlaylistDurationLabel => FormatPlaybackTime(PlaylistDuration);

	public string PlaybackTimeLabel => FormatPlaybackTime(_playbackElapsed);

	public double PlaybackProgress => Math.Clamp(_playbackElapsed / PlaylistDuration, 0.0, 1.0);

	public string? CurrentWaveformId
	{
		get
		{
			if (!(PlaybackMode == "fixed"))
			{
				if (!Playlist.Any((PlaylistEntry p) => p.Id == _playingId))
				{
					return Playlist.FirstOrDefault()?.Id;
				}
				return _playingId;
			}
			return Waveform;
		}
	}

	public string PlaybackTitle => WaveformChoices.FirstOrDefault((Zone w) => w.Id == CurrentWaveformId)?.Name ?? "列表为空";

	public string PlaybackSubtitle
	{
		get
		{
			if (!(PlaybackMode == "fixed"))
			{
				return $"播放列表 · {Playlist.Count} 个波形";
			}
			return "固定波形";
		}
	}

	public bool HasPlaylist => Playlist.Count > 0;

	public string PlaybackMode
	{
		get
		{
			return _playbackMode;
		}
		set
		{
			bool flag = ((value == "fixed" || value == "playlist") ? true : false);
			if (!flag || _playbackMode == value)
			{
				return;
			}
			_playbackMode = value;
			if (value == "playlist" && !_playlistInitialized)
			{
				_playlistInitialized = true;
				foreach (Zone waveformChoice in WaveformChoices)
				{
					AddPlaylist(waveformChoice.Id);
				}
			}
			Changed("PlaybackMode");
			Changed("FixedPlaybackVisibility");
			Changed("PlaylistVisibility");
			PlaybackViewChanged();
		}
	}

	public string PlaybackOrder
	{
		get
		{
			return _playbackOrder;
		}
		set
		{
			bool flag = ((value == "sequential" || value == "random") ? true : false);
			if (flag && Set(ref _playbackOrder, value, "PlaybackOrder"))
			{
				Changed("RandomPlayback");
				Changed("PlaybackOrderLabel");
				Changed("PlaybackOrderSymbol");
			}
		}
	}

	public bool RandomPlayback
	{
		get
		{
			return PlaybackOrder == "random";
		}
		set
		{
			PlaybackOrder = (value ? "random" : "sequential");
		}
	}

	public string PlaybackOrderLabel
	{
		get
		{
			if (!RandomPlayback)
			{
				return "顺序循环";
			}
			return "随机播放";
		}
	}

	public Symbol PlaybackOrderSymbol
	{
		get
		{
			if (!RandomPlayback)
			{
				return Symbol.RepeatAll;
			}
			return Symbol.Shuffle;
		}
	}

	public string PlaybackActivity
	{
		get
		{
			if (!(CalculatedStrength > 0.0))
			{
				return "等待触发";
			}
			return "随触发输出";
		}
	}

	public string PlaybackStatus
	{
		get
		{
			return _playbackStatus;
		}
		set
		{
			Set(ref _playbackStatus, value, "PlaybackStatus");
		}
	}

	public Visibility FixedPlaybackVisibility
	{
		get
		{
			if (!(PlaybackMode == "fixed"))
			{
				return Visibility.Collapsed;
			}
			return Visibility.Visible;
		}
	}

	public Visibility PlaylistVisibility
	{
		get
		{
			if (!(PlaybackMode == "playlist"))
			{
				return Visibility.Collapsed;
			}
			return Visibility.Visible;
		}
	}

	public string CurrentTrigger { get; internal set; } = "未触发";

	public string Name { get; }

	public string Key { get; }

	public bool Enabled
	{
		get
		{
			return _enabled;
		}
		set
		{
			if (Set(ref _enabled, value, "Enabled"))
			{
				Changed("CanEdit");
			}
		}
	}

	public bool MapEnabled
	{
		get
		{
			return _mapEnabled;
		}
		set
		{
			Set(ref _mapEnabled, value, "MapEnabled");
		}
	}

	public bool PanelEnabled
	{
		get
		{
			return _panelEnabled;
		}
		set
		{
			Set(ref _panelEnabled, value, "PanelEnabled");
		}
	}

	public bool SocketEnabled
	{
		get
		{
			return _socketEnabled;
		}
		set
		{
			Set(ref _socketEnabled, value, "SocketEnabled");
		}
	}

	public bool PlugEnabled
	{
		get
		{
			return _plugEnabled;
		}
		set
		{
			Set(ref _plugEnabled, value, "PlugEnabled");
		}
	}

	public bool PcsEnabled
	{
		get
		{
			return _pcsEnabled;
		}
		set
		{
			Set(ref _pcsEnabled, value, "PcsEnabled");
		}
	}

	public bool LmsEnabled
	{
		get
		{
			return _lmsEnabled;
		}
		set
		{
			Set(ref _lmsEnabled, value, "LmsEnabled");
		}
	}

	public bool ExtraEnabled
	{
		get
		{
			return _extraEnabled;
		}
		set
		{
			Set(ref _extraEnabled, value, "ExtraEnabled");
		}
	}

	public bool ContactsEnabled
	{
		get
		{
			return _contactsEnabled;
		}
		set
		{
			Set(ref _contactsEnabled, value, "ContactsEnabled");
		}
	}

	public double ContactPercent
	{
		get
		{
			return _contactPercent;
		}
		set
		{
			if (double.IsFinite(value) && Set(ref _contactPercent, Math.Round(Math.Clamp(value, 0.0, 100.0)), "ContactPercent"))
			{
				Changed("ContactLimit");
				Changed("ContactPercentLabel");
			}
		}
	}

	public string ContactPercentLabel => $"{ContactPercent:0}% · 最大 {ContactLimit:0.##}";

	public double ContactLimit
	{
		get
		{
			return LimitValue * ContactPercent / 100.0;
		}
		set
		{
			if (!_updatingLimit && double.IsFinite(value))
			{
				value = Math.Clamp(value, 0.0, LimitValue);
				ContactPercent = ((LimitValue > 0.0) ? (value / LimitValue * 100.0) : ContactPercent);
			}
		}
	}

	public int ZoneProfileRevision => _zoneProfileRevision;

	public string SocketZone
	{
		get
		{
			return _socketZone;
		}
		set
		{
			if (!string.IsNullOrEmpty(value))
			{
				Set(ref _socketZone, value, "SocketZone");
				RememberZones();
			}
		}
	}

	public string PlugZone
	{
		get
		{
			return _plugZone;
		}
		set
		{
			if (!string.IsNullOrEmpty(value))
			{
				Set(ref _plugZone, value, "PlugZone");
				RememberZones();
			}
		}
	}

	public string Limit
	{
		get
		{
			return _limit;
		}
		set
		{
			if (_limit == value)
			{
				return;
			}
			Set(ref _limit, value, "Limit");
			if (!int.TryParse(value, out var result) || result < 0 || result > 200)
			{
				return;
			}
			_updatingLimit = true;
			try
			{
				_limitValue = result;
				Changed("LimitValue");
				Changed("ContactLimit");
				Changed("ContactPercentLabel");
			}
			finally
			{
				_updatingLimit = false;
			}
		}
	}

	public double LimitValue
	{
		get
		{
			return _limitValue;
		}
		set
		{
			if (double.IsFinite(value))
			{
				Limit = Math.Clamp((int)Math.Round(value), 0, 200).ToString();
			}
		}
	}

	public string Waveform
	{
		get
		{
			return _waveform;
		}
		set
		{
			if (!string.IsNullOrEmpty(value) && Set(ref _waveform, value, "Waveform"))
			{
				PlaybackViewChanged();
			}
		}
	}

	public string ExtraPaths
	{
		get
		{
			return _extraPaths;
		}
		set
		{
			Set(ref _extraPaths, value, "ExtraPaths");
		}
	}

	public double[] DepthCurve
	{
		get
		{
			return _depthCurve;
		}
		set
		{
			if (value == null || value.Length != 6 || value.Any((double v) => !double.IsFinite(v) || v < 0.0 || v > 100.0))
			{
				throw new ArgumentException("曲线需要 6 个 0~100 的数值。");
			}
			if (!_depthCurve.SequenceEqual(value))
			{
				_depthCurve = value.ToArray();
				Changed("DepthCurve");
			}
		}
	}

	public double RiseTime
	{
		get
		{
			return _riseTime;
		}
		set
		{
			if (double.IsFinite(value) && Set(ref _riseTime, value, "RiseTime"))
			{
				Changed("RiseTimeLabel");
			}
		}
	}

	public double FallTime
	{
		get
		{
			return _fallTime;
		}
		set
		{
			if (double.IsFinite(value) && Set(ref _fallTime, value, "FallTime"))
			{
				Changed("FallTimeLabel");
			}
		}
	}

	public double BoostPercent
	{
		get
		{
			return _boostPercent;
		}
		set
		{
			if (double.IsFinite(value) && Set(ref _boostPercent, value, "BoostPercent"))
			{
				Changed("ResponseBoostLabel");
			}
		}
	}

	public double FrequencyStart
	{
		get
		{
			return _frequencyStart;
		}
		set
		{
			if (double.IsFinite(value) && Set(ref _frequencyStart, value, "FrequencyStart"))
			{
				Changed("ResponseFrequencyLabel");
			}
		}
	}

	public double FrequencyFull
	{
		get
		{
			return _frequencyFull;
		}
		set
		{
			if (double.IsFinite(value) && Set(ref _frequencyFull, value, "FrequencyFull"))
			{
				Changed("ResponseFrequencyLabel");
			}
		}
	}

	public double StrokeStart
	{
		get
		{
			return _strokeStart;
		}
		set
		{
			if (double.IsFinite(value) && Set(ref _strokeStart, value, "StrokeStart"))
			{
				Changed("ResponseStrokeLabel");
			}
		}
	}

	public double StrokeFull
	{
		get
		{
			return _strokeFull;
		}
		set
		{
			if (double.IsFinite(value) && Set(ref _strokeFull, value, "StrokeFull"))
			{
				Changed("ResponseStrokeLabel");
			}
		}
	}

	public string RiseTimeLabel => $"{RiseTime:0.##} 秒";

	public string FallTimeLabel => $"{FallTime:0.##} 秒";

	public string ResponseBoostLabel => $"{BoostPercent:0.##}%";

	public string ResponseFrequencyLabel => $"{FrequencyStart:0.##} – {FrequencyFull:0.##} Hz";

	public string ResponseStrokeLabel => $"{StrokeStart:0.##}% – {StrokeFull:0.##}%";

	public double OutputStrength
	{
		get
		{
			return _outputStrength;
		}
		set
		{
			Set(ref _outputStrength, value, "OutputStrength");
			Changed("StrengthTooltip");
		}
	}

	public double TargetStrength
	{
		get
		{
			return _targetStrength;
		}
		set
		{
			Set(ref _targetStrength, value, "TargetStrength");
			Changed("StrengthTooltip");
		}
	}

	public string MotionSummary
	{
		get
		{
			return _motionSummary;
		}
		set
		{
			Set(ref _motionSummary, value, "MotionSummary");
		}
	}

	public ObservableCollection<Zone> SocketZones { get; } = new ObservableCollection<Zone>();

	public ObservableCollection<Zone> PlugZones { get; } = new ObservableCollection<Zone>();

	public IReadOnlyList<string> Waveforms { get; private set; } = Array.Empty<string>();

	public IReadOnlyList<Zone> WaveformChoices { get; private set; } = Array.Empty<Zone>();

	public bool IsUpdatingZones { get; private set; }

	public string Debug
	{
		get
		{
			return _debug;
		}
		set
		{
			Set(ref _debug, value, "Debug");
		}
	}

	public string ParameterHint
	{
		get
		{
			return _parameterHint;
		}
		set
		{
			Set(ref _parameterHint, value, "ParameterHint");
		}
	}

	public double CalculatedStrength
	{
		get
		{
			return _calculatedStrength;
		}
		set
		{
			Set(ref _calculatedStrength, value, "CalculatedStrength");
			Changed("StrengthTooltip");
			Changed("CalculatedFraction");
			Changed("PlaybackActivity");
		}
	}

	public double CalculatedFraction => Math.Clamp(CalculatedStrength / 200.0, 0.0, 1.0);

	public string StrengthTooltip => $"计算 {CalculatedStrength:0}";

	public string TriggerLabel
	{
		get
		{
			return _triggerLabel;
		}
		set
		{
			Set(ref _triggerLabel, value, "TriggerLabel");
		}
	}

	public static string TimeText(double seconds)
	{
		if (!(seconds < 60.0))
		{
			if (seconds % 60.0 == 0.0)
			{
				return $"{seconds / 60.0:0} 分钟";
			}
			return $"{Math.Floor(seconds / 60.0):0} 分 {seconds % 60.0:0} 秒";
		}
		return $"{seconds:0} 秒";
	}

	private static string TimeRange(double lower, double upper)
	{
		return TimeText(lower) + "～" + TimeText(upper);
	}

	private void FeatureLabelsChanged()
	{
		string[] array = new string[6] { "DepthMixLabel", "RandomAmountLabel", "RandomIntervalLabel", "RandomDurationLabel", "IncrementIntervalLabel", "RestoreLabel" };
		foreach (string property in array)
		{
			Changed(property);
		}
	}

	private static double Number(JsonNode? node, double fallback)
	{
		if (node != null)
		{
			return JsonSerializer.Deserialize<double>(node.ToJsonString());
		}
		return fallback;
	}

	private void LoadFeatures(JsonObject basic)
	{
		SelfEnabled = basic["self_enabled"]?.GetValue<bool>() ?? true;
		DepthWeight = Number(basic["depth_weight"], 100.0);
		JsonNode jsonNode = basic["modulation"]?["random"];
		JsonNode jsonNode2 = basic["modulation"]?["increment"];
		RandomEnabled = jsonNode?["enabled"]?.GetValue<bool>() == true;
		IncrementEnabled = jsonNode2?["enabled"]?.GetValue<bool>() == true;
		RandomAmountMin = Number(jsonNode?["amount"]?[0], 5.0);
		RandomAmountMax = Number(jsonNode?["amount"]?[1], 10.0);
		RandomIntervalMin = Number(jsonNode?["interval"]?[0], 30.0);
		RandomIntervalMax = Number(jsonNode?["interval"]?[1], 60.0);
		RandomDurationMin = Number(jsonNode?["duration"]?[0], 30.0);
		RandomDurationMax = Number(jsonNode?["duration"]?[1], 60.0);
		IncrementIntervalMin = Number(jsonNode2?["interval"]?[0], 30.0);
		IncrementIntervalMax = Number(jsonNode2?["interval"]?[1], 60.0);
		IncrementLimit = Number(jsonNode2?["limit"], 20.0);
		RestoreSeconds = Number(jsonNode2?["restore"], 60.0);
	}

	private void ExportFeatures(JsonObject basic)
	{
		if (RandomAmountMin > RandomAmountMax || RandomIntervalMin < 1.0 || RandomIntervalMin > RandomIntervalMax || RandomDurationMin < 1.0 || RandomDurationMin > RandomDurationMax || IncrementIntervalMin < 1.0 || IncrementIntervalMin > IncrementIntervalMax || RestoreSeconds < 1.0)
		{
			throw new ArgumentException("强度调节区间无效。");
		}
		basic["self_enabled"] = SelfEnabled;
		basic["depth_weight"] = DepthWeight;
		JsonObject jsonObject = new JsonObject();
		JsonObject jsonObject2 = new JsonObject { ["enabled"] = RandomEnabled };
		InlineArray2<JsonNode> buffer = default;
		buffer[0] = (int)RandomAmountMin;
		buffer[1] = (int)RandomAmountMax;
		jsonObject2["amount"] = new JsonArray(buffer);
		InlineArray2<JsonNode> buffer2 = default;
		buffer2[0] = (int)RandomIntervalMin;
		buffer2[1] = (int)RandomIntervalMax;
		jsonObject2["interval"] = new JsonArray(buffer2);
		InlineArray2<JsonNode> buffer3 = default;
		buffer3[0] = (int)RandomDurationMin;
		buffer3[1] = (int)RandomDurationMax;
		jsonObject2["duration"] = new JsonArray(buffer3);
		jsonObject["random"] = jsonObject2;
		JsonObject jsonObject3 = new JsonObject
		{
			["enabled"] = IncrementEnabled,
			["limit"] = (int)IncrementLimit
		};
		InlineArray2<JsonNode> buffer4 = default;
		buffer4[0] = (int)IncrementIntervalMin;
		buffer4[1] = (int)IncrementIntervalMax;
		jsonObject3["interval"] = new JsonArray(buffer4);
		jsonObject3["restore"] = (int)RestoreSeconds;
		jsonObject["increment"] = jsonObject3;
		basic["modulation"] = jsonObject;
	}

	public void CopySettingsFrom(ChannelViewModel source)
	{
		JsonObject[] array = new JsonObject[3] { _basic, _runtime, _zoneProfiles };
		for (int i = 0; i < array.Length; i++)
		{
			array[i].Clear();
		}
		foreach (KeyValuePair<string, JsonNode> item in source._basic)
		{
			_basic[item.Key] = item.Value?.DeepClone();
		}
		foreach (KeyValuePair<string, JsonNode> item2 in source._runtime)
		{
			_runtime[item2.Key] = item2.Value?.DeepClone();
		}
		foreach (KeyValuePair<string, JsonNode> zoneProfile in source._zoneProfiles)
		{
			_zoneProfiles[zoneProfile.Key] = zoneProfile.Value?.DeepClone();
		}
		_changingAvatar = true;
		try
		{
			Enabled = source.Enabled;
			MapEnabled = source.MapEnabled;
			PanelEnabled = source.PanelEnabled;
			for (int j = 0; j < PanelButtons.Count; j++)
			{
				PanelButtons[j].Choice = source.PanelButtons[j].Choice;
			}
			SocketEnabled = source.SocketEnabled;
			PlugEnabled = source.PlugEnabled;
			PcsEnabled = source.PcsEnabled;
			LmsEnabled = source.LmsEnabled;
			ExtraEnabled = source.ExtraEnabled;
			ContactsEnabled = source.ContactsEnabled;
			SocketZone = source.SocketZone;
			PlugZone = source.PlugZone;
			Limit = source.Limit;
			Waveform = source.Waveform;
			ExtraPaths = source.ExtraPaths;
			RiseTime = source.RiseTime;
			FallTime = source.FallTime;
			BoostPercent = source.BoostPercent;
			FrequencyStart = source.FrequencyStart;
			FrequencyFull = source.FrequencyFull;
			StrokeStart = source.StrokeStart;
			StrokeFull = source.StrokeFull;
			SelfEnabled = source.SelfEnabled;
			DepthWeight = source.DepthWeight;
			RandomEnabled = source.RandomEnabled;
			RandomAmountMin = source.RandomAmountMin;
			RandomAmountMax = source.RandomAmountMax;
			RandomIntervalMin = source.RandomIntervalMin;
			RandomIntervalMax = source.RandomIntervalMax;
			RandomDurationMin = source.RandomDurationMin;
			RandomDurationMax = source.RandomDurationMax;
			IncrementEnabled = source.IncrementEnabled;
			IncrementLimit = source.IncrementLimit;
			IncrementIntervalMin = source.IncrementIntervalMin;
			IncrementIntervalMax = source.IncrementIntervalMax;
			RestoreSeconds = source.RestoreSeconds;
			DepthCurve = (double[])source.DepthCurve.Clone();
			ContactPercent = source.ContactPercent;
			CopyPlaybackFrom(source);
		}
		finally
		{
			_changingAvatar = false;
		}
	}

	public static bool IsConfigurationProperty(string? name)
	{
		bool flag;
		switch (name)
		{
		case "PanelRevision":
		case "PlaylistRevision":
		case "PlaybackMode":
		case "PlaybackOrder":
		case "PlaylistDuration":
		case "ContactPercent":
			flag = true;
			break;
		default:
			flag = false;
			break;
		}
		if (!flag)
		{
			if (name != null)
			{
				return ConfigurationProperties.Contains(name);
			}
			return false;
		}
		return true;
	}

	private static string DefaultPanelChoice(int number, string kind)
	{
		switch (number)
		{
		case 2:
			return "action:reset";
		case 3:
			return "action:decrease";
		case 4:
			return "action:increase";
		case 5:
			return "action:fire";
		case 6:
			return "action:chatbox";
		case 7:
		case 8:
		case 9:
		case 10:
		case 11:
		case 12:
		case 13:
		case 14:
		case 15:
			if (kind == "coyote")
			{
				return "waveform:" + PanelPresetNames[number - 7];
			}
			break;
		}
		return "action:none";
	}

	private void LoadPanel(JsonObject basic, string kind)
	{
		for (int i = 1; i <= 15; i++)
		{
			JsonNode jsonNode = basic["panel_buttons"]?[i.ToString()];
			string text = jsonNode?["action"]?.GetValue<string>();
			string choice;
			if (text == null)
			{
				choice = DefaultPanelChoice(i, kind);
			}
			else
			{
				choice = ((text == "waveform") ? ("waveform:" + jsonNode?["waveform"]?.GetValue<string>()) : ("action:" + text));
			}
			PanelButtonViewModel panelButtonViewModel = new PanelButtonViewModel(i, choice);
			panelButtonViewModel.PropertyChanged += (object? _, PropertyChangedEventArgs _) =>
			{
				_panelRevision++;
				Changed("PanelRevision");
			};
			PanelButtons.Add(panelButtonViewModel);
		}
	}

	private void UpdatePanelChoices(IEnumerable<Zone> waves)
	{
		List<Zone> list = new List<Zone>
		{
			new Zone("action:none", "无"),
			new Zone("action:increase", "加大 5"),
			new Zone("action:decrease", "减小 5"),
			new Zone("action:reset", "归零"),
			new Zone("action:fire", "按住开火"),
			new Zone("action:chatbox", "长按切换 Chatbox"),
			new Zone("action:toggle", "长按切换面板启停")
		};
		list.AddRange(waves.Select((Zone w) => new Zone("waveform:" + w.Id, "波形 · " + w.Name)));
		foreach (PanelButtonViewModel button in PanelButtons)
		{
			if (list.All((Zone c) => c.Id != button.Choice))
			{
				button.Choice = "action:none";
			}
		}
		PanelButtonChoices = list;
		Changed("PanelButtonChoices");
	}

	private void ExportPanel(JsonObject basic)
	{
		JsonObject jsonObject = ((basic["panel_buttons"] is JsonObject jsonObject2) ? ((JsonObject)jsonObject2.DeepClone()) : new JsonObject());
		foreach (PanelButtonViewModel panelButton in PanelButtons)
		{
			bool flag = panelButton.Choice.StartsWith("waveform:", StringComparison.Ordinal);
			jsonObject[panelButton.Number.ToString()] = new JsonObject
			{
				["action"] = (flag ? "waveform" : panelButton.Choice.Substring(7)),
				["waveform"] = (flag ? panelButton.Choice.Substring(9) : "")
			};
		}
		basic["panel_buttons"] = jsonObject;
	}

	public static string FormatPlaybackTime(double seconds)
	{
		return $"{(int)seconds / 60:00}:{(int)seconds % 60:00}";
	}

	private void PlaybackViewChanged()
	{
		foreach (PlaylistEntry item in Playlist)
		{
			item.IsCurrent = item.Id == CurrentWaveformId;
		}
		string[] array = new string[7] { "CurrentWaveformId", "PlaybackTitle", "PlaybackSubtitle", "PlaylistDurationLabel", "PlaybackProgress", "PlaybackTimeLabel", "HasPlaylist" };
		foreach (string property in array)
		{
			Changed(property);
		}
	}

	public void UpdatePlayback(JsonNode? state)
	{
		string text = state?["id"]?.GetValue<string>();
		double valueOrDefault = (state?["elapsed"]?.GetValue<double>()).GetValueOrDefault();
		bool flag = _playingId != text;
		_playingId = text;
		if (flag)
		{
			PlaybackViewChanged();
		}
		if (_playbackElapsed != valueOrDefault)
		{
			_playbackElapsed = valueOrDefault;
			Changed("PlaybackTimeLabel");
			Changed("PlaybackProgress");
		}
	}

	private void PlaybackChanged()
	{
		if (!_copyingPlayback)
		{
			_playlistRevision++;
			Changed("PlaylistRevision");
		}
		PlaybackViewChanged();
	}

	private void AppendPlaylist(string id, string name)
	{
		Playlist.Add(new PlaylistEntry(id, name));
	}

	public void AddPlaylist(string id)
	{
		Zone zone = WaveformChoices.FirstOrDefault((Zone w) => w.Id == id);
		if (!(zone == null) && !Playlist.Any((PlaylistEntry p) => p.Id == id))
		{
			_playlistInitialized = true;
			AppendPlaylist(id, zone.Name);
			SortPlaylist();
			PlaybackChanged();
		}
	}

	public void RemovePlaylist(PlaylistEntry item)
	{
		_playlistInitialized = true;
		if (Playlist.Remove(item))
		{
			PlaybackChanged();
		}
	}

	private void SortPlaylist()
	{
		PlaylistEntry[] array = Playlist.OrderBy((PlaylistEntry p) => Array.FindIndex(Waveforms.ToArray(), (string id) => id == p.Id)).ToArray();
		for (int num = 0; num < array.Length; num++)
		{
			int num2 = Playlist.IndexOf(array[num]);
			if (num2 != num)
			{
				Playlist.Move(num2, num);
			}
		}
	}

	private void UpdatePlaylistChoices()
	{
		bool flag = false;
		PlaylistEntry[] array = Playlist.ToArray();
		foreach (PlaylistEntry item in array)
		{
			Zone zone = WaveformChoices.FirstOrDefault((Zone w) => w.Id == item.Id);
			if (zone == null)
			{
				Playlist.Remove(item);
				flag = true;
			}
			else
			{
				item.Name = zone.Name;
			}
		}
		string text = string.Join("\n", Playlist.Select((PlaylistEntry p) => p.Id));
		SortPlaylist();
		if (flag || text != string.Join("\n", Playlist.Select((PlaylistEntry p) => p.Id)))
		{
			PlaybackChanged();
		}
		PlaybackViewChanged();
	}

	private void LoadPlayback(JsonObject basic)
	{
		JsonNode jsonNode = basic["waveform_playback"];
		_playbackMode = jsonNode?["mode"]?.GetValue<string>() ?? "fixed";
		_playbackOrder = jsonNode?["order"]?.GetValue<string>() ?? "sequential";
		if (jsonNode?["items"] is JsonArray jsonArray)
		{
			foreach (JsonNode item in jsonArray)
			{
				string id = item["id"].GetValue<string>();
				Zone zone = WaveformChoices.FirstOrDefault((Zone w) => w.Id == id);
				if (zone != null)
				{
					AppendPlaylist(id, zone.Name);
				}
			}
		}
		JsonNode node = jsonNode?["duration_seconds"] ?? ((!(jsonNode?["items"] is JsonArray { Count: >0 } jsonArray2)) ? null : jsonArray2[0]?["seconds"]);
		PlaylistDuration = Number(node, 30.0);
		_playlistInitialized = jsonNode?["initialized"]?.GetValue<bool>() ?? (Playlist.Count > 0 || _playbackMode == "playlist");
		SortPlaylist();
		PlaybackViewChanged();
	}

	private void ExportPlayback(JsonObject basic)
	{
		basic["waveform_playback"] = new JsonObject
		{
			["mode"] = PlaybackMode,
			["order"] = PlaybackOrder,
			["initialized"] = _playlistInitialized,
			["duration_seconds"] = (int)PlaylistDuration,
			["items"] = new JsonArray(((IEnumerable<PlaylistEntry>)Playlist).Select((Func<PlaylistEntry, JsonNode>)((PlaylistEntry p) => new JsonObject { ["id"] = p.Id })).ToArray())
		};
	}

	private void CopyPlaybackFrom(ChannelViewModel source)
	{
		_copyingPlayback = true;
		try
		{
			_playlistInitialized = true;
			PlaybackMode = source.PlaybackMode;
			PlaybackOrder = source.PlaybackOrder;
			PlaylistDuration = source.PlaylistDuration;
			Playlist.Clear();
			foreach (PlaylistEntry item in source.Playlist)
			{
				AppendPlaylist(item.Id, item.Name);
			}
			_playlistInitialized = source._playlistInitialized;
		}
		finally
		{
			_copyingPlayback = false;
		}
		PlaybackChanged();
	}

	private void RememberZones()
	{
		if (!_changingAvatar && !IsUpdatingZones && !string.IsNullOrEmpty(_avatarName))
		{
			_zoneProfiles[_avatarName] = new JsonObject
			{
				["socket_zone"] = SocketZone,
				["plug_zone"] = PlugZone
			};
			_zoneProfileRevision++;
			Changed("ZoneProfileRevision");
		}
	}

	public void UseAvatar(string name)
	{
		if (name == _avatarName)
		{
			return;
		}
		_avatarName = name;
		_changingAvatar = true;
		try
		{
			JsonNode jsonNode = (string.IsNullOrEmpty(name) ? null : _zoneProfiles[name]);
			SocketZone = jsonNode?["socket_zone"]?.GetValue<string>() ?? "*";
			PlugZone = jsonNode?["plug_zone"]?.GetValue<string>() ?? "*";
		}
		finally
		{
			_changingAvatar = false;
		}
	}

	public ChannelViewModel(string name, string kind, JsonObject basic, JsonObject runtime, JsonArray waveforms)
	{
		Name = name + " 通道";
		Key = "channel_" + name.ToLowerInvariant();
		_zoneProfiles = ((basic["zone_profiles"] is JsonObject jsonObject) ? ((JsonObject)jsonObject.DeepClone()) : new JsonObject());
		_basic = (JsonObject)basic.DeepClone();
		_runtime = (JsonObject)runtime.DeepClone();
		Enabled = basic["enabled"]?.GetValue<bool>() ?? true;
		MapEnabled = basic["map_enabled"]?.GetValue<bool>() ?? basic["extra_parameters"]["enabled"].GetValue<bool>();
		PanelEnabled = basic["panel_enabled"]?.GetValue<bool>() ?? false;
		SocketEnabled = basic["socket_enabled"]?.GetValue<bool>() ?? true;
		PlugEnabled = basic["plug_enabled"]?.GetValue<bool>() ?? true;
		PcsEnabled = basic["pcs_enabled"]?.GetValue<bool>() ?? false;
		LmsEnabled = basic["lms_enabled"]?.GetValue<bool>() ?? false;
		ExtraEnabled = basic["extra_parameters"]["enabled"].GetValue<bool>();
		SocketZone = "*";
		PlugZone = "*";
		Limit = basic["strength_limit"].ToString();
		Waveform = runtime["depth"]["waveform"].GetValue<string>();
		ContactsEnabled = basic["extra_parameters"]?["contacts"]?["enabled"]?.GetValue<bool>() == true;
		double? num = basic["extra_parameters"]?["contacts"]?["strength_limit"]?.GetValue<double>();
		ContactPercent = basic["extra_parameters"]?["contacts"]?["strength_percent"]?.GetValue<double>() ?? ((num.HasValue && LimitValue > 0.0) ? (num.Value / LimitValue * 100.0) : 50.0);
		if (basic["response"] is JsonObject jsonObject2)
		{
			RiseTime = jsonObject2["rise_time"]?.GetValue<double>() ?? 0.3;
			FallTime = jsonObject2["fall_time"]?.GetValue<double>() ?? 0.3;
			BoostPercent = jsonObject2["boost_percent"]?.GetValue<double>() ?? 10.0;
			FrequencyStart = jsonObject2["frequency_start"]?.GetValue<double>() ?? 1.0;
			FrequencyFull = jsonObject2["frequency_full"]?.GetValue<double>() ?? 2.0;
			StrokeStart = (jsonObject2["stroke_start"]?.GetValue<double>() ?? 0.1) * 100.0;
			StrokeFull = (jsonObject2["stroke_full"]?.GetValue<double>() ?? 0.4) * 100.0;
		}
		if (basic["depth_curve"] is JsonArray source)
		{
			DepthCurve = source.Select((JsonNode p) => p.GetValue<double>()).ToArray();
		}
		ExtraPaths = string.Join(Environment.NewLine, from p in basic["extra_parameters"]["paths"].AsArray()
			select p.GetValue<string>());
		LoadFeatures(basic);
		Waveforms = waveforms.Select((JsonNode p) => p.GetValue<string>()).ToArray();
		WaveformChoices = Waveforms.Select((string text) => new Zone(text, text)).ToArray();
		LoadPanel(basic, kind);
		UpdatePanelChoices(WaveformChoices);
		LoadPlayback(basic);
		UpdateZones(null, null);
	}

	public void UpdateWaveforms(JsonObject catalog)
	{
		Dictionary<string, string> names = catalog["items"].AsArray().ToDictionary((JsonNode p) => p["id"].GetValue<string>(), (JsonNode p) => p["name"].GetValue<string>());
		Waveforms = (from p in catalog["enabled"].AsArray()
			select p.GetValue<string>()).ToArray();
		WaveformChoices = Waveforms.Select((string id) => new Zone(id, names[id])).ToArray();
		if (!Waveforms.Contains(Waveform))
		{
			Waveform = Waveforms[0];
		}
		UpdatePanelChoices(WaveformChoices);
		UpdatePlaylistChoices();
		Changed("Waveforms");
		Changed("WaveformChoices");
		Changed("Waveform");
	}

	public void UpdateZones(JsonArray? sockets, JsonArray? plugs)
	{
		IsUpdatingZones = true;
		try
		{
			string socketZone = SocketZone;
			string plugZone = PlugZone;
			Populate(SocketZones, socketZone, sockets);
			Populate(PlugZones, plugZone, plugs);
			SocketZone = socketZone;
			PlugZone = plugZone;
			Changed("SocketZone");
			Changed("PlugZone");
		}
		finally
		{
			IsUpdatingZones = false;
		}
		static void Populate(ObservableCollection<Zone> items, string selected, JsonArray? zones)
		{
			List<Zone> list = new List<Zone>
			{
				new Zone("*", "任何正在触发的部位")
			};
			if (zones != null)
			{
				foreach (JsonNode zone in zones)
				{
					string id = zone?["zone_id"]?.GetValue<string>();
					if (!string.IsNullOrEmpty(id) && list.All((Zone z) => z.Id != id))
					{
						list.Add(new Zone(id, zone?["label"]?.GetValue<string>() ?? id));
					}
				}
			}
			if (selected != "*" && list.All((Zone z) => z.Id != selected))
			{
				list.Add(new Zone(selected, selected + "（未检测到）"));
			}
			if (items.SequenceEqual(list))
			{
				return;
			}
			items.Clear();
			foreach (Zone item in list)
			{
				items.Add(item);
			}
		}
	}

	public (JsonObject basic, JsonObject runtime) Export()
	{
		if (!int.TryParse(Limit, out var result) || result < 0 || result > 200)
		{
			throw new ArgumentException(Name + "上限应为 0~200。");
		}
		JsonObject jsonObject = (JsonObject)_basic.DeepClone();
		JsonObject jsonObject2 = (JsonObject)_runtime.DeepClone();
		ExportFeatures(jsonObject);
		ExportPanel(jsonObject);
		ExportPlayback(jsonObject);
		jsonObject["enabled"] = Enabled;
		jsonObject["map_enabled"] = MapEnabled;
		jsonObject["panel_enabled"] = PanelEnabled;
		jsonObject["zone_profiles"] = _zoneProfiles.DeepClone();
		jsonObject["socket_enabled"] = SocketEnabled;
		jsonObject["plug_enabled"] = PlugEnabled;
		jsonObject["pcs_enabled"] = PcsEnabled;
		jsonObject["lms_enabled"] = LmsEnabled;
		jsonObject["socket_zone"] = SocketZone;
		jsonObject["plug_zone"] = PlugZone;
		jsonObject["strength_limit"] = result;
		jsonObject["depth_curve"] = new JsonArray(((IEnumerable<double>)DepthCurve).Select((Func<double, JsonNode>)((double v) => JsonValue.Create(v))).ToArray());
		if (RiseTime < 0.0 || RiseTime > 5.0 || FallTime < 0.0 || FallTime > 5.0 || BoostPercent < 0.0 || BoostPercent > 100.0 || FrequencyStart < 0.0 || FrequencyFull > 10.0 || FrequencyFull <= FrequencyStart || StrokeStart < 0.0 || StrokeFull > 100.0 || StrokeFull <= StrokeStart)
		{
			throw new ArgumentException("响应时间或联合调节阈值无效。");
		}
		jsonObject["response"] = new JsonObject
		{
			["rise_time"] = RiseTime,
			["fall_time"] = FallTime,
			["boost_percent"] = BoostPercent,
			["frequency_start"] = FrequencyStart,
			["frequency_full"] = FrequencyFull,
			["stroke_start"] = StrokeStart / 100.0,
			["stroke_full"] = StrokeFull / 100.0
		};
		jsonObject["extra_parameters"]["enabled"] = ExtraEnabled;
		jsonObject["extra_parameters"]["contacts"] = new JsonObject
		{
			["enabled"] = ContactsEnabled,
			["strength_percent"] = ContactPercent
		};
		jsonObject["extra_parameters"]["paths"] = new JsonArray(((IEnumerable<string>)ExtraPaths.Split(new char[2] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)).Select((Func<string, JsonNode>)((string p) => JsonValue.Create(p.Trim()))).ToArray());
		jsonObject2["depth"]["waveform"] = Waveform;
		return (basic: jsonObject, runtime: jsonObject2);
	}
}
