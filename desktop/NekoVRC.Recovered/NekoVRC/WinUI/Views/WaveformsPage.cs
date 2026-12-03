using System;
using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.Navigation;
using Microsoft.UI.Xaml.Shapes;
using WinRT;
using WinRT.Interop;
using WinRT.Neko_VRCVtableClasses;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;
using Windows.Storage.Pickers;

namespace NekoVRC.WinUI.Views;

[WinRTRuntimeClassName("Microsoft.UI.Xaml.IUIElementOverrides")]
[WinRTExposedType(typeof(NekoVRC_WinUI_Views_WaveformsPageWinRTTypeDetails))]
public sealed class WaveformsPage : Page, IComponentConnector
{
	internal readonly record struct PreviewBar(double X, double Width, double Height);

	private const string DragPrefix = "NekoVRC-waveform:";

	private MainViewModel? _model;

	private JsonObject _catalog = new JsonObject();

	private readonly ObservableCollection<WaveformItem> _library = new ObservableCollection<WaveformItem>();

	private readonly ObservableCollection<WaveformItem> _enabled = new ObservableCollection<WaveformItem>();

	private byte[] _preview = Array.Empty<byte>();

	private byte[] _previewFrequency = Array.Empty<byte>();

	private double[] _previewPhase = Array.Empty<double>();

	private readonly List<Rectangle> _histogramBars = new List<Rectangle>();

	private readonly Stopwatch _previewClock = new Stopwatch();

	private readonly DispatcherTimer _previewTimer = new DispatcherTimer
	{
		Interval = TimeSpan.FromMilliseconds(33L)
	};

	private int _previewVersion;

	private bool _updating;

	private bool _working;

	private bool _active;

	[GeneratedCode("Microsoft.UI.Xaml.Markup.Compiler", " 3.0.0.2608")]
	private Grid WaveformLists;

	[GeneratedCode("Microsoft.UI.Xaml.Markup.Compiler", " 3.0.0.2608")]
	private Border PreviewCard;

	[GeneratedCode("Microsoft.UI.Xaml.Markup.Compiler", " 3.0.0.2608")]
	private Grid PreviewArea;

	[GeneratedCode("Microsoft.UI.Xaml.Markup.Compiler", " 3.0.0.2608")]
	private Canvas PreviewCanvas;

	[GeneratedCode("Microsoft.UI.Xaml.Markup.Compiler", " 3.0.0.2608")]
	private TextBlock PreviewTitle;

	[GeneratedCode("Microsoft.UI.Xaml.Markup.Compiler", " 3.0.0.2608")]
	private ToggleButton PreviewPlayback;

	[GeneratedCode("Microsoft.UI.Xaml.Markup.Compiler", " 3.0.0.2608")]
	private FontIcon PreviewPlaybackIcon;

	[GeneratedCode("Microsoft.UI.Xaml.Markup.Compiler", " 3.0.0.2608")]
	private TextBlock LibraryHeading;

	[GeneratedCode("Microsoft.UI.Xaml.Markup.Compiler", " 3.0.0.2608")]
	private TextBlock EnabledHeading;

	[GeneratedCode("Microsoft.UI.Xaml.Markup.Compiler", " 3.0.0.2608")]
	private Border LibraryContainer;

	[GeneratedCode("Microsoft.UI.Xaml.Markup.Compiler", " 3.0.0.2608")]
	private Border EnabledContainer;

	[GeneratedCode("Microsoft.UI.Xaml.Markup.Compiler", " 3.0.0.2608")]
	private ListView EnabledList;

	[GeneratedCode("Microsoft.UI.Xaml.Markup.Compiler", " 3.0.0.2608")]
	private ListView LibraryList;

	[GeneratedCode("Microsoft.UI.Xaml.Markup.Compiler", " 3.0.0.2608")]
	private TextBlock FormatHint;

	[GeneratedCode("Microsoft.UI.Xaml.Markup.Compiler", " 3.0.0.2608")]
	private InfoBar Notice;

	[GeneratedCode("Microsoft.UI.Xaml.Markup.Compiler", " 3.0.0.2608")]
	private ComboBox KindBox;

	[GeneratedCode("Microsoft.UI.Xaml.Markup.Compiler", " 3.0.0.2608")]
	private Button ImportFileButton;

	[GeneratedCode("Microsoft.UI.Xaml.Markup.Compiler", " 3.0.0.2608")]
	private Button ImportFolderButton;

