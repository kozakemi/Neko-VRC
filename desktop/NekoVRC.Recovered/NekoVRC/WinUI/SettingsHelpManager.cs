using System;
using System.Collections.Generic;
using System.Linq;
using CommunityToolkit.WinUI.Controls;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using NekoVRC.WinUI.Controls;
using Windows.Foundation;

namespace NekoVRC.WinUI;

internal sealed class SettingsHelpManager : IDisposable
{
	private static readonly DependencyProperty RegisteredProperty = DependencyProperty.RegisterAttached("Registered", typeof(bool), typeof(SettingsHelpManager), new PropertyMetadata(false));

	private readonly FrameworkElement _root;

	private readonly Panel _host;

	private readonly Border _tooltipOwner = new Border
	{
		Width = 0.0,
		Height = 0.0,
		IsHitTestVisible = false
	};

	private readonly HashSet<FrameworkElement> _live = new HashSet<FrameworkElement>();

	private readonly DispatcherTimer _delay = new DispatcherTimer
	{
		Interval = TimeSpan.FromMilliseconds(600L)
	};

	private readonly ToolTip _disabledTip = new ToolTip();

	private FrameworkElement? _hover;

	private readonly PointerEventHandler _pointerMoved;

	private readonly PointerEventHandler _pointerExited;

	private readonly PointerEventHandler _pointerPressed;

	internal bool DisabledTipOpen => _disabledTip.IsOpen;

	internal string DisabledTipText => _disabledTip.Content?.ToString() ?? "";

	internal string HoverState => $"live={_live.Count}, target={_hover?.GetType().Name}, tip={_disabledTip.IsOpen}, text={DisabledTipText}";

	internal SettingsHelpManager(Panel root)
	{
		_root = root;
		_host = root;
		root.Children.Add(_tooltipOwner);
		ToolTipService.SetToolTip(_tooltipOwner, _disabledTip);
		_delay.Tick += (object? _, object _) =>
		{
			_delay.Stop();
			if (!(_hover == null) && _hover.IsLoaded)
			{
				_disabledTip.XamlRoot = _root.XamlRoot;
				_disabledTip.PlacementTarget = _hover;
				_disabledTip.Content = Describe(_hover);
				_disabledTip.IsOpen = true;
			}
		};
		_pointerMoved = (object _, PointerRoutedEventArgs e) =>
		{
			PointerPoint currentPoint = e.GetCurrentPoint(_root);
			if (currentPoint.Properties.IsLeftButtonPressed)
			{
				Close();
			}
			else
			{
				HoverAt(currentPoint.Position);
			}
		};
		_pointerExited = (object _, PointerRoutedEventArgs e) =>
		{
			if (!new Rect(0.0, 0.0, _root.ActualWidth, _root.ActualHeight).Contains(e.GetCurrentPoint(_root).Position))
			{
				Close();
			}
		};
		_pointerPressed = (object _, PointerRoutedEventArgs _) =>
		{
			Close();
		};
		_root.AddHandler(UIElement.PointerMovedEvent, _pointerMoved, handledEventsToo: true);
		_root.AddHandler(UIElement.PointerExitedEvent, _pointerExited, handledEventsToo: true);
		_root.AddHandler(UIElement.PointerPressedEvent, _pointerPressed, handledEventsToo: true);
	}

	internal void Apply(DependencyObject root)
	{
		HashSet<DependencyObject> visited = new HashSet<DependencyObject>();
		Walk(root);
		void Walk(DependencyObject node)
		{
			if (visited.Add(node))
			{
				if (node is ItemsRepeater itemsRepeater && !(bool)itemsRepeater.GetValue(RegisteredProperty))
				{
					itemsRepeater.SetValue(RegisteredProperty, true);
					itemsRepeater.ElementPrepared += (ItemsRepeater _, ItemsRepeaterElementPreparedEventArgs e) =>
					{
						Apply(e.Element);
					};
				}
				if (node is FrameworkElement element && HelpCatalog.Resolve(element) != null)
				{
					Register(element);
				}
				for (int num = 0; num < VisualTreeHelper.GetChildrenCount(node); num++)
				{
					Walk(VisualTreeHelper.GetChild(node, num));
				}
				if (node is SettingsExpander settingsExpander)
				{
					foreach (DependencyObject item in settingsExpander.Items.OfType<DependencyObject>())
					{
						Walk(item);
					}
				}
			}
		}
	}

