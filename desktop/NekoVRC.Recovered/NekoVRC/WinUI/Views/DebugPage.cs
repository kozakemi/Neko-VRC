using System;
using System.CodeDom.Compiler;
using System.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;
using WinRT;
using WinRT.Neko_VRCVtableClasses;

namespace NekoVRC.WinUI.Views;

[WinRTRuntimeClassName("Microsoft.UI.Xaml.IUIElementOverrides")]
[WinRTExposedType(typeof(NekoVRC_WinUI_Views_WaveformsPageWinRTTypeDetails))]
public sealed class DebugPage : Page, IComponentConnector
{
	[GeneratedCode("Microsoft.UI.Xaml.Markup.Compiler", " 3.0.0.2608")]
	private bool _contentLoaded;

	public DebugPage()
	{
		InitializeComponent();
	}

	private void LogTextChanged(object sender, TextChangedEventArgs e)
	{
		FollowLatest((TextBox)sender);
	}

	private void LogLoaded(object sender, RoutedEventArgs e)
	{
		FollowLatest((TextBox)sender);
	}

	private static void FollowLatest(TextBox textBox)
	{
		textBox.DispatcherQueue.TryEnqueue(() =>
		{
			if (!(textBox.XamlRoot == null))
			{
				textBox.UpdateLayout();
				textBox.SelectionStart = textBox.Text.Length;
				ScrollViewer scrollViewer = FindScroll(textBox);
				scrollViewer?.ChangeView(null, scrollViewer.ScrollableHeight, null, disableAnimation: true);
			}
		});
	}

	private static ScrollViewer? FindScroll(DependencyObject root)
	{
		for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
		{
			DependencyObject child = VisualTreeHelper.GetChild(root, i);
			if (child is ScrollViewer result)
			{
				return result;
			}
			ScrollViewer scrollViewer = FindScroll(child);
			if (scrollViewer != null)
			{
				return scrollViewer;
			}
		}
		return null;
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
			Uri resourceLocator = new Uri("ms-appx:///Views/DebugPage.xaml");
			RecoveredBuildDiagnostics.Load(this, resourceLocator, ComponentResourceLocation.Application);
		}
	}

	[GeneratedCode("Microsoft.UI.Xaml.Markup.Compiler", " 3.0.0.2608")]
	[DebuggerNonUserCode]
	public void Connect(int connectionId, object target)
	{
        RecoveredBuildDiagnostics.Record($"Connect {GetType().FullName} {connectionId} {target?.GetType().FullName}");
		if (connectionId == 2)
		{
			TextBox textBox = target.As<TextBox>();
			textBox.TextChanged += LogTextChanged;
			textBox.Loaded += LogLoaded;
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
