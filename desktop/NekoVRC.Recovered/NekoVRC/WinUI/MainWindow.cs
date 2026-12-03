#define TRACE
using System;
using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Windows.Input;
using CommunityToolkit.WinUI.Controls;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Navigation;
using Microsoft.UI.Xaml.Shapes;
using NekoVRC.Desktop;
using NekoVRC.WinUI.Controls;
using NekoVRC.WinUI.SteamVR;
using NekoVRC.WinUI.Views;
using WinRT;
using WinRT.Interop;
using WinRT.Neko_VRCVtableClasses;
using Windows.Foundation;
using Windows.Graphics;
using Windows.Graphics.Imaging;
using Windows.Storage;
using Windows.Storage.Streams;
using Windows.UI;

namespace NekoVRC.WinUI;

[WinRTRuntimeClassName("Microsoft.UI.Xaml.Markup.IComponentConnector")]
[WinRTExposedType(typeof(NekoVRC_WinUI_Views_AboutPage_AboutPage_obj1_BindingsWinRTTypeDetails))]
public sealed class MainWindow : Window, IComponentConnector
{
	private SteamVRPanelService? _steamVRPanel;

	private readonly object _panelActionsLock = new object();

	private readonly Dictionary<(PanelActionKind, string, int), PanelAction> _panelActions = new Dictionary<(PanelActionKind, string, int), PanelAction>();

	private bool _panelDrainQueued;

	private int _panelPauseEpoch;

	private string _panelRuntimeError = "";

	private readonly BackendClient _client = new BackendClient();

	private readonly SettingsHelpManager _help;

	private readonly NotifyIcon _tray = new NotifyIcon();

	private readonly DispatcherTimer _timer = new DispatcherTimer
	{
		Interval = TimeSpan.FromMilliseconds(150L)
	};

	private bool _loaded;

	private bool _polling;

	private bool _exiting;

	private bool _allowClose;

	private Task? _exitTask;

	private NavigationTransitionInfo? _lastPageTransition;

	private const int MinimumWidth = 880;

	private const int MinimumHeight = 640;

	private const int DefaultWidth = 940;

	private const int DefaultHeight = 640;

	[GeneratedCode("Microsoft.UI.Xaml.Markup.Compiler", " 3.0.0.2608")]
	private Grid Root;

	[GeneratedCode("Microsoft.UI.Xaml.Markup.Compiler", " 3.0.0.2608")]
	private TitleBar AppTitleBar;

	[GeneratedCode("Microsoft.UI.Xaml.Markup.Compiler", " 3.0.0.2608")]
	private NavigationView Navigation;

	[GeneratedCode("Microsoft.UI.Xaml.Markup.Compiler", " 3.0.0.2608")]
	private NavigationViewItem AboutNavigationItem;

	[GeneratedCode("Microsoft.UI.Xaml.Markup.Compiler", " 3.0.0.2608")]
	private Grid LayoutArea;

	[GeneratedCode("Microsoft.UI.Xaml.Markup.Compiler", " 3.0.0.2608")]
	private StackPanel HeaderPanel;

	[GeneratedCode("Microsoft.UI.Xaml.Markup.Compiler", " 3.0.0.2608")]
	private Frame ContentFrame;

	[GeneratedCode("Microsoft.UI.Xaml.Markup.Compiler", " 3.0.0.2608")]
	private Grid HeaderBar;

	[GeneratedCode("Microsoft.UI.Xaml.Markup.Compiler", " 3.0.0.2608")]
	private OnboardingGuide GuidePanel;

	[GeneratedCode("Microsoft.UI.Xaml.Markup.Compiler", " 3.0.0.2608")]
	private InfoBar ErrorBar;

	[GeneratedCode("Microsoft.UI.Xaml.Markup.Compiler", " 3.0.0.2608")]
	private Grid HeaderActions;

	[GeneratedCode("Microsoft.UI.Xaml.Markup.Compiler", " 3.0.0.2608")]
	private TextBlock ServiceStatus;

	[GeneratedCode("Microsoft.UI.Xaml.Markup.Compiler", " 3.0.0.2608")]
	private StackPanel GlobalActions;

	[GeneratedCode("Microsoft.UI.Xaml.Markup.Compiler", " 3.0.0.2608")]
	private ToggleButton PauseButton;

	[GeneratedCode("Microsoft.UI.Xaml.Markup.Compiler", " 3.0.0.2608")]
	private FontIcon ServicePlaybackIcon;

	[GeneratedCode("Microsoft.UI.Xaml.Markup.Compiler", " 3.0.0.2608")]
	private TextBlock PageTitle;

	[GeneratedCode("Microsoft.UI.Xaml.Markup.Compiler", " 3.0.0.2608")]
	private BreadcrumbBar HeaderBreadcrumb;

	[GeneratedCode("Microsoft.UI.Xaml.Markup.Compiler", " 3.0.0.2608")]
	private bool _contentLoaded;

	private bool Preview => App.Arguments.FirstOrDefault() == "--preview-ui";

	public MainViewModel ViewModel { get; }

	private void StartSteamVRPanel()
	{
		if (App.TestDirectory != null || Preview || _exiting)
		{
			return;
		}
		_steamVRPanel = new SteamVRPanelService();
		_steamVRPanel.ActionRequested += QueuePanelAction;
		_steamVRPanel.StatusChanged += (string message) =>
		{
			DispatcherQueue.TryEnqueue(() =>
			{
				if (!_exiting)
				{
					Trace.WriteLine(message);
					if (message.Contains("不可用", StringComparison.Ordinal))
					{
						_panelRuntimeError = message;
						ErrorBar.Message = message;
						ErrorBar.IsOpen = true;
					}
					else if (ErrorBar.Message == _panelRuntimeError && _panelRuntimeError.Length > 0)
					{
						_panelRuntimeError = "";
						ErrorBar.IsOpen = false;
					}
				}
			});
		};
		PublishPanelState();
	}

	private void PublishPanelState()
	{
		if (_steamVRPanel != null && !_exiting)
		{
			_steamVRPanel.Publish(ViewModel.CapturePanelState());
			_steamVRPanel.SetEnabled(ViewModel.AppliedSteamVR);
		}
	}

	private void QueuePanelAction(PanelAction action)
	{
		if (_exiting)
		{
			return;
		}
		if (action.Kind == PanelActionKind.Pause)
		{
			Interlocked.Increment(ref _panelPauseEpoch);
			_client.EmergencyStop();
			lock (_panelActionsLock)
			{
				_panelActions.Remove((PanelActionKind.Resume, "coyote", 0));
			}
			DispatcherQueue.TryEnqueue(() =>
			{
				if (!_exiting)
				{
					ViewModel.Status = "正在暂停…";
					PublishPanelState();
				}
			});
			return;
		}
		lock (_panelActionsLock)
		{
			Dictionary<(PanelActionKind, string, int), PanelAction> panelActions = _panelActions;
			PanelActionKind kind = action.Kind;
			PanelActionKind kind2 = action.Kind;
			bool flag = (uint)(kind2 - 1) <= 1u;
			string item = (flag ? "coyote" : action.Device);
			PanelActionKind kind3 = action.Kind;
			bool flag2 = (uint)(kind3 - 1) <= 2u;
			panelActions[(kind, item, (!flag2) ? action.Channel : 0)] = action;
			if (_panelDrainQueued)
			{
				return;
			}
			_panelDrainQueued = true;
		}
		if (DispatcherQueue.TryEnqueue(async () =>
		{
			await DrainPanelActionsAsync();
		}))
		{
			return;
		}
		lock (_panelActionsLock)
		{
			_panelActions.Clear();
			_panelDrainQueued = false;
		}
	}

	private async Task DrainPanelActionsAsync()
	{
		while (!_exiting)
		{
			PanelAction action;
			lock (_panelActionsLock)
			{
				if (_panelActions.Count == 0)
				{
					_panelDrainQueued = false;
					return;
				}
				KeyValuePair<(PanelActionKind, string, int), PanelAction> keyValuePair = _panelActions.First();
				action = keyValuePair.Value;
				_panelActions.Remove(keyValuePair.Key);
			}
			int pauseEpoch = Volatile.Read(in _panelPauseEpoch);
			try
			{
				if (!ViewModel.AppliedSteamVR)
				{
					continue;
				}
				await ViewModel.ApplyPanelActionAsync(action);
				ViewModel.SetPanelError("");
				goto IL_0178;
			}
			catch (Exception ex)
			{
				ViewModel.SetPanelError("未应用：" + ex.Message);
				goto IL_0178;
			}
			finally
			{
				if (action.Kind == PanelActionKind.Resume && pauseEpoch != Volatile.Read(in _panelPauseEpoch))
				{
					_client.EmergencyStop();
				}
				PublishPanelState();
			}
			IL_0178:
			action = null;
		}
		lock (_panelActionsLock)
		{
			_panelActions.Clear();
			_panelDrainQueued = false;
		}
	}

	public MainWindow()
	{
		RecoveredBuildDiagnostics.Record("MainWindow constructor entered");
		InitializeComponent();
		HeaderBreadcrumb.ItemsSource = new string[1] { "基本设置" };
		ViewModel = new MainViewModel(_client);
		Root.DataContext = ViewModel;
		_help = new SettingsHelpManager(Root);
		ContentFrame.Navigated += (object _, NavigationEventArgs e) =>
		{
			_help.Close();
			object content = e.Content;
			FrameworkElement page = content as FrameworkElement;
			if ((object)page != null)
			{
				page.Loaded += (object obj, RoutedEventArgs e2) =>
				{
					_help.Apply(page);
				};
			}
		};
		ViewModel.GuideNavigationRequested += OpenGuideTarget;
		ViewModel.PropertyChanged += (object? _, PropertyChangedEventArgs args) =>
		{
			if (args.PropertyName == "Theme")
			{
				ApplyTheme();
			}
			if (args.PropertyName == "AppliedSteamVR")
			{
				PublishPanelState();
			}
		};
		ApplyTheme();
		ViewModel.QrReady += ShowQr;
		ViewModel.WaveformsRequested += OpenWaveforms;
		ViewModel.OperationError += (string message) =>
		{
			ErrorBar.Message = message;
			ErrorBar.IsOpen = message.Length > 0;
		};
		Title = "Neko-VRC";
		ExtendsContentIntoTitleBar = true;
		SetTitleBar(AppTitleBar);
		AppWindow.Resize(new SizeInt32(940, 640));
		UpdateMinimumSize();
		string text = System.IO.Path.Combine(AppContext.BaseDirectory, "Assets", "neko-vrc.ico");
		if (File.Exists(text))
		{
			AppWindow.SetIcon(text);
		}
		_tray.Icon = Icon.ExtractAssociatedIcon(Environment.ProcessPath) ?? SystemIcons.Application;
		_tray.Text = "Neko-VRC";
		_tray.DoubleClick += (object? _, EventArgs _) =>
		{
			DispatcherQueue.TryEnqueue(Restore);
		};
		ContextMenuStrip contextMenuStrip = new ContextMenuStrip
		{
			Items = 
			{
				{
					"打开",
					(System.Drawing.Image?)null,
					(EventHandler?)((object? _, EventArgs _) =>
					{
						DispatcherQueue.TryEnqueue(Restore);
					})
				},
				{
					"暂停",
					(System.Drawing.Image?)null,
					(EventHandler?)((object? _, EventArgs _) =>
					{
						DispatcherQueue.TryEnqueue(() =>
						{
							ViewModel.StopCommand.Execute(null);
						});
					})
				},
				{
					"退出",
					(System.Drawing.Image?)null,
					(EventHandler?)((object? _, EventArgs _) =>
					{
						DispatcherQueue.TryEnqueue(async () =>
						{
							await FinishExitAsync();
						});
					})
				}
			}
		};
		_tray.ContextMenuStrip = contextMenuStrip;
		AppWindow.Closing += (AppWindow sender, AppWindowClosingEventArgs e) =>
		{
			if (!_allowClose)
			{
				e.Cancel = true;
				if (!_exiting)
				{
					if (ViewModel.Background && App.TestDirectory == null)
					{
						AppWindow.Hide();
						_tray.Visible = true;
					}
					else
					{
						FinishExitAsync();
					}
				}
			}
		};
		_timer.Tick += async (object? _, object _) =>
		{
			if (_polling || _exiting)
			{
				return;
			}
			_polling = true;
			try
			{
				if (Preview)
				{
					await _client.CallAsync("snapshot");
				}
				else
				{
					await ViewModel.PollAsync();
				}
			}
			catch (Exception exc)
			{
				_timer.Stop();
				ReportFailure(exc);
			}
			finally
			{
				_polling = false;
				PublishPanelState();
			}
		};
	}

	private void BreadcrumbLayoutUpdated(object? sender, object e)
	{
        try
        {
		foreach (BreadcrumbBarItem item in Descendants(HeaderBreadcrumb).OfType<BreadcrumbBarItem>())
		{
			if (item.Height != 40.0)
			{
				item.Height = 40.0;
			}
			foreach (FrameworkElement item2 in Descendants(item).OfType<FrameworkElement>())
			{
				if (item2 is Microsoft.UI.Xaml.Controls.Button button && item2.Name == "PART_ItemButton")
				{
					if (button.Padding != new Thickness(0.0))
					{
						button.Padding = new Thickness(0.0);
					}
					if (button.Height != 40.0)
					{
						button.Height = 40.0;
					}
				}
				if (item2 is ContentPresenter contentPresenter && item2.Name == "PART_LastItemContentPresenter")
				{
					if (contentPresenter.Padding != new Thickness(0.0))
					{
						contentPresenter.Padding = new Thickness(0.0);
					}
					if (contentPresenter.Height != 40.0)
					{
						contentPresenter.Height = 40.0;
					}
				}
			}
		}
	
        }
        catch (Exception error)
        {
            RecoveredBuildDiagnostics.Record("Event BreadcrumbLayoutUpdated failed: " + error);
            throw;
        }
    }

    internal void PrepareLayoutProbe(string mode)
    {
        Root.Loaded -= RootLoaded;
        if (mode == "--probe-main-plain-breadcrumb") HeaderBreadcrumb.Resources = new ResourceDictionary();
        if (mode == "--probe-main-no-backdrop") SystemBackdrop = null;
    }

	private async void RootLoaded(object sender, RoutedEventArgs e)
	{
		if (_loaded)
		{
			return;
		}
		RecoveredBuildDiagnostics.Record("RootLoaded entered");
		_loaded = true;
		Root.XamlRoot.Changed += (XamlRoot _, XamlRootChangedEventArgs _) =>
		{
			UpdateMinimumSize();
		};
		UpdateMinimumSize();
		double rasterizationScale = Root.XamlRoot.RasterizationScale;
		AppWindow.Resize(new SizeInt32((int)Math.Ceiling(940.0 * rasterizationScale), (int)Math.Ceiling(640.0 * rasterizationScale)));
		try
		{
			if (App.TestDirectory != null)
			{
				Directory.CreateDirectory(App.TestDirectory);
			}
			RecoveredBuildDiagnostics.Record("Opening backend");
			await _client.OpenAsync((App.TestDirectory == null) ? null : System.IO.Path.Combine(App.TestDirectory, "config"), App.TestDirectory != null);
			if (_exiting)
			{
				return;
			}
			RecoveredBuildDiagnostics.Record("Initializing view model");
			await ViewModel.InitializeAsync();
			RecoveredBuildDiagnostics.Record("View model initialized");
			if (!_exiting)
			{
				Navigation.SelectedItem = Navigation.MenuItems[0];
				UpdateCaptionColors();
				_help.Apply(Root);
				if (App.TestDirectory != null)
				{
					await SmokeAsync();
					return;
				}
				_timer.Start();
				await ViewModel.DeviceActionAsync("start");
				StartSteamVRPanel();
			}
		}
		catch (Exception exc)
		{
			ReportFailure(exc);
		}
	}

	public async void ReportFailure(Exception exc)
	{
		RecoveredBuildDiagnostics.Record($"Runtime failure 0x{exc.HResult:X8}: {exc} {Environment.StackTrace}");
		if (!_exiting)
		{
			ErrorBar.Message = exc.Message;
			ErrorBar.IsOpen = true;
			if (App.TestDirectory != null)
			{
				File.WriteAllText(System.IO.Path.Combine(App.TestDirectory, "error.txt"), exc?.ToString() + "\n" + _client.Diagnostics);
				await FinishExitAsync(1);
			}
		}
	}

	private void ThemeChanged(FrameworkElement sender, object args)
	{
        try
        {
		UpdateCaptionColors();
	
        }
        catch (Exception error)
        {
            RecoveredBuildDiagnostics.Record("Event ThemeChanged failed: " + error);
            throw;
        }
    }

	private void ApplyTheme()
	{
		Grid root = Root;
		string theme = ViewModel.Theme;
		ElementTheme requestedTheme = ((theme == "light") ? ElementTheme.Light : ((theme == "dark") ? ElementTheme.Dark : ElementTheme.Default));
		root.RequestedTheme = requestedTheme;
	}

	private void UpdateCaptionColors()
	{
		if (!(AppWindow == null))
		{
			AppWindowTitleBar titleBar = AppWindow.TitleBar;
			titleBar.ButtonBackgroundColor = Colors.Transparent;
			titleBar.ButtonInactiveBackgroundColor = Colors.Transparent;
			titleBar.ButtonForegroundColor = ((Root.ActualTheme == ElementTheme.Dark) ? Colors.White : Colors.Black);
		}
	}

	private void PaneToggleRequested(TitleBar sender, object args)
	{
		Navigation.IsPaneOpen = !Navigation.IsPaneOpen;
	}

	private void OpenWaveforms()
	{
		Navigation.SelectedItem = Navigation.MenuItems[0];
		ViewModel.SelectPage("waveforms");
		PageTitle.Text = "波形库";
		PageTitle.Visibility = Visibility.Collapsed;
		HeaderBreadcrumb.ItemsSource = new string[2] { "基本设置", "波形库" };
		HeaderBreadcrumb.Visibility = Visibility.Visible;
		ContentFrame.Navigate(typeof(WaveformsPage), ViewModel, new SlideNavigationTransitionInfo
		{
			Effect = SlideNavigationTransitionEffect.FromRight
		});
	}

	private async void OpenGuideTarget(string target)
	{
		string tag;
		if (target == "general:qr")
		{
			tag = "general";
		}
		else
		{
			tag = (target.StartsWith("curve:", StringComparison.Ordinal) ? target.Substring(6) : target);
		}
		NavigationViewItem navigationViewItem = Navigation.MenuItems.OfType<NavigationViewItem>().Single((NavigationViewItem i) => object.Equals(i.Tag, tag));
		if (Navigation.SelectedItem != navigationViewItem)
		{
			Navigation.SelectedItem = navigationViewItem;
		}
		else
		{
			ViewModel.SelectPage(tag);
			PageTitle.Text = navigationViewItem.Content?.ToString() ?? "";
			HeaderBreadcrumb.ItemsSource = new string[1] { PageTitle.Text };
			ContentFrame.Navigate((tag == "general") ? typeof(GeneralPage) : typeof(DevicePage), ViewModel, new SlideNavigationTransitionInfo
			{
				Effect = SlideNavigationTransitionEffect.FromRight
			});
			ContentFrame.BackStack.Clear();
		}
		if (target.StartsWith("curve:", StringComparison.Ordinal))
		{
			OpenCurvePage(ViewModel.Devices.Single((DeviceViewModel d) => d.Kind == tag).Channels[0]);
		}
		await Task.Delay(150);
		if (_exiting)
		{
			return;
		}
		Root.UpdateLayout();
		if (target == "general:qr")
		{
			Descendants(ContentFrame).OfType<Microsoft.UI.Xaml.Controls.Button>().FirstOrDefault((Microsoft.UI.Xaml.Controls.Button b) => object.Equals(b.Content, "App 扫码连接"))?.StartBringIntoView();
		}
		else if (ViewModel.GuideStep == 4 && tag == "general")
		{
			SettingsExpander settingsExpander = Descendants(ContentFrame).OfType<SettingsExpander>().FirstOrDefault((SettingsExpander e) => e.Name == "ChatboxSettings");
			if (settingsExpander != null)
			{
				settingsExpander.IsExpanded = true;
				settingsExpander.StartBringIntoView();
			}
		}
		else
		{
			int guideStep = ViewModel.GuideStep;
			bool flag = (uint)(guideStep - 2) <= 1u;
			if (flag && !target.StartsWith("curve:", StringComparison.Ordinal))
			{
				SettingsExpander settingsExpander2 = Descendants(ContentFrame).OfType<SettingsExpander>().FirstOrDefault((SettingsExpander e) => e.Name == "ChannelSettings");
				if (settingsExpander2 != null)
				{
					settingsExpander2.IsExpanded = true;
					settingsExpander2.StartBringIntoView();
				}
			}
		}
		_help.Apply(ContentFrame);
	}

	private void BreadcrumbClicked(BreadcrumbBar sender, BreadcrumbBarItemClickedEventArgs args)
	{
		NavigateBreadcrumb(args.Index);
	}

	internal void OpenCurvePage(ChannelViewModel channel)
	{
		OpenChannelPage(channel, typeof(CurvePage), "映射曲线");
	}

	internal void OpenParametersPage(ChannelViewModel channel)
	{
		OpenChannelPage(channel, typeof(ParametersPage), "自定义参数");
	}

	internal void OpenPlaybackPage(ChannelViewModel channel)
	{
		OpenChannelPage(channel, typeof(PlaybackPage), "波形");
	}

	private void OpenChannelPage(ChannelViewModel channel, Type page, string title)
	{
		DeviceViewModel deviceViewModel = ViewModel.Devices.First((DeviceViewModel d) => d.Channels.Contains(channel));
		ViewModel.SelectPage(deviceViewModel.Kind);
		string text = ((deviceViewModel.Kind == "opossum") ? "负鼠设置" : "郊狼设置");
		HeaderBreadcrumb.ItemsSource = new string[2]
		{
			text,
			channel.Name + title
		};
		PageTitle.Visibility = Visibility.Collapsed;
		HeaderBreadcrumb.Visibility = Visibility.Visible;
		ContentFrame.Navigate(page, channel, new SlideNavigationTransitionInfo
		{
			Effect = SlideNavigationTransitionEffect.FromRight
		});
		ContentFrame.BackStack.Clear();
	}

	private void NavigateBreadcrumb(int index)
	{
		bool flag = index == 0;
		if (flag)
		{
			object content = ContentFrame.Content;
			bool flag2 = ((content is CurvePage || content is ParametersPage || content is PlaybackPage) ? true : false);
			flag = flag2;
		}
		if (flag)
		{
			HeaderBreadcrumb.ItemsSource = new string[1] { (ViewModel.CurrentDevice?.Kind == "opossum") ? "负鼠设置" : "郊狼设置" };
			ContentFrame.Navigate(typeof(DevicePage), ViewModel, new SlideNavigationTransitionInfo
			{
				Effect = SlideNavigationTransitionEffect.FromLeft
			});
			ContentFrame.BackStack.Clear();
		}
		else if (index == 0 && ContentFrame.Content is WaveformsPage)
		{
			ViewModel.SelectPage("general");
			PageTitle.Text = "基本设置";
			HeaderBreadcrumb.ItemsSource = new string[1] { "基本设置" };
			ContentFrame.Navigate(typeof(GeneralPage), ViewModel, new SlideNavigationTransitionInfo
			{
				Effect = SlideNavigationTransitionEffect.FromLeft
			});
			ContentFrame.BackStack.Clear();
		}
	}

