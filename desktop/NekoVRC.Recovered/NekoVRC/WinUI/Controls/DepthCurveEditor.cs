using System;
using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using WinRT;
using WinRT.Neko_VRCVtableClasses;
using Windows.Foundation;
using Windows.System;

namespace NekoVRC.WinUI.Controls;

[WinRTRuntimeClassName("Microsoft.UI.Xaml.IUIElementOverrides")]
[WinRTExposedType(typeof(NekoVRC_WinUI_Views_DeviceViewWinRTTypeDetails))]
public sealed class DepthCurveEditor : UserControl, IComponentConnector
{
	public static readonly DependencyProperty ValuesProperty = DependencyProperty.Register("Values", typeof(object), typeof(DepthCurveEditor), new PropertyMetadata(null, (DependencyObject sender, DependencyPropertyChangedEventArgs _) =>
	{
		((DepthCurveEditor)sender).Refresh();
	}));

	private readonly Thumb[] _handles = new Thumb[6];

	private readonly ToolTip[] _tips = new ToolTip[6];

	private readonly List<Line> _gridLines = new List<Line>();

	private readonly TextBlock[] _xLabels = new TextBlock[6];

	private readonly TextBlock[] _yLabels = new TextBlock[6];

	private Polyline? _line;

	private int _dragging = -1;

	private double _dragValue;

	private readonly DispatcherTimer _responseTimer = new DispatcherTimer
	{
		Interval = TimeSpan.FromMilliseconds(50L)
	};

	private readonly Stopwatch _responseClock = new Stopwatch();

	[GeneratedCode("Microsoft.UI.Xaml.Markup.Compiler", " 3.0.0.2608")]
	private StackPanel ResponseSection;

	[GeneratedCode("Microsoft.UI.Xaml.Markup.Compiler", " 3.0.0.2608")]
	private StackPanel ResponseSettings;

	[GeneratedCode("Microsoft.UI.Xaml.Markup.Compiler", " 3.0.0.2608")]
	private Canvas ResponsePlot;

	[GeneratedCode("Microsoft.UI.Xaml.Markup.Compiler", " 3.0.0.2608")]
	private Canvas YAxis;

	[GeneratedCode("Microsoft.UI.Xaml.Markup.Compiler", " 3.0.0.2608")]
	private Canvas Plot;

	[GeneratedCode("Microsoft.UI.Xaml.Markup.Compiler", " 3.0.0.2608")]
	private Canvas XAxis;

	[GeneratedCode("Microsoft.UI.Xaml.Markup.Compiler", " 3.0.0.2608")]
	private Button ResetButton;

	[GeneratedCode("Microsoft.UI.Xaml.Markup.Compiler", " 3.0.0.2608")]
	private bool _contentLoaded;

	public object? Values
	{
		get
		{
			return GetValue(ValuesProperty);
		}
		set
		{
			SetValue(ValuesProperty, value);
		}
	}

	private double[] Points
	{
		get
		{
			if (!(Values is IEnumerable<double> source))
			{
				return Linear();
			}
			return source.ToArray();
		}
	}

	internal bool ResponsePreviewRunning => _responseTimer.IsEnabled;

	private static double[] Linear()
	{
		return new double[6] { 0.0, 20.0, 40.0, 60.0, 80.0, 100.0 };
	}

	private void ResponsePlotLoaded(object sender, RoutedEventArgs args)
	{
		_responseClock.Restart();
		_responseTimer.Start();
		DrawResponse();
	}

	private void ResponsePlotUnloaded(object sender, RoutedEventArgs args)
	{
		StopResponsePreview();
	}

	internal void StopResponsePreview()
	{
		_responseTimer.Stop();
		_responseClock.Stop();
	}

	private void ResponsePlotSizeChanged(object sender, SizeChangedEventArgs args)
	{
		DrawResponse();
	}

	private void ResponseResetClicked(object sender, RoutedEventArgs e)
	{
		RestoreResponseDefaults();
	}

	internal void RestoreResponseDefaults()
	{
		if (DataContext is ChannelViewModel channelViewModel)
		{
			double riseTime = (channelViewModel.FallTime = 0.3);
			channelViewModel.RiseTime = riseTime;
			channelViewModel.BoostPercent = 10.0;
			channelViewModel.FrequencyStart = 1.0;
			channelViewModel.FrequencyFull = 2.0;
			channelViewModel.StrokeStart = 10.0;
			channelViewModel.StrokeFull = 40.0;
		}
	}

