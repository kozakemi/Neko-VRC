using System;
using System.CodeDom.Compiler;
using System.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.Navigation;
using NekoVRC.WinUI.Controls;
using WinRT;
using WinRT.Neko_VRCVtableClasses;

namespace NekoVRC.WinUI.Views;

[WinRTRuntimeClassName("Microsoft.UI.Xaml.IUIElementOverrides")]
[WinRTExposedType(typeof(NekoVRC_WinUI_Views_WaveformsPageWinRTTypeDetails))]
public sealed class CurvePage : Page, IComponentConnector
{
	[GeneratedCode("Microsoft.UI.Xaml.Markup.Compiler", " 3.0.0.2608")]
	private ScrollViewer CurveScroll;

	[GeneratedCode("Microsoft.UI.Xaml.Markup.Compiler", " 3.0.0.2608")]
	private DepthCurveEditor Editor;

	[GeneratedCode("Microsoft.UI.Xaml.Markup.Compiler", " 3.0.0.2608")]
	private bool _contentLoaded;

	public CurvePage()
	{
		InitializeComponent();
	}

	protected override void OnNavigatedTo(NavigationEventArgs e)
	{
		base.OnNavigatedTo(e);
		DataContext = e.Parameter;
		Editor.SetBinding(DepthCurveEditor.ValuesProperty, new Binding
		{
			Source = e.Parameter,
			Path = new PropertyPath("DepthCurve"),
			Mode = BindingMode.TwoWay
		});
	}

	protected override void OnNavigatedFrom(NavigationEventArgs e)
	{
		Editor.StopResponsePreview();
		base.OnNavigatedFrom(e);
	}

	[GeneratedCode("Microsoft.UI.Xaml.Markup.Compiler", " 3.0.0.2608")]
	[DebuggerNonUserCode]
	public void InitializeComponent()
	{
		if (!_contentLoaded)
		{
			_contentLoaded = true;
			Uri resourceLocator = new Uri("ms-appx:///Views/CurvePage.xaml");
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
			CurveScroll = target.As<ScrollViewer>();
			break;
		case 3:
			Editor = target.As<DepthCurveEditor>();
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
