using System;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Shapes;

namespace NekoVRC.WinUI.Controls;

public sealed class StrengthSlider : Slider
{
	public static readonly DependencyProperty CalculatedStrengthProperty = DependencyProperty.Register("CalculatedStrength", typeof(double), typeof(StrengthSlider), new PropertyMetadata(0.0, (DependencyObject sender, DependencyPropertyChangedEventArgs _) =>
	{
		((StrengthSlider)sender).UpdateLevel();
	}));

	private Grid? _levelTrack;

	private Thumb? _thumb;

	public double CalculatedStrength
	{
		get
		{
			return (double)GetValue(CalculatedStrengthProperty);
		}
		set
		{
			SetValue(CalculatedStrengthProperty, value);
		}
	}

	internal Border? LevelBar { get; private set; }

	public StrengthSlider()
	{
		DefaultStyleKey = typeof(Slider);
	}

	protected override void OnApplyTemplate()
	{
		if ((object)_levelTrack != null)
		{
			_levelTrack.SizeChanged -= LevelSizeChanged;
			if (_levelTrack.Parent is Panel panel)
			{
				panel.Children.Remove(_levelTrack);
			}
		}
		if ((object)_thumb != null)
		{
			_thumb.SizeChanged -= ThumbSizeChanged;
		}
		_levelTrack = null;
		LevelBar = null;
		_thumb = null;
		base.OnApplyTemplate();
		if (GetTemplateChild("HorizontalTemplate") is Grid grid && GetTemplateChild("HorizontalDecreaseRect") is Rectangle source && GetTemplateChild("HorizontalThumb") is Thumb thumb)
		{
			_thumb = thumb;
			LevelBar = new Border
			{
				Name = "CalculatedStrengthLevel",
				Height = 6.0,
				CornerRadius = new CornerRadius(3.0),
				HorizontalAlignment = HorizontalAlignment.Left,
				IsHitTestVisible = false
			};
			LevelBar.SetBinding(Border.BackgroundProperty, new Binding
			{
				Source = source,
				Path = new PropertyPath("Fill")
			});
			AutomationProperties.SetName(LevelBar, "当前计算强度");
			_levelTrack = new Grid
			{
				Height = 6.0,
				VerticalAlignment = VerticalAlignment.Center,
				IsHitTestVisible = false
			};
			Grid.SetRowSpan(_levelTrack, 3);
			Grid.SetColumnSpan(_levelTrack, 3);
			_levelTrack.Children.Add(LevelBar);
			grid.Children.Insert(grid.Children.IndexOf(thumb), _levelTrack);
			_levelTrack.SizeChanged += LevelSizeChanged;
			thumb.SizeChanged += ThumbSizeChanged;
			UpdateTrackInset();
		}
	}

	private void LevelSizeChanged(object sender, SizeChangedEventArgs args)
	{
		UpdateLevel();
	}

	private void ThumbSizeChanged(object sender, SizeChangedEventArgs args)
	{
		UpdateTrackInset();
	}

	private void UpdateTrackInset()
	{
		if ((object)_levelTrack != null && (object)_thumb != null)
		{
			_levelTrack.Margin = new Thickness(0.0, 0.0, _thumb.ActualWidth / 2.0, 0.0);
			UpdateLevel();
		}
	}

	private void UpdateLevel()
	{
		if ((object)LevelBar != null && (object)_levelTrack != null)
		{
			double num = (double.IsFinite(CalculatedStrength) ? Math.Clamp(CalculatedStrength / 200.0, 0.0, 1.0) : 0.0);
			Thumb? thumb = _thumb;
			double num2 = (((object)thumb != null) ? (thumb.ActualWidth / 2.0) : 0.0);
			LevelBar.Width = ((num > 0.0) ? (num2 + Math.Max(0.0, _levelTrack.ActualWidth - num2) * num) : 0.0);
			LevelBar.Visibility = ((!(num > 0.0)) ? Visibility.Collapsed : Visibility.Visible);
		}
	}
}