	private void DrawResponse()
	{
		if (DataContext is ChannelViewModel channelViewModel && !(ResponsePlot.ActualWidth <= 0.0))
		{
			Polyline polyline = new Polyline
			{
				Style = (Style)Resources["CurveLine"],
				StrokeDashArray = new DoubleCollection { 3.0, 3.0 },
				Opacity = 0.5
			};
			Polyline polyline2 = new Polyline
			{
				Style = (Style)Resources["CurveLine"]
			};
			double num = 0.0;
			double actualWidth = ResponsePlot.ActualWidth;
			double num2 = Math.Max(1.0, ResponsePlot.ActualHeight - 8.0);
			double num3 = _responseClock.Elapsed.TotalSeconds % 6.0;
			for (int i = 0; i <= 300; i++)
			{
				double num4 = (double)i * 0.02;
				double num5 = ((num4 >= 0.7 && num4 < 3.7) ? 0.8 : 0.0);
				double num6 = ((num5 > num) ? channelViewModel.RiseTime : channelViewModel.FallTime);
				num += (num5 - num) * ((num6 <= 0.0) ? 1.0 : (1.0 - Math.Exp((0.0 - Math.Log(10.0)) * 0.02 / num6)));
				polyline.Points.Add(new Point(num4 / 6.0 * actualWidth, num2 * (1.0 - num5)));
				polyline2.Points.Add(new Point(num4 / 6.0 * actualWidth, num2 * (1.0 - num)));
			}
			ResponsePlot.Children.Clear();
			ResponsePlot.Children.Add(polyline);
			ResponsePlot.Children.Add(polyline2);
			ResponsePlot.Children.Add(new Line
			{
				X1 = num3 / 6.0 * actualWidth,
				X2 = num3 / 6.0 * actualWidth,
				Y1 = 0.0,
				Y2 = num2,
				Style = (Style)Resources["CurveGridLine"]
			});
		}
	}

	public DepthCurveEditor()
	{
		InitializeComponent();
		_responseTimer.Tick += (object? _, object _) =>
		{
			DrawResponse();
		};
		Unloaded += (object _, RoutedEventArgs _) =>
		{
			_responseTimer.Stop();
		};
		for (int num = 0; num < 6; num++)
		{
			_gridLines.Add(new Line
			{
				Style = (Style)Resources["CurveGridLine"],
				IsHitTestVisible = false
			});
			_gridLines.Add(new Line
			{
				Style = (Style)Resources["CurveGridLine"],
				IsHitTestVisible = false
			});
		}
		foreach (Line gridLine in _gridLines)
		{
			Plot.Children.Add(gridLine);
		}
		_line = new Polyline
		{
			Style = (Style)Resources["CurveLine"],
			IsHitTestVisible = false
		};
		Plot.Children.Add(_line);
		for (int num2 = 0; num2 < 6; num2++)
		{
			int index = num2;
			Thumb thumb = new Thumb
			{
				Style = (Style)Resources["CurveHandle"]
			};
			ToolTip tip = new ToolTip
			{
				Placement = PlacementMode.Top
			};
			_handles[num2] = thumb;
			_tips[num2] = tip;
			ToolTipService.SetToolTip(thumb, tip);
			thumb.DragStarted += (object _, DragStartedEventArgs _) =>
			{
				BeginDrag(index);
			};
			thumb.DragDelta += (object _, DragDeltaEventArgs e) =>
			{
				DragVertical(e.VerticalChange);
			};
			thumb.DragCompleted += (object _, DragCompletedEventArgs _) =>
			{
				EndDrag();
			};
			thumb.KeyDown += (object _, KeyRoutedEventArgs e) =>
			{
				HandleKey(index, e);
			};
			thumb.GotFocus += (object _, RoutedEventArgs _) =>
			{
				tip.IsOpen = true;
			};
			thumb.LostFocus += (object _, RoutedEventArgs _) =>
			{
				if (_dragging != index)
				{
					tip.IsOpen = false;
				}
			};
			Plot.Children.Add(thumb);
			_xLabels[num2] = new TextBlock
			{
				Text = (num2 * 20).ToString(),
				FontSize = 12.0,
				Width = 32.0,
				TextAlignment = TextAlignment.Center
			};
			_yLabels[num2] = new TextBlock
			{
				Text = (num2 * 20).ToString(),
				FontSize = 12.0,
				Width = 28.0,
				TextAlignment = TextAlignment.Right
			};
			XAxis.Children.Add(_xLabels[num2]);
			YAxis.Children.Add(_yLabels[num2]);
		}
		Loaded += (object _, RoutedEventArgs _) =>
		{
			Refresh();
		};
		ActualThemeChanged += (FrameworkElement _, object _) =>
		{
			Refresh();
		};
		Unloaded += (object _, RoutedEventArgs _) =>
		{
			_dragging = -1;
			ToolTip[] tips = _tips;
			for (int i = 0; i < tips.Length; i++)
			{
				tips[i].IsOpen = false;
			}
		};
	}

