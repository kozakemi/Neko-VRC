using System;
using System.CodeDom.Compiler;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.Navigation;
using WinRT;
using WinRT.Neko_VRCVtableClasses;

namespace NekoVRC.WinUI.Views;

[WinRTRuntimeClassName("Microsoft.UI.Xaml.IUIElementOverrides")]
[WinRTExposedType(typeof(NekoVRC_WinUI_Views_WaveformsPageWinRTTypeDetails))]
public sealed class PlaybackPage : Page, IComponentConnector
{
	private bool _changing;

	[GeneratedCode("Microsoft.UI.Xaml.Markup.Compiler", " 3.0.0.2608")]
	private InfoBar Notice;

	[GeneratedCode("Microsoft.UI.Xaml.Markup.Compiler", " 3.0.0.2608")]
	private ListView PlaylistView;

	[GeneratedCode("Microsoft.UI.Xaml.Markup.Compiler", " 3.0.0.2608")]
	private ComboBox AddWaveform;

	[GeneratedCode("Microsoft.UI.Xaml.Markup.Compiler", " 3.0.0.2608")]
	private StackPanel TransportControls;

	[GeneratedCode("Microsoft.UI.Xaml.Markup.Compiler", " 3.0.0.2608")]
	private SymbolIcon PlaybackOrderIcon;

	[GeneratedCode("Microsoft.UI.Xaml.Markup.Compiler", " 3.0.0.2608")]
	private bool _contentLoaded;

	private ChannelViewModel Channel => (ChannelViewModel)DataContext;

	public PlaybackPage()
	{
		InitializeComponent();
	}

	protected override void OnNavigatedTo(NavigationEventArgs e)
	{
		base.OnNavigatedTo(e);
		DataContext = e.Parameter;
	}

	private void AddClicked(object sender, RoutedEventArgs e)
	{
		if (AddWaveform.SelectedValue is string id)
		{
			Channel.AddPlaylist(id);
		}
	}

	private void RemoveClicked(object sender, RoutedEventArgs e)
	{
		Channel.RemovePlaylist((PlaylistEntry)((FrameworkElement)sender).DataContext);
	}

	private async void PlayClicked(object sender, RoutedEventArgs e)
	{
		await PlayAsync((PlaylistEntry)((FrameworkElement)sender).DataContext);
	}

	private async void PlaySelectedClicked(object sender, RoutedEventArgs e)
	{
		await PlayAsync((PlaylistView.SelectedItem as PlaylistEntry) ?? CurrentEntry());
	}

	private async void PreviousClicked(object sender, RoutedEventArgs e)
	{
		await StepAsync(-1);
	}

	private async void NextClicked(object sender, RoutedEventArgs e)
	{
		await StepAsync(1);
	}

	private async void PlaylistDoubleTapped(object sender, DoubleTappedRoutedEventArgs e)
	{
		await PlayAsync(PlaylistView.SelectedItem as PlaylistEntry);
	}

	private PlaylistEntry? CurrentEntry()
	{
		return Channel.Playlist.FirstOrDefault((PlaylistEntry p) => p.Id == Channel.CurrentWaveformId) ?? Channel.Playlist.FirstOrDefault();
	}

	internal Task StepAsync(int direction)
	{
		if (Channel.Playlist.Count == 0)
		{
			return Task.CompletedTask;
		}
		int index = (Channel.Playlist.IndexOf(CurrentEntry()) + direction + Channel.Playlist.Count) % Channel.Playlist.Count;
		return PlayAsync(Channel.Playlist[index]);
	}

	internal async Task PlayAsync(PlaylistEntry? entry)
	{
		if (_changing || entry == null)
		{
			return;
		}
		_changing = true;
		TransportControls.Opacity = 0.6;
		try
		{
			await App.CurrentWindow.ViewModel.PlayWaveformAsync(Channel, entry.Id);
			PlaylistView.SelectedItem = entry;
			Notice.IsOpen = false;
		}
		catch (Exception ex)
		{
			Notice.Message = ex.Message;
			Notice.IsOpen = true;
		}
		finally
		{
			_changing = false;
			TransportControls.Opacity = 1.0;
		}
	}

	[GeneratedCode("Microsoft.UI.Xaml.Markup.Compiler", " 3.0.0.2608")]
	[DebuggerNonUserCode]
	public void InitializeComponent()
	{
		if (!_contentLoaded)
		{
			_contentLoaded = true;
			Uri resourceLocator = new Uri("ms-appx:///Views/PlaybackPage.xaml");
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
			Notice = target.As<InfoBar>();
			break;
		case 3:
			PlaylistView = target.As<ListView>();
			PlaylistView.DoubleTapped += PlaylistDoubleTapped;
			break;
		case 5:
			target.As<Button>().Click += PlayClicked;
			break;
		case 6:
			target.As<Button>().Click += RemoveClicked;
			break;
		case 7:
			AddWaveform = target.As<ComboBox>();
			break;
		case 8:
			target.As<Button>().Click += AddClicked;
			break;
		case 9:
			TransportControls = target.As<StackPanel>();
			break;
		case 10:
			target.As<Button>().Click += PreviousClicked;
			break;
		case 11:
			target.As<Button>().Click += PlaySelectedClicked;
			break;
		case 12:
			target.As<Button>().Click += NextClicked;
			break;
		case 13:
			PlaybackOrderIcon = target.As<SymbolIcon>();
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