	[GeneratedCode("Microsoft.UI.Xaml.Markup.Compiler", " 3.0.0.2608")]
	private bool _contentLoaded;

	internal bool IsPreviewAnimating => _previewTimer.IsEnabled;

	internal int PreviewFrameCount { get; private set; }

	public Task LoadTask { get; private set; } = Task.CompletedTask;

	private string Kind => (KindBox.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "coyote";

	public WaveformsPage()
	{
		InitializeComponent();
		LibraryList.ItemsSource = _library;
		EnabledList.ItemsSource = _enabled;
		_previewTimer.Tick += PreviewTick;
		Loaded += (object _, RoutedEventArgs _) =>
		{
			if (_active && _preview.Length != 0)
			{
				SetPreviewPlayback(PreviewPlayback.IsChecked == true);
			}
		};
		Unloaded += (object _, RoutedEventArgs _) =>
		{
			StopPreviewTimer();
		};
	}

	protected override void OnNavigatedTo(NavigationEventArgs e)
	{
		base.OnNavigatedTo(e);
		_model = (MainViewModel)e.Parameter;
		_active = true;
		KindBox.SelectedIndex = 0;
		LoadTask = Perform(async () =>
		{
			ApplyCatalog((await _model.WaveformOperationAsync("waveforms"))["catalog"].AsObject());
		});
	}

	protected override void OnNavigatedFrom(NavigationEventArgs e)
	{
		_active = false;
		_previewVersion++;
		StopPreviewTimer();
		base.OnNavigatedFrom(e);
	}

	private async Task Perform(Func<Task> action)
	{
		if (_working)
		{
			return;
		}
		_working = true;
		ComboBox kindBox = KindBox;
		Button importFileButton = ImportFileButton;
		bool flag = (ImportFolderButton.IsEnabled = false);
		bool isEnabled = (importFileButton.IsEnabled = flag);
		kindBox.IsEnabled = isEnabled;
		ListView libraryList = LibraryList;
		ListView enabledList = EnabledList;
		flag = (EnabledList.CanReorderItems = false);
		isEnabled = (enabledList.CanDragItems = flag);
		libraryList.CanDragItems = isEnabled;
		try
		{
			await action();
		}
		catch (Exception ex)
		{
			Notice.Severity = InfoBarSeverity.Error;
			Notice.Message = ex.Message;
			Notice.IsOpen = true;
		}
		finally
		{
			_working = false;
			ComboBox kindBox2 = KindBox;
			Button importFileButton2 = ImportFileButton;
			flag = (ImportFolderButton.IsEnabled = true);
			isEnabled = (importFileButton2.IsEnabled = flag);
			kindBox2.IsEnabled = isEnabled;
			ListView libraryList2 = LibraryList;
			ListView enabledList2 = EnabledList;
			flag = (EnabledList.CanReorderItems = true);
			isEnabled = (enabledList2.CanDragItems = flag);
			libraryList2.CanDragItems = isEnabled;
		}
	}

	private void ApplyCatalog(JsonObject catalog)
	{
		_catalog = (JsonObject)catalog.DeepClone();
		Populate();
	}

	private void Populate()
	{
		if (!(_catalog[Kind] is JsonObject jsonObject))
		{
			return;
		}
		_updating = true;
		_previewVersion++;
		Dictionary<string, WaveformItem> dictionary = (from n in jsonObject["items"].AsArray()
			select new WaveformItem(n["id"].GetValue<string>(), n["name"].GetValue<string>(), n["builtin"].GetValue<bool>(), n["duration"].GetValue<double>())).ToDictionary((WaveformItem p) => p.Id);
		string[] enabled = (from n in jsonObject["enabled"].AsArray()
			select n.GetValue<string>()).ToArray();
		_library.Clear();
		_enabled.Clear();
		foreach (WaveformItem item in dictionary.Values.Where((WaveformItem p) => !enabled.Contains(p.Id)))
		{
			_library.Add(item);
		}
		string[] array = enabled;
		foreach (string key in array)
		{
			_enabled.Add(dictionary[key]);
		}
		_updating = false;
		FormatHint.Text = ((Kind == "coyote") ? "支持郊狼 .pulse、ZIP 或文件夹，拖到右侧加入选择框，拖回左侧移出，Ctrl / Shift 多选，拖动排序" : "负鼠库独立保存。仅导入标记为 opossum 的帧文件；郊狼 .pulse 不通用。");
		ClearPreview();
	}

	private void KindChanged(object sender, SelectionChangedEventArgs e)
	{
		if (_model != null && !_working)
		{
			Populate();
		}
	}

	private static void InitializePicker(object picker)
	{
		InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(App.CurrentWindow));
	}

