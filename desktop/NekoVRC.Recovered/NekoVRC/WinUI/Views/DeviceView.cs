using System;
using System.CodeDom.Compiler;
using System.Diagnostics;
using CommunityToolkit.WinUI.Controls;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Markup;
using WinRT;
using WinRT.Neko_VRCVtableClasses;

namespace NekoVRC.WinUI.Views;

[WinRTRuntimeClassName("Microsoft.UI.Xaml.IUIElementOverrides")]
[WinRTExposedType(typeof(NekoVRC_WinUI_Views_DeviceViewWinRTTypeDetails))]
public sealed class DeviceView : UserControl, IComponentConnector
{
	[GeneratedCode("Microsoft.UI.Xaml.Markup.Compiler", " 3.0.0.2608")]
	private StackPanel ConnectionActions;

	[GeneratedCode("Microsoft.UI.Xaml.Markup.Compiler", " 3.0.0.2608")]
	private bool _contentLoaded;

	public DeviceView()
	{
		InitializeComponent();
	}

	private void CurveClicked(object sender, RoutedEventArgs e)
	{
		App.CurrentWindow?.OpenCurvePage((ChannelViewModel)((FrameworkElement)sender).DataContext);
	}

	private void ParametersClicked(object sender, RoutedEventArgs e)
	{
		App.CurrentWindow?.OpenParametersPage((ChannelViewModel)((FrameworkElement)sender).DataContext);
	}

	private void PlaybackClicked(object sender, RoutedEventArgs e)
	{
		App.CurrentWindow?.OpenPlaybackPage((ChannelViewModel)((FrameworkElement)sender).DataContext);
	}

	[GeneratedCode("Microsoft.UI.Xaml.Markup.Compiler", " 3.0.0.2608")]
	[DebuggerNonUserCode]
	public void InitializeComponent()
	{
		if (!_contentLoaded)
		{
			_contentLoaded = true;
			Uri resourceLocator = new Uri("ms-appx:///Views/DeviceView.xaml");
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
		case 3:
			target.As<SettingsCard>().Click += PlaybackClicked;
			break;
		case 4:
			target.As<SettingsCard>().Click += ParametersClicked;
			break;
		case 5:
			target.As<SettingsCard>().Click += CurveClicked;
			break;
		case 6:
			ConnectionActions = target.As<StackPanel>();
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