	internal void SetPoint(int index, double value)
	{
		if (index >= 0 && index <= 5 && double.IsFinite(value))
		{
			double[] points = Points;
			points[index] = Math.Clamp(Math.Round(value), 0.0, 100.0);
			Values = points;
		}
	}

	internal void RestoreLinear()
	{
		Values = Linear();
	}

	internal void BeginDrag(int index)
	{
		_dragging = index;
		_dragValue = Points[index];
		_tips[index].IsOpen = true;
	}

	internal void DragVertical(double change)
	{
		if (_dragging >= 0 && double.IsFinite(change))
		{
			_dragValue = Math.Clamp(_dragValue - change * 100.0 / Math.Max(1.0, Plot.ActualHeight), 0.0, 100.0);
			SetPoint(_dragging, _dragValue);
		}
	}

	internal void EndDrag()
	{
		if (_dragging >= 0)
		{
			_tips[_dragging].IsOpen = false;
		}
		_dragging = -1;
	}

	private void ResetClicked(object sender, RoutedEventArgs e)
	{
		RestoreLinear();
	}

	private void PlotSizeChanged(object sender, SizeChangedEventArgs e)
	{
		Refresh();
	}

	private void HandleKey(int index, KeyRoutedEventArgs e)
	{
		double num = Points[index];
		switch (e.Key)
		{
		default:
			return;
		case VirtualKey.Up:
			num++;
			break;
		case VirtualKey.Down:
			num--;
			break;
		case VirtualKey.Home:
			num = 0.0;
			break;
		case VirtualKey.End:
			num = 100.0;
			break;
		case VirtualKey.Left:
		case VirtualKey.Right:
			return;
		}
		SetPoint(index, num);
		e.Handled = true;
	}

	private void Refresh()
	{
		if ((object)_line == null)
		{
			return;
		}
		double[] points = Points;
		if (points.Length == 6 && !points.Any((double v) => !double.IsFinite(v) || v < 0.0 || v > 100.0))
		{
			double actualWidth = Plot.ActualWidth;
			double actualHeight = Plot.ActualHeight;
			_line.Points = new PointCollection();
			for (int num = 0; num < 6; num++)
			{
				double num2 = actualWidth * (double)num / 5.0;
				double num3 = actualHeight * (1.0 - points[num] / 100.0);
				_line.Points.Add(new Point(num2, num3));
				Canvas.SetLeft(_handles[num], num2 - 14.0);
				Canvas.SetTop(_handles[num], num3 - 14.0);
				_tips[num].Content = $"深度 {num * 20}% → 强度 {points[num]:0}%";
				AutomationProperties.SetName(_handles[num], $"深度 {num * 20}%，强度 {points[num]:0}%");
				Canvas.SetLeft(_xLabels[num], num2 - 16.0);
				Canvas.SetTop(_xLabels[num], 4.0);
				Canvas.SetTop(_yLabels[num], actualHeight * (1.0 - (double)num / 5.0) - 8.0);
				_gridLines[num * 2].X1 = 0.0;
				_gridLines[num * 2].X2 = actualWidth;
				Line line = _gridLines[num * 2];
				double y = (_gridLines[num * 2].Y2 = actualHeight * (double)num / 5.0);
				line.Y1 = y;
				Line line2 = _gridLines[num * 2 + 1];
				y = (_gridLines[num * 2 + 1].X2 = num2);
				line2.X1 = y;
				_gridLines[num * 2 + 1].Y1 = 0.0;
				_gridLines[num * 2 + 1].Y2 = actualHeight;
			}
		}
	}

	[GeneratedCode("Microsoft.UI.Xaml.Markup.Compiler", " 3.0.0.2608")]
	[DebuggerNonUserCode]
	public void InitializeComponent()
	{
		if (!_contentLoaded)
		{
			_contentLoaded = true;
			Uri resourceLocator = new Uri("ms-appx:///Controls/DepthCurveEditor.xaml");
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
		case 4:
			ResponseSection = target.As<StackPanel>();
			break;
		case 5:
			ResponseSettings = target.As<StackPanel>();
			break;
		case 6:
			ResponsePlot = target.As<Canvas>();
			ResponsePlot.SizeChanged += ResponsePlotSizeChanged;
			ResponsePlot.Loaded += ResponsePlotLoaded;
			ResponsePlot.Unloaded += ResponsePlotUnloaded;
			break;
		case 7:
			target.As<Button>().Click += ResponseResetClicked;
			break;
		case 8:
			YAxis = target.As<Canvas>();
			break;
		case 9:
			Plot = target.As<Canvas>();
			Plot.SizeChanged += PlotSizeChanged;
			break;
		case 10:
			XAxis = target.As<Canvas>();
			break;
		case 11:
			ResetButton = target.As<Button>();
			ResetButton.Click += ResetClicked;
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
