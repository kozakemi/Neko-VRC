using System;
using System.CodeDom.Compiler;
using System.Diagnostics;
using CommunityToolkit.WinUI.Controls;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.Navigation;
using WinRT;
using WinRT.Neko_VRCVtableClasses;

namespace NekoVRC.WinUI.Views;

[WinRTRuntimeClassName("Microsoft.UI.Xaml.IUIElementOverrides")]
[WinRTExposedType(typeof(NekoVRC_WinUI_Views_WaveformsPageWinRTTypeDetails))]
public sealed class ParametersPage : Page, IComponentConnector
{
	[GeneratedCode("Microsoft.UI.Xaml.Markup.Compiler", " 3.0.0.2608")]
	private SettingsExpander ContactsSettings;

	[GeneratedCode("Microsoft.UI.Xaml.Markup.Compiler", " 3.0.0.2608")]
	private SettingsExpander PanelSettings;

	[GeneratedCode("Microsoft.UI.Xaml.Markup.Compiler", " 3.0.0.2608")]
	private SettingsExpander OscParametersSettings;

	[GeneratedCode("Microsoft.UI.Xaml.Markup.Compiler", " 3.0.0.2608")]
	private bool _contentLoaded;

	public ParametersPage()
	{
		InitializeComponent();
	}

	protected override void OnNavigatedTo(NavigationEventArgs e)
	{
		base.OnNavigatedTo(e);
		DataContext = e.Parameter;
	}

	[GeneratedCode("Microsoft.UI.Xaml.Markup.Compiler", " 3.0.0.2608")]
	[DebuggerNonUserCode]
	public void InitializeComponent()
	{
		if (!_contentLoaded)
		{
			_contentLoaded = true;
			Uri resourceLocator = new Uri("ms-appx:///Views/ParametersPage.xaml");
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
			ContactsSettings = target.As<SettingsExpander>();
			break;
		case 4:
			PanelSettings = target.As<SettingsExpander>();
			break;
		case 5:
			OscParametersSettings = target.As<SettingsExpander>();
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