	private async void ImportFiles(object sender, RoutedEventArgs e)
	{
		await Perform(async () =>
		{
			FileOpenPicker fileOpenPicker = new FileOpenPicker
			{
				FileTypeFilter = { ".pulse", ".zip" }
			};
			InitializePicker(fileOpenPicker);
			IReadOnlyList<StorageFile> readOnlyList = await fileOpenPicker.PickMultipleFilesAsync();
			if (readOnlyList.Count > 0)
			{
				await ImportPathsAsync(readOnlyList.Select((StorageFile f) => f.Path));
			}
		});
	}

	private async void ImportFolder(object sender, RoutedEventArgs e)
	{
		await Perform(async () =>
		{
			FolderPicker folderPicker = new FolderPicker
			{
				FileTypeFilter = { "*" }
			};
			InitializePicker(folderPicker);
			StorageFolder storageFolder = await folderPicker.PickSingleFolderAsync();
			if (storageFolder != null)
			{
				await ImportPathsAsync(new string[1] { storageFolder.Path });
			}
		});
	}

	public async Task ImportPathsAsync(IEnumerable<string> paths)
	{
		JsonObject jsonObject = await _model.WaveformOperationAsync("waveform_import", new JsonObject
		{
			["kind"] = Kind,
			["paths"] = new JsonArray(paths.Select((Func<string, JsonNode>)((string p) => JsonValue.Create(p))).ToArray())
		});
		ApplyCatalog(jsonObject["catalog"].AsObject());
		JsonNode jsonNode = jsonObject["report"];
		Notice.Message = $"已导入 {jsonNode["imported"]}，重复跳过 {jsonNode["duplicates"]}，无效 {jsonNode["failed"]}。拖到右侧后即可选用。";
		Notice.Severity = ((jsonNode["failed"].GetValue<int>() > 0) ? InfoBarSeverity.Warning : InfoBarSeverity.Informational);
		ToolTipService.SetToolTip(Notice, string.Join(Environment.NewLine, from n in jsonNode["errors"].AsArray()
			select n.ToString()));
		Notice.IsOpen = true;
	}

	private async void SelectionChanged(object sender, SelectionChangedEventArgs e)
	{
		if (_updating || _model == null || !_active || !(e.AddedItems.LastOrDefault() is WaveformItem waveformItem))
		{
			return;
		}
		int version = ++_previewVersion;
		ClearPreview();
		PreviewTitle.Text = waveformItem.Name;
		try
		{
			JsonObject jsonObject = await _model.WaveformOperationAsync("waveform_preview", new JsonObject
			{
				["kind"] = Kind,
				["id"] = waveformItem.Id
			});
			if (version == _previewVersion && _active)
			{
				_preview = Convert.FromHexString(jsonObject["sample_hex"].GetValue<string>());
				_previewFrequency = Convert.FromHexString(jsonObject["frequency_hex"]?.GetValue<string>() ?? "");
				if (_previewFrequency.Length != 0 && _previewFrequency.Length != _preview.Length)
				{
					throw new InvalidOperationException("预览频率样本长度无效。");
				}
				_previewPhase = BuildPhase(_previewFrequency);
				PreviewPlayback.IsEnabled = _preview.Length != 0;
				SetPreviewPlayback(play: true);
			}
		}
		catch (Exception ex)
		{
			if (_active && version == _previewVersion)
			{
				Notice.Message = ex.Message;
				Notice.IsOpen = true;
			}
		}
	}

	private void PreviewSizeChanged(object sender, SizeChangedEventArgs e)
	{
		DrawPreview();
	}

	private void ClearPreview()
	{
		StopPreviewTimer();
		_previewClock.Reset();
		_preview = Array.Empty<byte>();
		_histogramBars.Clear();
		PreviewCanvas.Children.Clear();
		_previewFrequency = Array.Empty<byte>();
		_previewPhase = Array.Empty<double>();
		PreviewPlayback.IsEnabled = false;
		PreviewPlayback.IsChecked = true;
		PreviewPlaybackIcon.Glyph = "\ue769";
		AutomationProperties.SetName(PreviewPlayback, "暂停预览");
		PreviewTitle.Text = "";
	}

	private void StopPreviewTimer()
	{
		_previewTimer.Stop();
		_previewClock.Stop();
	}

