using System;
using System.CodeDom.Compiler;
using System.Diagnostics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.Media;
using WinRT;
using WinRT.Neko_VRCVtableClasses;
using Windows.System;

namespace NekoVRC.WinUI.Controls;

[WinRTRuntimeClassName("Microsoft.UI.Xaml.IUIElementOverrides")]
[WinRTExposedType(typeof(NekoVRC_WinUI_Views_DeviceViewWinRTTypeDetails))]
public sealed class RangeSlider : UserControl, IComponentConnector
{
	public static readonly DependencyProperty MinimumProperty = DependencyProperty.Register("Minimum", typeof(double), typeof(RangeSlider), new PropertyMetadata(0.0, Changed));

	public static readonly DependencyProperty MaximumProperty = DependencyProperty.Register("Maximum", typeof(double), typeof(RangeSlider), new PropertyMetadata(100.0, Changed));

	public static readonly DependencyProperty LowerValueProperty = DependencyProperty.Register("LowerValue", typeof(double), typeof(RangeSlider), new PropertyMetadata(0.0, Changed));

	public static readonly DependencyProperty UpperValueProperty = DependencyProperty.Register("UpperValue", typeof(double), typeof(RangeSlider), new PropertyMetadata(100.0, Changed));

	public static readonly DependencyProperty IsTimeProperty = DependencyProperty.Register("IsTime", typeof(bool), typeof(RangeSlider), new PropertyMetadata(false, Changed));

	public static readonly DependencyProperty StepFrequencyProperty = DependencyProperty.Register("StepFrequency", typeof(double), typeof(RangeSlider), new PropertyMetadata(1.0, Changed));

	public static readonly DependencyProperty MinimumRangeProperty = DependencyProperty.Register("MinimumRange", typeof(double), typeof(RangeSlider), new PropertyMetadata(0.0, Changed));

	public static readonly DependencyProperty UnitProperty = DependencyProperty.Register("Unit", typeof(string), typeof(RangeSlider), new PropertyMetadata("", Changed));

	public static readonly DependencyProperty LowerLabelProperty = DependencyProperty.Register("LowerLabel", typeof(string), typeof(RangeSlider), new PropertyMetadata("", Changed));

	public static readonly DependencyProperty UpperLabelProperty = DependencyProperty.Register("UpperLabel", typeof(string), typeof(RangeSlider), new PropertyMetadata("", Changed));

	private double _dragValue;

	private readonly ToolTip _lowTip = new ToolTip();

	private readonly ToolTip _highTip = new ToolTip();

	[GeneratedCode("Microsoft.UI.Xaml.Markup.Compiler", " 3.0.0.2608")]
	private Canvas Track;

	[GeneratedCode("Microsoft.UI.Xaml.Markup.Compiler", " 3.0.0.2608")]
	private VisualStateGroup CommonStates;

	[GeneratedCode("Microsoft.UI.Xaml.Markup.Compiler", " 3.0.0.2608")]
	private VisualState Normal;

	[GeneratedCode("Microsoft.UI.Xaml.Markup.Compiler", " 3.0.0.2608")]
	private VisualState Disabled;

	[GeneratedCode("Microsoft.UI.Xaml.Markup.Compiler", " 3.0.0.2608")]
	private Border Rail;

	[GeneratedCode("Microsoft.UI.Xaml.Markup.Compiler", " 3.0.0.2608")]
	private Border Selection;

	[GeneratedCode("Microsoft.UI.Xaml.Markup.Compiler", " 3.0.0.2608")]
	private Thumb LowThumb;

	[GeneratedCode("Microsoft.UI.Xaml.Markup.Compiler", " 3.0.0.2608")]
	private Thumb HighThumb;

	[GeneratedCode("Microsoft.UI.Xaml.Markup.Compiler", " 3.0.0.2608")]
	private bool _contentLoaded;

	public double Minimum
	{
		get
		{
			return (double)GetValue(MinimumProperty);
		}
		set
		{
			SetValue(MinimumProperty, value);
		}
	}