	private void Register(FrameworkElement element)
	{
		if (!(bool)element.GetValue(RegisteredProperty))
		{
			element.SetValue(RegisteredProperty, true);
			element.Loaded += (object _, RoutedEventArgs _) =>
			{
				_live.Add(element);
				Update(element);
			};
			element.Unloaded += (object _, RoutedEventArgs _) =>
			{
				_live.Remove(element);
				if (_hover == element)
				{
					Close();
				}
			};
			if (element is Control control)
			{
				control.IsEnabledChanged += (object _, DependencyPropertyChangedEventArgs _) =>
				{
					Update(element);
				};
			}
			element.GotFocus += (object _, RoutedEventArgs e) =>
			{
				if (e.OriginalSource == element && element is Control && element.FocusState == FocusState.Keyboard && ToolTipService.GetToolTip(element) is ToolTip toolTip)
				{
					toolTip.XamlRoot = element.XamlRoot;
					toolTip.IsOpen = true;
				}
			};
			element.LostFocus += (object _, RoutedEventArgs _) =>
			{
				if (ToolTipService.GetToolTip(element) is ToolTip toolTip)
				{
					toolTip.IsOpen = false;
				}
			};
		}
		if (element.IsLoaded)
		{
			_live.Add(element);
		}
		Update(element);
	}

	internal static string Describe(FrameworkElement element)
	{
		string text = HelpCatalog.Resolve(element) ?? "";
		if (!(element is Control { IsEnabled: false }))
		{
			return text;
		}
		string text2;
		if (element.DataContext is ChannelViewModel channelViewModel)
		{
			if (channelViewModel.ConfigurationEditable)
			{
				if (channelViewModel.Enabled)
				{
					text2 = ((!channelViewModel.ExtraEnabled && text.Contains("触摸")) ? "请先启用自定义 OSC 参数" : "请先开启对应功能");
				}
				else
				{
					text2 = "请先启用当前通道";
				}
			}
			else
			{
				text2 = "关闭 A/B 同步后可单独修改 B";
			}
		}
		else
		{
			text2 = "请先完成所需条件或等待当前操作结束";
		}
		return text.TrimEnd('。') + "；" + text2 + "。";
	}

	private static void Update(FrameworkElement element)
	{
		string text = Describe(element);
		AutomationProperties.SetHelpText(element, text);
		if ((!(element is Slider) && !(element is RangeSlider)) || 1 == 0)
		{
			if (ToolTipService.GetToolTip(element) is ToolTip toolTip)
			{
				toolTip.Content = text;
				return;
			}
			ToolTipService.SetToolTip(element, new ToolTip
			{
				Content = text
			});
		}
	}

	private bool Contains(FrameworkElement element, Point point)
	{
		if (!element.IsLoaded || element.ActualWidth <= 0.0 || element.ActualHeight <= 0.0)
		{
			return false;
		}
		DependencyObject dependencyObject = element;
		while (dependencyObject != null)
		{
			if (dependencyObject is UIElement { Visibility: Visibility.Collapsed })
			{
				return false;
			}
			FrameworkElement frameworkElement = dependencyObject as FrameworkElement;
			bool flag = (object)frameworkElement != null;
			if (flag)
			{
				bool flag2 = dependencyObject == element;
				if (!flag2)
				{
					bool flag3 = ((dependencyObject is ScrollViewer || dependencyObject is Frame) ? true : false);
					flag2 = flag3;
				}
				flag = flag2;
			}
			if (flag)
			{
				Point point2 = frameworkElement.TransformToVisual(_root).TransformPoint(default);
				if (!new Rect(point2.X, point2.Y, frameworkElement.ActualWidth, frameworkElement.ActualHeight).Contains(point))
				{
					return false;
				}
			}
			dependencyObject = VisualTreeHelper.GetParent(dependencyObject);
		}
		return true;
	}

	internal void HoverAt(Point point)
	{
		FrameworkElement frameworkElement = _live.Where((FrameworkElement e) => e is Control { IsEnabled: false } && Contains(e, point)).OrderByDescending(Depth).FirstOrDefault();
		if (!(frameworkElement == _hover))
		{
			Close();
			_hover = frameworkElement;
			if (frameworkElement != null)
			{
				_delay.Start();
			}
		}
		static int Depth(DependencyObject node)
		{
			int num = 0;
			while ((node = VisualTreeHelper.GetParent(node)) != null)
			{
				num++;
			}
			return num;
		}
	}

	internal void Close()
	{
		_delay.Stop();
		_disabledTip.IsOpen = false;
		_hover = null;
	}

	public void Dispose()
	{
		Close();
		_live.Clear();
		_root.RemoveHandler(UIElement.PointerMovedEvent, _pointerMoved);
		_root.RemoveHandler(UIElement.PointerExitedEvent, _pointerExited);
		_root.RemoveHandler(UIElement.PointerPressedEvent, _pointerPressed);
		ToolTipService.SetToolTip(_tooltipOwner, null);
		_host.Children.Remove(_tooltipOwner);
	}
}