	private void TogglePreviewPlayback(object sender, RoutedEventArgs e)
	{
		SetPreviewPlayback(PreviewPlayback.IsChecked == true);
	}

	internal void SetPreviewPlayback(bool play)
	{
		PreviewPlayback.IsChecked = play;
		PreviewPlaybackIcon.Glyph = (play ? "\ue769" : "\ue768");
		AutomationProperties.SetName(PreviewPlayback, play ? "暂停预览" : "播放预览");
		if (play && _active && IsLoaded && _preview.Length != 0)
		{
			_previewClock.Start();
			_previewTimer.Start();
		}
		else
		{
			StopPreviewTimer();
		}
		DrawPreview();
	}

	private void PreviewTick(object? sender, object e)
	{
		if (!_active || !IsLoaded || _preview.Length == 0 || PreviewPlayback.IsChecked != true)
		{
			StopPreviewTimer();
			return;
		}
		MainWindow? currentWindow = App.CurrentWindow;
		if ((object)currentWindow == null || !currentWindow.AppWindow.IsVisible)
		{
			_previewClock.Stop();
			_previewTimer.Interval = TimeSpan.FromSeconds(1L);
		}
		else
		{
			_previewTimer.Interval = TimeSpan.FromMilliseconds(33L);
			_previewClock.Start();
			DrawPreview();
		}
	}

	private void DrawPreview()
	{
		double num = Math.Max(0.0, PreviewCanvas.ActualWidth - 2.0);
		double num2 = Math.Max(0.0, PreviewCanvas.ActualHeight - 4.0);
		if (_preview.Length == 0 || num <= 0.0 || num2 <= 0.0)
		{
			return;
		}
		double totalMilliseconds = _previewClock.Elapsed.TotalMilliseconds;
		List<PreviewBar> list = PreviewGeometry(_preview, _previewPhase, totalMilliseconds, num, num2);
		while (_histogramBars.Count < list.Count)
		{
			Rectangle item = new Rectangle
			{
				Style = (Style)Resources["HistogramBarStyle"],
				IsHitTestVisible = false
			};
			_histogramBars.Add(item);
			PreviewCanvas.Children.Add(item);
		}
		for (int i = 0; i < _histogramBars.Count; i++)
		{
			Rectangle rectangle = _histogramBars[i];
			rectangle.Visibility = ((i >= list.Count) ? Visibility.Collapsed : Visibility.Visible);
			if (i < list.Count)
			{
				PreviewBar previewBar = list[i];
				rectangle.Width = previewBar.Width;
				rectangle.Height = previewBar.Height;
				rectangle.Opacity = 0.8;
				Canvas.SetLeft(rectangle, 1.0 + previewBar.X);
				Canvas.SetTop(rectangle, 2.0 + num2 - rectangle.Height);
			}
		}
		PreviewFrameCount++;
	}

	internal static double[] BuildPhase(byte[] frequencies)
	{
		if (frequencies.Length == 0)
		{
			return Array.Empty<double>();
		}
		double[] array = new double[frequencies.Length + 1];
		for (int i = 0; i < frequencies.Length; i++)
		{
			array[i + 1] = array[i] + 0.025 * FrequencyHz(frequencies[i]);
		}
		return array;
	}

	internal static List<PreviewBar> PreviewGeometry(byte[] amplitudes, double[] phase, double elapsedMs, double width, double height)
	{
		List<PreviewBar> list = new List<PreviewBar>();
		if (amplitudes.Length == 0 || width <= 0.0 || height <= 0.0)
		{
			return list;
		}
		double num = elapsedMs - 2000.0;
		long num2 = (long)Math.Floor(num / 25.0);
		long num3 = (long)Math.Ceiling(elapsedMs / 25.0);
		for (long num4 = num2; num4 < num3; num4++)
		{
			int num5 = (int)((num4 % amplitudes.Length + amplitudes.Length) % amplitudes.Length);
			double num6 = Math.Max(num, num4 * 25);
			double num7 = Math.Min(elapsedMs, (num4 + 1) * 25);
			double height2 = height * (double)Math.Clamp((int)amplitudes[num5], 0, 100) / 100.0;
			if (phase.Length == 0)
			{
				double x = (num6 - num) / 2000.0 * width;
				list.Add(new PreviewBar(x, Math.Max(0.0, (num7 - num6) / 2000.0 * width - 1.0), height2));
				continue;
			}
			double num8 = phase[num5 + 1] - phase[num5];
			double num9 = Math.Floor((double)num4 / (double)amplitudes.Length) * phase[^1] + phase[num5];
			double num10 = num9 + (num6 - (double)(num4 * 25)) / 25.0 * num8;
			double num11 = num9 + (num7 - (double)(num4 * 25)) / 25.0 * num8;
			for (double num12 = Math.Ceiling(num10 - 1E-09); num12 < num11 - 1E-09; num12++)
			{
				double num13 = Math.Clamp(((double)(num4 * 25) + (num12 - num9) / num8 * 25.0 - num) / 2000.0 * width, 0.0, width);
				double val = Math.Min(3.0, 25.0 / num8 / 2000.0 * width * 0.3);
				list.Add(new PreviewBar(num13, Math.Min(val, width - num13), height2));
			}
		}
		return list;
	}