	public double Maximum
	{
		get
		{
			return (double)GetValue(MaximumProperty);
		}
		set
		{
			SetValue(MaximumProperty, value);
		}
	}

	public double LowerValue
	{
		get
		{
			return (double)GetValue(LowerValueProperty);
		}
		set
		{
			SetValue(LowerValueProperty, value);
		}
	}

	public double UpperValue
	{
		get
		{
			return (double)GetValue(UpperValueProperty);
		}
		set
		{
			SetValue(UpperValueProperty, value);
		}
	}

	public bool IsTime
	{
		get
		{
			return (bool)GetValue(IsTimeProperty);
		}
		set
		{
			SetValue(IsTimeProperty, value);
		}
	}

	public double StepFrequency
	{
		get
		{
			return (double)GetValue(StepFrequencyProperty);
		}
		set
		{
			SetValue(StepFrequencyProperty, value);
		}
	}

	public double MinimumRange
	{
		get
		{
			return (double)GetValue(MinimumRangeProperty);
		}
		set
		{
			SetValue(MinimumRangeProperty, value);
		}
	}

	public string Unit
	{
		get
		{
			return (string)GetValue(UnitProperty);
		}
		set
		{
			SetValue(UnitProperty, value);
		}
	}

	public string LowerLabel
	{
		get
		{
			return (string)GetValue(LowerLabelProperty);
		}
		set
		{
			SetValue(LowerLabelProperty, value);
		}
	}

	public string UpperLabel
	{
		get
		{
			return (string)GetValue(UpperLabelProperty);
		}
		set
		{
			SetValue(UpperLabelProperty, value);
		}
	}

	private double Span => Math.Max(1.0, Maximum - Minimum);

	private double TrackWidth => Math.Max(1.0, Track.ActualWidth - 18.0);

	private double Step
	{
		get
		{
			if (!double.IsFinite(StepFrequency) || !(StepFrequency > 0.0))
			{
				return 1.0;
			}
			return StepFrequency;
		}
	}

	public RangeSlider()
	{
		InitializeComponent();
		Loaded += (object _, RoutedEventArgs _) =>
		{
			UpdateEnabledState();
		};
		IsEnabledChanged += (object _, DependencyPropertyChangedEventArgs _) =>
		{
			UpdateEnabledState();
		};
		ToolTipService.SetToolTip(LowThumb, _lowTip);
		ToolTipService.SetToolTip(HighThumb, _highTip);
	}

	private void UpdateEnabledState()
	{
		VisualStateManager.GoToState(this, IsEnabled ? "Normal" : "Disabled", useTransitions: true);
	}

	private static void Changed(DependencyObject sender, DependencyPropertyChangedEventArgs e)
	{
		((RangeSlider)sender).Render();
	}

	private double Position(double value)
	{
		return Math.Clamp((value - Minimum) / Span, 0.0, 1.0) * TrackWidth;
	}

	private void Render()
	{
		if (!(Track == null))
		{
			Rail.Width = Track.ActualWidth;
			double num = Position(LowerValue);
			double num2 = Math.Max(num, Position(UpperValue));
			Canvas.SetLeft(Selection, num + 9.0);
			Selection.Width = num2 - num;
			Canvas.SetLeft(LowThumb, num);
			Canvas.SetLeft(HighThumb, num2);
			_lowTip.Content = FormatValue(LowerValue, LowerLabel);
			_highTip.Content = FormatValue(UpperValue, UpperLabel);
		}
	}

	private string FormatValue(double value, string label)
	{
		return (string.IsNullOrEmpty(label) ? "" : (label + " ")) + (IsTime ? ChannelViewModel.TimeText(value) : $"{value:0.##}{Unit}");
	}

	private void TrackChanged(object sender, SizeChangedEventArgs e)
	{
		Render();
	}