	private void ContentFrameSizeChanged(object sender, SizeChangedEventArgs args)
	{
        try
        {
		ContentFrame.Clip = new RectangleGeometry
		{
			Rect = new Rect(0.0, 0.0, args.NewSize.Width, args.NewSize.Height)
		};
	
        }
        catch (Exception error)
        {
            RecoveredBuildDiagnostics.Record("Event ContentFrameSizeChanged failed: " + error);
            throw;
        }
    }

	private void UpdateMinimumSize()
	{
		if (!_exiting && AppWindow.Presenter is OverlappedPresenter overlappedPresenter)
		{
			double num = Root.XamlRoot?.RasterizationScale ?? 1.0;
			int num2 = (int)Math.Ceiling(880.0 * num);
			int num3 = (int)Math.Ceiling(640.0 * num);
			if (overlappedPresenter.PreferredMinimumWidth != num2)
			{
				overlappedPresenter.PreferredMinimumWidth = num2;
			}
			if (overlappedPresenter.PreferredMinimumHeight != num3)
			{
				overlappedPresenter.PreferredMinimumHeight = num3;
			}
		}
	}

	private void NavigationChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs e)
	{
		if (e.SelectedItem is NavigationViewItem navigationViewItem && ViewModel != null)
		{
			string text = navigationViewItem.Tag?.ToString() ?? "general";
			ViewModel.SelectPage(text);
			PageTitle.Text = navigationViewItem.Content?.ToString() ?? "";
			HeaderBreadcrumb.ItemsSource = new string[1] { PageTitle.Text };
			Type typeFromHandle;
			switch (text)
			{
			case "coyote":
			case "opossum":
				typeFromHandle = typeof(DevicePage);
				break;
			case "debug":
				typeFromHandle = typeof(DebugPage);
				break;
			case "about":
				typeFromHandle = typeof(AboutPage);
				break;
			default:
				typeFromHandle = typeof(GeneralPage);
				break;
			}
			Type sourcePageType = typeFromHandle;
			_lastPageTransition = e.RecommendedNavigationTransitionInfo ?? new EntranceNavigationTransitionInfo();
			ContentFrame.Navigate(sourcePageType, ViewModel, _lastPageTransition);
			ContentFrame.BackStack.Clear();
			ContentFrame.ForwardStack.Clear();
		}
	}

	internal void Restore()
	{
		if (!_exiting)
		{
			if (AppWindow.Presenter is OverlappedPresenter { State: OverlappedPresenterState.Minimized } overlappedPresenter)
			{
				overlappedPresenter.Restore();
			}
			AppWindow.Show();
			Activate();
			_tray.Visible = false;
			SetForegroundWindow(WindowNative.GetWindowHandle(this));
		}
	}

	[DllImport("user32.dll")]
	private static extern bool SetForegroundWindow(nint window);

	private Task FinishExitAsync(int code = 0)
	{
		return _exitTask ?? (_exitTask = ExitCoreAsync(code));
	}

	private async Task ExitCoreAsync(int code)
	{
		_exiting = true;
		_help.Dispose();
		_timer.Stop();
		AppWindow.Hide();
		_tray.Visible = false;
		try
		{
			_client.EmergencyStop();
			if (_steamVRPanel != null)
			{
				await _steamVRPanel.DisposeAsync();
			}
			try
			{
				await ViewModel.FlushSettingsAsync();
			}
			catch (Exception)
			{
			}
			await _client.DisposeAsync();
			if (App.TestDirectory != null)
			{
				InlineArray2<Task> buffer = default;
				buffer[0] = _client.DisposeAsync().AsTask();
				buffer[1] = _client.DisposeAsync().AsTask();
				await Task.WhenAll(buffer);
				_client.EmergencyStop();
				try
				{
					await _client.OpenAsync(App.TestDirectory, isolatedTest: true);
					throw new Exception("Disposed backend client reopened.");
				}
				catch (ObjectDisposedException)
				{
					return;
				}
			}
		}
		finally
		{
			_tray.Dispose();
			Environment.ExitCode = code;
			_allowClose = true;
			Close();
			Microsoft.UI.Xaml.Application.Current.Exit();
		}
	}

	private async void ShowQr(JsonArray matrix)
	{
		if (_exiting)
		{
			return;
		}
		try
		{
			double num = 340.0 / (double)matrix.Count;
			Canvas canvas = new Canvas
			{
				Width = 340.0,
				Height = 340.0,
				Background = new SolidColorBrush(Colors.White)
			};
			for (int i = 0; i < matrix.Count; i++)
			{
				for (int j = 0; j < matrix.Count; j++)
				{
					if (matrix[i][j].GetValue<bool>())
					{
						Microsoft.UI.Xaml.Shapes.Rectangle rectangle = new Microsoft.UI.Xaml.Shapes.Rectangle
						{
							Width = num,
							Height = num,
							Fill = new SolidColorBrush(Colors.Black)
						};
						Canvas.SetLeft(rectangle, (double)j * num);
						Canvas.SetTop(rectangle, (double)i * num);
						canvas.Children.Add(rectangle);
					}
				}
			}
			await new ContentDialog
			{
				Title = "App 扫码连接",
				Content = canvas,
				CloseButtonText = "关闭",
				XamlRoot = Root.XamlRoot
			}.ShowAsync();
		}
		catch (Exception ex)
		{
			ErrorBar.Message = ex.Message;
			ErrorBar.IsOpen = true;
		}
	}

	private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
	{
		for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
		{
			DependencyObject child = VisualTreeHelper.GetChild(root, i);
			yield return child;
			foreach (DependencyObject item in Descendants(child))
			{
				yield return item;
			}
		}
	}

	private async Task VerifyDeviceBindingsAsync(bool expand)
	{
		DeviceViewModel device = ViewModel.CurrentDevice;
		SettingsExpander[] channelPanels = (from e in Descendants(ContentFrame).OfType<SettingsExpander>()
			where e.Name == "ChannelSettings"
			select e).ToArray();
		if (channelPanels.Length != 2)
		{
			throw new Exception("Channel headers missing.");
		}
		_help.Apply(ContentFrame);
		SettingsExpander[] array = channelPanels;
		for (int num = 0; num < array.Length; num++)
		{
			if (!array[num].Items.Select((object item) =>
			{
				string? result = ((!(item is SettingsCard settingsCard3)) ? ((!(item is SettingsExpander { Header: var header })) ? "" : header?.ToString()) : (settingsCard3.Header ?? settingsCard3.Tag)?.ToString());
				return result;
			}).SequenceEqual(new string[10] { "强度上限", "深度 / 速度权重", "波形", "随机跳变", "强度自增", "插座深度", "插头深度", "自我触发", "自定义参数", "映射曲线" }))
			{
				throw new Exception("Channel settings row order is wrong.");
			}
		}
		array = channelPanels;
		for (int num = 0; num < array.Length; num++)
		{
			array[num].IsExpanded = true;
		}
		await Task.Delay(250);
		Root.UpdateLayout();
		foreach (ItemsRepeater item in Descendants(ContentFrame).OfType<ItemsRepeater>())
		{
			item.VerticalCacheLength = 100.0;
		}
		Root.UpdateLayout();
		await Task.Delay(250);
		await CaptureAsync("channel-open-" + device.Kind);
		Microsoft.UI.Xaml.Controls.ComboBox[] source = Descendants(ContentFrame).OfType<Microsoft.UI.Xaml.Controls.ComboBox>().ToArray();
		Microsoft.UI.Xaml.Controls.ComboBox comboBox = source.Single((Microsoft.UI.Xaml.Controls.ComboBox c) => c.ItemsSource == device.Devices);
		if (device.Devices.Count > 0 && (comboBox.SelectedItem as BluetoothDevice)?.Address != device.SelectedDevice?.Address)
		{
			throw new Exception("Bluetooth host selection is not shown after navigation.");
		}
		Microsoft.UI.Xaml.Controls.ComboBox comboBox2 = source.Single((Microsoft.UI.Xaml.Controls.ComboBox c) => c.ItemsSource == device.ConnectionModes);
		if (comboBox2.SelectedValue as string != device.Mode || !(comboBox2.SelectedItem is ConnectionMode connectionMode) || string.IsNullOrWhiteSpace(connectionMode.Name))
		{
			throw new Exception("Connection mode selection/display lost.");
		}
		string mode = device.Mode;
		comboBox2.SelectedValue = "app";
		if (device.Mode != "app")
		{
			throw new Exception("App mode selection failed.");
		}
		comboBox2.SelectedValue = "bluetooth";
		if (device.Mode != "bluetooth")
		{
			throw new Exception("Bluetooth mode selection failed.");
		}
		device.Mode = null;
		if (device.Mode != "bluetooth")
		{
			throw new Exception("Transient selection cleared the connection mode.");
		}
		comboBox2.SelectedValue = mode;
		foreach (ChannelViewModel channel in device.Channels)
		{
			SettingsCard settingsCard = channelPanels.Single((SettingsExpander p) => p.DataContext == channel).Items.OfType<SettingsCard>().Single((SettingsCard c) => object.Equals(c.Header, "波形"));
			if (!settingsCard.IsClickEnabled || settingsCard.Content != null || string.IsNullOrEmpty(channel.Waveform))
			{
				throw new Exception("Waveform must use a native subpage entry.");
			}
			if (device.Kind == "coyote" && (channel.Waveforms[0] != "纯粹" || channel.Waveform != "纯粹"))
			{
				throw new Exception("New Coyote profiles must default to the first Pure waveform.");
			}
			StrengthSlider strengthSlider = Descendants(ContentFrame).OfType<StrengthSlider>().Single((StrengthSlider s) => s.DataContext == channel);
			TextBlock textBlock = Descendants(channelPanels.Single((SettingsExpander p) => p.DataContext == channel).Items.OfType<SettingsCard>().Single((SettingsCard c) => object.Equals(c.Header, "强度上限"))).OfType<TextBlock>().Single((TextBlock t) => t.Text == "强度上限");
			double num2 = textBlock.TransformToVisual(ContentFrame).TransformPoint(default).Y + textBlock.ActualHeight / 2.0;
			double num3 = strengthSlider.TransformToVisual(ContentFrame).TransformPoint(default).Y + strengthSlider.ActualHeight / 2.0;
			if (Math.Abs(num2 - num3) > 1.0)
			{
				throw new Exception("Limit label and slider must share one row.");
			}
			Microsoft.UI.Xaml.Controls.ComboBox comboBox3 = source.Single((Microsoft.UI.Xaml.Controls.ComboBox c) => c.ItemsSource == channel.SocketZones);
			Microsoft.UI.Xaml.Controls.ComboBox comboBox4 = source.Single((Microsoft.UI.Xaml.Controls.ComboBox c) => c.ItemsSource == channel.PlugZones);
			double x = strengthSlider.TransformToVisual(ContentFrame).TransformPoint(default).X;
			if (Math.Abs(x - comboBox3.TransformToVisual(ContentFrame).TransformPoint(default).X) > 1.0 || Math.Abs(x - comboBox4.TransformToVisual(ContentFrame).TransformPoint(default).X) > 1.0)
			{
				throw new Exception("Strength slider and zone selectors must share their left edge.");
			}
			SettingsCard settingsCard2 = channelPanels.Single((SettingsExpander p) => p.DataContext == channel).Items.OfType<SettingsCard>().Single((SettingsCard c) => object.Equals(c.Header, "映射曲线"));
			if (!settingsCard2.IsClickEnabled || settingsCard2.Content != null)
			{
				throw new Exception("Curve entry must use the native action chevron without an Edit button.");
			}
			Border border = strengthSlider.LevelBar ?? throw new Exception("Native Slider meter was not attached.");
			string text = channelPanels.Single((SettingsExpander p) => p.DataContext == channel).Description?.ToString() ?? "";
			if (strengthSlider.CalculatedStrength != channel.CalculatedStrength || border.IsHitTestVisible || text != $"计算 {channel.CalculatedStrength:0}")
			{
				throw new Exception("Response output meter/source label must use the control envelope, not waveform samples.");
			}
			Microsoft.UI.Xaml.Shapes.Rectangle rectangle = Descendants(strengthSlider).OfType<Microsoft.UI.Xaml.Shapes.Rectangle>().Single((Microsoft.UI.Xaml.Shapes.Rectangle r) => r.Name == "HorizontalTrackRect");
			Microsoft.UI.Xaml.Shapes.Rectangle rectangle2 = Descendants(strengthSlider).OfType<Microsoft.UI.Xaml.Shapes.Rectangle>().Single((Microsoft.UI.Xaml.Shapes.Rectangle r) => r.Name == "HorizontalDecreaseRect");
			Thumb thumb = Descendants(strengthSlider).OfType<Thumb>().Single((Thumb t) => t.Name == "HorizontalThumb");
			double num4 = 1.0 / Root.XamlRoot.RasterizationScale;
			if (thumb.Width != 18.0 || thumb.Height != 18.0 || Math.Abs(thumb.ActualWidth - 18.0) > num4 || Math.Abs(thumb.ActualHeight - 18.0) > num4)
			{
				throw new Exception($"Native Slider thumb style/rounded size is wrong: {thumb.ActualWidth} x {thumb.ActualHeight}.");
			}
			if (border.Height != 6.0 || border.ActualHeight <= rectangle.ActualHeight || (object)border.Background != rectangle2.Fill)
			{
				throw new Exception("Level must be thicker than the native track and reuse its official accent brush.");
			}
			if (Math.Abs(border.ActualWidth - (thumb.ActualWidth / 2.0 + (strengthSlider.ActualWidth - thumb.ActualWidth) * channel.CalculatedStrength / 200.0)) > 1.0)
			{
				throw new Exception("Level endpoints are not aligned to native Slider thumb travel.");
			}
			strengthSlider.CalculatedStrength = 0.0;
			if (border.Visibility != Visibility.Collapsed)
			{
				throw new Exception("Zero strength must hide the thick level.");
			}
			strengthSlider.CalculatedStrength = 200.0;
			if (Math.Abs(border.Width - (strengthSlider.ActualWidth - thumb.ActualWidth / 2.0)) > 1.0)
			{
				throw new Exception("Full-scale strength does not reach native Slider endpoint.");
			}
			strengthSlider.CalculatedStrength = 35.0;
			Microsoft.UI.Xaml.Controls.TextBox textBox = Descendants(ContentFrame).OfType<Microsoft.UI.Xaml.Controls.TextBox>().Single((Microsoft.UI.Xaml.Controls.TextBox t) => AutomationProperties.GetName(t) == "通道强度上限" && t.DataContext == channel);
			string limit = channel.Limit;
			if (strengthSlider.Minimum != 0.0 || strengthSlider.Maximum != 200.0 || strengthSlider.StepFrequency != 1.0 || strengthSlider.ActualWidth < 80.0)
			{
				throw new Exception("Limit slider bounds or layout are wrong.");
			}
			if (strengthSlider.TickPlacement != TickPlacement.None || Descendants((Page)ContentFrame.Content).OfType<TextBlock>().Any((TextBlock t) =>
			{
				bool flag = t.DataContext == channel;
				if (flag)
				{
					string text2 = t.Text;
					bool flag2 = ((text2 == "0" || text2 == "200") ? true : false);
					flag = flag2;
				}
				return flag;
			}))
			{
				throw new Exception("Slider ticks or endpoint labels were not removed.");
			}
			int[] array2 = new int[3] { 0, 37, 200 };
			for (int num = 0; num < array2.Length; num++)
			{
				int num5 = array2[num];
				strengthSlider.Value = num5;
				if (channel.Limit != num5.ToString() || textBox.Text != num5.ToString() || channel.Export().basic["strength_limit"].GetValue<int>() != num5)
				{
					throw new Exception("Slider did not update the limit input/export.");
				}
			}
			textBox.Text = "83";
			if (strengthSlider.Value != 83.0)
			{
				throw new Exception("Limit input did not update the slider.");
			}
			textBox.Text = "";
			if (strengthSlider.Value != 83.0)
			{
				throw new Exception("Empty input changed the last valid slider value.");
			}
			try
			{
				channel.Export();
				throw new Exception("Empty limit was accepted.");
			}
			catch (ArgumentException)
			{
			}
			textBox.Text = "201";
			try
			{
				channel.Export();
				throw new Exception("Out-of-range limit was accepted.");
			}
			catch (ArgumentException)
			{
			}
			textBox.Text = limit;
			ToggleSwitch[] array3 = (from t in Descendants(ContentFrame).OfType<ToggleSwitch>()
				where t.DataContext == channel
				select t).ToArray();
			if (array3.Length != 6)
			{
				throw new Exception("Channel, depth, self and addition switches are required.");
			}
			ToggleSwitch[] array4 = array3;
			foreach (ToggleSwitch toggleSwitch in array4)
			{
				bool isOn = toggleSwitch.IsOn;
				toggleSwitch.IsOn = !isOn;
				string name = AutomationProperties.GetName(toggleSwitch);
				if (name switch
				{
					"启用通道" => channel.Enabled, 
					"插座深度" => channel.SocketEnabled, 
					"插头深度" => channel.PlugEnabled, 
					"自我触发" => channel.SelfEnabled, 
					"随机跳变" => channel.RandomEnabled, 
					"强度自增" => channel.IncrementEnabled, 
					_ => throw new Exception("Unexpected channel-page toggle: " + name), 
				} == isOn)
				{
					throw new Exception("Settings toggle binding failed: " + name);
				}
				toggleSwitch.IsOn = isOn;
			}
			bool mapEnabled = channel.MapEnabled;
			channel.ExtraEnabled = !channel.ExtraEnabled;
			if (channel.MapEnabled != mapEnabled)
			{
				throw new Exception("Parameter and map toggles are coupled.");
			}
			channel.ExtraEnabled = !channel.ExtraEnabled;
		}
		if (expand)
		{
			await VerifyAdditionRangesAsync(channelPanels[0], device.Channels[0]);
		}
		if (!expand)
		{
			array = channelPanels;
			for (int num = 0; num < array.Length; num++)
			{
				array[num].IsExpanded = false;
			}
			return;
		}
		foreach (ChannelViewModel channel2 in device.Channels)
		{
			OpenCurvePage(channel2);
			await Task.Delay(150);
			Root.UpdateLayout();
			DepthCurveEditor editor = Descendants(ContentFrame).OfType<DepthCurveEditor>().Single();
			Canvas root = Descendants(editor).OfType<Canvas>().Single((Canvas c) => c.Name == "Plot");
			Thumb[] handles = Descendants(root).OfType<Thumb>().ToArray();
			if (handles.Length != 6)
			{
				throw new Exception("Curve must have six fixed-depth handles.");
			}
			double[] original = channel2.DepthCurve.ToArray();
			double[] source2 = handles.Select(Canvas.GetLeft).ToArray();
			editor.SetPoint(2, 67.0);
			if (channel2.DepthCurve[2] != 67.0 || channel2.Export().basic["depth_curve"][2].GetValue<double>() != 67.0)
			{
				throw new Exception("Curve TwoWay binding/export failed.");
			}
			if (source2.Where((double value, int i) => Math.Abs(value - Canvas.GetLeft(handles[i])) > 0.01).Any())
			{
				throw new Exception("Curve depth coordinates moved.");
			}
			Microsoft.UI.Xaml.Controls.ToolTip toolTip = (Microsoft.UI.Xaml.Controls.ToolTip)ToolTipService.GetToolTip(handles[2]);
			if (!toolTip.Content.ToString().Contains("40%") || !toolTip.Content.ToString().Contains("67%"))
			{
				throw new Exception("Curve hover value is stale.");
			}
			editor.BeginDrag(2);
			if (!toolTip.IsOpen)
			{
				throw new Exception("Curve tooltip must remain visible while dragging.");
			}
			editor.DragVertical(-12.0);
			if (channel2.DepthCurve[2] <= 67.0)
			{
				throw new Exception("Dragging up did not increase curve strength.");
			}
			editor.EndDrag();
			if (toolTip.IsOpen)
			{
				throw new Exception("Curve drag tooltip did not close.");
			}
			if (source2.Where((double value, int i) => Math.Abs(value - Canvas.GetLeft(handles[i])) > 0.01).Any())
			{
				throw new Exception("Dragging changed a fixed curve depth.");
			}
			editor.SetPoint(0, 45.0);
			editor.SetPoint(5, 35.0);
			if (channel2.DepthCurve[0] != 45.0 || channel2.DepthCurve[5] != 35.0)
			{
				throw new Exception("Curve endpoint heights must be editable.");
			}
			editor.SetPoint(3, -50.0);
			if (channel2.DepthCurve[3] != 0.0)
			{
				throw new Exception("Curve lower bound failed.");
			}
			editor.SetPoint(3, 150.0);
			if (channel2.DepthCurve[3] != 100.0)
			{
				throw new Exception("Curve upper bound failed.");
			}
			await CaptureAsync(Root.ActualTheme.ToString() + "-curve-custom-" + device.Kind + "-" + channel2.Key, editor);
			editor.RestoreLinear();
			if (!channel2.DepthCurve.SequenceEqual(new double[6] { 0.0, 20.0, 40.0, 60.0, 80.0, 100.0 }))
			{
				throw new Exception("Restore linear failed.");
			}
			Descendants(editor).OfType<Slider>().Single((Slider n) => AutomationProperties.GetName(n) == "上升时间（秒）").Value = 0.45;
			if (channel2.RiseTime != 0.45 || channel2.Export().basic["response"]["rise_time"].GetValue<double>() != 0.45)
			{
				throw new Exception("Response control binding/export failed.");
			}
			await Task.Delay(100);
			if (Descendants(editor).OfType<Canvas>().Single((Canvas c) => c.Name == "ResponsePlot").Children.Count != 3)
			{
				throw new Exception("Target/output response preview did not render.");
			}
			await CaptureAsync($"response-{Root.ActualTheme}-{device.Kind}", editor);
			channel2.RiseTime = 0.3;
			editor.Values = original;
			await CaptureAsync(Root.ActualTheme.ToString() + "-curve-" + device.Kind + "-" + channel2.Key, editor);
			NavigateBreadcrumb(0);
			await Task.Delay(150);
			if (editor.ResponsePreviewRunning)
			{
				throw new Exception("Leaving the response page must stop its preview timer.");
			}
		}
	}

	private void VerifyHeaderAndPage(string tag)
	{
		bool flag = ((tag == "coyote" || tag == "opossum") ? true : false);
		bool flag2 = flag;
		Page page = (Page)ContentFrame.Content;
		if (Descendants(page).OfType<DeviceView>().ToArray().Length != (flag2 ? 1 : 0))
		{
			throw new Exception("Wrong active connection view after navigation.");
		}
		if (flag2 && (page.DataContext != ViewModel.CurrentDevice || ViewModel.CurrentDevice?.Kind != tag))
		{
			throw new Exception("Device page is not pinned to the selected host.");
		}
		if (flag2)
		{
			ICommand[] array = (from b in Descendants(page).OfType<StackPanel>().Single((StackPanel p) => p.Name == "ConnectionActions").Children.OfType<Microsoft.UI.Xaml.Controls.Button>()
				select b.Command).ToArray();
			if (array.Length != 4 || !array.SequenceEqual(new ICommand[4]
			{
				ViewModel.CurrentDevice.ScanCommand,
				ViewModel.CurrentDevice.ConnectCommand,
				ViewModel.CurrentDevice.DisconnectCommand,
				ViewModel.CurrentDevice.QrCommand
			}, null))
			{
				throw new Exception("Connection actions are not in the device page.");
			}
		}
		if (tag == "general" && Descendants(page).OfType<Microsoft.UI.Xaml.Controls.Button>().Count((Microsoft.UI.Xaml.Controls.Button b) => object.Equals(b.Content, "App 扫码连接") && b.Command == ViewModel.QrCommand) != 1)
		{
			throw new Exception("General QR action was not restored.");
		}
		if (Descendants(HeaderActions).OfType<Microsoft.UI.Xaml.Controls.Primitives.ButtonBase>().Count() != 1 || PauseButton.Command != ViewModel.PauseResumeCommand)
		{
			throw new Exception("Header must contain one combined Pause/Resume button.");
		}
		if (_lastPageTransition == null || _lastPageTransition is SuppressNavigationTransitionInfo)
		{
			throw new Exception("Page animation was disabled.");
		}
		Windows.Foundation.Point value = GlobalActions.TransformToVisual(LayoutArea).TransformPoint(default);
		Windows.Foundation.Point value2 = ServiceStatus.TransformToVisual(LayoutArea).TransformPoint(default);
		if (Math.Abs(value.X + GlobalActions.ActualWidth - LayoutArea.ActualWidth) > 1.0 || Math.Abs(value.Y + GlobalActions.ActualHeight / 2.0 - HeaderBar.ActualHeight / 2.0) > 1.0)
		{
			throw new Exception("Action buttons are not fixed at the header's right edge.");
		}
		if (Math.Abs(value2.X + ServiceStatus.ActualWidth + 12.0 - value.X) > 1.0 || Math.Abs(value2.Y + ServiceStatus.ActualHeight / 2.0 - value.Y - GlobalActions.ActualHeight / 2.0) > 1.0 || ServiceStatus.TextAlignment != TextAlignment.Right || ServiceStatus.ActualWidth < 80.0)
		{
			throw new Exception($"Service/avatar status is not on the left of the same button row: {tag}, origin={value2}, size={ServiceStatus.ActualWidth}x{ServiceStatus.ActualHeight}, actions={value}, size={GlobalActions.ActualWidth}x{GlobalActions.ActualHeight}.");
		}
		if (!(HeaderBar.ActualHeight > 41.0))
		{
			RectangleGeometry clip = ContentFrame.Clip;
			if ((object)clip != null && !(Math.Abs(clip.Rect.Height - ContentFrame.ActualHeight) > 1.0))
			{
				if (ContentFrame.BackStack.Count != 0 || ContentFrame.ForwardStack.Count != 0)
				{
					throw new Exception("Menu navigation retained stale pages.");
				}
				return;
			}
		}
		throw new Exception("Compact header or transition viewport is incorrect.");
	}

	private async Task VerifyChannelFeatureSyncAsync()
	{
		foreach (DeviceViewModel device in ViewModel.Devices)
		{
			ChannelViewModel[] backups = device.Channels.Select((ChannelViewModel channel) =>
			{
				(JsonObject, JsonObject) tuple5 = channel.Export();
				return new ChannelViewModel(channel.Name.Substring(0, 1), device.Kind, tuple5.Item1, tuple5.Item2, new JsonArray(((IEnumerable<string>)channel.Waveforms).Select((Func<string, JsonNode>)((string w) => JsonValue.Create(w))).ToArray()));
			}).ToArray();
			ChannelViewModel a = device.Channels[0];
			ChannelViewModel b = device.Channels[1];
			if (device.SyncChannels || !a.SelfEnabled || a.DepthWeight != 100.0 || a.RandomEnabled || a.IncrementEnabled)
			{
				throw new Exception("Channel feature defaults must preserve depth-only input and opt-in additions.");
			}
			device.SyncChannels = true;
			a.Limit = "60";
			a.SelfEnabled = false;
			a.DepthWeight = 40.0;
			a.RandomEnabled = true;
			a.RandomAmountMin = 7.0;
			a.RandomAmountMax = 12.0;
			a.PanelEnabled = true;
			a.PanelButtons[10].Choice = "action:fire";
			a.ContactPercent = 35.0;
			a.PlaybackMode = "playlist";
			a.PlaybackOrder = "random";
			a.PlaylistDuration = 77.0;
			a.RandomIntervalMin = 15.0;
			a.RandomDurationMax = 55.0;
			a.IncrementEnabled = true;
			a.IncrementLimit = 25.0;
			a.RestoreSeconds = 120.0;
			a.DepthCurve = new double[6] { 0.0, 25.0, 40.0, 65.0, 80.0, 100.0 };
			if (a.Waveforms.Count > 1)
			{
				a.Waveform = a.Waveforms[1];
			}
			(JsonObject, JsonObject) tuple = a.Export();
			(JsonObject, JsonObject) tuple2 = b.Export();
			if (!JsonNode.DeepEquals(tuple.Item1, tuple2.Item1) || !JsonNode.DeepEquals(tuple.Item2, tuple2.Item2) || b.ConfigurationEditable || b.CanEdit)
			{
				throw new Exception("A/B synchronization must copy all channel configuration and lock B editing.");
			}
			await ViewModel.PendingApplyTask;
			JsonNode? jsonNode = (await _client.CallAsync("init"))["data"];
			JsonNode jsonNode2 = jsonNode["basic"]["dglab3"][device.Kind];
			JsonNode? jsonNode3 = jsonNode2["sync_channels"];
			if (jsonNode3 == null || !jsonNode3.GetValue<bool>() || !JsonNode.DeepEquals(jsonNode2["channel_a"], jsonNode2["channel_b"]))
			{
				throw new Exception("A/B sync or new channel fields did not auto-save.");
			}
			JsonNode jsonNode4 = jsonNode["runtime"]["device_channels"][device.Kind];
			JsonNode? jsonNode5 = jsonNode4["A"]["panel_sync"];
			if (jsonNode5 != null && jsonNode5.GetValue<bool>())
			{
				JsonNode? jsonNode6 = jsonNode4["B"]["panel_sync"];
				if (jsonNode6 != null && jsonNode6.GetValue<bool>())
				{
					device.SyncChannels = false;
					b.SelfEnabled = true;
					if (a.SelfEnabled || !b.ConfigurationEditable)
					{
						throw new Exception("Disabling sync must restore independent B settings.");
					}
					if (device.Kind == "opossum")
					{
						Navigation.SelectedItem = Navigation.MenuItems[2];
						await Task.Delay(150);
						Root.UpdateLayout();
						Descendants(ContentFrame).OfType<Microsoft.UI.Xaml.Controls.ComboBox>().Single((Microsoft.UI.Xaml.Controls.ComboBox c) => AutomationProperties.GetName(c) == "负鼠通道模式").SelectedValue = "socket_depth_split";
						a.Limit = "41";
						(JsonObject, JsonObject) tuple3 = a.Export();
						(JsonObject, JsonObject) tuple4 = b.Export();
						if (device.SyncChannels || !device.SocketDepthSplit || b.ConfigurationEditable || b.CanEdit || b.Limit != "41" || !JsonNode.DeepEquals(tuple3.Item1, tuple4.Item1) || !JsonNode.DeepEquals(tuple3.Item2, tuple4.Item2))
						{
							throw new Exception("Socket depth split must copy A settings to B and lock B editing.");
						}
						await ViewModel.PendingApplyTask;
						JsonNode jsonNode7 = (await _client.CallAsync("init"))["data"];
						JsonNode jsonNode8 = jsonNode7["basic"]["dglab3"][device.Kind];
						JsonNode? jsonNode9 = jsonNode8["socket_depth_split"];
						if (jsonNode9 == null || !jsonNode9.GetValue<bool>() || (jsonNode8["sync_channels"]?.GetValue<bool>() ?? true))
						{
							throw new Exception("Socket depth split must auto-save separately from A/B synchronization.");
						}
						if (!JsonNode.DeepEquals(jsonNode8["channel_a"], jsonNode8["channel_b"]))
						{
							throw new Exception("Socket depth split must persist matching A/B settings.");
						}
						string[] array = new string[2] { "A", "B" };
						foreach (string propertyName in array)
						{
							JsonNode? jsonNode10 = jsonNode7["runtime"]["device_channels"][device.Kind][propertyName]["socket_depth_split"];
							if (jsonNode10 == null || !jsonNode10.GetValue<bool>())
							{
								throw new Exception("Socket depth split did not reach both handlers.");
							}
						}
						device.SyncChannels = true;
						if (device.SocketDepthSplit || device.ChannelMode != "synchronized")
						{
							throw new Exception("Sync must disable depth splitting.");
						}
						device.ChannelMode = "socket_depth_split";
						if (device.SyncChannels)
						{
							throw new Exception("Depth splitting must disable sync.");
						}
						device.ChannelMode = "independent";
						if (!b.ConfigurationEditable)
						{
							throw new Exception("Leaving split mode must unlock B.");
						}
					}
					else
					{
						device.ChannelMode = "socket_depth_split";
						if (device.SocketDepthSplit || device.ChannelMode != "independent")
						{
							throw new Exception("Coyote must not enable Opossum depth splitting.");
						}
					}
					a.CopySettingsFrom(backups[0]);
					b.CopySettingsFrom(backups[1]);
					continue;
				}
			}
			throw new Exception("A/B sync must reach both runtime panel routes, not just copy UI settings.");
		}
		await ViewModel.PendingApplyTask;
	}

	private async Task VerifyAdditionRangesAsync(SettingsExpander panel, ChannelViewModel channel)
	{
		SettingsExpander[] nested = (from e in Descendants(panel).OfType<SettingsExpander>()
			where e.Name != "ChannelSettings"
			select e).ToArray();
		SettingsExpander[] array = nested;
		for (int num = 0; num < array.Length; num++)
		{
			array[num].IsExpanded = true;
		}
		bool randomEnabled = (channel.IncrementEnabled = true);
		channel.RandomEnabled = randomEnabled;
		await Task.Delay(150);
		Root.UpdateLayout();
		foreach (ItemsRepeater item in Descendants(panel).OfType<ItemsRepeater>())
		{
			item.VerticalCacheLength = 100.0;
		}
		Root.UpdateLayout();
		await Task.Delay(150);
		_help.Apply(panel);
		object[] array2 = (from c in Descendants(panel).OfType<SettingsCard>()
			where c.Header is string && string.IsNullOrEmpty(AutomationProperties.GetHelpText(c))
			select c.Header).ToArray();
		if (array2.Length != 0)
		{
			throw new Exception("Channel option help is missing: " + string.Join(", ", array2));
		}
		RangeSlider[] ranges = Descendants(panel).OfType<RangeSlider>().ToArray();
		if (ranges.Length != 4)
		{
			throw new Exception("Four dual-thumb range controls must be realized.");
		}
		double leftEdge = Descendants(panel).OfType<StrengthSlider>().Single().TransformToVisual(panel)
			.TransformPoint(default)
			.X;
		if (ranges.Select((RangeSlider r) => r.TransformToVisual(panel).TransformPoint(default).X).Concat(from r in Descendants(panel).OfType<Slider>()
			select r.TransformToVisual(panel).TransformPoint(default).X).Any((double x) => Math.Abs(x - leftEdge) > 1.0))
		{
			throw new Exception("All channel sliders must share their left edge, including nested range sliders.");
		}
		Thumb thumb = Descendants(ranges[0]).OfType<Thumb>().First();
		Ellipse inner = Descendants(thumb).OfType<Ellipse>().Single((Ellipse e) => e.Name == "InnerThumb");
		if (!VisualStateManager.GoToState(thumb, "PointerOver", useTransitions: true))
		{
			throw new Exception("Range thumb must expose native pointer states.");
		}
		await Task.Delay(300);
		if (((CompositeTransform)inner.RenderTransform).ScaleX < 1.1)
		{
			throw new Exception("Native hover animation did not expand the range thumb.");
		}
		VisualStateManager.GoToState(thumb, "Pressed", useTransitions: true);
		await Task.Delay(300);
		if (((CompositeTransform)inner.RenderTransform).ScaleX > 0.8)
		{
			throw new Exception("Native pressed animation did not contract the range thumb.");
		}
		channel.RandomEnabled = false;
		await Task.Delay(300);
		if (ranges[0].IsEnabled || ((CompositeTransform)inner.RenderTransform).ScaleX < 1.1)
		{
			throw new Exception("Disabling a range must enter its disabled thumb state.");
		}
		channel.RandomEnabled = true;
		VisualStateManager.GoToState(thumb, "Normal", useTransitions: true);
		await Task.Delay(300);
		if (((CompositeTransform)inner.RenderTransform).ScaleX > 0.9)
		{
			throw new Exception("Enabling a range must animate back to its normal thumb size.");
		}
		RangeSlider rangeSlider = ranges.Single((RangeSlider r) => AutomationProperties.GetName(r) == "随机跳变强度增量变化");
		double lowerValue = rangeSlider.LowerValue;
		double upperValue = rangeSlider.UpperValue;
		rangeSlider.SimulateDrag(lower: true, 15.0);
		if (channel.RandomAmountMin <= lowerValue || channel.RandomAmountMin != rangeSlider.LowerValue)
		{
			throw new Exception("Range drag failed to update the lower endpoint binding.");
		}
		rangeSlider.SimulateDrag(lower: true, 10000.0);
		if (rangeSlider.LowerValue != rangeSlider.UpperValue)
		{
			throw new Exception("Range thumbs must meet without crossing.");
		}
		rangeSlider.SimulateDrag(lower: false, 10000.0);
		if (channel.RandomAmountMax != 50.0)
		{
			throw new Exception("Upper range thumb must clamp to its allowed maximum.");
		}
		rangeSlider.SimulateDrag(lower: true, -10000.0);
		if (channel.RandomAmountMin != 0.0)
		{
			throw new Exception("Lower range thumb must clamp to its allowed minimum.");
		}
		rangeSlider.LowerValue = lowerValue;
		rangeSlider.UpperValue = upperValue;
		RangeSlider rangeSlider2 = ranges.Single((RangeSlider r) => r.Maximum == 600.0);
		double upperValue2 = rangeSlider2.UpperValue;
		rangeSlider2.UpperValue = 120.0;
		if (channel.IncrementIntervalMax != 120.0 || channel.Export().basic["modulation"]["increment"]["interval"][1].GetValue<int>() != 120)
		{
			throw new Exception("Timed range must export integer seconds and update its model.");
		}
		rangeSlider2.UpperValue = upperValue2;
		await CaptureAsync("channel-features-" + ViewModel.CurrentDevice.Kind, panel);
		nested[0].StartBringIntoView();
		await Task.Delay(250);
		Root.UpdateLayout();
		await CaptureAsync("channel-features-viewport-" + Root.ActualTheme.ToString() + "-" + ViewModel.CurrentDevice.Kind);
		randomEnabled = (channel.IncrementEnabled = false);
		channel.RandomEnabled = randomEnabled;
		array = nested;
		for (int num = 0; num < array.Length; num++)
		{
			array[num].IsExpanded = false;
		}
	}

	private async Task VerifyOnboardingAsync()
	{
		JsonObject initial = (await _client.CallAsync("init"))["data"].AsObject();
		bool flag = initial["settings"]["general"]["onboarding"]["status"].GetValue<string>() == "pending";
		if (ViewModel.GuideVisible != flag)
		{
			throw new Exception("Guide visibility must follow pending status without forcing upgraded profiles.");
		}
		if (!ViewModel.GuideVisible)
		{
			ViewModel.StartGuideCommand.Execute(null);
			await ViewModel.GuideSaveTask;
			await Task.Delay(50);
		}
		await Task.Delay(150);
		Root.UpdateLayout();
		if (GuidePanel.ActualHeight < 80.0 || !ViewModel.GuideVisible)
		{
			throw new Exception("Fresh guide must provide an inline, nonmodal walkthrough.");
		}
		JsonNode beforeBasic = initial["basic"].DeepClone();
		JsonNode beforeSettings = initial["settings"].DeepClone();
		beforeSettings["general"].AsObject().Remove("onboarding");
		Microsoft.UI.Xaml.Media.Brush guideBackground = Root.Background;
		Root.Background = new SolidColorBrush(Windows.UI.Color.FromArgb(byte.MaxValue, 243, 243, 243));
		await CaptureAsync("onboarding-first-step");
		Root.Background = guideBackground;
		if (!ViewModel.GuideDescription.Contains("先在主页") || !ViewModel.GuideDescription.Contains("扫描蓝牙”→在主机上强制配对"))
		{
			throw new Exception("Onboarding must explain home QR and search/pair/connect order.");
		}
		ViewModel.GuideAppCommand.Execute(null);
		await Task.Delay(250);
		if (!(ContentFrame.Content is GeneralPage))
		{
			throw new Exception("App guide action must return to homepage QR without changing routes.");
		}
		if (!(AboutNavigationItem.Icon is FontIcon { Glyph: "\ue82d" }))
		{
			throw new Exception("Copyright navigation must use the book icon.");
		}
		if (!MainViewModel.DescribeGuideState(1, "coyote", new JsonObject()).Contains("等待"))
		{
			throw new Exception("Missing VRChat must stay pending.");
		}
		JsonObject jsonObject = new JsonObject { ["avatar"] = new JsonObject
		{
			["found"] = true,
			["sockets"] = new JsonArray(),
			["plugs"] = new JsonArray(),
			["parameter_availability"] = new JsonObject
			{
				["known"] = true,
				["pcs"] = true,
				["lms"] = false
			}
		} };
		if (!MainViewModel.DescribeGuideState(1, "coyote", jsonObject).Contains("PCS"))
		{
			throw new Exception("Guide must recommend only detected fallbacks.");
		}
		jsonObject["avatar"]["parameter_availability"]["pcs"] = false;
		if (!MainViewModel.DescribeGuideState(1, "coyote", jsonObject).Contains("没有可用"))
		{
			throw new Exception("Guide must describe missing parameters honestly.");
		}
		JsonObject snapshot = new JsonObject { ["runtime"] = new JsonObject { ["bluetooth"] = new JsonObject { ["coyote"] = new JsonObject { ["error"] = "测试连接失败" } } } };
		if (!MainViewModel.DescribeGuideState(0, "coyote", snapshot).Contains("测试连接失败"))
		{
			throw new Exception("Guide must surface actual connection errors.");
		}
		JsonObject jsonObject2 = new JsonObject { ["runtime"] = new JsonObject
		{
			["devices"] = new JsonArray((JsonNode)new JsonObject { ["device_kind"] = "opossum" }),
			["device_channels"] = new JsonObject { ["opossum"] = new JsonObject { ["A"] = new JsonObject { ["calculated_strength"] = 25 } } }
		} };
		if (!MainViewModel.DescribeGuideState(0, "opossum", jsonObject2).Contains("已连接 1") || !MainViewModel.DescribeGuideState(3, "opossum", jsonObject2).Contains("A 25") || !MainViewModel.DescribeGuideState(3, "coyote", jsonObject2).Contains("未连接"))
		{
			throw new Exception("Guide must keep device types and calculated values isolated.");
		}
		jsonObject2["runtime"]["output_paused"] = true;
		if (!MainViewModel.DescribeGuideState(3, "opossum", jsonObject2).Contains("暂停"))
		{
			throw new Exception("Paused output must not be reported as active.");
		}
		ViewModel.GuideKind = "opossum";
		await ViewModel.GuideSaveTask;
		ViewModel.GuideActionCommand.Execute(null);
		await Task.Delay(300);
		if (ViewModel.CurrentDevice?.Kind != "opossum" || !(ContentFrame.Content is DevicePage))
		{
			throw new Exception("Guide action must open existing settings for its selected device.");
		}
		await ViewModel.MoveGuideAsync(1);
		await ViewModel.MoveGuideAsync(1);
		ViewModel.GuideAdvancedCommand.Execute(null);
		await Task.Delay(300);
		if (!(ContentFrame.Content is CurvePage) || !ViewModel.GuideVisible)
		{
			throw new Exception("Optional advanced settings must keep the walkthrough visible.");
		}
		await ViewModel.MoveGuideAsync(-1);
		if (ViewModel.GuideStep != 1)
		{
			throw new Exception("Guide Back did not preserve step state.");
		}
		await ViewModel.MoveGuideAsync(1);
		await ViewModel.MoveGuideAsync(1);
		await ViewModel.MoveGuideAsync(1);
		ViewModel.GuideActionCommand.Execute(null);
		await Task.Delay(300);
		Root.UpdateLayout();
		if (!(ContentFrame.Content is GeneralPage) || !Descendants(ContentFrame).OfType<SettingsExpander>().Single((SettingsExpander e) => e.Name == "ChatboxSettings").IsExpanded)
		{
			throw new Exception("Last guide step must link to the existing Chatbox settings.");
		}
		await ViewModel.MoveGuideAsync(1);
		if (ViewModel.GuideVisible)
		{
			throw new Exception("Completed guide did not close.");
		}
		if ((await _client.CallAsync("init"))["data"]["settings"]["general"]["onboarding"]["status"].GetValue<string>() != "completed")
		{
			throw new Exception("Guide completion did not persist.");
		}
		ViewModel.StartGuideCommand.Execute(null);
		await ViewModel.GuideSaveTask;
		await Task.Delay(50);
		if (!ViewModel.GuideVisible || ViewModel.GuideStep != 0)
		{
			throw new Exception("Guide cannot be reopened from the homepage.");
		}
		await ViewModel.FinishGuideAsync("skipped");
		JsonNode jsonNode = (await _client.CallAsync("init"))["data"];
		JsonNode jsonNode2 = jsonNode["settings"].DeepClone();
		jsonNode2["general"].AsObject().Remove("onboarding");
		if (!JsonNode.DeepEquals(beforeBasic, jsonNode["basic"]) || !JsonNode.DeepEquals(beforeSettings, jsonNode2))
		{
			throw new Exception("Guide must never alter device settings or output limits by itself.");
		}
		JsonObject failureInit = (JsonObject)initial.DeepClone();
		failureInit["settings"]["general"]["onboarding"] = new JsonObject
		{
			["status"] = "pending",
			["step"] = 2,
			["device"] = "coyote"
		};
		bool savedChannels = false;
		MainViewModel failing = new MainViewModel(_client, (string method, JsonObject? payload) =>
		{
			switch (method)
			{
			case "init":
				return Task.FromResult(new JsonObject { ["data"] = failureInit.DeepClone() });
			case "set_onboarding":
				return Task.FromException<JsonObject>(new IOException("test progress write failure"));
			case "save":
				savedChannels = true;
				break;
			}
			return Task.FromResult(new JsonObject());
		});
		await failing.InitializeAsync();
		try
		{
			await failing.FinishGuideAsync("skipped");
			throw new Exception("Progress write failure must surface.");
		}
		catch (IOException)
		{
		}
		if (!failing.GuideVisible)
		{
			throw new Exception("Failed progress write must not pretend the guide was dismissed.");
		}
		failing.Devices[0].Channels[0].Limit = "51";
		await failing.FlushSettingsAsync();
		if (!savedChannels)
		{
			throw new Exception("A guide preference failure must not block ordinary channel saves.");
		}
		Navigation.SelectedItem = Navigation.MenuItems[1];
		Navigation.SelectedItem = Navigation.MenuItems[0];
		await Task.Delay(200);
		Root.UpdateLayout();
		_help.Apply(Root);
		if (GuidePanel.ActualHeight > 1.0)
		{
			throw new Exception("Closed guide must not reserve content height.");
		}
		SettingsCard settingsCard = Descendants(ContentFrame).OfType<SettingsCard>().Single((SettingsCard c) => object.Equals(c.Header, "设备连接"));
		if (settingsCard.Description != null || !SettingsHelpManager.Describe(settingsCard).Contains("无需 OSC 分流") || !(ToolTipService.GetToolTip(settingsCard) is Microsoft.UI.Xaml.Controls.ToolTip))
		{
			throw new Exception("Connection description must live in its one-sentence tooltip.");
		}
	}

	private async Task VerifyChatboxOptionsAsync()
	{
		Navigation.SelectedItem = Navigation.MenuItems[0];
		await Task.Delay(150);
		Root.UpdateLayout();
		if (AppTitleBar.IconSource != null)
		{
			throw new Exception("The title bar must not display an application icon.");
		}
		if (!File.Exists(System.IO.Path.Combine(AppContext.BaseDirectory, "Assets", "neko-vrc.ico")) || !File.Exists(System.IO.Path.Combine(AppContext.BaseDirectory, "Assets", "neko-vrc.png")))
		{
			throw new Exception("New icon resources missing.");
		}
		SettingsExpander expander = Descendants(ContentFrame).OfType<SettingsExpander>().Single((SettingsExpander e) => e.Name == "ChatboxSettings");
		if (expander.IsExpanded || expander.Items.Count != 5)
		{
			throw new Exception("Chatbox must default collapsed with five display rows.");
		}
		expander.IsExpanded = true;
		await Task.Delay(180);
		Root.UpdateLayout();
		foreach (ItemsRepeater item in Descendants(expander).OfType<ItemsRepeater>())
		{
			item.VerticalCacheLength = 100.0;
		}
		Root.UpdateLayout();
		_help.Apply(expander);
		ToggleSwitch master = Toggle("启用聊天框显示");
		ToggleSwitch strength = Toggle("强度字符动画");
		ToggleSwitch limits = Toggle("通道强度上限");
		ToggleSwitch waveform = Toggle("当前波形名");
		ToggleSwitch panelButtons = Toggle("面板按键说明");
		ToggleSwitch always = Toggle("无论是否在触发都显示");
		if (Descendants(expander).OfType<Microsoft.UI.Xaml.Controls.ComboBox>().Any() || always.IsOn)
		{
			throw new Exception("Chatbox must remove the reserved dropdown and default always-display off.");
		}
		bool oldMaster = ViewModel.Chatbox;
		bool oldStrength = ViewModel.ChatboxStrength;
		bool oldLimits = ViewModel.ChatboxLimits;
		bool oldAlways = ViewModel.ChatboxAlways;
		bool oldWaveform = ViewModel.ChatboxWaveform;
		bool oldPanelButtons = ViewModel.ChatboxPanelButtons;
		try
		{
			master.IsOn = true;
			(bool, bool)[] array = new (bool, bool)[4]
			{
				(true, false),
				(false, true),
				(true, true),
				(false, false)
			};
			for (int num = 0; num < array.Length; num++)
			{
				(bool, bool) pair = array[num];
				(strength.IsOn, limits.IsOn) = pair;
				await ViewModel.PendingApplyTask;
				JsonNode jsonNode = (await _client.CallAsync("init"))["data"]["settings"]["chatbox"];
				if (!jsonNode["enable"].GetValue<bool>() || jsonNode["show_strength_animation"].GetValue<bool>() != pair.Item1 || jsonNode["show_channel_limits"].GetValue<bool>() != pair.Item2)
				{
					throw new Exception("Chatbox display options did not save independently without Apply.");
				}
			}
			bool[] array2 = new bool[2] { true, false };
			foreach (bool value in array2)
			{
				panelButtons.IsOn = value;
				await ViewModel.PendingApplyTask;
				bool flag = ViewModel.ChatboxPanelButtons != value;
				if (!flag)
				{
					flag = (await _client.CallAsync("init"))["data"]["settings"]["chatbox"]["show_panel_buttons"].GetValue<bool>() != value;
				}
				if (flag)
				{
					throw new Exception("Panel legend toggle must apply and persist immediately.");
				}
				waveform.IsOn = value;
				await ViewModel.PendingApplyTask;
				flag = ViewModel.ChatboxWaveform != value;
				if (!flag)
				{
					flag = (await _client.CallAsync("init"))["data"]["settings"]["chatbox"]["show_waveform_name"].GetValue<bool>() != value;
				}
				if (flag)
				{
					throw new Exception("Waveform display toggle must apply and persist immediately.");
				}
				always.IsOn = value;
				await ViewModel.PendingApplyTask;
				flag = ViewModel.ChatboxAlways != value;
				if (!flag)
				{
					flag = (await _client.CallAsync("init"))["data"]["settings"]["chatbox"]["show_when_idle"].GetValue<bool>() != value;
				}
				if (flag)
				{
					throw new Exception("Always-display toggle must apply and persist immediately.");
				}
			}
			strength.IsOn = true;
			limits.IsOn = true;
			Root.UpdateLayout();
			await Task.Delay(200);
			Microsoft.UI.Xaml.Media.Brush background = Root.Background;
			Root.Background = new SolidColorBrush((Root.ActualTheme == ElementTheme.Dark) ? Windows.UI.Color.FromArgb(byte.MaxValue, 32, 32, 32) : Windows.UI.Color.FromArgb(byte.MaxValue, 243, 243, 243));
			await CaptureAsync("chatbox-options-expanded");
			Root.Background = background;
			master.IsOn = false;
			Root.UpdateLayout();
			if (strength.IsEnabled || limits.IsEnabled || always.IsEnabled || waveform.IsEnabled || panelButtons.IsEnabled)
			{
				throw new Exception("Chatbox master off must disable child options.");
			}
			strength.StartBringIntoView();
			await Task.Delay(200);
			Root.UpdateLayout();
			Windows.Foundation.Point point = strength.TransformToVisual(Root).TransformPoint(new Windows.Foundation.Point(strength.ActualWidth / 2.0, strength.ActualHeight / 2.0));
			_help.HoverAt(point);
			await Task.Delay(700);
			if (!_help.DisabledTipOpen || !_help.DisabledTipText.Contains("先"))
			{
				throw new Exception($"Disabled settings must expose a native tooltip explaining their prerequisite: {_help.HoverState}, point={point}.");
			}
			await CaptureAsync("help-disabled-chatbox");
			_help.Close();
			master.IsOn = true;
			Root.UpdateLayout();
			strength.Focus(FocusState.Keyboard);
			await Task.Delay(100);
			if (!(ToolTipService.GetToolTip(strength) is Microsoft.UI.Xaml.Controls.ToolTip { IsOpen: not false }))
			{
				throw new Exception("Keyboard focus must expose option help.");
			}
			master.Focus(FocusState.Programmatic);
			await Task.Delay(250);
			if (ToolTipService.GetToolTip(strength) is Microsoft.UI.Xaml.Controls.ToolTip { IsOpen: not false })
			{
				throw new Exception("Leaving keyboard focus must close the option tooltip.");
			}
		}
		finally
		{
			ViewModel.Chatbox = oldMaster;
			ViewModel.ChatboxStrength = oldStrength;
			ViewModel.ChatboxLimits = oldLimits;
			ViewModel.ChatboxAlways = oldAlways;
			ViewModel.ChatboxWaveform = oldWaveform;
			ViewModel.ChatboxPanelButtons = oldPanelButtons;
			await ViewModel.FlushSettingsAsync();
			expander.IsExpanded = false;
		}
		ToggleSwitch Toggle(string name)
		{
			return Descendants(expander).OfType<ToggleSwitch>().Single((ToggleSwitch t) => AutomationProperties.GetName(t) == name);
		}
	}

	private async Task VerifySteamVRRollbackAsync()
	{
		JsonObject initial = (JsonObject)(await _client.CallAsync("init")).DeepClone();
		initial["data"]["settings"]["general"]["steamvr_auto_start"] = false;
		int saves = 0;
		string lastError = "";
		MainViewModel isolated = new MainViewModel(_client, (string method, JsonObject? data) =>
		{
			if (method == "init")
			{
				return Task.FromResult((JsonObject)initial.DeepClone());
			}
			if (method == "save")
			{
				saves++;
				if (data["settings"]["general"]["steamvr_auto_start"].GetValue<bool>())
				{
					return Task.FromException<JsonObject>(new IOException("模拟 SteamVR 保存失败"));
				}
			}
			return Task.FromResult(new JsonObject());
		});
		isolated.OperationError += (string message) =>
		{
			lastError = message;
		};
		await isolated.InitializeAsync();
		saves = 0;
		Navigation.SelectedItem = Navigation.MenuItems[0];
		await Task.Delay(100);
		Root.UpdateLayout();
		Page page = (Page)ContentFrame.Content;
		object previousContext = page.DataContext;
		try
		{
			page.DataContext = isolated;
			await Task.Delay(50);
			Root.UpdateLayout();
			ToggleSwitch toggle = Descendants(page).OfType<ToggleSwitch>().Single((ToggleSwitch t) => AutomationProperties.GetName(t) == "跟随 SteamVR 启动");
			toggle.IsOn = true;
			await isolated.PendingApplyTask;
			await Task.Delay(150);
			if (toggle.IsOn || isolated.SteamVR || saves != 1 || !lastError.Contains("保存失败"))
			{
				throw new Exception($"SteamVR failed enable must revert the visible toggle without retrying: toggle={toggle.IsOn}, model={isolated.SteamVR}, saves={saves}, error={lastError}, bound={toggle.DataContext == isolated}.");
			}
			isolated.Background = !isolated.Background;
			await isolated.PendingApplyTask;
			if (isolated.SteamVR || saves != 2)
			{
				throw new Exception("A later unrelated edit retried the rejected SteamVR enable.");
			}
			ChannelViewModel channel = isolated.Devices[0].Channels[0];
			string limit = channel.Limit;
			channel.Limit = "";
			toggle.IsOn = true;
			await isolated.PendingApplyTask;
			if (toggle.IsOn || isolated.SteamVR)
			{
				throw new Exception("Local validation failure did not revert the SteamVR toggle.");
			}
			channel.Limit = limit;
			await isolated.PendingApplyTask;
		}
		finally
		{
			page.DataContext = previousContext;
			Root.UpdateLayout();
		}
	}

	private async Task VerifyPanelDropdownLayoutAsync()
	{
		List<object> records = new List<object>();
		List<string> failures = new List<string>();
		ElementTheme[] array = new ElementTheme[2]
		{
			ElementTheme.Light,
			ElementTheme.Dark
		};
		for (int i = 0; i < array.Length; i++)
		{
			ElementTheme theme = array[i];
			Root.RequestedTheme = theme;
			foreach (DeviceViewModel device in ViewModel.Devices)
			{
				ChannelViewModel channel = device.Channels[0];
				string[] saved = channel.PanelButtons.Select((PanelButtonViewModel b) => b.Choice).ToArray();
				Navigation.SelectedItem = Navigation.MenuItems.OfType<NavigationViewItem>().Single((NavigationViewItem navigationViewItem) => object.Equals(navigationViewItem.Tag, device.Kind));
				OpenParametersPage(channel);
				await Task.Delay(150);
				Root.UpdateLayout();
				SettingsExpander panel = Descendants(ContentFrame).OfType<SettingsExpander>().Single((SettingsExpander p) => p.Name == "PanelSettings");
				panel.IsExpanded = true;
				await Task.Delay(120);
				foreach (ItemsRepeater item in Descendants(panel).OfType<ItemsRepeater>())
				{
					item.VerticalCacheLength = 100.0;
				}
				Root.UpdateLayout();
				string id = channel.PanelButtonChoices.OrderByDescending((Zone c) => c.Name.Length).First().Id;
				foreach (PanelButtonViewModel panelButton in channel.PanelButtons)
				{
					panelButton.Choice = id;
				}
				int[] array2 = new int[3] { 880, 940, 1280 };
				foreach (int width in array2)
				{
					bool[] array3 = new bool[2] { true, false };
					foreach (bool openPane in array3)
					{
						double rasterizationScale = Root.XamlRoot.RasterizationScale;
						AppWindow.Resize(new SizeInt32((int)Math.Ceiling((double)width * rasterizationScale), (int)Math.Ceiling(640.0 * rasterizationScale)));
						Navigation.IsPaneOpen = openPane;
						await Task.Delay(200);
						Root.UpdateLayout();
						foreach (ItemsRepeater item2 in Descendants(panel).OfType<ItemsRepeater>())
						{
							item2.VerticalCacheLength = 100.0;
						}
						Root.UpdateLayout();
						Microsoft.UI.Xaml.Controls.ComboBox[] array4 = Descendants(panel).OfType<Microsoft.UI.Xaml.Controls.ComboBox>().ToArray();
						if (array4.Length != 15)
						{
							throw new Exception("All fifteen panel mappings must be realized.");
						}
						Microsoft.UI.Xaml.Controls.ComboBox[] array5 = array4;
						foreach (Microsoft.UI.Xaml.Controls.ComboBox box in array5)
						{
							FrameworkElement frameworkElement = (FrameworkElement)VisualTreeHelper.GetParent(box);
							Grid grid = (Grid)VisualTreeHelper.GetParent(frameworkElement);
							int column = Grid.GetColumn(frameworkElement);
							double num4 = grid.ColumnDefinitions.Take(column).Sum((ColumnDefinition c) => c.ActualWidth) + (double)column * grid.ColumnSpacing;
							double num5 = num4 + grid.ColumnDefinitions[column].ActualWidth;
							double x = box.TransformToVisual(grid).TransformPoint(default).X;
							double num6 = x + box.ActualWidth;
							FrameworkElement frameworkElement2 = Descendants(box).OfType<FrameworkElement>().FirstOrDefault((FrameworkElement e) => e.Name == "DropDownGlyph");
							double num7 = ((frameworkElement2 == null) ? 0.0 : (frameworkElement2.TransformToVisual(grid).TransformPoint(default).X + frameworkElement2.ActualWidth));
							double num8 = box.TransformToVisual(ContentFrame).TransformPoint(default).X + box.ActualWidth;
							TextBlock textBlock = Descendants(box).OfType<TextBlock>().FirstOrDefault((TextBlock t) => t.Text == ((Zone)box.SelectedItem).Name);
							bool flag = x < num4 - 1.0 || num6 > num5 + 1.0 || num6 > grid.ActualWidth + 1.0 || num7 > num5 + 1.0 || num8 > ContentFrame.ActualWidth + 1.0;
							if (frameworkElement2 == null || frameworkElement2.ActualWidth <= 0.0 || textBlock == null || textBlock.TextTrimming != TextTrimming.CharacterEllipsis || textBlock.TransformToVisual(box).TransformPoint(default).X + textBlock.ActualWidth > box.ActualWidth + 1.0)
							{
								failures.Add($"{theme}/{device.Kind}/{width}/{AutomationProperties.GetName(box)}: arrow={frameworkElement2?.Name}/{frameworkElement2?.ActualWidth}, selected={textBlock?.Text}, trimming={textBlock?.TextTrimming}, selectedWidth={textBlock?.ActualWidth}, boxWidth={box.ActualWidth}");
							}
							records.Add(new
							{
								theme = theme.ToString(),
								device = device.Kind,
								width = width,
								openPane = openPane,
								name = AutomationProperties.GetName(box),
								column = column,
								start = num4,
								end = num5,
								left = x,
								right = num6,
								actualWidth = box.ActualWidth,
								minWidth = box.MinWidth,
								rowWidth = grid.ActualWidth,
								arrowRight = num7,
								pageRight = num8,
								pageWidth = ContentFrame.ActualWidth,
								actualPaneOpen = Navigation.IsPaneOpen,
								selectedTrimmed = textBlock?.IsTextTrimmed,
								overflow = flag
							});
							if (flag)
							{
								failures.Add($"{theme}/{device.Kind}/{width}/pane={openPane}/{AutomationProperties.GetName(box)}: {x:0.##}..{num6:0.##} vs column {num4:0.##}..{num5:0.##}");
							}
						}
						if ((theme == ElementTheme.Light && width == 940) & openPane)
						{
							panel.StartBringIntoView(new BringIntoViewOptions
							{
								AnimationDesired = false
							});
							await Task.Delay(100);
							Microsoft.UI.Xaml.Media.Brush background = Root.Background;
							Root.Background = new SolidColorBrush(Windows.UI.Color.FromArgb(byte.MaxValue, 243, 243, 243));
							await CaptureAsync("panel-layout-" + device.Kind);
							Root.Background = background;
						}
					}
				}
				Descendants(panel).OfType<Microsoft.UI.Xaml.Controls.ComboBox>().Single((Microsoft.UI.Xaml.Controls.ComboBox c) => AutomationProperties.GetName(c) == "面板按钮 15").SelectedValue = "action:fire";
				if (channel.PanelButtons[14].Choice != "action:fire")
				{
					throw new Exception("Panel choice binding was broken by the layout change.");
				}
				await ViewModel.FlushSettingsAsync();
				if ((await _client.CallAsync("init"))["data"]["basic"]["dglab3"][device.Kind][channel.Key]["panel_buttons"]["15"]["action"].GetValue<string>() != "fire")
				{
					throw new Exception("Panel choice no longer saves immediately.");
				}
				for (int num9 = 0; num9 < saved.Length; num9++)
				{
					channel.PanelButtons[num9].Choice = saved[num9];
				}
				await ViewModel.FlushSettingsAsync();
				NavigateBreadcrumb(0);
			}
		}
		File.WriteAllText(System.IO.Path.Combine(App.TestDirectory, "panel-layout-metrics.json"), JsonSerializer.Serialize(records));
		if (failures.Count > 0)
		{
			throw new Exception("Panel dropdowns extend outside their columns: " + string.Join("; ", failures.Take(6)));
		}
	}

	private async Task VerifyPlaybackSettingsAsync()
	{
		foreach (DeviceViewModel device in ViewModel.Devices)
		{
			foreach (ChannelViewModel channel in device.Channels)
			{
				(JsonObject, JsonObject) tuple = channel.Export();
				ChannelViewModel backup = new ChannelViewModel(channel.Name.Substring(0, 1), device.Kind, tuple.Item1, tuple.Item2, new JsonArray(((IEnumerable<string>)channel.Waveforms).Select((Func<string, JsonNode>)((string w) => JsonValue.Create(w))).ToArray()));
				Navigation.SelectedItem = Navigation.MenuItems.OfType<NavigationViewItem>().Single((NavigationViewItem i) => object.Equals(i.Tag, device.Kind));
				OpenPlaybackPage(channel);
				await Task.Delay(150);
				Root.UpdateLayout();
				if (!(ContentFrame.Content is PlaybackPage) || channel.PlaybackMode != "fixed")
				{
					throw new Exception("Fixed waveform must remain the default subpage mode.");
				}
				Descendants(ContentFrame).OfType<Microsoft.UI.Xaml.Controls.ComboBox>().Single((Microsoft.UI.Xaml.Controls.ComboBox b) => AutomationProperties.GetName(b) == "波形播放模式").SelectedValue = "playlist";
				await Task.Delay(150);
				Root.UpdateLayout();
				if (!channel.Playlist.Select((PlaylistEntry p) => p.Id).SequenceEqual(channel.Waveforms) || channel.PlaylistDuration != 30.0)
				{
					throw new Exception("Initial playlist must match this device's ordinary waveform order with thirty-second durations.");
				}
				PlaylistEntry first = channel.Playlist[0];
				Slider slider = Descendants(ContentFrame).OfType<Slider>().Single();
				slider.Value = 10.0;
				if (channel.PlaylistDuration != 10.0 || slider.Minimum != 10.0 || slider.Maximum != 300.0)
				{
					var binding = slider.GetBindingExpression(Microsoft.UI.Xaml.Controls.Primitives.RangeBase.ValueProperty);
                    throw new Exception($"Shared duration slider bounds/binding failed: model={channel.PlaylistDuration}, value={slider.Value}, minimum={slider.Minimum}, maximum={slider.Maximum}, mode={binding?.ParentBinding.Mode}, trigger={binding?.ParentBinding.UpdateSourceTrigger}, source={binding?.DataItem?.GetType().FullName}.");
				}
				slider.Value = 300.0;
				if (channel.PlaylistDuration != 300.0)
				{
					throw new Exception("Five-minute shared duration failed.");
				}
				slider.Value = 30.0;
				ToggleButton order = Descendants(ContentFrame).OfType<ToggleButton>().Single();
				SymbolIcon symbolIcon = Descendants(order).OfType<SymbolIcon>().Single();
				order.IsChecked = false;
				if (symbolIcon.Symbol != Symbol.RepeatAll || channel.PlaybackOrder != "sequential")
				{
					throw new Exception("Sequential playback must use the repeat-all icon.");
				}
				order.IsChecked = true;
				if (symbolIcon.Symbol != Symbol.Shuffle || channel.PlaybackOrder != "random")
				{
					throw new Exception("Random playback must use the shuffle icon.");
				}
				if (channel.Playlist.Count > 1)
				{
					PlaylistEntry playlistEntry = channel.Playlist.Last();
					channel.RemovePlaylist(playlistEntry);
					channel.AddPlaylist(playlistEntry.Id);
				}
				await ViewModel.FlushSettingsAsync();
				JsonNode jsonNode = (await _client.CallAsync("init"))["data"]["basic"]["dglab3"][device.Kind][channel.Key]["waveform_playback"];
				if (jsonNode["mode"].GetValue<string>() != "playlist" || jsonNode["order"].GetValue<string>() != "random" || jsonNode["duration_seconds"].GetValue<int>() != 30 || jsonNode["items"].AsArray().Count != channel.Playlist.Count || jsonNode["items"].AsArray().Any((JsonNode jsonNode3) => jsonNode3?["seconds"] != null))
				{
					throw new Exception("Playlist mode, order and contents must persist immediately.");
				}
				await ViewModel.PlayWaveformAsync(channel, first.Id);
				JsonNode jsonNode2 = (await _client.CallAsync("snapshot"))["data"]["runtime"]["device_channels"][device.Kind][channel.Name.Substring(0, 1)];
				if (jsonNode2["waveform_playback"]["id"].GetValue<string>() != first.Id || jsonNode2["calculated_strength"].GetValue<double>() != 0.0)
				{
					throw new Exception("Immediate waveform selection must not synthesize intensity.");
				}
				PlaybackPage page = (PlaybackPage)ContentFrame.Content;
				if (channel.Playlist.Count > 1)
				{
					await page.StepAsync(1);
					if (channel.CurrentWaveformId != channel.Playlist[1].Id)
					{
						throw new Exception("Next transport control failed.");
					}
					await page.StepAsync(-1);
					if (channel.CurrentWaveformId != first.Id)
					{
						throw new Exception("Previous transport control failed.");
					}
				}
				Microsoft.UI.Xaml.Media.Brush oldBackground = Root.Background;
				Root.Background = new SolidColorBrush((Root.ActualTheme == ElementTheme.Dark) ? Windows.UI.Color.FromArgb(byte.MaxValue, 32, 32, 32) : Windows.UI.Color.FromArgb(byte.MaxValue, 243, 243, 243));
				if (device.Kind == "coyote" && channel.Name.StartsWith("A"))
				{
					order.IsChecked = false;
					await CaptureAsync("playback-order-sequential");
					order.IsChecked = true;
				}
				await CaptureAsync("playback-" + device.Kind + "-" + channel.Key);
				Root.Background = oldBackground;
				PlaylistEntry[] array = channel.Playlist.ToArray();
				foreach (PlaylistEntry item in array)
				{
					channel.RemovePlaylist(item);
				}
				await ViewModel.FlushSettingsAsync();
				JsonObject item2 = channel.Export().basic;
				if (new ChannelViewModel(channel.Name.Substring(0, 1), device.Kind, item2, channel.Export().runtime, new JsonArray(((IEnumerable<string>)channel.Waveforms).Select((Func<string, JsonNode>)((string w) => JsonValue.Create(w))).ToArray())).Playlist.Count != 0)
				{
					throw new Exception("Deleted playlist entries must not reappear after reload.");
				}
				channel.CopySettingsFrom(backup);
				await ViewModel.FlushSettingsAsync();
				NavigateBreadcrumb(0);
				if (!(ContentFrame.Content is DevicePage))
				{
					throw new Exception("Playback parent breadcrumb must return to this device.");
				}
			}
		}
	}

	private async Task VerifyResponseStyleAsync()
	{
		ElementTheme themeBefore = Root.RequestedTheme;
		SizeInt32 sizeBefore = AppWindow.Size;
		ElementTheme[] array = new ElementTheme[2]
		{
			ElementTheme.Light,
			ElementTheme.Dark
		};
		foreach (ElementTheme theme in array)
		{
			Root.RequestedTheme = theme;
			foreach (DeviceViewModel device in ViewModel.Devices)
			{
				foreach (ChannelViewModel channel in device.Channels)
				{
					(JsonObject, JsonObject) tuple = channel.Export();
					ChannelViewModel backup = new ChannelViewModel(channel.Name.Substring(0, 1), device.Kind, tuple.Item1, tuple.Item2, new JsonArray(((IEnumerable<string>)channel.Waveforms).Select((Func<string, JsonNode>)((string w) => JsonValue.Create(w))).ToArray()));
					Navigation.SelectedItem = Navigation.MenuItems.OfType<NavigationViewItem>().Single((NavigationViewItem navigationViewItem) => object.Equals(navigationViewItem.Tag, device.Kind));
					OpenCurvePage(channel);
					await Task.Delay(200);
					Root.UpdateLayout();
					DepthCurveEditor editor = Descendants(ContentFrame).OfType<DepthCurveEditor>().Single();
					if (!(ContentFrame.Content is CurvePage) || Descendants(editor).OfType<Expander>().Any() || Descendants(editor).OfType<SettingsExpander>().Any())
					{
						throw new Exception("Response settings must be visible without an expander.");
					}
					SettingsCard[] cards = (from c in Descendants(editor).OfType<SettingsCard>()
						where c.Header is string
						select c).ToArray();
					Slider[] sliders = Descendants(editor).OfType<Slider>().ToArray();
					RangeSlider[] ranges = Descendants(editor).OfType<RangeSlider>().ToArray();
					if (cards.Length != 5 || sliders.Length != 3 || ranges.Length != 2 || Descendants(editor).OfType<NumberBox>().Any() || Descendants(editor).OfType<Microsoft.UI.Xaml.Controls.TextBox>().Any() || !editor.ResponsePreviewRunning)
					{
						throw new Exception("Response must have three single sliders, two range sliders, and no input boxes.");
					}
					Slider slider = sliders.Single((Slider s) => Name(s) == "上升时间（秒）");
					slider.Value = 0.45;
					if (Math.Abs(channel.RiseTime - 0.45) > 0.001 || !channel.RiseTimeLabel.Contains("0.45"))
					{
						throw new Exception("Response slider must update the value and read-only label.");
					}
					channel.RiseTime = 0.37;
					if (Math.Abs(channel.RiseTime - 0.37) > 0.001 || Math.Abs(slider.Value - 0.37) > 0.001)
					{
						throw new Exception("Existing response precision must survive slider binding.");
					}
					RangeSlider rangeSlider = ranges.Single((RangeSlider s) => Name(s) == "加成频率区间");
					RangeSlider rangeSlider2 = ranges.Single((RangeSlider s) => Name(s) == "行程范围区间");
					rangeSlider.SimulateDrag(lower: true, TrackWidth(rangeSlider) * 0.03);
					rangeSlider.SimulateDrag(lower: false, TrackWidth(rangeSlider) * 0.07);
					if (Math.Abs(channel.FrequencyStart - 1.3) > 0.001 || Math.Abs(channel.FrequencyFull - 2.7) > 0.001)
					{
						throw new Exception("Frequency thumbs must support fractional Hz and both live bindings.");
					}
					rangeSlider.SimulateDrag(lower: true, 10000.0);
					if (rangeSlider.UpperValue - rangeSlider.LowerValue < 0.0999)
					{
						throw new Exception("Frequency endpoints must not meet or cross.");
					}
					rangeSlider.SimulateDrag(lower: false, 10000.0);
					if (rangeSlider.UpperValue != 10.0)
					{
						throw new Exception("Frequency upper thumb must stop at 10 Hz.");
					}
					rangeSlider.SimulateDrag(lower: true, -10000.0);
					rangeSlider.SimulateDrag(lower: false, -10000.0);
					if (rangeSlider.LowerValue != 0.0 || rangeSlider.UpperValue <= rangeSlider.LowerValue)
					{
						throw new Exception("Frequency lower boundary must remain valid.");
					}
					rangeSlider.UpperValue = 2.7;
					rangeSlider.LowerValue = 1.3;
					rangeSlider2.SimulateDrag(lower: true, TrackWidth(rangeSlider2) * 0.1);
					rangeSlider2.SimulateDrag(lower: false, TrackWidth(rangeSlider2) * 0.2);
					if (channel.StrokeStart != 20.0 || channel.StrokeFull != 60.0)
					{
						throw new Exception("Both stroke endpoint bindings must update live.");
					}
					rangeSlider2.SimulateDrag(lower: true, 10000.0);
					if (rangeSlider2.UpperValue - rangeSlider2.LowerValue < 1.0)
					{
						throw new Exception("Stroke endpoints must not meet or cross.");
					}
					rangeSlider2.LowerValue = 20.0;
					if (!((Microsoft.UI.Xaml.Controls.ToolTip)ToolTipService.GetToolTip(Descendants(rangeSlider).OfType<Thumb>().Single((Thumb t) => t.Name == "LowThumb"))).Content.ToString().Contains("起点 1.3 Hz"))
					{
						throw new Exception("Range tooltips must identify the endpoint and fractional units.");
					}
					sliders.Single((Slider s) => Name(s) == "最大加成（%）").Value = 100.0;
					await ViewModel.FlushSettingsAsync();
					JsonNode jsonNode = (await _client.CallAsync("init"))["data"]["basic"]["dglab3"][device.Kind][channel.Key]["response"];
					if (Math.Abs(jsonNode["rise_time"].GetValue<double>() - 0.37) > 0.001 || jsonNode["boost_percent"].GetValue<double>() != 100.0 || Math.Abs(jsonNode["frequency_start"].GetValue<double>() - 1.3) > 0.001 || Math.Abs(jsonNode["frequency_full"].GetValue<double>() - 2.7) > 0.001 || jsonNode["stroke_start"].GetValue<double>() != 0.2 || jsonNode["stroke_full"].GetValue<double>() != 0.6)
					{
						throw new Exception("Response values must persist immediately without losing precision.");
					}
					PointInt32 position = AppWindow.Position;
					((IInvokeProvider)new ButtonAutomationPeer(Descendants(editor).OfType<Microsoft.UI.Xaml.Controls.Button>().Single((Microsoft.UI.Xaml.Controls.Button b) => Name(b) == "恢复默认响应")).GetPattern(PatternInterface.Invoke)).Invoke();
					await Task.Delay(100);
					Root.UpdateLayout();
					if (channel.RiseTime != 0.3 || channel.FallTime != 0.3 || channel.BoostPercent != 10.0 || channel.FrequencyStart != 1.0 || channel.FrequencyFull != 2.0 || channel.StrokeStart != 10.0 || channel.StrokeFull != 40.0)
					{
						throw new Exception("Restore response defaults must retain the existing algorithm defaults.");
					}
					if (AppWindow.Position.X != position.X || AppWindow.Position.Y != position.Y)
					{
						throw new Exception("Editing the response must not move the window.");
					}
					Canvas canvas = Descendants(editor).OfType<Canvas>().Single((Canvas c) => c.Name == "ResponsePlot");
					if (canvas.Children.Count != 3 || canvas.ActualWidth <= 0.0)
					{
						throw new Exception("Response preview did not render target/output/cursor.");
					}
					int[] array2 = new int[2] { 940, 880 };
					foreach (int num2 in array2)
					{
						double rasterizationScale = Root.XamlRoot.RasterizationScale;
						AppWindow.Resize(new SizeInt32((int)Math.Ceiling((double)num2 * rasterizationScale), (int)Math.Ceiling(640.0 * rasterizationScale)));
						await Task.Delay(100);
						Root.UpdateLayout();
						double[] lefts = (from s in sliders.Cast<FrameworkElement>().Concat(ranges)
							select s.TransformToVisual(editor).TransformPoint(default).X).ToArray();
						if (lefts.Any((double x) => Math.Abs(x - lefts[0]) > 1.0))
						{
							throw new Exception("Response slider left edges must align.");
						}
						if (cards.Any((SettingsCard c) => c.ActualWidth > editor.ActualWidth + 1.0 || c.ActualWidth < editor.ActualWidth - 1.0))
						{
							throw new Exception("Response rows must fill the page at the minimum window width.");
						}
						if (sliders.Cast<FrameworkElement>().Concat(ranges).Any((FrameworkElement b) => b.TransformToVisual(editor).TransformPoint(default).X + b.ActualWidth > editor.ActualWidth + 1.0))
						{
							throw new Exception("Response sliders extend outside the page.");
						}
					}
					_help.Apply(editor);
					if (cards.Any((SettingsCard c) => string.IsNullOrEmpty(AutomationProperties.GetHelpText(c))))
					{
						throw new Exception("Every response setting needs its existing hover help.");
					}
					if (device.Kind == "coyote" && channel.Name.StartsWith("A"))
					{
						Microsoft.UI.Xaml.Media.Brush oldBackground = Root.Background;
						Root.Background = new SolidColorBrush((theme == ElementTheme.Dark) ? Windows.UI.Color.FromArgb(byte.MaxValue, 32, 32, 32) : Windows.UI.Color.FromArgb(byte.MaxValue, 243, 243, 243));
						Descendants(ContentFrame).OfType<ScrollViewer>().Single((ScrollViewer s) => s.Name == "CurveScroll").ChangeView(null, 250.0, null, disableAnimation: true);
						await Task.Delay(80);
						await CaptureAsync($"response-style-{theme}");
						Root.Background = oldBackground;
					}
					channel.CopySettingsFrom(backup);
					await ViewModel.FlushSettingsAsync();
					NavigateBreadcrumb(0);
					await Task.Delay(150);
					if (editor.ResponsePreviewRunning)
					{
						throw new Exception("Response timer must stop when its page is unloaded.");
					}
				}
			}
		}
		Root.RequestedTheme = themeBefore;
		AppWindow.Resize(sizeBefore);
		static string Name(FrameworkElement e)
		{
			return AutomationProperties.GetName(e);
		}
		static double TrackWidth(RangeSlider root)
		{
			return Descendants(root).OfType<Canvas>().Single((Canvas c) => c.Name == "Track").ActualWidth - 18.0;
		}
	}

	private static int FreePort(bool udp = false)
	{
		using Socket socket = new Socket(AddressFamily.InterNetwork, (!udp) ? SocketType.Stream : SocketType.Dgram, udp ? ProtocolType.Udp : ProtocolType.Tcp);
		socket.Bind(new IPEndPoint(IPAddress.Loopback, 0));
		return ((IPEndPoint)socket.LocalEndPoint).Port;
	}

	[DllImport("user32.dll", SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	private static extern bool PostMessageW(nint window, uint message, nint wParam, nint lParam);

	private async Task CaptureAsync(string name, FrameworkElement? element = null)
	{
		RenderTargetBitmap bitmap = new RenderTargetBitmap();
		await bitmap.RenderAsync(element ?? Root);
		IBuffer buffer = await bitmap.GetPixelsAsync();
		byte[] bytes = new byte[buffer.Length];
		using (DataReader dataReader = DataReader.FromBuffer(buffer))
		{
			dataReader.ReadBytes(bytes);
		}
		using IRandomAccessStream stream = await (await (await StorageFolder.GetFolderFromPathAsync(App.TestDirectory)).CreateFileAsync(name + ".png", CreationCollisionOption.ReplaceExisting)).OpenAsync(FileAccessMode.ReadWrite);
		BitmapEncoder bitmapEncoder = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, stream);
		bitmapEncoder.SetPixelData(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied, (uint)bitmap.PixelWidth, (uint)bitmap.PixelHeight, 96.0, 96.0, bytes);
		await bitmapEncoder.FlushAsync();
	}

	private async Task SmokeAsync()
	{
		JsonNode? jsonNode = (await _client.CallAsync("init"))["data"]["settings"]["general"]["game_bridge_enabled"];
		if (jsonNode == null || !jsonNode.GetValue<bool>())
		{
			throw new Exception("World integration must default on.");
		}
		if (Descendants(ContentFrame).OfType<SettingsCard>().Any((SettingsCard c) => object.Equals(c.Header, "麻将世界联动")))
		{
			throw new Exception("World integration master switch must be hidden.");
		}
		await _client.CallAsync("bluetooth_check");
		ViewModel.PrepareSmokePorts(FreePort(), FreePort(), FreePort(), FreePort(udp: true));
		await ViewModel.SaveAsync();
		await ViewModel.DeviceActionAsync("start");
		await ViewModel.PollAsync();
		await VerifyOnboardingAsync();
		await VerifySteamVRPanelAsync();
		if (App.Arguments[0] == "--smoke-panel-layout")
		{
			await VerifyPanelDropdownLayoutAsync();
			File.WriteAllText(System.IO.Path.Combine(App.TestDirectory, "result.txt"), "PASS: fifteen panel dropdown bounds, arrow and selected-text clipping; five-column alignment; long selections; minimum/normal/wide windows; both device kinds, themes and navigation pane states.\n");
			await FinishExitAsync();
			return;
		}
		if (App.Arguments[0] == "--smoke-response-style")
		{
			await VerifyResponseStyleAsync();
			await VerifyPlaybackSettingsAsync();
			File.WriteAllText(System.IO.Path.Combine(App.TestDirectory, "result.txt"), "PASS: always-visible response sliders with no input boxes; paired frequency/stroke ranges, fractional Hz, strict endpoint bounds and unit tooltips; live persistence and reset; four channels and both themes; minimum-width alignment; preview cleanup; native repeat/shuffle icons and playlist controls.\n");
			await FinishExitAsync();
			return;
		}
		if (App.Arguments[0] == "--smoke-channel-modes")
		{
			await VerifyChannelFeatureSyncAsync();
			File.WriteAllText(System.IO.Path.Combine(App.TestDirectory, "result.txt"), "PASS: native channel mode selector; split A/B configuration copy, B editing lock and live persistence; runtime split routing; independent mode unlock; SteamVR B action protection.\n");
			await FinishExitAsync();
			return;
		}
		if (App.Arguments[0] == "--smoke-waveforms")
		{
			await VerifySteamVRRollbackAsync();
			await VerifyWaveformsAsync();
			File.WriteAllText(System.IO.Path.Combine(App.TestDirectory, "result.txt"), "PASS: SteamVR toggle rollback/bindings; native heading alignment/glyph; amplitude and frequency previews; waveform catalog and navigation.\n");
			await FinishExitAsync();
			return;
		}
		string value = (await _client.CallAsync("snapshot"))["data"]["log_path"].GetValue<string>();
		using (FileStream stream = new FileStream(value, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
		{
			using StreamReader streamReader = new StreamReader(stream, Encoding.UTF8);
			string text = streamReader.ReadToEnd();
			if (!text.Contains("强度 device=") || !text.Contains("neko-vrc:") || text.Contains("shocking_vrchat:"))
			{
				throw new Exception("Per-run log file/brand/response persistence failed.");
			}
			if (ViewModel.Logs.Contains(value) || ViewModel.Logs.Split('\n', StringSplitOptions.RemoveEmptyEntries).Any((string line) => !line.Contains("目标 ") || !line.Contains("输出 ") || !line.Contains("反馈 ")))
			{
				throw new Exception("Debug must show target, response output and feedback only.");
			}
		}
		if (MainViewModel.FormatCommunicationLatency(new JsonObject
		{
			["kind"] = "app_ack",
			["milliseconds"] = 12.5
		}) != "App 确认往返 12.5 ms" || MainViewModel.FormatCommunicationLatency(new JsonObject
		{
			["kind"] = "ble_write_response",
			["milliseconds"] = 3.25
		}) != "蓝牙写入 3.25 ms" || MainViewModel.FormatCommunicationLatency(new JsonObject
		{
			["kind"] = "ble_write_enqueue",
			["milliseconds"] = 1.5
		}) != "蓝牙入队 1.5 ms" || MainViewModel.FormatCommunicationLatency(null) != "通信延迟：暂无数据")
		{
			throw new Exception("Connection latency labels must distinguish measured links and missing data.");
		}
		JsonArray qr = (await _client.CallAsync("qr"))["data"]["matrix"].AsArray();
		if (qr.Count < 21 || qr.Any((JsonNode row) => row.AsArray().Count != qr.Count))
		{
			throw new Exception("App QR matrix is invalid.");
		}
		if (ViewModel.Devices.Count != 2 || ViewModel.Devices.Any((DeviceViewModel d) => d.Channels.Count != 2))
		{
			throw new Exception("Four channels were not loaded.");
		}
		if (ViewModel.Devices.Any((DeviceViewModel d) => d.Mode != "bluetooth"))
		{
			throw new Exception("New profiles must default to Bluetooth direct.");
		}
		if (new DeviceViewModel("coyote", ViewModel, new JsonObject
		{
			["mode"] = "app",
			["address"] = "",
			["model"] = "coyote3"
		}).Mode != "app")
		{
			throw new Exception("Saved App mode was overwritten by the new default.");
		}
		foreach (DeviceViewModel device2 in ViewModel.Devices)
		{
			foreach (ChannelViewModel channel2 in device2.Channels)
			{
				if (!channel2.SocketEnabled || !channel2.PlugEnabled || !channel2.ExtraEnabled || channel2.PcsEnabled || channel2.LmsEnabled)
				{
					throw new Exception("Channel defaults are wrong.");
				}
				(JsonObject, JsonObject) tuple = channel2.Export();
				tuple.Item1.Remove("pcs_enabled");
				tuple.Item1.Remove("lms_enabled");
				ChannelViewModel channelViewModel = new ChannelViewModel(channel2.Name.Substring(0, 1), device2.Kind, tuple.Item1, tuple.Item2, new JsonArray(((IEnumerable<string>)channel2.Waveforms).Select((Func<string, JsonNode>)((string w) => JsonValue.Create(w))).ToArray()));
				if (channelViewModel.PcsEnabled || channelViewModel.LmsEnabled)
				{
					throw new Exception("Missing fallback fields must also default off in the frontend.");
				}
			}
		}
		await VerifyChannelFeatureSyncAsync();
		await VerifyPlaybackSettingsAsync();
		if (!ExtendsContentIntoTitleBar || Navigation.GetType() != typeof(NavigationView))
		{
			throw new Exception("Stock WinUI navigation/title bar missing.");
		}
		if (!(AppWindow.Presenter is OverlappedPresenter { PreferredMinimumWidth: var preferredMinimumWidth } overlappedPresenter) || preferredMinimumWidth != (int)Math.Ceiling(880.0 * Root.XamlRoot.RasterizationScale) || overlappedPresenter.PreferredMinimumHeight != (int)Math.Ceiling(640.0 * Root.XamlRoot.RasterizationScale))
		{
			throw new Exception("Native minimum window dimensions are not set.");
		}
		if (ServicePlaybackIcon.Glyph != "\ue769" || PauseButton.IsChecked != true || PauseButton.ActualWidth != 28.0 || PauseButton.ActualHeight != 24.0 || ServicePlaybackIcon.FontSize != 12.0)
		{
			throw new Exception("Service button must match preview's compact native playback icon style.");
		}
		if (ViewModel.StatusLine != ViewModel.Status + " · 等待读取模型 OSC 参数")
		{
			throw new Exception("Waiting hint is not in the global status line.");
		}
		await VerifyChatboxOptionsAsync();
		DeviceViewModel scanDevice = ViewModel.Devices[0];
		string serviceStatus = ViewModel.Status;
		TaskCompletionSource<JsonArray> scanResult = new TaskCompletionSource<JsonArray>();
		Task task = scanDevice.ScanAsync(() => scanResult.Task);
		if (scanDevice.ScanStatus != "扫描蓝牙设备…" || ViewModel.Status != serviceStatus)
		{
			throw new Exception("Scan status replaced service status.");
		}
		scanResult.SetResult(new JsonArray((JsonNode)new JsonObject
		{
			["device_kind"] = "coyote",
			["address"] = "00:00:00:00:00:01",
			["name"] = "测试郊狼",
			["model"] = "coyote3"
		}));
		await task;
		if (scanDevice.Devices.Count != 1 || ViewModel.Status != serviceStatus)
		{
			throw new Exception("Scan results were not isolated.");
		}
		await scanDevice.ScanAsync(() => Task.FromException<JsonArray>(new Exception("测试错误")));
		if (scanDevice.ScanStatus != "扫描失败：测试错误" || ViewModel.Status != serviceStatus)
		{
			throw new Exception("Scan failure replaced service status.");
		}
		JsonObject jsonObject = new JsonObject { ["avatar_name"] = "WinUI 3 测试 Avatar" };
		InlineArray2<JsonNode> buffer = default;
		buffer[0] = new JsonObject
		{
			["zone_id"] = "Socket_One",
			["label"] = "Socket 部位一"
		};
		buffer[1] = new JsonObject
		{
			["zone_id"] = "Socket_Two",
			["label"] = "Socket 部位二"
		};
		jsonObject["sockets"] = new JsonArray(buffer);
		jsonObject["plugs"] = new JsonArray((JsonNode)new JsonObject
		{
			["zone_id"] = "Plug_One",
			["label"] = "Plug 部位一"
		});
		JsonObject catalog = jsonObject;
		JsonObject jsonObject2 = new JsonObject();
		string[] array = new string[2] { "coyote", "opossum" };
		foreach (string propertyName in array)
		{
			JsonObject jsonObject3 = new JsonObject();
			string[] array2 = new string[2] { "A", "B" };
			foreach (string text2 in array2)
			{
				JsonObject jsonObject4 = new JsonObject
				{
					["strength_percentage"] = 0.5,
					["calculated_strength"] = 35.0,
					["upper_strength"] = 70,
					["output_strength"] = 35.0,
					["target_strength"] = 35.0,
					["trigger_type"] = ((text2 == "A") ? "sps_socket" : "lms")
				};
				InlineArray4<JsonNode> buffer2 = default;
				buffer2[0] = 100;
				buffer2[1] = 0;
				buffer2[2] = 100;
				buffer2[3] = 0;
				jsonObject4["sent_strengths"] = new JsonArray(buffer2);
				jsonObject3[text2] = jsonObject4;
			}
			jsonObject2[propertyName] = jsonObject3;
		}
		JsonObject jsonObject5 = new JsonObject
		{
			["service"] = "running",
			["avatar"] = catalog.DeepClone()
		};
		JsonObject jsonObject6 = new JsonObject { ["device_channels"] = jsonObject2 };
		InlineArray2<JsonNode> buffer3 = default;
		buffer3[0] = new JsonObject
		{
			["device_kind"] = "coyote",
			["device_name"] = "测试郊狼",
			["transport"] = "bluetooth",
			["communication_latency"] = new JsonObject
			{
				["kind"] = "ble_write_response",
				["milliseconds"] = 3.25
			}
		};
		buffer3[1] = new JsonObject
		{
			["device_kind"] = "opossum",
			["device_name"] = "测试负鼠",
			["transport"] = "app",
			["communication_latency"] = new JsonObject
			{
				["kind"] = "app_ack",
				["milliseconds"] = 12.5
			}
		};
		jsonObject6["devices"] = new JsonArray(buffer3);
		jsonObject5["runtime"] = jsonObject6;
		JsonObject testState = jsonObject5;
		JsonObject jsonObject7 = testState.DeepClone().AsObject();
		jsonObject7["runtime"]["devices"][0]["output_feedback"] = new JsonObject { ["A"] = new JsonObject { ["fault"] = "fixture feedback timeout" } };
		jsonObject7["runtime"]["device_channels"]["coyote"]["A"]["feedback_fault"] = "fixture feedback timeout";
		jsonObject7["runtime"]["device_channels"]["coyote"]["A"]["calculated_strength"] = 0.0;
		ViewModel.UpdateState(jsonObject7);
		if (!ViewModel.Devices[0].Status.Contains("A 通道输出保护") || !ViewModel.Devices[0].Channels[0].CurrentTrigger.Contains("输出保护") || ViewModel.Devices[0].Channels[0].CalculatedStrength != 0.0 || ViewModel.Devices[0].Channels[1].CalculatedStrength != 35.0)
		{
			throw new Exception("Feedback fault UI must identify only the affected channel and show zero calculated output.");
		}
		ViewModel.UpdateState(testState);
		if (!ViewModel.Devices[0].Status.Contains("蓝牙写入 3.25 ms") || !ViewModel.Devices[1].Status.Contains("App 确认往返 12.5 ms"))
		{
			throw new Exception("Connection card latencies are missing or mixed between device types.");
		}
		ChannelViewModel autoChannel = ViewModel.Devices[0].Channels[0];
		double[] originalCurve = autoChannel.DepthCurve.ToArray();
		autoChannel.DepthCurve = new double[6] { 0.0, 10.0, 25.0, 45.0, 70.0, 100.0 };
		await ViewModel.PendingApplyTask;
		JsonNode? jsonNode2 = (await _client.CallAsync("init"))["data"];
		if (jsonNode2["basic"]["dglab3"]["coyote"]["channel_a"]["depth_curve"][2].GetValue<double>() != 25.0)
		{
			throw new Exception("Curve was not automatically applied/persisted.");
		}
		if (jsonNode2["basic"]["dglab3"]["opossum"]["channel_a"]["depth_curve"][2].GetValue<double>() != 40.0)
		{
			throw new Exception("Curve leaked into a different device.");
		}
		autoChannel.DepthCurve = originalCurve;
		autoChannel.RiseTime = 0.45;
		await ViewModel.PendingApplyTask;
		JsonNode jsonNode3 = (await _client.CallAsync("init"))["data"];
		if (jsonNode3["basic"]["dglab3"]["coyote"]["channel_a"]["response"]["rise_time"].GetValue<double>() != 0.45 || jsonNode3["basic"]["dglab3"]["opossum"]["channel_a"]["response"]["rise_time"].GetValue<double>() != 0.3)
		{
			throw new Exception("Response hot-save/default isolation failed.");
		}
		autoChannel.RiseTime = 0.3;
		await ViewModel.PendingApplyTask;
		string originalAutoLimit = autoChannel.Limit;
		autoChannel.Limit = "77";
		await ViewModel.PendingApplyTask;
		if ((await _client.CallAsync("init"))["data"]["basic"]["dglab3"]["coyote"]["channel_a"]["strength_limit"].GetValue<int>() != 77)
		{
			throw new Exception("Limit edit was not automatically applied/persisted.");
		}
		for (int value2 = 78; value2 < 84; value2++)
		{
			autoChannel.LimitValue = value2;
			await Task.Delay(50);
		}
		if ((await _client.CallAsync("init"))["data"]["basic"]["dglab3"]["coyote"]["channel_a"]["strength_limit"].GetValue<int>() < 78)
		{
			throw new Exception("Continuous dragging was delayed until release instead of throttled live application.");
		}
		await ViewModel.PendingApplyTask;
		autoChannel.Limit = "77";
		await ViewModel.PendingApplyTask;
		autoChannel.Limit = "";
		await ViewModel.PendingApplyTask;
		if ((await _client.CallAsync("init"))["data"]["basic"]["dglab3"]["coyote"]["channel_a"]["strength_limit"].GetValue<int>() != 77 || !ErrorBar.IsOpen)
		{
			throw new Exception("Invalid pending input overwrote the last valid limit.");
		}
		autoChannel.Limit = originalAutoLimit;
		await ViewModel.PendingApplyTask;
		bool originalBackground = ViewModel.Background;
		ViewModel.Background = !originalBackground;
		await ViewModel.PendingApplyTask;
		if ((await _client.CallAsync("init"))["data"]["settings"]["general"]["run_in_background"].GetValue<bool>() == originalBackground)
		{
			throw new Exception("General setting was not automatically applied.");
		}
		ViewModel.Background = originalBackground;
		await ViewModel.PendingApplyTask;
		ViewModel.QrReady -= ShowQr;
		bool qrRaised = false;
		Action<JsonArray> qrCapture = (JsonArray matrix) =>
		{
			qrRaised = matrix.Count >= 21;
		};
		ViewModel.QrReady += qrCapture;
		try
		{
			ViewModel.Devices[0].HasBluetoothConnection = true;
			await ViewModel.ShowQrAsync();
			if (!qrRaised || ViewModel.Devices[0].Mode != "bluetooth" || ViewModel.Devices[1].Mode != "app")
			{
				throw new Exception("General QR displaced a connected BLE host or failed to select App routing.");
			}
			await ViewModel.ShowQrAsync("coyote");
			if (ViewModel.Devices[0].Mode != "app")
			{
				throw new Exception("Device QR did not select its own App route.");
			}
		}
		finally
		{
			ViewModel.QrReady -= qrCapture;
			ViewModel.QrReady += ShowQr;
			foreach (DeviceViewModel device3 in ViewModel.Devices)
			{
				device3.HasBluetoothConnection = false;
				device3.Mode = "bluetooth";
			}
			await ViewModel.FlushSettingsAsync();
		}
		if (ViewModel.StatusLine != ViewModel.Status + " · " + ViewModel.Avatar || ServiceStatus.Text != ViewModel.StatusLine)
		{
			throw new Exception("Avatar status-line binding failed.");
		}
		(bool, bool, string)[] array3 = new (bool, bool, string)[4]
		{
			(false, false, "无任何可用插座/插头参数"),
			(true, false, "推荐使用 PCS 触发"),
			(false, true, "推荐使用 LMS 触发"),
			(true, true, "推荐使用 PCS/LMS 触发")
		};
		for (int num = 0; num < array3.Length; num++)
		{
			var (flag, flag2, text3) = array3[num];
			ViewModel.UpdateState(new JsonObject
			{
				["service"] = "running",
				["avatar"] = new JsonObject
				{
					["avatar_name"] = "无深度测试 Avatar",
					["sockets"] = new JsonArray(),
					["plugs"] = new JsonArray(),
					["parameter_availability"] = new JsonObject
					{
						["known"] = true,
						["socket"] = false,
						["plug"] = false,
						["pcs"] = flag,
						["lms"] = flag2
					}
				}
			});
			if (ViewModel.ParameterHint != text3 || ServiceStatus.Text != "服务运行中 · " + text3 + " · 无深度测试 Avatar")
			{
				throw new Exception("Global availability/fallback hint is wrong.");
			}
		}
		ViewModel.UpdateState(testState);
		foreach (ChannelViewModel item3 in ViewModel.Devices.SelectMany((DeviceViewModel d) => d.Channels))
		{
			if (item3.SocketZones.Count != 3 || item3.PlugZones.Count != 2 || item3.SocketZones[2].Name != "Socket 部位二")
			{
				throw new Exception("zone_id/label catalog not loaded.");
			}
			item3.SocketZone = "Socket_Two";
			item3.PlugZone = "Plug_One";
			item3.UpdateZones(null, null);
			if (item3.SocketZone != "Socket_Two" || !item3.SocketZones.Last().Name.EndsWith("（未检测到）"))
			{
				throw new Exception("Missing selected zone lost.");
			}
			item3.UpdateZones(catalog["sockets"].AsArray(), catalog["plugs"].AsArray());
		}
		foreach (ChannelViewModel item4 in ViewModel.Devices.SelectMany((DeviceViewModel d) => d.Channels))
		{
			item4.UseAvatar("New model");
			if (item4.SocketZone != "*" || item4.PlugZone != "*")
			{
				throw new Exception("Unknown model inherited zones.");
			}
			item4.UseAvatar("");
			if (item4.SocketZone != "*" || item4.PlugZone != "*")
			{
				throw new Exception("Undetected avatar inherited zones.");
			}
			item4.UseAvatar("WinUI 3 测试 Avatar");
			if (item4.SocketZone != "Socket_Two" || item4.PlugZone != "Plug_One")
			{
				throw new Exception("Avatar-name profile did not restore.");
			}
		}
		NavigationViewItem[] navigationItems = Navigation.MenuItems.OfType<NavigationViewItem>().Concat(Navigation.FooterMenuItems.OfType<NavigationViewItem>()).ToArray();
		if (navigationItems.Single((NavigationViewItem i) => object.Equals(i.Tag, "coyote")).Content?.ToString() != "郊狼设置" || navigationItems.Single((NavigationViewItem i) => object.Equals(i.Tag, "opossum")).Content?.ToString() != "负鼠设置")
		{
			throw new Exception("Device navigation labels are wrong.");
		}
		string[] array4 = ViewModel.Devices.SelectMany((DeviceViewModel d) => d.Channels).Select((ChannelViewModel c) =>
		{
			(JsonObject, JsonObject) tuple3 = c.Export();
			return tuple3.Item1.ToJsonString() + tuple3.Item2.ToJsonString();
		}).ToArray();
		string[] array5 = ViewModel.Devices.Select((DeviceViewModel d) => d.Mode + "|" + d.Address + "|" + d.SelectedDevice?.Address).ToArray();
		for (int num3 = 0; num3 < 3; num3++)
		{
			array = new string[8] { "coyote", "general", "opossum", "debug", "coyote", "about", "opossum", "general" };
			foreach (string tag in array)
			{
				DevicePage devicePage = ContentFrame.Content as DevicePage;
				object obj = devicePage?.DataContext;
				Navigation.SelectedItem = navigationItems.Single((NavigationViewItem i) => object.Equals(i.Tag, tag));
				Root.UpdateLayout();
				VerifyHeaderAndPage(tag);
				if (devicePage != null && devicePage.DataContext != obj)
				{
					throw new Exception("Outgoing device binding changed during its animation.");
				}
			}
		}
		string[] array6 = ViewModel.Devices.SelectMany((DeviceViewModel d) => d.Channels).Select((ChannelViewModel c) =>
		{
			(JsonObject, JsonObject) tuple3 = c.Export();
			return tuple3.Item1.ToJsonString() + tuple3.Item2.ToJsonString();
		}).ToArray();
		if (!array4.SequenceEqual(array6) || !array5.SequenceEqual(ViewModel.Devices.Select((DeviceViewModel d) => d.Mode + "|" + d.Address + "|" + d.SelectedDevice?.Address)))
		{
			File.WriteAllText(System.IO.Path.Combine(App.TestDirectory, "navigation-state.json"), JsonSerializer.Serialize(new
			{
				channelStateBeforeNavigation = array4,
				channelStateAfterNavigation = array6,
				connectionStateBeforeNavigation = array5,
				connectionStateAfterNavigation = ViewModel.Devices.Select((DeviceViewModel d) => d.Mode + "|" + d.Address + "|" + d.SelectedDevice?.Address).ToArray()
			}, new JsonSerializerOptions
			{
				WriteIndented = true
			}));
			throw new Exception("Navigation reset unsaved channel or connection settings.");
		}
		ElementTheme[] array7 = new ElementTheme[2]
		{
			ElementTheme.Light,
			ElementTheme.Dark
		};
		for (int value2 = 0; value2 < array7.Length; value2++)
		{
			ElementTheme theme = array7[value2];
			ViewModel.Theme = ((theme == ElementTheme.Light) ? "light" : "dark");
			Root.Background = new SolidColorBrush((theme == ElementTheme.Dark) ? Windows.UI.Color.FromArgb(byte.MaxValue, 32, 32, 32) : Windows.UI.Color.FromArgb(byte.MaxValue, 243, 243, 243));
			SizeInt32[] array8 = new SizeInt32[3]
			{
				new SizeInt32(940, 640),
				new SizeInt32(1120, 920),
				new SizeInt32(880, 640)
			};
			for (int num4 = 0; num4 < array8.Length; num4++)
			{
				SizeInt32 size = array8[num4];
				string suffix;
				if (size.Width == 940)
				{
					suffix = "";
				}
				else
				{
					suffix = ((size.Width == 1120) ? "-large" : "-minimum");
				}
				double rasterizationScale = Root.XamlRoot.RasterizationScale;
				AppWindow.Resize(new SizeInt32((int)Math.Ceiling((double)size.Width * rasterizationScale), (int)Math.Ceiling((double)size.Height * rasterizationScale)));
				NavigationViewItem[] array9 = navigationItems;
				foreach (NavigationViewItem item in array9)
				{
					Navigation.SelectedItem = item;
					await Task.Delay(750);
					Root.UpdateLayout();
					Page page = ContentFrame.Content as Page;
					bool flag3 = (object)page == null;
					string text4;
					if (!flag3)
					{
						object dataContext = page.DataContext;
						text4 = item.Tag?.ToString();
						bool flag4 = ((text4 == "coyote" || text4 == "opossum") ? true : false);
						flag3 = dataContext != (flag4 ? ((Observable)ViewModel.CurrentDevice) : ((Observable)ViewModel));
					}
					if (flag3)
					{
						throw new Exception("Navigation did not load the bound page.");
					}
					if (Navigation.Header != null || PageTitle.Text != item.Content?.ToString() || Math.Abs(PageTitle.TransformToVisual(Root).TransformPoint(default).X - ContentFrame.TransformToVisual(Root).TransformPoint(default).X) > 1.0)
					{
						throw new Exception("Page title is not aligned with page content.");
					}
					VerifyHeaderAndPage(item.Tag.ToString());
					if (item.Tag?.ToString() == "general")
					{
						Microsoft.UI.Xaml.Controls.ComboBox comboBox = Descendants((Page)ContentFrame.Content).OfType<Microsoft.UI.Xaml.Controls.ComboBox>().Single((Microsoft.UI.Xaml.Controls.ComboBox c) => AutomationProperties.GetName(c) == "外观模式");
						string savedTheme = ViewModel.Theme;
						array = new string[3] { "light", "dark", "system" };
						for (int num = 0; num < array.Length; num++)
						{
							string text5 = (string)(comboBox.SelectedValue = array[num]);
							if (ViewModel.Theme != text5 || Root.RequestedTheme != (ElementTheme)((text5 == "light") ? 1 : ((text5 == "dark") ? 2 : 0)))
							{
								throw new Exception("Theme selector did not immediately update the root theme.");
							}
						}
						ViewModel.Theme = null;
						if (ViewModel.Theme != "system")
						{
							throw new Exception("Transient binding cleared the theme choice.");
						}
						ViewModel.Theme = savedTheme;
						await ViewModel.ThemeSaveTask;
						if ((await _client.CallAsync("init"))["data"]["settings"]["general"]["theme"].GetValue<string>() != savedTheme)
						{
							throw new Exception("Theme was not automatically persisted without Save.");
						}
						Root.UpdateLayout();
					}
					string avatar = ViewModel.Avatar;
					ViewModel.Avatar = string.Concat(Enumerable.Repeat("很长的 Avatar 名称 Long Avatar Name · ", 12));
					Root.UpdateLayout();
					VerifyHeaderAndPage(item.Tag.ToString());
					if (!object.Equals(ToolTipService.GetToolTip(ServiceStatus), ViewModel.StatusLine))
					{
						throw new Exception("Full status/avatar tooltip is missing.");
					}
					ViewModel.Avatar = avatar;
					Root.UpdateLayout();
					flag3 = size.Width == 940;
					if (flag3)
					{
						text4 = item.Tag?.ToString();
						bool flag4 = ((text4 == "coyote" || text4 == "opossum") ? true : false);
						flag3 = flag4;
					}
					if (flag3)
					{
						if (Descendants(ContentFrame).OfType<SettingsExpander>().Count((SettingsExpander e) => e.Name == "ChannelSettings") != 2)
						{
							throw new Exception("Collapsed channel headers missing.");
						}
						if (Descendants((Page)ContentFrame.Content).OfType<ScrollViewer>().Any((ScrollViewer s) => object.Equals(s.Tag, "PageScroll") && s.ScrollableHeight > 1.0))
						{
							throw new Exception("Default collapsed device settings should fit without scrolling.");
						}
					}
					if (Descendants(ContentFrame).OfType<ScrollViewer>().Any((ScrollViewer s) => object.Equals(s.Tag, "PageScroll") && s.ComputedHorizontalScrollBarVisibility == Visibility.Visible))
					{
						throw new Exception("Unexpected page horizontal scrollbar.");
					}
					if (Descendants(ContentFrame).OfType<ScrollViewer>().Any((ScrollViewer s) => object.Equals(s.Tag, "PageScroll") && s.ActualHeight > ContentFrame.ActualHeight + 1.0))
					{
						throw new Exception("Page scrolling is not constrained to the content frame.");
					}
					text4 = item.Tag?.ToString();
					if ((text4 == "coyote" || text4 == "opossum") ? true : false)
					{
						foreach (SettingsExpander item5 in from e in Descendants(ContentFrame).OfType<SettingsExpander>()
							where e.Name == "ChannelSettings"
							select e)
						{
							item5.IsExpanded = true;
						}
						await Task.Delay(250);
						Root.UpdateLayout();
						foreach (ItemsRepeater item6 in Descendants(ContentFrame).OfType<ItemsRepeater>())
						{
							item6.VerticalCacheLength = 100.0;
						}
						Root.UpdateLayout();
						await Task.Delay(150);
						Microsoft.UI.Xaml.Controls.ComboBox[] array10 = Descendants(ContentFrame).OfType<Microsoft.UI.Xaml.Controls.ComboBox>().Where((Microsoft.UI.Xaml.Controls.ComboBox c) =>
						{
							string name = AutomationProperties.GetName(c);
							return (name == "插座部位" || name == "插头部位") ? true : false;
						}).ToArray();
						int retry = 0;
						while (array10.Length != 4 && retry < 5)
						{
							await Task.Delay(100);
							Root.UpdateLayout();
							foreach (ItemsRepeater item7 in Descendants(ContentFrame).OfType<ItemsRepeater>())
							{
								item7.VerticalCacheLength = 100.0;
							}
							array10 = Descendants(ContentFrame).OfType<Microsoft.UI.Xaml.Controls.ComboBox>().Where((Microsoft.UI.Xaml.Controls.ComboBox c) =>
							{
								string name = AutomationProperties.GetName(c);
								return (name == "插座部位" || name == "插头部位") ? true : false;
							}).ToArray();
							retry++;
						}
						if (array10.Length != 4 || array10.Any((Microsoft.UI.Xaml.Controls.ComboBox c) => c.SelectedValue as string != ((c.ItemsSource == ((ChannelViewModel)c.DataContext).SocketZones) ? "Socket_Two" : "Plug_One")))
						{
							throw new Exception("Socket/Plug ComboBox selection binding failed: " + array10.Length + " " + string.Join(";", array10.Select((Microsoft.UI.Xaml.Controls.ComboBox c) => AutomationProperties.GetName(c) + "=" + c.SelectedValue)));
						}
						await VerifyDeviceBindingsAsync(size.Width == 940);
					}
					if (item.Tag?.ToString() == "debug")
					{
						Microsoft.UI.Xaml.Controls.TextBox log = Descendants(ContentFrame).OfType<Microsoft.UI.Xaml.Controls.TextBox>().Single((Microsoft.UI.Xaml.Controls.TextBox t) => AutomationProperties.GetName(t) == "运行日志");
						if (log.FontFamily.Source != PageTitle.FontFamily.Source || log.FontSize != 14.0)
						{
							throw new Exception("Debug log does not use the standard control font.");
						}
						if (Descendants((Page)ContentFrame.Content).OfType<SettingsCard>().Any() || log.ActualHeight < ContentFrame.ActualHeight - 9.0 || log.ActualWidth < ContentFrame.ActualWidth - 1.0 || !log.IsReadOnly)
						{
							throw new Exception("Debug page must contain only the full-height read-only log.");
						}
						ViewModel.Logs = "日志显示测试\n第二条打印信息";
						if (log.Text.Replace("\r\n", "\n").Replace('\r', '\n') != ViewModel.Logs)
						{
							throw new Exception("Log binding is not updated: " + JsonSerializer.Serialize(log.Text));
						}
						ViewModel.Logs = string.Join('\n', from i in Enumerable.Range(0, 150)
							select $"21:00:00 郊狼 A：计算 {i} / 实际 100");
						ScrollViewer scrollViewer = null;
						for (int retry = 0; retry < 50; retry++)
						{
							await Task.Delay(20);
							scrollViewer = Descendants(log).OfType<ScrollViewer>().FirstOrDefault((ScrollViewer s) => s.ScrollableHeight > 0.0);
							if (scrollViewer != null && Math.Abs(scrollViewer.VerticalOffset - scrollViewer.ScrollableHeight) <= 1.0)
							{
								break;
							}
						}
						if (scrollViewer == null || Math.Abs(scrollViewer.VerticalOffset - scrollViewer.ScrollableHeight) > 1.0)
						{
							throw new Exception($"Debug log did not automatically follow the latest line: offset={scrollViewer?.VerticalOffset}, end={scrollViewer?.ScrollableHeight}.");
						}
					}
					await CaptureAsync($"{theme.ToString().ToLowerInvariant()}-{item.Tag}{suffix}");
				}
			}
		}
		ViewModel.Theme = "system";
		Root.Background = null;
		await VerifySteamVRRollbackAsync();
		await VerifyWaveformsAsync();
		ChannelViewModel changedChannel = ViewModel.Devices[0].Channels[0];
		changedChannel.SocketEnabled = false;
		Navigation.SelectedItem = Navigation.MenuItems[1];
		await Task.Delay(150);
		OpenCurvePage(changedChannel);
		await Task.Delay(500);
		Root.UpdateLayout();
		if (!(ContentFrame.Content is CurvePage) || ((Page)ContentFrame.Content).DataContext != changedChannel)
		{
			throw new Exception("Curve subpage context lost.");
		}
		DepthCurveEditor depthCurveEditor = Descendants(ContentFrame).OfType<DepthCurveEditor>().Single();
		double[] savedCurve = changedChannel.DepthCurve.ToArray();
		depthCurveEditor.SetPoint(2, 71.0);
		if (changedChannel.DepthCurve[2] != 71.0)
		{
			throw new Exception("Curve subpage binding failed.");
		}
		await ViewModel.FlushSettingsAsync();
		changedChannel.DepthCurve = savedCurve;
		Microsoft.UI.Xaml.Media.Brush previousBackground = Root.Background;
		Root.Background = new SolidColorBrush((Root.ActualTheme == ElementTheme.Dark) ? Windows.UI.Color.FromArgb(byte.MaxValue, 32, 32, 32) : Windows.UI.Color.FromArgb(byte.MaxValue, 243, 243, 243));
		await CaptureAsync("curve-subpage");
		Root.Background = previousBackground;
		NavigateBreadcrumb(0);
		if (!(ContentFrame.Content is DevicePage))
		{
			throw new Exception("Curve parent navigation failed.");
		}
		foreach (DeviceViewModel device in ViewModel.Devices)
		{
			Navigation.SelectedItem = Navigation.MenuItems.OfType<NavigationViewItem>().Single((NavigationViewItem i) => object.Equals(i.Tag, device.Kind));
			foreach (ChannelViewModel channel in device.Channels)
			{
				OpenParametersPage(channel);
				await Task.Delay(150);
				Root.UpdateLayout();
				if (!(ContentFrame.Content is ParametersPage) || ((Page)ContentFrame.Content).DataContext != channel)
				{
					throw new Exception("Parameter subpage context lost.");
				}
				SettingsExpander[] sections = Descendants(ContentFrame).OfType<SettingsExpander>().ToArray();
				if (!sections.Select((SettingsExpander e) => e.Header?.ToString()).SequenceEqual(new string[3] { "触摸 / 摩擦", "面板", "自定义 OSC 参数" }) || sections.Any((SettingsExpander e) => e.IsExpanded))
				{
					throw new Exception("Contact cap and last-row OSC input must default to collapsed subitems.");
				}
				SettingsExpander[] array11 = sections;
				for (int num = 0; num < array11.Length; num++)
				{
					array11[num].IsExpanded = true;
				}
				await Task.Delay(180);
				Root.UpdateLayout();
				foreach (ItemsRepeater item8 in Descendants(ContentFrame).OfType<ItemsRepeater>())
				{
					item8.VerticalCacheLength = 100.0;
				}
				Root.UpdateLayout();
				_help.Apply(ContentFrame);
				if (Descendants(ContentFrame).OfType<ToggleSwitch>().Any((ToggleSwitch t) => string.IsNullOrEmpty(AutomationProperties.GetHelpText(t))))
				{
					throw new Exception("All parameter source switches require one-sentence help.");
				}
				Microsoft.UI.Xaml.Controls.TextBox log = Descendants(ContentFrame).OfType<Microsoft.UI.Xaml.Controls.TextBox>().Single((Microsoft.UI.Xaml.Controls.TextBox t) => t.AcceptsReturn);
				ToggleSwitch toggle = Descendants(ContentFrame).OfType<ToggleSwitch>().Single((ToggleSwitch t) => AutomationProperties.GetName(t) == "启用自定义参数");
				ToggleSwitch pcsToggle = Descendants(ContentFrame).OfType<ToggleSwitch>().Single((ToggleSwitch t) => AutomationProperties.GetName(t) == "PCS 触发");
				ToggleSwitch lmsToggle = Descendants(ContentFrame).OfType<ToggleSwitch>().Single((ToggleSwitch t) => AutomationProperties.GetName(t) == "LMS 触发");
				ToggleSwitch toggleSwitch = Descendants(ContentFrame).OfType<ToggleSwitch>().Single((ToggleSwitch t) => AutomationProperties.GetName(t) == "面板");
				bool panelEnabled = channel.PanelEnabled;
				toggleSwitch.IsOn = !panelEnabled;
				if (channel.PanelEnabled == panelEnabled || !ChannelViewModel.IsConfigurationProperty("PanelEnabled") || channel.Export().basic["panel_enabled"].GetValue<bool>() != !panelEnabled)
				{
					throw new Exception("Panel switch must auto-apply and export independently of map events.");
				}
				toggleSwitch.IsOn = panelEnabled;
				Microsoft.UI.Xaml.Controls.ComboBox[] buttons = (from c in Descendants(ContentFrame).OfType<Microsoft.UI.Xaml.Controls.ComboBox>()
					where AutomationProperties.GetName(c).StartsWith("面板按钮 ")
					select c).ToArray();
				if (buttons.Length != 15)
				{
					throw new Exception("Panel must expose exactly fifteen editable button mappings.");
				}
				for (int num6 = 0; num6 < 5; num6++)
				{
					double x = buttons[num6].TransformToVisual(ContentFrame).TransformPoint(default).X;
					for (int num7 = 1; num7 < 3; num7++)
					{
						if (Math.Abs(buttons[num7 * 5 + num6].TransformToVisual(ContentFrame).TransformPoint(default).X - x) > 1.0)
						{
							throw new Exception("All three panel rows must share the same five column positions.");
						}
					}
				}
				if (!(from c in channel.PanelButtonChoices
					where c.Id.StartsWith("waveform:")
					select c.Id.Substring(9)).SequenceEqual(channel.Waveforms))
				{
					throw new Exception("Panel waveform choices must match this device's ordinary waveform dropdown exactly.");
				}
				if (channel.Key == "channel_a")
				{
					SettingsExpander panelSection = sections.Single((SettingsExpander s) => object.Equals(s.Header, "面板"));
					panelSection.StartBringIntoView();
					await Task.Delay(350);
					Root.UpdateLayout();
					await CaptureAsync("panel-buttons-" + device.Kind, panelSection);
				}
				string suffix = channel.PanelButtons[14].Choice;
				buttons[14].SelectedValue = "action:fire";
				if (channel.PanelButtons[14].Choice != "action:fire" || !ChannelViewModel.IsConfigurationProperty("PanelRevision"))
				{
					throw new Exception("Panel button dropdown must immediately update channel configuration.");
				}
				await ViewModel.PendingApplyTask;
				if ((await _client.CallAsync("init"))["data"]["basic"]["dglab3"][device.Kind][channel.Key]["panel_buttons"]?["15"]?["action"]?.GetValue<string>() != "fire")
				{
					throw new Exception("Custom panel mapping was not persisted immediately.");
				}
				channel.PanelButtons[14].Choice = suffix;
				ToggleSwitch toggleSwitch2 = Descendants(ContentFrame).OfType<ToggleSwitch>().Single((ToggleSwitch t) => AutomationProperties.GetName(t) == "地图事件");
				ToggleSwitch toggleSwitch3 = Descendants(ContentFrame).OfType<ToggleSwitch>().Single((ToggleSwitch t) => AutomationProperties.GetName(t) == "触摸与摩擦");
				Slider slider = Descendants(ContentFrame).OfType<Slider>().Single((Slider s) => AutomationProperties.GetName(s) == "触摸与摩擦最大强度百分比");
				string savedTheme = channel.ExtraPaths;
				bool savedEnabled = channel.ExtraEnabled;
				bool savedPcs = channel.PcsEnabled;
				bool savedLms = channel.LmsEnabled;
				bool savedMap = channel.MapEnabled;
				pcsToggle.IsOn = !savedPcs;
				lmsToggle.IsOn = !savedLms;
				toggleSwitch2.IsOn = !savedMap;
				if (channel.PcsEnabled == savedPcs || channel.LmsEnabled == savedLms || channel.MapEnabled == savedMap)
				{
					throw new Exception("Nested source bindings failed.");
				}
				string originalChannelLimit = channel.Limit;
				bool savedContacts = channel.ContactsEnabled;
				double savedContactLimit = channel.ContactPercent;
				if (slider.Value != 50.0)
				{
					throw new Exception("Initial contact percentage must be 50.");
				}
				channel.LimitValue = 80.0;
				if (slider.Value != 50.0 || slider.Maximum != 100.0 || channel.ContactLimit != 40.0)
				{
					throw new Exception("Contact percentage must follow the channel limit.");
				}
				channel.LimitValue = 20.0;
				if (slider.Value != 50.0 || channel.ContactLimit != 10.0)
				{
					throw new Exception("Changing the cap must preserve the contact percentage.");
				}
				channel.LimitValue = 80.0;
				toggleSwitch3.IsOn = true;
				slider.Value = 60.0;
				channel.LimitValue = 50.0;
				if (slider.Value != 60.0 || channel.ContactLimit != 30.0)
				{
					throw new Exception("Configured contact percentage must follow a lower channel cap.");
				}
				slider.Value = 999.0;
				if (channel.ContactPercent != 100.0 || slider.Value != 100.0)
				{
					throw new Exception("Contact percentage must clamp at 100.");
				}
				slider.Value = 35.0;
				log.Text = "/avatar/parameters/Shock/TouchAreaA\n/avatar/parameters/Shock/TouchAreaC";
				toggle.IsOn = !savedEnabled;
				await ViewModel.FlushSettingsAsync();
				JsonNode jsonNode4 = (await _client.CallAsync("init"))["data"]["basic"]["dglab3"][device.Kind][channel.Key];
				if (jsonNode4["extra_parameters"]["paths"].AsArray().Count != 2 || channel.ExtraEnabled == savedEnabled)
				{
					throw new Exception("Parameter subpage edits did not persist.");
				}
				if (jsonNode4["pcs_enabled"].GetValue<bool>() == savedPcs || jsonNode4["lms_enabled"].GetValue<bool>() == savedLms || jsonNode4["map_enabled"].GetValue<bool>() == savedMap)
				{
					throw new Exception("Nested source switches did not persist independently.");
				}
				if (!jsonNode4["extra_parameters"]["contacts"]["enabled"].GetValue<bool>() || jsonNode4["extra_parameters"]["contacts"]["strength_percent"].GetValue<double>() != 35.0)
				{
					throw new Exception("Contact toggle and percentage did not persist.");
				}
				channel.Limit = originalChannelLimit;
				channel.ContactsEnabled = savedContacts;
				channel.ContactPercent = savedContactLimit;
				channel.ExtraPaths = savedTheme;
				channel.ExtraEnabled = savedEnabled;
				channel.PcsEnabled = savedPcs;
				channel.LmsEnabled = savedLms;
				channel.MapEnabled = savedMap;
				await ViewModel.FlushSettingsAsync();
				if (device.Kind == "coyote" && channel.Key == "channel_a")
				{
					await Task.Delay(350);
					Microsoft.UI.Xaml.Media.Brush background = Root.Background;
					Root.Background = new SolidColorBrush(Windows.UI.Color.FromArgb(byte.MaxValue, 243, 243, 243));
					await CaptureAsync("parameters-subpage-expanded");
					array11 = sections;
					for (int num = 0; num < array11.Length; num++)
					{
						array11[num].IsExpanded = false;
					}
					await Task.Delay(200);
					Root.UpdateLayout();
					await CaptureAsync("parameters-subpage");
					Root.Background = background;
				}
				NavigateBreadcrumb(0);
				if (!(ContentFrame.Content is DevicePage))
				{
					throw new Exception("Parameter breadcrumb did not return to device settings.");
				}
			}
		}
		ViewModel.Theme = "dark";
		await ViewModel.SaveAsync();
		JsonNode? jsonNode5 = (await _client.CallAsync("init"))["data"];
		if (jsonNode5["settings"]["general"]["theme"].GetValue<string>() != "dark")
		{
			throw new Exception("Theme setting was not persisted.");
		}
		if (jsonNode5["basic"]["dglab3"]["coyote"]["channel_a"]["socket_enabled"].GetValue<bool>())
		{
			throw new Exception("Hot save did not persist.");
		}
		TaskCompletionSource busyOperation = new TaskCompletionSource();
		ViewModel.Run(() => busyOperation.Task);
		if (!ViewModel.Busy || !PauseButton.IsEnabled)
		{
			throw new Exception("Pause must remain available during other backend operations.");
		}
		PauseButton.Command.Execute(null);
		if (ViewModel.OutputPaused || ServicePlaybackIcon.Glyph != "\ue769")
		{
			throw new Exception("Pause icon must wait for confirmed backend state.");
		}
		busyOperation.SetResult();
		await Task.Delay(300);
		await ViewModel.PollAsync();
		if (!ViewModel.Status.Contains("已暂停") || !ViewModel.OutputPaused || ServicePlaybackIcon.Glyph != "\ue768" || PauseButton.IsChecked != false || AutomationProperties.GetName(PauseButton) != "恢复")
		{
			throw new Exception("Combined pause button did not confirm independent pause.");
		}
		PauseButton.Command.Execute(null);
		for (int value2 = 0; value2 < 200; value2++)
		{
			if (!ViewModel.Busy)
			{
				break;
			}
			await Task.Delay(10);
		}
		await ViewModel.PollAsync();
		if (ViewModel.OutputPaused || ServicePlaybackIcon.Glyph != "\ue769" || PauseButton.IsChecked != true || ViewModel.Status != "服务运行中")
		{
			throw new Exception("The same button did not resume service.");
		}
		string result = "PASS: waveform chevron entry and parent breadcrumbs; animated histogram, preview pause/resume and timer cleanup; import/deduplication, catalog reorder, device isolation, live custom selection, both themes; no Save button; automatic coalesced settings application/persistence and invalid-input protection; scoped QR selects App without displacing connected BLE hosts; computed-strength meter/source labels are independent of waveform samples; default 940x640 compact layout; global hints and help; themes, five pages and three sizes; 24 rapid switches preserve settings; pause/resume and immediate-hide shutdown.\n";
		result += "PASS: per-channel feedback protection label, connection status and zero calculation without affecting the other channel.\n";
		result += "PASS: channel feature defaults, A/B copy and read-only B, independent-device auto-save, Self switch, integer calculated strength, and four dual-thumb range bindings/drag bounds.\nPASS: expandable Chatbox master switch, independent strength/limit displays, idle-channel display toggle and removed animation dropdown and live persistence; new transparent PNG/ICO resources.\n";
		result += "PASS: inline onboarding, navigation, live status, skip/reopen/completion persistence, UI-only writes and save-failure isolation; centralized help and connection tooltip.\n";
		result += "PASS: four independent six-point depth curves; vertical-only drag handler and live tooltip; editable endpoints, bounds, restore linear, TwoWay bindings and automatic persistence.\n";
		if (Preview)
		{
			changedChannel.SocketEnabled = true;
			ViewModel.Background = false;
			ViewModel.UpdateState(testState);
			Navigation.SelectedItem = navigationItems[0];
			ViewModel.Status = "WinUI 3 预览 · 隔离配置，未连接设备";
			File.WriteAllText(System.IO.Path.Combine(App.TestDirectory, "result.txt"), "PASS: isolated WinUI preview and page/binding checks.\n");
			AppWindow.Resize(new SizeInt32((int)Math.Ceiling(940.0 * Root.XamlRoot.RasterizationScale), (int)Math.Ceiling(640.0 * Root.XamlRoot.RasterizationScale)));
			_timer.Start();
			return;
		}
		string sameBackendLog = (await _client.CallAsync("snapshot"))["data"]["log_path"].GetValue<string>();
		bool[] array12 = new bool[2] { false, true };
		for (int value2 = 0; value2 < array12.Length; value2++)
		{
			if (array12[value2] && AppWindow.Presenter is OverlappedPresenter overlappedPresenter2)
			{
				overlappedPresenter2.Minimize();
			}
			else
			{
				AppWindow.Hide();
				_tray.Visible = true;
			}
			ProcessStartInfo processStartInfo = new ProcessStartInfo(Environment.ProcessPath)
			{
				UseShellExecute = false,
				CreateNoWindow = true
			};
			array = App.Arguments;
			foreach (string item2 in array)
			{
				processStartInfo.ArgumentList.Add(item2);
			}
			using Process secondInstance = Process.Start(processStartInfo) ?? throw new Exception("Could not launch activation test.");
			await secondInstance.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(15L));
			for (int num4 = 0; num4 < 100; num4++)
			{
				if (AppWindow.IsVisible)
				{
					break;
				}
				await Task.Delay(10);
			}
			if (secondInstance.ExitCode != 0 || !AppWindow.IsVisible || _tray.Visible)
			{
				goto IL_6072;
			}
			OverlappedPresenter obj3 = AppWindow.Presenter as OverlappedPresenter;
			if ((object)obj3 != null && obj3.State == OverlappedPresenterState.Minimized)
			{
				goto IL_6072;
			}
			if ((await _client.CallAsync("snapshot"))["data"]["log_path"].GetValue<string>() != sameBackendLog)
			{
				throw new Exception("Relaunch restarted the backend.");
			}
			goto end_IL_5f1a;
			IL_6072:
			throw new Exception("Relaunch did not restore the existing hidden/minimized instance.");
			end_IL_5f1a:;
		}
		result += "PASS: real secondary-process activation restores hidden/minimized window without restarting backend; response uses an always-visible settings subpage.\n";
		Stopwatch closeTimer = Stopwatch.StartNew();
		Task task2;
		if (App.Arguments[0] == "--smoke-test-close")
		{
			if (!PostMessageW(WindowNative.GetWindowHandle(this), 16u, IntPtr.Zero, IntPtr.Zero))
			{
				throw new Exception("Could not send caption close message.");
			}
			await Task.Delay(100);
			task2 = _exitTask ?? throw new Exception("Window close did not start graceful shutdown.");
		}
		else
		{
			task2 = FinishExitAsync();
		}
		if (AppWindow.IsVisible || closeTimer.ElapsedMilliseconds > 250)
		{
			throw new Exception("Window did not hide immediately before backend cleanup.");
		}
		if (task2 != FinishExitAsync())
		{
			throw new Exception("Duplicate exit does not share cleanup task.");
		}
		File.WriteAllText(System.IO.Path.Combine(App.TestDirectory, "result.txt"), result + $"Window hidden within {closeTimer.ElapsedMilliseconds} ms.\n");
		await task2;
	}

	private async Task VerifySteamVRPanelAsync()
	{
		JsonObject initial = (JsonObject)(await _client.CallAsync("init")).DeepClone();
		initial["data"]["settings"]["general"]["steamvr_auto_start"] = false;
		initial["data"]["basic"]["dglab3"]["coyote"]["sync_channels"] = false;
		initial["data"]["basic"]["dglab3"]["opossum"]["sync_channels"] = false;
		JsonObject saved = null;
		bool rejectEnable = true;
		MainViewModel model = new MainViewModel(_client, (string method, JsonObject? data) =>
		{
			if (method == "init")
			{
				return Task.FromResult((JsonObject)initial.DeepClone());
			}
			if (method == "save")
			{
				if (rejectEnable && data["settings"]["general"]["steamvr_auto_start"].GetValue<bool>())
				{
					return Task.FromException<JsonObject>(new IOException("拒绝 SteamVR 注册"));
				}
				saved = (JsonObject)data.DeepClone();
			}
			return Task.FromResult(new JsonObject());
		});
		await model.InitializeAsync();
		Snapshot();
		PanelState panelState = model.CapturePanelState();
		if (!panelState.IsFresh(Environment.TickCount64) || !panelState.Coyote.Connected || panelState.Opossum.Connected || panelState.Coyote.A.Calculated != 42 || panelState.Coyote.A.Source != "插座深度")
		{
			throw new Exception("VR panel must capture current device-specific backend values.");
		}
		await model.ApplyPanelActionAsync(new PanelAction(PanelActionKind.SyncChannels, "coyote", 0, 1));
		DeviceViewModel coyote = model.Devices[0];
		DeviceViewModel opossum = model.Devices[1];
		if (coyote.SyncChannels && !coyote.Channels[1].ConfigurationEditable && !opossum.SyncChannels)
		{
			JsonObject jsonObject = saved;
			if (jsonObject != null && jsonObject["basic"]?["dglab3"]?["coyote"]?["sync_channels"]?.GetValue<bool>() == true)
			{
				coyote.Channels[0].RandomEnabled = true;
				coyote.Channels[0].BoostPercent = 35.0;
				coyote.Channels[0].LimitValue = 123.0;
				await model.PendingApplyTask;
				(JsonObject, JsonObject) tuple = coyote.Channels[0].Export();
				(JsonObject, JsonObject) tuple2 = coyote.Channels[1].Export();
				if (!JsonNode.DeepEquals(tuple.Item1, tuple2.Item1) || !JsonNode.DeepEquals(tuple.Item2, tuple2.Item2) || model.CapturePanelState().Coyote.B.Limit != 123)
				{
					throw new Exception("Desktop-to-VR sync must copy complete A configuration to B.");
				}
				try
				{
					await model.ApplyPanelActionAsync(new PanelAction(PanelActionKind.Limit, "coyote", 1, 200));
					throw new Exception("Synced B was editable in VR");
				}
				catch (InvalidOperationException)
				{
				}
				await model.ApplyPanelActionAsync(new PanelAction(PanelActionKind.Limit, "coyote", 0, 137));
				if (coyote.Channels[0].LimitValue == 137.0 && coyote.Channels[1].LimitValue == 137.0)
				{
					JsonObject jsonObject2 = saved;
					if (jsonObject2 != null && jsonObject2["basic"]?["dglab3"]?["coyote"]?["channel_b"]?["strength_limit"]?.GetValue<int>() == 137)
					{
						await model.ApplyPanelActionAsync(new PanelAction(PanelActionKind.SyncChannels, "opossum", 0, 1));
						await model.ApplyPanelActionAsync(new PanelAction(PanelActionKind.SyncChannels));
						if (coyote.SyncChannels || !opossum.SyncChannels || !coyote.Channels[1].ConfigurationEditable)
						{
							throw new Exception("Per-device sync states must remain independent.");
						}
						await model.ApplyPanelActionAsync(new PanelAction(PanelActionKind.ChannelEnabled, "coyote", 1));
						if (coyote.Channels[1].Enabled || !coyote.Channels[0].Enabled)
						{
							throw new Exception("Unlocked B channel toggle must not disable A.");
						}
						opossum.ChannelMode = "socket_depth_split";
						if (!model.CapturePanelState().Opossum.BSettingsLocked || model.CapturePanelState().Opossum.SyncChannels)
						{
							throw new Exception("Split mode must lock VR B settings without enabling panel input sync.");
						}
						PanelAction[] array = new PanelAction[2]
						{
							new PanelAction(PanelActionKind.Limit, "opossum", 1, 200),
							new PanelAction(PanelActionKind.ChannelEnabled, "opossum", 1)
						};
						foreach (PanelAction action in array)
						{
							bool blocked = false;
							try
							{
								await model.ApplyPanelActionAsync(action);
							}
							catch (InvalidOperationException)
							{
								blocked = true;
							}
							if (!blocked)
							{
								throw new Exception("Split B settings were editable in VR.");
							}
						}
						await model.ApplyPanelActionAsync(new PanelAction(PanelActionKind.Limit, "opossum", 0, 71));
						if (opossum.Channels[1].LimitValue != 71.0)
						{
							throw new Exception("Split VR A setting must propagate to B.");
						}
						opossum.ChannelMode = "independent";
						if (model.CapturePanelState().Opossum.BSettingsLocked)
						{
							throw new Exception("Independent mode must unlock VR B.");
						}
						await model.ApplyPanelActionAsync(new PanelAction(PanelActionKind.Chatbox, "coyote", 0, 1));
						if (model.Chatbox)
						{
							JsonObject jsonObject3 = saved;
							if (jsonObject3 != null && jsonObject3["settings"]?["chatbox"]?["enable"]?.GetValue<bool>() == true)
							{
								model.SteamVR = true;
								if (model.AppliedSteamVR)
								{
									throw new Exception("Overlay activated before successful save.");
								}
								await model.PendingApplyTask;
								if (model.SteamVR || model.AppliedSteamVR)
								{
									throw new Exception("Failed registration must leave overlay disabled.");
								}
								rejectEnable = false;
								model.SteamVR = true;
								await model.PendingApplyTask;
								if (!model.AppliedSteamVR)
								{
									throw new Exception("Successful SteamVR setting did not enable overlay.");
								}
								model.SteamVR = false;
								await model.PendingApplyTask;
								if (model.AppliedSteamVR)
								{
									throw new Exception("SteamVR switch-off did not disable overlay.");
								}
								File.WriteAllText(System.IO.Path.Combine(App.TestDirectory, "steamvr-panel-result.txt"), "PASS: four-channel snapshot; complete A/B config sync and persistence; per-device isolation; B lock; desktop/VR slider and toggles; confirmed enable with rollback.\n");
								return;
							}
						}
						throw new Exception("VR Chatbox immediate save failed.");
					}
				}
				throw new Exception("VR slider must update both desktop and saved B configuration.");
			}
		}
		throw new Exception("VR A/B sync must persist to the existing per-device desktop setting.");
		void Snapshot()
		{
			model.UpdateState(new JsonObject
			{
				["service"] = "running",
				["avatar"] = new JsonObject
				{
					["found"] = true,
					["avatar_name"] = "Panel test",
					["sockets"] = new JsonArray(),
					["plugs"] = new JsonArray()
				},
				["runtime"] = new JsonObject
				{
					["devices"] = new JsonArray((JsonNode)new JsonObject
					{
						["device_kind"] = "coyote",
						["transport"] = "bluetooth",
						["device_name"] = "Test host"
					}),
					["device_channels"] = new JsonObject { ["coyote"] = new JsonObject { ["A"] = new JsonObject
					{
						["calculated_strength"] = 42.0,
						["trigger_type"] = "sps_socket"
					} } }
				}
			});
		}
	}

	private async Task VerifyWaveformsAsync()
	{
		Navigation.SelectedItem = Navigation.MenuItems[0];
		await Task.Delay(100);
		Root.UpdateLayout();
		Root.Background = new SolidColorBrush((Root.ActualTheme == ElementTheme.Dark) ? Windows.UI.Color.FromArgb(byte.MaxValue, 32, 32, 32) : Windows.UI.Color.FromArgb(byte.MaxValue, 243, 243, 243));
		SettingsCard settingsCard = Descendants((Page)ContentFrame.Content).OfType<SettingsCard>().Single((SettingsCard card) => object.Equals(card.Header, "波形库"));
		if (settingsCard.Description != null || !settingsCard.IsClickEnabled || !settingsCard.IsActionIconVisible || settingsCard.Content != null || settingsCard.Command != ViewModel.WaveformsCommand)
		{
			throw new Exception("Waveform entry must be a clickable settings card with a right chevron, not a nested button.");
		}
		TextBlock textBlock = Descendants(HeaderBreadcrumb).OfType<TextBlock>().Single((TextBlock t) => t.Text == "基本设置" && t.ActualWidth > 0.0 && Shown(t));
		Windows.Foundation.Point rootPosition = textBlock.TransformToVisual(Root).TransformPoint(default);
		double rootBaseline = rootPosition.Y + textBlock.BaselineOffset;
		OpenWaveforms();
		await Task.Delay(100);
		WaveformsPage page = (WaveformsPage)ContentFrame.Content;
		await page.LoadTask;
		Root.UpdateLayout();
		TextBlock parentHeading = Descendants(HeaderBreadcrumb).OfType<TextBlock>().Single((TextBlock t) => t.Text == "基本设置" && t.ActualWidth > 0.0 && Shown(t));
		Windows.Foundation.Point value = parentHeading.TransformToVisual(Root).TransformPoint(default);
		if (Math.Abs(value.X - rootPosition.X) > 0.01 || Math.Abs(value.Y + parentHeading.BaselineOffset - rootBaseline) > 0.01 || HeaderBreadcrumb.ItemTemplate != null)
		{
			throw new Exception($"Native root/parent heading alignment changed: {rootPosition} vs {value}.");
		}
		await CaptureAsync("heading-native");
		TextBlock textBlock2 = Descendants(Descendants(HeaderBreadcrumb).OfType<BreadcrumbBarItem>().Single((BreadcrumbBarItem item) => object.Equals(item.Content, "基本设置"))).OfType<TextBlock>().Single((TextBlock t) => t.Name == "PART_ChevronTextBlock");
		if (textBlock2.Text != "\ue974" || textBlock2.FontSize != 20.0 || parentHeading.FontSize != 28.0)
		{
			throw new Exception("Breadcrumb heading must use official native glyph and typography resources.");
		}
		if (AppTitleBar.IsBackButtonVisible || PageTitle.Visibility != Visibility.Collapsed || HeaderBreadcrumb.Visibility != Visibility.Visible || !((IEnumerable<string>)HeaderBreadcrumb.ItemsSource).SequenceEqual(new string[2] { "基本设置", "波形库" }))
		{
			throw new Exception("Waveform subpage must use parent-title breadcrumbs without a caption back button.");
		}
		NavigateBreadcrumb(1);
		if (page != ContentFrame.Content)
		{
			throw new Exception("Clicking the current breadcrumb should not reload the page.");
		}
		Microsoft.UI.Xaml.Controls.ListView builtinList = Descendants(page).OfType<Microsoft.UI.Xaml.Controls.ListView>().Single((Microsoft.UI.Xaml.Controls.ListView l) => l.Name == "EnabledList");
		List<WaveformsPage.PreviewBar> list = WaveformsPage.PreviewGeometry(new byte[1] { 25 }, WaveformsPage.BuildPhase(new byte[1] { 10 }), 2000.0, 600.0, 100.0);
		List<WaveformsPage.PreviewBar> list2 = WaveformsPage.PreviewGeometry(new byte[1] { 100 }, WaveformsPage.BuildPhase(new byte[1] { 240 }), 2000.0, 600.0, 100.0);
		if (list.Count != 200 || list2.Count != 2 || list.Any((WaveformsPage.PreviewBar b) => Math.Abs(b.Height - 25.0) > 0.01) || list2.Any((WaveformsPage.PreviewBar b) => Math.Abs(b.Height - 100.0) > 0.01) || Math.Abs(list[1].X - list[0].X - 3.0) > 0.01 || Math.Abs(list2[1].X - list2[0].X - 300.0) > 0.01)
		{
			throw new Exception("Combined preview must encode amplitude in height and physical frequency in spacing.");
		}
		double[] array = new double[5] { 0.0, 0.1, 125.5, 2001.0, 3500123.0 };
		foreach (double elapsedMs in array)
		{
			List<WaveformsPage.PreviewBar> list3 = WaveformsPage.PreviewGeometry(new byte[1] { 25 }, WaveformsPage.BuildPhase(new byte[1] { 10 }), elapsedMs, 400.0, 100.0);
			if (list3.Count != 200 || list3.Any((WaveformsPage.PreviewBar b) => b.X < 0.0 || b.X + b.Width > 400.01 || b.Height != 25.0))
			{
				throw new Exception("Looped/negative preview phase or clipping is incorrect.");
			}
		}
		if (Math.Abs(WaveformsPage.PreviewGeometry(new byte[2] { 25, 100 }, WaveformsPage.BuildPhase(new byte[2] { 10, 240 }), 2000.0, 600.0, 100.0)[3].X - 16.425) > 0.0001)
		{
			throw new Exception("Frequency changes reset pulse phase instead of integrating it.");
		}
		List<WaveformsPage.PreviewBar> list4 = WaveformsPage.PreviewGeometry(new byte[2] { 25, 100 }, Array.Empty<double>(), 2000.0, 600.0, 100.0);
		if (list4.Count != 80 || list4[0].Height != 25.0 || list4[1].Height != 100.0)
		{
			throw new Exception("Opossum envelope must retain 25 ms amplitudes without a fake frequency.");
		}
		(string, string, bool)[] array2 = new (string, string, bool)[3]
		{
			("脉冲", "pulse", true),
			("压缩", "compress", true),
			("树荫", "shade", false)
		};
		for (int num2 = 0; num2 < array2.Length; num2++)
		{
			(string, string, bool) tuple = array2[num2];
			string name = tuple.Item1;
			string suffix = tuple.Item2;
			bool changes = tuple.Item3;
			builtinList.SelectedItem = builtinList.Items.OfType<WaveformItem>().Single((WaveformItem wave) => wave.Name == name);
			await Task.Delay(450);
			page.SetPreviewPlayback(play: false);
			Root.UpdateLayout();
			double[] array3 = WaveformsPage.BuildPhase(Convert.FromHexString((await ViewModel.WaveformOperationAsync("waveform_preview", new JsonObject
			{
				["kind"] = "coyote",
				["id"] = ((WaveformItem)builtinList.SelectedItem).Id
			}))["frequency_hex"].GetValue<string>()));
			double[] source = array3.Zip(array3.Skip(1), (double a, double b) => b - a).ToArray();
			Microsoft.UI.Xaml.Shapes.Rectangle[] array4 = (from b in Descendants(page).OfType<Canvas>().Single((Canvas c) => c.Name == "PreviewCanvas").Children.OfType<Microsoft.UI.Xaml.Shapes.Rectangle>()
				where b.Visibility == Visibility.Visible
				select b).ToArray();
			if (Descendants(page).OfType<Canvas>().Count() != 1 || array4.Length == 0 || array4.Any((Microsoft.UI.Xaml.Shapes.Rectangle b) => b.Height <= 0.0) || array4.Max((Microsoft.UI.Xaml.Shapes.Rectangle b) => b.Height) - array4.Min((Microsoft.UI.Xaml.Shapes.Rectangle b) => b.Height) > 0.01 || source.Max() - source.Min() > 0.01 != changes)
			{
				throw new Exception("Constant amplitude/frequency must share one truthful pulse plot: " + name);
			}
			await CaptureAsync("waveform-frequency-" + suffix);
		}
		if (WaveformsPage.FrequencyHz(10) != 100.0 || WaveformsPage.FrequencyHz(100) != 10.0 || WaveformsPage.FrequencyHz(200) != 1.6666666666666667 || WaveformsPage.FrequencyHz(240) != 1.0)
		{
			throw new Exception("Coyote frequency bytes were not decoded to real Hz.");
		}
		string pulsePath = System.IO.Path.Combine(App.TestDirectory, "smoke.pulse");
		File.WriteAllText(pulsePath, "Dungeonlab+pulse:0,1,16=0,83,3,1,1/0-1,100-1");
		await page.ImportPathsAsync(new string[1] { pulsePath });
		await page.ImportPathsAsync(new string[1] { pulsePath });
		Microsoft.UI.Xaml.Controls.ListView[] source2 = Descendants(page).OfType<Microsoft.UI.Xaml.Controls.ListView>().ToArray();
		Microsoft.UI.Xaml.Controls.ListView library = source2.Single((Microsoft.UI.Xaml.Controls.ListView l) => l.Name == "LibraryList");
		Microsoft.UI.Xaml.Controls.ListView enabled = source2.Single((Microsoft.UI.Xaml.Controls.ListView l) => l.Name == "EnabledList");
		WaveformItem imported = library.Items.OfType<WaveformItem>().Single((WaveformItem i) => !i.Builtin);
		library.SelectedItem = imported;
		await Task.Delay(150);
		if (!Descendants(page).OfType<Canvas>().Single((Canvas c) => c.Name == "PreviewCanvas").Children.OfType<Microsoft.UI.Xaml.Shapes.Rectangle>().Any((Microsoft.UI.Xaml.Shapes.Rectangle bar) => bar.Height > 0.0) || !page.IsPreviewAnimating)
		{
			throw new Exception("Dynamic waveform histogram did not render/start.");
		}
		int frame = page.PreviewFrameCount;
		await Task.Delay(100);
		if (page.PreviewFrameCount <= frame)
		{
			throw new Exception("Waveform histogram is static instead of animated.");
		}
		page.SetPreviewPlayback(play: false);
		frame = page.PreviewFrameCount;
		await Task.Delay(100);
		if (page.IsPreviewAnimating || page.PreviewFrameCount != frame)
		{
			throw new Exception("Pause preview did not freeze the visual clock.");
		}
		page.SetPreviewPlayback(play: true);
		await Task.Delay(100);
		if (!page.IsPreviewAnimating || page.PreviewFrameCount <= frame)
		{
			throw new Exception("Preview did not resume.");
		}
		await page.MoveSelectionAsync(new string[1] { imported.Id }.ToHashSet(), enable: true);
		if (!enabled.Items.OfType<WaveformItem>().Any((WaveformItem i) => i.Id == imported.Id) || library.Items.OfType<WaveformItem>().Any((WaveformItem i) => i.Id == imported.Id))
		{
			throw new Exception("Cross-list waveform move failed.");
		}
		await page.MoveSelectionAsync(new string[1] { imported.Id }.ToHashSet(), enable: false);
		if (enabled.Items.OfType<WaveformItem>().Any((WaveformItem i) => i.Id == imported.Id))
		{
			throw new Exception("Waveform removal failed.");
		}
		string[] source3 = (from i in enabled.Items.OfType<WaveformItem>()
			select i.Id).Prepend(imported.Id).ToArray();
		await ViewModel.WaveformOperationAsync("waveform_select", new JsonObject
		{
			["kind"] = "coyote",
			["enabled"] = new JsonArray(((IEnumerable<string>)source3).Select((Func<string, JsonNode>)((string id) => JsonValue.Create(id))).ToArray())
		});
		ChannelViewModel coyote = ViewModel.Devices[0].Channels[0];
		ChannelViewModel channelViewModel = ViewModel.Devices[1].Channels[0];
		if (coyote.WaveformChoices[0].Name != imported.Name || channelViewModel.Waveforms.Contains(imported.Id))
		{
			throw new Exception("Waveform library display names/isolation failed.");
		}
		coyote.Waveform = imported.Id;
		await ViewModel.PendingApplyTask;
		Navigation.SelectedItem = Navigation.MenuItems[1];
		await Task.Delay(150);
		Root.UpdateLayout();
		if (page.IsPreviewAnimating)
		{
			throw new Exception("Outgoing waveform page retained its animation timer.");
		}
		foreach (SettingsExpander item in from e in Descendants(ContentFrame).OfType<SettingsExpander>()
			where e.Name == "ChannelSettings"
			select e)
		{
			item.IsExpanded = true;
		}
		await Task.Delay(250);
		Root.UpdateLayout();
		foreach (ItemsRepeater item2 in Descendants(ContentFrame).OfType<ItemsRepeater>())
		{
			item2.VerticalCacheLength = 100.0;
		}
		Root.UpdateLayout();
		await Task.Delay(250);
		OpenPlaybackPage(coyote);
		await Task.Delay(150);
		Root.UpdateLayout();
		Microsoft.UI.Xaml.Controls.ComboBox comboBox = Descendants(ContentFrame).OfType<Microsoft.UI.Xaml.Controls.ComboBox>().Single((Microsoft.UI.Xaml.Controls.ComboBox b) => AutomationProperties.GetName(b) == "固定波形");
		if (comboBox.SelectedValue as string != imported.Id || (comboBox.SelectedItem as Zone)?.Name != imported.Name)
		{
			throw new Exception("Imported waveform selection did not survive page navigation.");
		}
		if ((await _client.CallAsync("init"))["data"]["settings"]["dglab3"]["coyote"]["channel_a"]["depth"]["waveform"].GetValue<string>() != imported.Id)
		{
			throw new Exception("Imported waveform was not hot-applied.");
		}
		coyote.Waveform = "纯粹";
		await ViewModel.PendingApplyTask;
		OpenWaveforms();
		await Task.Delay(100);
		page = (WaveformsPage)ContentFrame.Content;
		await page.LoadTask;
		Microsoft.UI.Xaml.Controls.ComboBox kindBox = Descendants(page).OfType<Microsoft.UI.Xaml.Controls.ComboBox>().Single((Microsoft.UI.Xaml.Controls.ComboBox b) => b.Name == "KindBox");
		SizeInt32 originalSize = AppWindow.Size;
		double scale = Root.XamlRoot.RasterizationScale;
		int[] array5 = new int[3] { 880, 940, 1120 };
		foreach (int num3 in array5)
		{
			AppWindow.Resize(new SizeInt32((int)Math.Ceiling((double)num3 * scale), originalSize.Height));
			await Task.Delay(100);
			Root.UpdateLayout();
			string[] array6 = new string[2] { "Library", "Enabled" };
			foreach (string prefix in array6)
			{
				TextBlock textBlock3 = Descendants(page).OfType<TextBlock>().Single((TextBlock t) => t.Name == prefix + "Heading");
				Border border = Descendants(page).OfType<Border>().Single((Border b) => b.Name == prefix + "Container");
				if ((object)VisualTreeHelper.GetParent(textBlock3) != VisualTreeHelper.GetParent(border) || Math.Abs(textBlock3.TransformToVisual(page).TransformPoint(default).X - border.TransformToVisual(page).TransformPoint(default).X) > 0.01)
				{
					throw new Exception("Waveform heading and sortable list must share an exact column: " + prefix);
				}
			}
		}
		AppWindow.Resize(originalSize);
		await Task.Delay(100);
		Root.UpdateLayout();
		string[] array7 = new string[2] { "light", "dark" };
		foreach (string suffix in array7)
		{
			ViewModel.Theme = suffix;
			Root.Background = new SolidColorBrush((suffix == "light") ? Windows.UI.Color.FromArgb(byte.MaxValue, 243, 243, 243) : Windows.UI.Color.FromArgb(byte.MaxValue, 32, 32, 32));
			array5 = new int[2] { 0, 1 };
			foreach (int index in array5)
			{
				kindBox.SelectedIndex = index;
				await Task.Delay(450);
				Root.UpdateLayout();
				Descendants(page).OfType<Microsoft.UI.Xaml.Controls.ListView>().Single((Microsoft.UI.Xaml.Controls.ListView l) => l.Name == "EnabledList").SelectedIndex = 0;
				await Task.Delay(150);
				Root.UpdateLayout();
				if (index == 1 && Descendants(page).OfType<Microsoft.UI.Xaml.Controls.ListView>().SelectMany((Microsoft.UI.Xaml.Controls.ListView l) => l.Items.OfType<WaveformItem>()).Any((WaveformItem i) => i.Id == imported.Id))
				{
					throw new Exception("Coyote waveform leaked into Opossum library.");
				}
				Border root = Descendants(page).OfType<Border>().Single((Border b) => b.Name == "PreviewCard");
				TextBlock previewTitle = Descendants(root).OfType<TextBlock>().Single((TextBlock t) => t.Name == "PreviewTitle");
				WaveformItem waveformItem = (WaveformItem)Descendants(page).OfType<Microsoft.UI.Xaml.Controls.ListView>().Single((Microsoft.UI.Xaml.Controls.ListView l) => l.Name == "EnabledList").SelectedItem;
				if (previewTitle.Text != waveformItem.Name || Descendants(root).OfType<TextBlock>().Any((TextBlock t) => t != previewTitle && !string.IsNullOrEmpty(t.Text) && !InIcon(t)) || Descendants(root).Any((DependencyObject t) => !(t is ToggleButton) && ToolTipService.GetToolTip(t) != null))
				{
					throw new Exception("Waveform preview must show only the waveform name, chart and icon control.");
				}
				if (page.ActualWidth > ContentFrame.ActualWidth + 1.0 || Descendants(page).OfType<Microsoft.UI.Xaml.Controls.ListView>().Any((Microsoft.UI.Xaml.Controls.ListView l) => l.ActualHeight < 100.0))
				{
					throw new Exception("Waveform layout does not fit minimum window dimensions.");
				}
				await CaptureAsync($"{suffix}-waveforms-{index}");
			}
		}
		Root.Background = null;
		ViewModel.Theme = "system";
		NavigateBreadcrumb(0);
		if (!(ContentFrame.Content is GeneralPage) || AppTitleBar.IsBackButtonVisible || HeaderBreadcrumb.Visibility != Visibility.Visible || PageTitle.Visibility != Visibility.Collapsed || page.IsPreviewAnimating)
		{
			throw new Exception("Parent breadcrumb navigation or animation cleanup failed.");
		}
		static bool InIcon(DependencyObject node)
		{
			DependencyObject dependencyObject = node;
			while (dependencyObject != null)
			{
				if (dependencyObject is IconElement)
				{
					return true;
				}
				dependencyObject = VisualTreeHelper.GetParent(dependencyObject);
			}
			return false;
		}
		static bool Shown(DependencyObject node)
		{
			DependencyObject dependencyObject = node;
			while (dependencyObject != null)
			{
				if (dependencyObject is UIElement { Visibility: not Visibility.Visible })
				{
					return false;
				}
				dependencyObject = VisualTreeHelper.GetParent(dependencyObject);
			}
			return true;
		}
	}

	[GeneratedCode("Microsoft.UI.Xaml.Markup.Compiler", " 3.0.0.2608")]
	[DebuggerNonUserCode]
	public void InitializeComponent()
	{
		if (!_contentLoaded)
		{
			_contentLoaded = true;
			Uri resourceLocator = new Uri("ms-appx:///MainWindow.xaml");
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
			Root = target.As<Grid>();
			Root.Loaded += RootLoaded;
			Root.ActualThemeChanged += ThemeChanged;
			break;
		case 3:
			AppTitleBar = target.As<TitleBar>();
			AppTitleBar.PaneToggleRequested += PaneToggleRequested;
			break;
		case 4:
			Navigation = target.As<NavigationView>();
			Navigation.SelectionChanged += NavigationChanged;
			break;
		case 5:
			AboutNavigationItem = target.As<NavigationViewItem>();
			break;
		case 6:
			LayoutArea = target.As<Grid>();
			break;
		case 7:
			HeaderPanel = target.As<StackPanel>();
			break;
		case 8:
			ContentFrame = target.As<Frame>();
			ContentFrame.SizeChanged += ContentFrameSizeChanged;
			break;
		case 9:
			HeaderBar = target.As<Grid>();
			break;
		case 10:
			GuidePanel = target.As<OnboardingGuide>();
			break;
		case 11:
			ErrorBar = target.As<InfoBar>();
			break;
		case 12:
			HeaderActions = target.As<Grid>();
			break;
		case 13:
			ServiceStatus = target.As<TextBlock>();
			break;
		case 14:
			GlobalActions = target.As<StackPanel>();
			break;
		case 15:
			PauseButton = target.As<ToggleButton>();
			break;
		case 16:
			ServicePlaybackIcon = target.As<FontIcon>();
			break;
		case 17:
			PageTitle = target.As<TextBlock>();
			break;
		case 18:
			HeaderBreadcrumb = target.As<BreadcrumbBar>();
			HeaderBreadcrumb.ItemClicked += BreadcrumbClicked;
			HeaderBreadcrumb.LayoutUpdated += BreadcrumbLayoutUpdated;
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