	internal static double FrequencyHz(byte encoded)
	{
		double value = ((encoded <= 100) ? encoded : ((encoded <= 200) ? (100 + (encoded - 100) * 5) : (600 + (encoded - 200) * 10)));
		return 1000.0 / Math.Clamp(value, 10.0, 1000.0);
	}

	private void WaveDragStarting(object sender, DragItemsStartingEventArgs e)
	{
		JsonNode[] items = e.Items.OfType<WaveformItem>().Select((Func<WaveformItem, JsonNode>)((WaveformItem p) => JsonValue.Create(p.Id))).ToArray();
		e.Data.SetText("NekoVRC-waveform:" + new JsonObject
		{
			["kind"] = Kind,
			["source"] = ((sender == EnabledList) ? "enabled" : "library"),
			["ids"] = new JsonArray(items)
		}.ToJsonString());
		e.Data.RequestedOperation = DataPackageOperation.Move;
	}

	private void DragOverList(object sender, DragEventArgs e)
	{
		if (!_working && e.DataView.Contains(StandardDataFormats.Text))
		{
			e.AcceptedOperation = DataPackageOperation.Move;
		}
	}

	private async void DropOnList(object sender, DragEventArgs e)
	{
		if (_working || !e.DataView.Contains(StandardDataFormats.Text))
		{
			return;
		}
		DragOperationDeferral deferral = e.GetDeferral();
		try
		{
			string text = await e.DataView.GetTextAsync();
			if (!text.StartsWith("NekoVRC-waveform:", StringComparison.Ordinal))
			{
				return;
			}
			JsonNode jsonNode = JsonNode.Parse(text.Substring("NekoVRC-waveform:".Length));
			if (jsonNode["kind"].GetValue<string>() != Kind)
			{
				e.AcceptedOperation = DataPackageOperation.None;
				e.Handled = true;
				return;
			}
			bool flag = sender == EnabledList;
			bool flag2 = jsonNode["source"].GetValue<string>() == "enabled";
			if (flag != flag2)
			{
				e.Handled = true;
				HashSet<string> ids = (from n in jsonNode["ids"].AsArray()
					select n.GetValue<string>()).ToHashSet();
				await MoveSelectionAsync(ids, flag);
			}
		}
		catch (Exception ex)
		{
			e.Handled = true;
			Notice.Message = ex.Message;
			Notice.IsOpen = true;
		}
		finally
		{
			deferral.Complete();
		}
	}

	private async void AddSelected(object sender, RoutedEventArgs e)
	{
		await MoveSelectionAsync((from p in LibraryList.SelectedItems.OfType<WaveformItem>()
			select p.Id).ToHashSet(), enable: true);
	}

	private async void RemoveSelected(object sender, RoutedEventArgs e)
	{
		await MoveSelectionAsync((from p in EnabledList.SelectedItems.OfType<WaveformItem>()
			select p.Id).ToHashSet(), enable: false);
	}

	internal Task MoveSelectionAsync(HashSet<string> ids, bool enable)
	{
		return Perform(async () =>
		{
			ObservableCollection<WaveformItem> observableCollection = (enable ? _library : _enabled);
			ObservableCollection<WaveformItem> observableCollection2 = (enable ? _enabled : _library);
			_updating = true;
			WaveformItem[] array = observableCollection.Where((WaveformItem p) => ids.Contains(p.Id)).ToArray();
			foreach (WaveformItem item in array)
			{
				observableCollection.Remove(item);
				observableCollection2.Add(item);
			}
			_updating = false;
			await PersistAsync();
		});
	}