	private void Move(bool lower, double value)
	{
		if (double.IsFinite(value))
		{
			value = Math.Round(Math.Round(value / Step) * Step, 10);
			double num = (double.IsFinite(MinimumRange) ? Math.Clamp(MinimumRange, 0.0, Maximum - Minimum) : 0.0);
			if (lower)
			{
				LowerValue = Math.Clamp(value, Minimum, Math.Max(Minimum, Math.Min(Maximum, UpperValue - num)));
			}
			else
			{
				UpperValue = Math.Clamp(value, Math.Min(Maximum, Math.Max(Minimum, LowerValue + num)), Maximum);
			}
		}
	}

	private void LowDragged(object sender, DragDeltaEventArgs e)
	{
		Move(lower: true, _dragValue += e.HorizontalChange / TrackWidth * Span);
	}

	private void HighDragged(object sender, DragDeltaEventArgs e)
	{
		Move(lower: false, _dragValue += e.HorizontalChange / TrackWidth * Span);
	}

	private void DragStarted(object sender, DragStartedEventArgs e)
	{
		_dragValue = ((sender == LowThumb) ? LowerValue : UpperValue);
		if (sender == LowThumb)
		{
			_lowTip.IsOpen = true;
		}
		else
		{
			_highTip.IsOpen = true;
		}
	}

	private void DragCompleted(object sender, DragCompletedEventArgs e)
	{
		ToolTip lowTip = _lowTip;
		bool isOpen = (_highTip.IsOpen = false);
		lowTip.IsOpen = isOpen;
	}

	private void ThumbKeyDown(object sender, KeyRoutedEventArgs e)
	{
		int num;
		switch (e.Key)
		{
		case VirtualKey.Left:
		case VirtualKey.Down:
			num = -1;
			break;
		case VirtualKey.Up:
		case VirtualKey.Right:
			num = 1;
			break;
		default:
			num = 0;
			break;
		}
		int num2 = num;
		if (num2 != 0)
		{
			Move(sender == LowThumb, ((sender == LowThumb) ? LowerValue : UpperValue) + (double)num2 * Step);
			e.Handled = true;
		}
	}

	private void TrackPressed(object sender, PointerRoutedEventArgs e)
	{
		DependencyObject dependencyObject = e.OriginalSource as DependencyObject;
		while (dependencyObject != null && dependencyObject != Track)
		{
			if (dependencyObject is Thumb)
			{
				return;
			}
			dependencyObject = VisualTreeHelper.GetParent(dependencyObject);
		}
		double num = e.GetCurrentPoint(Track).Position.X - 9.0;
		Move(Math.Abs(num - Position(LowerValue)) <= Math.Abs(num - Position(UpperValue)), Minimum + num / TrackWidth * Span);
		e.Handled = true;
	}

	internal void SimulateDrag(bool lower, double pixels)
	{
		Move(lower, (lower ? LowerValue : UpperValue) + pixels / TrackWidth * Span);
	}

	[GeneratedCode("Microsoft.UI.Xaml.Markup.Compiler", " 3.0.0.2608")]
	[DebuggerNonUserCode]
	public void InitializeComponent()
	{
		if (!_contentLoaded)
		{
			_contentLoaded = true;
			Uri resourceLocator = new Uri("ms-appx:///Controls/RangeSlider.xaml");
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
		case 10:
			Track = target.As<Canvas>();
			Track.SizeChanged += TrackChanged;
			Track.PointerPressed += TrackPressed;
			break;
		case 11:
			CommonStates = target.As<VisualStateGroup>();
			break;
		case 12:
			Normal = target.As<VisualState>();
			break;
		case 13:
			Disabled = target.As<VisualState>();
			break;
		case 14:
			Rail = target.As<Border>();
			break;
		case 15:
			Selection = target.As<Border>();
			break;
		case 16:
			LowThumb = target.As<Thumb>();
			LowThumb.DragDelta += LowDragged;
			LowThumb.DragStarted += DragStarted;
			LowThumb.DragCompleted += DragCompleted;
			LowThumb.KeyDown += ThumbKeyDown;
			break;
		case 17:
			HighThumb = target.As<Thumb>();
			HighThumb.DragDelta += HighDragged;
			HighThumb.DragStarted += DragStarted;
			HighThumb.DragCompleted += DragCompleted;
			HighThumb.KeyDown += ThumbKeyDown;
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