	private async void ReorderCompleted(ListViewBase sender, DragItemsCompletedEventArgs args)
	{
		if (!_working && !_updating && _active && args.DropResult == DataPackageOperation.Move)
		{
			await Perform(PersistAsync);
		}
	}

	private async Task PersistAsync()
	{
		string[] array = _enabled.Select((WaveformItem p) => p.Id).ToArray();
		if ((from n in _catalog[Kind]["enabled"].AsArray()
			select n.GetValue<string>()).SequenceEqual(array))
		{
			return;
		}
		try
		{
			_catalog = (JsonObject)(await _model.WaveformOperationAsync("waveform_select", new JsonObject
			{
				["kind"] = Kind,
				["enabled"] = new JsonArray(((IEnumerable<string>)array).Select((Func<string, JsonNode>)((string p) => JsonValue.Create(p))).ToArray())
			}))["catalog"].DeepClone();
			Notice.IsOpen = false;
		}
		catch
		{
			Populate();
			throw;
		}
	}

	[GeneratedCode("Microsoft.UI.Xaml.Markup.Compiler", " 3.0.0.2608")]
	[DebuggerNonUserCode]
	public void InitializeComponent()
	{
		if (!_contentLoaded)
		{
			_contentLoaded = true;
			Uri resourceLocator = new Uri("ms-appx:///Views/WaveformsPage.xaml");
			RecoveredBuildDiagnostics.Load(this, resourceLocator, ComponentResourceLocation.Application);
		}
	}

	[GeneratedCode("Microsoft.UI.Xaml.Markup.Compiler", " 3.0.0.2608")]
	[DebuggerNonUserCode]
	public void Connect(int connectionId, object target)
	{
        RecoveredBuildDiagnostics.Record($"Connect {GetType().FullName} {connectionId} {target?.GetType().FullName}");
		switch (connectionId)
		{
		case 2:
			WaveformLists = target.As<Grid>();
			break;
		case 3:
			PreviewCard = target.As<Border>();
			break;
		case 4:
			PreviewArea = target.As<Grid>();
			PreviewArea.SizeChanged += PreviewSizeChanged;
			break;
		case 5:
			PreviewCanvas = target.As<Canvas>();
			PreviewCanvas.SizeChanged += PreviewSizeChanged;
			break;
		case 6:
			PreviewTitle = target.As<TextBlock>();
			break;
		case 7:
			PreviewPlayback = target.As<ToggleButton>();
			PreviewPlayback.Click += TogglePreviewPlayback;
			break;
		case 8:
			PreviewPlaybackIcon = target.As<FontIcon>();
			break;
		case 9:
			LibraryHeading = target.As<TextBlock>();
			break;
		case 10:
			EnabledHeading = target.As<TextBlock>();
			break;
		case 11:
			LibraryContainer = target.As<Border>();
			break;
		case 12:
			EnabledContainer = target.As<Border>();
			break;
		case 13:
			EnabledList = target.As<ListView>();
			EnabledList.DragItemsStarting += WaveDragStarting;
			EnabledList.DragItemsCompleted += ReorderCompleted;
			EnabledList.DragOver += DragOverList;
			EnabledList.Drop += DropOnList;
			EnabledList.SelectionChanged += SelectionChanged;
			break;
		case 15:
			target.As<Button>().Click += AddSelected;
			break;
		case 16:
			target.As<Button>().Click += RemoveSelected;
			break;
		case 17:
			LibraryList = target.As<ListView>();
			LibraryList.DragItemsStarting += WaveDragStarting;
			LibraryList.DragOver += DragOverList;
			LibraryList.Drop += DropOnList;
			LibraryList.SelectionChanged += SelectionChanged;
			break;
		case 19:
			FormatHint = target.As<TextBlock>();
			break;
		case 20:
			Notice = target.As<InfoBar>();
			break;
		case 21:
			KindBox = target.As<ComboBox>();
			KindBox.SelectionChanged += KindChanged;
			break;
		case 22:
			ImportFileButton = target.As<Button>();
			ImportFileButton.Click += ImportFiles;
			break;
		case 23:
			ImportFolderButton = target.As<Button>();
			ImportFolderButton.Click += ImportFolder;
			break;
		}
		_contentLoaded = true;
	}

	[GeneratedCode("Microsoft.UI.Xaml.Markup.Compiler", " 3.0.0.2608")]
	[DebuggerNonUserCode]
	public IComponentConnector GetBindingConnector(int connectionId, object target)
	{
		return null;
	}
}
