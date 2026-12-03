using System;
using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using System.Windows.Input;
using CommunityToolkit.WinUI.Controls;
using CommunityToolkit.WinUI.Controls.SettingsControlsRns.CommunityToolkit_WinUI_Controls_SettingsControls_XamlTypeInfo;
using Microsoft.UI.Composition.SystemBackdrops;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.XamlTypeInfo;
using NekoVRC.WinUI.Controls;
using NekoVRC.WinUI.Views;
using Windows.UI.Text;

namespace NekoVRC.WinUI.NekoVRC_WinUI_XamlTypeInfo;

[GeneratedCode("Microsoft.UI.Xaml.Markup.Compiler", " 3.0.0.2608")]
[DebuggerNonUserCode]
internal class XamlTypeInfoProvider
{
	private Dictionary<string, IXamlType> _xamlTypeCacheByName = new Dictionary<string, IXamlType>();

	private Dictionary<Type, IXamlType> _xamlTypeCacheByType = new Dictionary<Type, IXamlType>();

	private Dictionary<string, IXamlMember> _xamlMembers = new Dictionary<string, IXamlMember>();

	private string[] _typeNameTable;

	private Type[] _typeTable;

	private List<IXamlMetadataProvider> _otherProviders;

	private List<IXamlMetadataProvider> OtherProviders
	{
		get
		{
			if (_otherProviders == null)
			{
				List<IXamlMetadataProvider> list = new List<IXamlMetadataProvider>();
				IXamlMetadataProvider item = new XamlControlsXamlMetaDataProvider();
				list.Add(item);
				item = new CommunityToolkit.WinUI.Controls.SettingsControlsRns.CommunityToolkit_WinUI_Controls_SettingsControls_XamlTypeInfo.XamlMetaDataProvider();
				list.Add(item);
				_otherProviders = list;
			}
			return _otherProviders;
		}
	}

	public IXamlType GetXamlTypeByType(Type type)
	{
		IXamlType value;
		lock (_xamlTypeCacheByType)
		{
			if (_xamlTypeCacheByType.TryGetValue(type, out value))
			{
				return value;
			}
			int num = LookupTypeIndexByType(type);
			if (num != -1)
			{
				value = CreateXamlType(num);
			}
			XamlUserType xamlUserType = value as XamlUserType;
			if (value == null || (xamlUserType != null && xamlUserType.IsReturnTypeStub && !xamlUserType.IsLocalType))
			{
				IXamlType xamlType = CheckOtherMetadataProvidersForType(type);
				if (xamlType != null && (xamlType.IsConstructible || value == null))
				{
					value = xamlType;
				}
			}
			if (value != null)
			{
				_xamlTypeCacheByName.Add(value.FullName, value);
				_xamlTypeCacheByType.Add(value.UnderlyingType, value);
			}
		}
		return value;
	}

	public IXamlType GetXamlTypeByName(string typeName)
	{
		if (string.IsNullOrEmpty(typeName))
		{
			return null;
		}
		IXamlType value;
		lock (_xamlTypeCacheByType)
		{
			if (_xamlTypeCacheByName.TryGetValue(typeName, out value))
			{
				return value;
			}
			int num = LookupTypeIndexByName(typeName);
			if (num != -1)
			{
				value = CreateXamlType(num);
			}
			XamlUserType xamlUserType = value as XamlUserType;
			if (value == null || (xamlUserType != null && xamlUserType.IsReturnTypeStub && !xamlUserType.IsLocalType))
			{
				IXamlType xamlType = CheckOtherMetadataProvidersForName(typeName);
				if (xamlType != null && (xamlType.IsConstructible || value == null))
				{
					value = xamlType;
				}
			}
			if (value != null)
			{
				_xamlTypeCacheByName.Add(value.FullName, value);
				_xamlTypeCacheByType.Add(value.UnderlyingType, value);
			}
		}
		return value;
	}

	public IXamlMember GetMemberByLongName(string longMemberName)
	{
		if (string.IsNullOrEmpty(longMemberName))
		{
			return null;
		}
		IXamlMember value;
		lock (_xamlMembers)
		{
			if (_xamlMembers.TryGetValue(longMemberName, out value))
			{
				return value;
			}
			value = CreateXamlMember(longMemberName);
			if (value != null)
			{
				_xamlMembers.Add(longMemberName, value);
			}
		}
		return value;
	}

	private void InitTypeTables()
	{
		_typeNameTable = new string[75];
		_typeNameTable[0] = "Microsoft.UI.Xaml.Controls.XamlControlsResources";
		_typeNameTable[1] = "Microsoft.UI.Xaml.ResourceDictionary";
		_typeNameTable[2] = "Object";
		_typeNameTable[3] = "Boolean";
		_typeNameTable[4] = "Microsoft.UI.Xaml.Controls.Primitives.Thumb";
		_typeNameTable[5] = "CommunityToolkit.WinUI.Controls.SettingsCard";
		_typeNameTable[6] = "Microsoft.UI.Xaml.Controls.Primitives.ButtonBase";
		_typeNameTable[7] = "Microsoft.UI.Xaml.Controls.ContentControl";
		_typeNameTable[8] = "CommunityToolkit.WinUI.Controls.ContentAlignment";
		_typeNameTable[9] = "System.Enum";
		_typeNameTable[10] = "System.ValueType";
		_typeNameTable[11] = "Microsoft.UI.Xaml.Controls.IconElement";
		_typeNameTable[12] = "String";
		_typeNameTable[13] = "NekoVRC.WinUI.Controls.RangeSlider";
		_typeNameTable[14] = "Microsoft.UI.Xaml.Controls.UserControl";
		_typeNameTable[15] = "Double";
		_typeNameTable[16] = "NekoVRC.WinUI.Controls.DepthCurveEditor";
		_typeNameTable[17] = "Microsoft.UI.Xaml.Controls.InfoBar";
		_typeNameTable[18] = "Microsoft.UI.Xaml.Controls.Control";
		_typeNameTable[19] = "Microsoft.UI.Xaml.Controls.InfoBarSeverity";
		_typeNameTable[20] = "System.Windows.Input.ICommand";
		_typeNameTable[21] = "Microsoft.UI.Xaml.Style";
		_typeNameTable[22] = "Microsoft.UI.Xaml.DataTemplate";
		_typeNameTable[23] = "Microsoft.UI.Xaml.Controls.IconSource";
		_typeNameTable[24] = "Microsoft.UI.Xaml.Controls.InfoBarTemplateSettings";
		_typeNameTable[25] = "Microsoft.UI.Xaml.DependencyObject";
		_typeNameTable[26] = "NekoVRC.WinUI.Controls.OnboardingGuide";
		_typeNameTable[27] = "Microsoft.UI.Xaml.Media.MicaBackdrop";
		_typeNameTable[28] = "Microsoft.UI.Xaml.Media.SystemBackdrop";
		_typeNameTable[29] = "Microsoft.UI.Composition.SystemBackdrops.MicaKind";
		_typeNameTable[30] = "Microsoft.UI.Xaml.Controls.TitleBar";
		_typeNameTable[31] = "Microsoft.UI.Xaml.UIElement";
		_typeNameTable[32] = "Microsoft.UI.Xaml.Controls.TitleBarTemplateSettings";
		_typeNameTable[33] = "Microsoft.UI.Xaml.Controls.NavigationView";
		_typeNameTable[34] = "Microsoft.UI.Xaml.Controls.NavigationViewBackButtonVisible";
		_typeNameTable[35] = "System.Collections.Generic.IList`1<Object>";
		_typeNameTable[36] = "Microsoft.UI.Xaml.Controls.AutoSuggestBox";
		_typeNameTable[37] = "Microsoft.UI.Xaml.Controls.NavigationViewDisplayMode";
		_typeNameTable[38] = "Microsoft.UI.Xaml.Controls.StyleSelector";
		_typeNameTable[39] = "Microsoft.UI.Xaml.Controls.DataTemplateSelector";
		_typeNameTable[40] = "Microsoft.UI.Xaml.Controls.NavigationViewOverflowLabelMode";
		_typeNameTable[41] = "Microsoft.UI.Xaml.Controls.NavigationViewPaneDisplayMode";
		_typeNameTable[42] = "Microsoft.UI.Xaml.Controls.NavigationViewSelectionFollowsFocus";
		_typeNameTable[43] = "Microsoft.UI.Xaml.Controls.NavigationViewShoulderNavigationEnabled";
		_typeNameTable[44] = "Microsoft.UI.Xaml.Controls.NavigationViewTemplateSettings";
		_typeNameTable[45] = "Microsoft.UI.Xaml.Controls.NavigationViewItem";
		_typeNameTable[46] = "Microsoft.UI.Xaml.Controls.NavigationViewItemBase";
		_typeNameTable[47] = "Microsoft.UI.Xaml.Controls.InfoBadge";
		_typeNameTable[48] = "Microsoft.UI.Xaml.Controls.BreadcrumbBar";
		_typeNameTable[49] = "Windows.UI.Text.FontWeight";
		_typeNameTable[50] = "Microsoft.UI.Xaml.Thickness";
		_typeNameTable[51] = "NekoVRC.WinUI.MainWindow";
		_typeNameTable[52] = "Microsoft.UI.Xaml.Window";
		_typeNameTable[53] = "NekoVRC.WinUI.MainViewModel";
		_typeNameTable[54] = "NekoVRC.WinUI.Observable";
		_typeNameTable[55] = "NekoVRC.WinUI.Views.AboutPage";
		_typeNameTable[56] = "Microsoft.UI.Xaml.Controls.Page";
		_typeNameTable[57] = "NekoVRC.WinUI.Views.CurvePage";
		_typeNameTable[58] = "NekoVRC.WinUI.Views.DebugPage";
		_typeNameTable[59] = "NekoVRC.WinUI.Views.DeviceView";
		_typeNameTable[60] = "NekoVRC.WinUI.Views.DevicePage";
		_typeNameTable[61] = "CommunityToolkit.WinUI.Controls.SettingsExpander";
		_typeNameTable[62] = "NekoVRC.WinUI.Controls.StrengthSlider";
		_typeNameTable[63] = "Microsoft.UI.Xaml.Controls.Slider";
		_typeNameTable[64] = "NekoVRC.WinUI.Views.GeneralPage";
		_typeNameTable[65] = "NekoVRC.WinUI.Views.ParametersPage";
		_typeNameTable[66] = "Microsoft.UI.Xaml.Controls.ProgressBar";
		_typeNameTable[67] = "Microsoft.UI.Xaml.Controls.Primitives.RangeBase";
		_typeNameTable[68] = "Microsoft.UI.Xaml.Controls.ProgressBarTemplateSettings";
		_typeNameTable[69] = "NekoVRC.WinUI.Views.PlaybackPage";
		_typeNameTable[70] = "NekoVRC.WinUI.Views.WaveformsPage";
		_typeNameTable[71] = "System.Threading.Tasks.Task";
		_typeNameTable[72] = "Microsoft.UI.Xaml.Controls.TreeViewNode";
		_typeNameTable[73] = "System.Collections.Generic.IList`1<Microsoft.UI.Xaml.Controls.TreeViewNode>";
		_typeNameTable[74] = "Int32";
		_typeTable = new Type[75];
		_typeTable[0] = typeof(XamlControlsResources);
		_typeTable[1] = typeof(ResourceDictionary);
		_typeTable[2] = typeof(object);
		_typeTable[3] = typeof(bool);
		_typeTable[4] = typeof(Thumb);
		_typeTable[5] = typeof(SettingsCard);
		_typeTable[6] = typeof(ButtonBase);
		_typeTable[7] = typeof(ContentControl);
		_typeTable[8] = typeof(ContentAlignment);
		_typeTable[9] = typeof(Enum);
		_typeTable[10] = typeof(ValueType);
		_typeTable[11] = typeof(IconElement);
		_typeTable[12] = typeof(string);
		_typeTable[13] = typeof(RangeSlider);
		_typeTable[14] = typeof(UserControl);
		_typeTable[15] = typeof(double);
		_typeTable[16] = typeof(DepthCurveEditor);
		_typeTable[17] = typeof(InfoBar);
		_typeTable[18] = typeof(Control);
		_typeTable[19] = typeof(InfoBarSeverity);
		_typeTable[20] = typeof(ICommand);
		_typeTable[21] = typeof(Style);
		_typeTable[22] = typeof(DataTemplate);
		_typeTable[23] = typeof(IconSource);
		_typeTable[24] = typeof(InfoBarTemplateSettings);
		_typeTable[25] = typeof(DependencyObject);
		_typeTable[26] = typeof(OnboardingGuide);
		_typeTable[27] = typeof(MicaBackdrop);
		_typeTable[28] = typeof(SystemBackdrop);
		_typeTable[29] = typeof(MicaKind);
		_typeTable[30] = typeof(TitleBar);
		_typeTable[31] = typeof(UIElement);
		_typeTable[32] = typeof(TitleBarTemplateSettings);
		_typeTable[33] = typeof(NavigationView);
		_typeTable[34] = typeof(NavigationViewBackButtonVisible);
		_typeTable[35] = typeof(IList<object>);
		_typeTable[36] = typeof(AutoSuggestBox);
		_typeTable[37] = typeof(NavigationViewDisplayMode);
		_typeTable[38] = typeof(StyleSelector);
		_typeTable[39] = typeof(DataTemplateSelector);
		_typeTable[40] = typeof(NavigationViewOverflowLabelMode);
		_typeTable[41] = typeof(NavigationViewPaneDisplayMode);
		_typeTable[42] = typeof(NavigationViewSelectionFollowsFocus);
		_typeTable[43] = typeof(NavigationViewShoulderNavigationEnabled);
		_typeTable[44] = typeof(NavigationViewTemplateSettings);
		_typeTable[45] = typeof(NavigationViewItem);
		_typeTable[46] = typeof(NavigationViewItemBase);
		_typeTable[47] = typeof(InfoBadge);
		_typeTable[48] = typeof(BreadcrumbBar);
		_typeTable[49] = typeof(FontWeight);
		_typeTable[50] = typeof(Thickness);
		_typeTable[51] = typeof(MainWindow);
		_typeTable[52] = typeof(Window);
		_typeTable[53] = typeof(MainViewModel);
		_typeTable[54] = typeof(Observable);
		_typeTable[55] = typeof(AboutPage);
		_typeTable[56] = typeof(Page);
		_typeTable[57] = typeof(CurvePage);
		_typeTable[58] = typeof(DebugPage);
		_typeTable[59] = typeof(DeviceView);
		_typeTable[60] = typeof(DevicePage);
		_typeTable[61] = typeof(SettingsExpander);
		_typeTable[62] = typeof(StrengthSlider);
		_typeTable[63] = typeof(Slider);
		_typeTable[64] = typeof(GeneralPage);
		_typeTable[65] = typeof(ParametersPage);
		_typeTable[66] = typeof(ProgressBar);
		_typeTable[67] = typeof(RangeBase);
		_typeTable[68] = typeof(ProgressBarTemplateSettings);
		_typeTable[69] = typeof(PlaybackPage);
		_typeTable[70] = typeof(WaveformsPage);
		_typeTable[71] = typeof(Task);
		_typeTable[72] = typeof(TreeViewNode);
		_typeTable[73] = typeof(IList<TreeViewNode>);
		_typeTable[74] = typeof(int);
	}

	private int LookupTypeIndexByName(string typeName)
	{
		if (_typeNameTable == null)
		{
			InitTypeTables();
		}
		for (int i = 0; i < _typeNameTable.Length; i++)
		{
			if (string.CompareOrdinal(_typeNameTable[i], typeName) == 0)
			{
				return i;
			}
		}
		return -1;
	}

	private int LookupTypeIndexByType(Type type)
	{
		if (_typeTable == null)
		{
			InitTypeTables();
		}
		for (int i = 0; i < _typeTable.Length; i++)
		{
			if (type == _typeTable[i])
			{
				return i;
			}
		}
		return -1;
	}

	private object Activate_0_XamlControlsResources()
	{
		return new XamlControlsResources();
	}

	private object Activate_5_SettingsCard()
	{
		return new SettingsCard();
	}

	private object Activate_13_RangeSlider()
	{
		return new RangeSlider();
	}

	private object Activate_16_DepthCurveEditor()
	{
		return new DepthCurveEditor();
	}

	private object Activate_17_InfoBar()
	{
		return new InfoBar();
	}

	private object Activate_24_InfoBarTemplateSettings()
	{
		return new InfoBarTemplateSettings();
	}

	private object Activate_26_OnboardingGuide()
	{
		return new OnboardingGuide();
	}

	private object Activate_27_MicaBackdrop()
	{
		return new MicaBackdrop();
	}

	private object Activate_30_TitleBar()
	{
		return new TitleBar();
	}

	private object Activate_32_TitleBarTemplateSettings()
	{
		return new TitleBarTemplateSettings();
	}

	private object Activate_33_NavigationView()
	{
		return new NavigationView();
	}

	private object Activate_44_NavigationViewTemplateSettings()
	{
		return new NavigationViewTemplateSettings();
	}

	private object Activate_45_NavigationViewItem()
	{
		return new NavigationViewItem();
	}

	private object Activate_47_InfoBadge()
	{
		return new InfoBadge();
	}

	private object Activate_48_BreadcrumbBar()
	{
		return new BreadcrumbBar();
	}

	private object Activate_51_MainWindow()
	{
		return new MainWindow();
	}

	private object Activate_54_Observable()
	{
		return new Observable();
	}

	private object Activate_55_AboutPage()
	{
		return new AboutPage();
	}

	private object Activate_57_CurvePage()
	{
		return new CurvePage();
	}

	private object Activate_58_DebugPage()
	{
		return new DebugPage();
	}

	private object Activate_59_DeviceView()
	{
		return new DeviceView();
	}

	private object Activate_60_DevicePage()
	{
		return new DevicePage();
	}

	private object Activate_61_SettingsExpander()
	{
		return new SettingsExpander();
	}

	private object Activate_62_StrengthSlider()
	{
		return new StrengthSlider();
	}

	private object Activate_64_GeneralPage()
	{
		return new GeneralPage();
	}

	private object Activate_65_ParametersPage()
	{
		return new ParametersPage();
	}

	private object Activate_66_ProgressBar()
	{
		return new ProgressBar();
	}

	private object Activate_69_PlaybackPage()
	{
		return new PlaybackPage();
	}

	private object Activate_70_WaveformsPage()
	{
		return new WaveformsPage();
	}

	private object Activate_72_TreeViewNode()
	{
		return new TreeViewNode();
	}

	private void StaticInitializer_0_XamlControlsResources()
	{
		RuntimeHelpers.RunClassConstructor(typeof(XamlControlsResources).TypeHandle);
	}

	private void StaticInitializer_5_SettingsCard()
	{
		RuntimeHelpers.RunClassConstructor(typeof(SettingsCard).TypeHandle);
	}

	private void StaticInitializer_8_ContentAlignment()
	{
		RuntimeHelpers.RunClassConstructor(typeof(ContentAlignment).TypeHandle);
	}

	private void StaticInitializer_9_Enum()
	{
		RuntimeHelpers.RunClassConstructor(typeof(Enum).TypeHandle);
	}

	private void StaticInitializer_10_ValueType()
	{
		RuntimeHelpers.RunClassConstructor(typeof(ValueType).TypeHandle);
	}

	private void StaticInitializer_13_RangeSlider()
	{
		RuntimeHelpers.RunClassConstructor(typeof(RangeSlider).TypeHandle);
	}

	private void StaticInitializer_16_DepthCurveEditor()
	{
		RuntimeHelpers.RunClassConstructor(typeof(DepthCurveEditor).TypeHandle);
	}

	private void StaticInitializer_17_InfoBar()
	{
		RuntimeHelpers.RunClassConstructor(typeof(InfoBar).TypeHandle);
	}

	private void StaticInitializer_19_InfoBarSeverity()
	{
		RuntimeHelpers.RunClassConstructor(typeof(InfoBarSeverity).TypeHandle);
	}

	private void StaticInitializer_20_ICommand()
	{
		RuntimeHelpers.RunClassConstructor(typeof(ICommand).TypeHandle);
	}

	private void StaticInitializer_24_InfoBarTemplateSettings()
	{
		RuntimeHelpers.RunClassConstructor(typeof(InfoBarTemplateSettings).TypeHandle);
	}

	private void StaticInitializer_26_OnboardingGuide()
	{
		RuntimeHelpers.RunClassConstructor(typeof(OnboardingGuide).TypeHandle);
	}

	private void StaticInitializer_27_MicaBackdrop()
	{
		RuntimeHelpers.RunClassConstructor(typeof(MicaBackdrop).TypeHandle);
	}

	private void StaticInitializer_29_MicaKind()
	{
		RuntimeHelpers.RunClassConstructor(typeof(MicaKind).TypeHandle);
	}

	private void StaticInitializer_30_TitleBar()
	{
		RuntimeHelpers.RunClassConstructor(typeof(TitleBar).TypeHandle);
	}

	private void StaticInitializer_32_TitleBarTemplateSettings()
	{
		RuntimeHelpers.RunClassConstructor(typeof(TitleBarTemplateSettings).TypeHandle);
	}

	private void StaticInitializer_33_NavigationView()
	{
		RuntimeHelpers.RunClassConstructor(typeof(NavigationView).TypeHandle);
	}

	private void StaticInitializer_34_NavigationViewBackButtonVisible()
	{
		RuntimeHelpers.RunClassConstructor(typeof(NavigationViewBackButtonVisible).TypeHandle);
	}

	private void StaticInitializer_35_IList()
	{
		RuntimeHelpers.RunClassConstructor(typeof(IList<object>).TypeHandle);
	}

	private void StaticInitializer_37_NavigationViewDisplayMode()
	{
		RuntimeHelpers.RunClassConstructor(typeof(NavigationViewDisplayMode).TypeHandle);
	}

	private void StaticInitializer_40_NavigationViewOverflowLabelMode()
	{
		RuntimeHelpers.RunClassConstructor(typeof(NavigationViewOverflowLabelMode).TypeHandle);
	}

	private void StaticInitializer_41_NavigationViewPaneDisplayMode()
	{
		RuntimeHelpers.RunClassConstructor(typeof(NavigationViewPaneDisplayMode).TypeHandle);
	}

	private void StaticInitializer_42_NavigationViewSelectionFollowsFocus()
	{
		RuntimeHelpers.RunClassConstructor(typeof(NavigationViewSelectionFollowsFocus).TypeHandle);
	}

	private void StaticInitializer_43_NavigationViewShoulderNavigationEnabled()
	{
		RuntimeHelpers.RunClassConstructor(typeof(NavigationViewShoulderNavigationEnabled).TypeHandle);
	}

	private void StaticInitializer_44_NavigationViewTemplateSettings()
	{
		RuntimeHelpers.RunClassConstructor(typeof(NavigationViewTemplateSettings).TypeHandle);
	}

	private void StaticInitializer_45_NavigationViewItem()
	{
		RuntimeHelpers.RunClassConstructor(typeof(NavigationViewItem).TypeHandle);
	}

	private void StaticInitializer_46_NavigationViewItemBase()
	{
		RuntimeHelpers.RunClassConstructor(typeof(NavigationViewItemBase).TypeHandle);
	}

	private void StaticInitializer_47_InfoBadge()
	{
		RuntimeHelpers.RunClassConstructor(typeof(InfoBadge).TypeHandle);
	}

	private void StaticInitializer_48_BreadcrumbBar()
	{
		RuntimeHelpers.RunClassConstructor(typeof(BreadcrumbBar).TypeHandle);
	}

	private void StaticInitializer_49_FontWeight()
	{
		RuntimeHelpers.RunClassConstructor(typeof(FontWeight).TypeHandle);
	}

	private void StaticInitializer_50_Thickness()
	{
		RuntimeHelpers.RunClassConstructor(typeof(Thickness).TypeHandle);
	}

	private void StaticInitializer_51_MainWindow()
	{
		RuntimeHelpers.RunClassConstructor(typeof(MainWindow).TypeHandle);
	}

	private void StaticInitializer_53_MainViewModel()
	{
		RuntimeHelpers.RunClassConstructor(typeof(MainViewModel).TypeHandle);
	}

	private void StaticInitializer_54_Observable()
	{
		RuntimeHelpers.RunClassConstructor(typeof(Observable).TypeHandle);
	}

	private void StaticInitializer_55_AboutPage()
	{
		RuntimeHelpers.RunClassConstructor(typeof(AboutPage).TypeHandle);
	}

	private void StaticInitializer_57_CurvePage()
	{
		RuntimeHelpers.RunClassConstructor(typeof(CurvePage).TypeHandle);
	}

	private void StaticInitializer_58_DebugPage()
	{
		RuntimeHelpers.RunClassConstructor(typeof(DebugPage).TypeHandle);
	}

	private void StaticInitializer_59_DeviceView()
	{
		RuntimeHelpers.RunClassConstructor(typeof(DeviceView).TypeHandle);
	}

	private void StaticInitializer_60_DevicePage()
	{
		RuntimeHelpers.RunClassConstructor(typeof(DevicePage).TypeHandle);
	}

	private void StaticInitializer_61_SettingsExpander()
	{
		RuntimeHelpers.RunClassConstructor(typeof(SettingsExpander).TypeHandle);
	}

	private void StaticInitializer_62_StrengthSlider()
	{
		RuntimeHelpers.RunClassConstructor(typeof(StrengthSlider).TypeHandle);
	}

	private void StaticInitializer_64_GeneralPage()
	{
		RuntimeHelpers.RunClassConstructor(typeof(GeneralPage).TypeHandle);
	}

	private void StaticInitializer_65_ParametersPage()
	{
		RuntimeHelpers.RunClassConstructor(typeof(ParametersPage).TypeHandle);
	}

	private void StaticInitializer_66_ProgressBar()
	{
		RuntimeHelpers.RunClassConstructor(typeof(ProgressBar).TypeHandle);
	}

	private void StaticInitializer_68_ProgressBarTemplateSettings()
	{
		RuntimeHelpers.RunClassConstructor(typeof(ProgressBarTemplateSettings).TypeHandle);
	}

	private void StaticInitializer_69_PlaybackPage()
	{
		RuntimeHelpers.RunClassConstructor(typeof(PlaybackPage).TypeHandle);
	}

	private void StaticInitializer_70_WaveformsPage()
	{
		RuntimeHelpers.RunClassConstructor(typeof(WaveformsPage).TypeHandle);
	}

	private void StaticInitializer_71_Task()
	{
		RuntimeHelpers.RunClassConstructor(typeof(Task).TypeHandle);
	}

	private void StaticInitializer_72_TreeViewNode()
	{
		RuntimeHelpers.RunClassConstructor(typeof(TreeViewNode).TypeHandle);
	}

	private void StaticInitializer_73_IList()
	{
		RuntimeHelpers.RunClassConstructor(typeof(IList<TreeViewNode>).TypeHandle);
	}

	private void MapAdd_0_XamlControlsResources(object instance, object key, object item)
	{
		((IDictionary<object, object>)instance).Add(key, item);
	}

	private void VectorAdd_35_IList(object instance, object item)
	{
		((ICollection<object>)instance).Add(item);
	}

	private void VectorAdd_73_IList(object instance, object item)
	{
		ICollection<TreeViewNode> collection = (ICollection<TreeViewNode>)instance;
		TreeViewNode item2 = (TreeViewNode)item;
		collection.Add(item2);
	}

	private IXamlType CreateXamlType(int typeIndex)
	{
		XamlSystemBaseType result = null;
		string fullName = _typeNameTable[typeIndex];
		Type type = _typeTable[typeIndex];
		switch (typeIndex)
		{
		case 0:
		{
			XamlUserType xamlUserType47 = new XamlUserType(this, fullName, type, GetXamlTypeByName("Microsoft.UI.Xaml.ResourceDictionary"));
			xamlUserType47.Activator = Activate_0_XamlControlsResources;
			xamlUserType47.StaticInitializer = StaticInitializer_0_XamlControlsResources;
			xamlUserType47.DictionaryAdd = MapAdd_0_XamlControlsResources;
			xamlUserType47.AddMemberName("UseCompactResources");
			result = xamlUserType47;
			break;
		}
		case 1:
			result = new XamlSystemBaseType(fullName, type);
			break;
		case 2:
			result = new XamlSystemBaseType(fullName, type);
			break;
		case 3:
			result = new XamlSystemBaseType(fullName, type);
			break;
		case 4:
			result = new XamlSystemBaseType(fullName, type);
			break;
		case 5:
		{
			XamlUserType xamlUserType46 = new XamlUserType(this, fullName, type, GetXamlTypeByName("Microsoft.UI.Xaml.Controls.Primitives.ButtonBase"));
			xamlUserType46.Activator = Activate_5_SettingsCard;
			xamlUserType46.StaticInitializer = StaticInitializer_5_SettingsCard;
			xamlUserType46.AddMemberName("ContentAlignment");
			xamlUserType46.AddMemberName("Header");
			xamlUserType46.AddMemberName("Description");
			xamlUserType46.AddMemberName("HeaderIcon");
			xamlUserType46.AddMemberName("ActionIcon");
			xamlUserType46.AddMemberName("ActionIconToolTip");
			xamlUserType46.AddMemberName("IsClickEnabled");
			xamlUserType46.AddMemberName("IsActionIconVisible");
			result = xamlUserType46;
			break;
		}
		case 6:
			result = new XamlSystemBaseType(fullName, type);
			break;
		case 7:
			result = new XamlSystemBaseType(fullName, type);
			break;
		case 8:
		{
			XamlUserType xamlUserType45 = new XamlUserType(this, fullName, type, GetXamlTypeByName("System.Enum"));
			xamlUserType45.StaticInitializer = StaticInitializer_8_ContentAlignment;
			xamlUserType45.AddEnumValue("Right", ContentAlignment.Right);
			xamlUserType45.AddEnumValue("Left", ContentAlignment.Left);
			xamlUserType45.AddEnumValue("Vertical", ContentAlignment.Vertical);
			result = xamlUserType45;
			break;
		}
		case 9:
			result = new XamlUserType(this, fullName, type, GetXamlTypeByName("System.ValueType"))
			{
				StaticInitializer = StaticInitializer_9_Enum
			};
			break;
		case 10:
			result = new XamlUserType(this, fullName, type, GetXamlTypeByName("Object"))
			{
				StaticInitializer = StaticInitializer_10_ValueType
			};
			break;
		case 11:
			result = new XamlSystemBaseType(fullName, type);
			break;
		case 12:
			result = new XamlSystemBaseType(fullName, type);
			break;
		case 13:
		{
			XamlUserType xamlUserType44 = new XamlUserType(this, fullName, type, GetXamlTypeByName("Microsoft.UI.Xaml.Controls.UserControl"));
			xamlUserType44.Activator = Activate_13_RangeSlider;
			xamlUserType44.StaticInitializer = StaticInitializer_13_RangeSlider;
			xamlUserType44.AddMemberName("Minimum");
			xamlUserType44.AddMemberName("Maximum");
			xamlUserType44.AddMemberName("StepFrequency");
			xamlUserType44.AddMemberName("MinimumRange");
			xamlUserType44.AddMemberName("LowerValue");
			xamlUserType44.AddMemberName("UpperValue");
			xamlUserType44.AddMemberName("LowerLabel");
			xamlUserType44.AddMemberName("UpperLabel");
			xamlUserType44.AddMemberName("Unit");
			xamlUserType44.AddMemberName("IsTime");
			xamlUserType44.SetIsLocalType();
			result = xamlUserType44;
			break;
		}
		case 14:
			result = new XamlSystemBaseType(fullName, type);
			break;
		case 15:
			result = new XamlSystemBaseType(fullName, type);
			break;
		case 16:
		{
			XamlUserType xamlUserType43 = new XamlUserType(this, fullName, type, GetXamlTypeByName("Microsoft.UI.Xaml.Controls.UserControl"));
			xamlUserType43.Activator = Activate_16_DepthCurveEditor;
			xamlUserType43.StaticInitializer = StaticInitializer_16_DepthCurveEditor;
			xamlUserType43.AddMemberName("Values");
			xamlUserType43.SetIsLocalType();
			result = xamlUserType43;
			break;
		}
		case 17:
		{
			XamlUserType xamlUserType42 = new XamlUserType(this, fullName, type, GetXamlTypeByName("Microsoft.UI.Xaml.Controls.Control"));
			xamlUserType42.Activator = Activate_17_InfoBar;
			xamlUserType42.StaticInitializer = StaticInitializer_17_InfoBar;
			xamlUserType42.SetContentPropertyName("Microsoft.UI.Xaml.Controls.InfoBar.Content");
			xamlUserType42.AddMemberName("Content");
			xamlUserType42.AddMemberName("IsOpen");
			xamlUserType42.AddMemberName("IsClosable");
			xamlUserType42.AddMemberName("Severity");
			xamlUserType42.AddMemberName("Title");
			xamlUserType42.AddMemberName("Message");
			xamlUserType42.AddMemberName("ActionButton");
			xamlUserType42.AddMemberName("CloseButtonCommand");
			xamlUserType42.AddMemberName("CloseButtonCommandParameter");
			xamlUserType42.AddMemberName("CloseButtonStyle");
			xamlUserType42.AddMemberName("ContentTemplate");
			xamlUserType42.AddMemberName("IconSource");
			xamlUserType42.AddMemberName("IsIconVisible");
			xamlUserType42.AddMemberName("TemplateSettings");
			result = xamlUserType42;
			break;
		}
		case 18:
			result = new XamlSystemBaseType(fullName, type);
			break;
		case 19:
		{
			XamlUserType xamlUserType41 = new XamlUserType(this, fullName, type, GetXamlTypeByName("System.Enum"));
			xamlUserType41.StaticInitializer = StaticInitializer_19_InfoBarSeverity;
			xamlUserType41.AddEnumValue("Informational", InfoBarSeverity.Informational);
			xamlUserType41.AddEnumValue("Success", InfoBarSeverity.Success);
			xamlUserType41.AddEnumValue("Warning", InfoBarSeverity.Warning);
			xamlUserType41.AddEnumValue("Error", InfoBarSeverity.Error);
			result = xamlUserType41;
			break;
		}
		case 20:
		{
			XamlUserType xamlUserType40 = new XamlUserType(this, fullName, type, null);
			xamlUserType40.StaticInitializer = StaticInitializer_20_ICommand;
			xamlUserType40.SetIsReturnTypeStub();
			result = xamlUserType40;
			break;
		}
		case 21:
			result = new XamlSystemBaseType(fullName, type);
			break;
		case 22:
			result = new XamlSystemBaseType(fullName, type);
			break;
		case 23:
			result = new XamlSystemBaseType(fullName, type);
			break;
		case 24:
		{
			XamlUserType xamlUserType39 = new XamlUserType(this, fullName, type, GetXamlTypeByName("Microsoft.UI.Xaml.DependencyObject"));
			xamlUserType39.StaticInitializer = StaticInitializer_24_InfoBarTemplateSettings;
			xamlUserType39.SetIsReturnTypeStub();
			result = xamlUserType39;
			break;
		}
		case 25:
			result = new XamlSystemBaseType(fullName, type);
			break;
		case 26:
		{
			XamlUserType xamlUserType38 = new XamlUserType(this, fullName, type, GetXamlTypeByName("Microsoft.UI.Xaml.Controls.UserControl"));
			xamlUserType38.Activator = Activate_26_OnboardingGuide;
			xamlUserType38.StaticInitializer = StaticInitializer_26_OnboardingGuide;
			xamlUserType38.SetIsLocalType();
			result = xamlUserType38;
			break;
		}
		case 27:
		{
			XamlUserType xamlUserType37 = new XamlUserType(this, fullName, type, GetXamlTypeByName("Microsoft.UI.Xaml.Media.SystemBackdrop"));
			xamlUserType37.Activator = Activate_27_MicaBackdrop;
			xamlUserType37.StaticInitializer = StaticInitializer_27_MicaBackdrop;
			xamlUserType37.AddMemberName("Kind");
			result = xamlUserType37;
			break;
		}
		case 28:
			result = new XamlSystemBaseType(fullName, type);
			break;
		case 29:
		{
			XamlUserType xamlUserType36 = new XamlUserType(this, fullName, type, GetXamlTypeByName("System.Enum"));
			xamlUserType36.StaticInitializer = StaticInitializer_29_MicaKind;
			xamlUserType36.AddEnumValue("Base", MicaKind.Base);
			xamlUserType36.AddEnumValue("BaseAlt", MicaKind.BaseAlt);
			result = xamlUserType36;
			break;
		}
		case 30:
		{
			XamlUserType xamlUserType35 = new XamlUserType(this, fullName, type, GetXamlTypeByName("Microsoft.UI.Xaml.Controls.Control"));
			xamlUserType35.Activator = Activate_30_TitleBar;
			xamlUserType35.StaticInitializer = StaticInitializer_30_TitleBar;
			xamlUserType35.SetContentPropertyName("Microsoft.UI.Xaml.Controls.TitleBar.Content");
			xamlUserType35.AddMemberName("Content");
			xamlUserType35.AddMemberName("Title");
			xamlUserType35.AddMemberName("IsBackButtonVisible");
			xamlUserType35.AddMemberName("IsPaneToggleButtonVisible");
			xamlUserType35.AddMemberName("IconSource");
			xamlUserType35.AddMemberName("IsBackButtonEnabled");
			xamlUserType35.AddMemberName("LeftHeader");
			xamlUserType35.AddMemberName("RightHeader");
			xamlUserType35.AddMemberName("Subtitle");
			xamlUserType35.AddMemberName("TemplateSettings");
			result = xamlUserType35;
			break;
		}
		case 31:
			result = new XamlSystemBaseType(fullName, type);
			break;
		case 32:
		{
			XamlUserType xamlUserType34 = new XamlUserType(this, fullName, type, GetXamlTypeByName("Microsoft.UI.Xaml.DependencyObject"));
			xamlUserType34.StaticInitializer = StaticInitializer_32_TitleBarTemplateSettings;
			xamlUserType34.SetIsReturnTypeStub();
			result = xamlUserType34;
			break;
		}
		case 33:
		{
			XamlUserType xamlUserType33 = new XamlUserType(this, fullName, type, GetXamlTypeByName("Microsoft.UI.Xaml.Controls.ContentControl"));
			xamlUserType33.Activator = Activate_33_NavigationView;
			xamlUserType33.StaticInitializer = StaticInitializer_33_NavigationView;
			xamlUserType33.AddMemberName("IsSettingsVisible");
			xamlUserType33.AddMemberName("IsBackButtonVisible");
			xamlUserType33.AddMemberName("IsPaneToggleButtonVisible");
			xamlUserType33.AddMemberName("OpenPaneLength");
			xamlUserType33.AddMemberName("ExpandedModeThresholdWidth");
			xamlUserType33.AddMemberName("AlwaysShowHeader");
			xamlUserType33.AddMemberName("MenuItems");
			xamlUserType33.AddMemberName("FooterMenuItems");
			xamlUserType33.AddMemberName("AutoSuggestBox");
			xamlUserType33.AddMemberName("CompactModeThresholdWidth");
			xamlUserType33.AddMemberName("CompactPaneLength");
			xamlUserType33.AddMemberName("ContentOverlay");
			xamlUserType33.AddMemberName("DisplayMode");
			xamlUserType33.AddMemberName("FooterMenuItemsSource");
			xamlUserType33.AddMemberName("Header");
			xamlUserType33.AddMemberName("HeaderTemplate");
			xamlUserType33.AddMemberName("IsBackEnabled");
			xamlUserType33.AddMemberName("IsPaneOpen");
			xamlUserType33.AddMemberName("IsPaneVisible");
			xamlUserType33.AddMemberName("IsTitleBarAutoPaddingEnabled");
			xamlUserType33.AddMemberName("MenuItemContainerStyle");
			xamlUserType33.AddMemberName("MenuItemContainerStyleSelector");
			xamlUserType33.AddMemberName("MenuItemTemplate");
			xamlUserType33.AddMemberName("MenuItemTemplateSelector");
			xamlUserType33.AddMemberName("MenuItemsSource");
			xamlUserType33.AddMemberName("OverflowLabelMode");
			xamlUserType33.AddMemberName("PaneCustomContent");
			xamlUserType33.AddMemberName("PaneDisplayMode");
			xamlUserType33.AddMemberName("PaneFooter");
			xamlUserType33.AddMemberName("PaneHeader");
			xamlUserType33.AddMemberName("PaneTitle");
			xamlUserType33.AddMemberName("PaneToggleButtonStyle");
			xamlUserType33.AddMemberName("SelectedItem");
			xamlUserType33.AddMemberName("SelectionFollowsFocus");
			xamlUserType33.AddMemberName("SettingsItem");
			xamlUserType33.AddMemberName("ShoulderNavigationEnabled");
			xamlUserType33.AddMemberName("TemplateSettings");
			result = xamlUserType33;
			break;
		}
		case 34:
		{
			XamlUserType xamlUserType32 = new XamlUserType(this, fullName, type, GetXamlTypeByName("System.Enum"));
			xamlUserType32.StaticInitializer = StaticInitializer_34_NavigationViewBackButtonVisible;
			xamlUserType32.AddEnumValue("Collapsed", NavigationViewBackButtonVisible.Collapsed);
			xamlUserType32.AddEnumValue("Visible", NavigationViewBackButtonVisible.Visible);
			xamlUserType32.AddEnumValue("Auto", NavigationViewBackButtonVisible.Auto);
			result = xamlUserType32;
			break;
		}
		case 35:
		{
			XamlUserType xamlUserType31 = new XamlUserType(this, fullName, type, null);
			xamlUserType31.StaticInitializer = StaticInitializer_35_IList;
			xamlUserType31.CollectionAdd = VectorAdd_35_IList;
			xamlUserType31.SetIsReturnTypeStub();
			result = xamlUserType31;
			break;
		}
		case 36:
			result = new XamlSystemBaseType(fullName, type);
			break;
		case 37:
		{
			XamlUserType xamlUserType30 = new XamlUserType(this, fullName, type, GetXamlTypeByName("System.Enum"));
			xamlUserType30.StaticInitializer = StaticInitializer_37_NavigationViewDisplayMode;
			xamlUserType30.AddEnumValue("Minimal", NavigationViewDisplayMode.Minimal);
			xamlUserType30.AddEnumValue("Compact", NavigationViewDisplayMode.Compact);
			xamlUserType30.AddEnumValue("Expanded", NavigationViewDisplayMode.Expanded);
			result = xamlUserType30;
			break;
		}
		case 38:
			result = new XamlSystemBaseType(fullName, type);
			break;
		case 39:
			result = new XamlSystemBaseType(fullName, type);
			break;
		case 40:
		{
			XamlUserType xamlUserType29 = new XamlUserType(this, fullName, type, GetXamlTypeByName("System.Enum"));
			xamlUserType29.StaticInitializer = StaticInitializer_40_NavigationViewOverflowLabelMode;
			xamlUserType29.AddEnumValue("MoreLabel", NavigationViewOverflowLabelMode.MoreLabel);
			xamlUserType29.AddEnumValue("NoLabel", NavigationViewOverflowLabelMode.NoLabel);
			result = xamlUserType29;
			break;
		}
		case 41:
		{
			XamlUserType xamlUserType28 = new XamlUserType(this, fullName, type, GetXamlTypeByName("System.Enum"));
			xamlUserType28.StaticInitializer = StaticInitializer_41_NavigationViewPaneDisplayMode;
			xamlUserType28.AddEnumValue("Auto", NavigationViewPaneDisplayMode.Auto);
			xamlUserType28.AddEnumValue("Left", NavigationViewPaneDisplayMode.Left);
			xamlUserType28.AddEnumValue("Top", NavigationViewPaneDisplayMode.Top);
			xamlUserType28.AddEnumValue("LeftCompact", NavigationViewPaneDisplayMode.LeftCompact);
			xamlUserType28.AddEnumValue("LeftMinimal", NavigationViewPaneDisplayMode.LeftMinimal);
			result = xamlUserType28;
			break;
		}
		case 42:
		{
			XamlUserType xamlUserType27 = new XamlUserType(this, fullName, type, GetXamlTypeByName("System.Enum"));
			xamlUserType27.StaticInitializer = StaticInitializer_42_NavigationViewSelectionFollowsFocus;
			xamlUserType27.AddEnumValue("Disabled", NavigationViewSelectionFollowsFocus.Disabled);
			xamlUserType27.AddEnumValue("Enabled", NavigationViewSelectionFollowsFocus.Enabled);
			result = xamlUserType27;
			break;
		}
		case 43:
		{
			XamlUserType xamlUserType26 = new XamlUserType(this, fullName, type, GetXamlTypeByName("System.Enum"));
			xamlUserType26.StaticInitializer = StaticInitializer_43_NavigationViewShoulderNavigationEnabled;
			xamlUserType26.AddEnumValue("WhenSelectionFollowsFocus", NavigationViewShoulderNavigationEnabled.WhenSelectionFollowsFocus);
			xamlUserType26.AddEnumValue("Always", NavigationViewShoulderNavigationEnabled.Always);
			xamlUserType26.AddEnumValue("Never", NavigationViewShoulderNavigationEnabled.Never);
			result = xamlUserType26;
			break;
		}
		case 44:
		{
			XamlUserType xamlUserType25 = new XamlUserType(this, fullName, type, GetXamlTypeByName("Microsoft.UI.Xaml.DependencyObject"));
			xamlUserType25.StaticInitializer = StaticInitializer_44_NavigationViewTemplateSettings;
			xamlUserType25.SetIsReturnTypeStub();
			result = xamlUserType25;
			break;
		}
		case 45:
		{
			XamlUserType xamlUserType24 = new XamlUserType(this, fullName, type, GetXamlTypeByName("Microsoft.UI.Xaml.Controls.NavigationViewItemBase"));
			xamlUserType24.Activator = Activate_45_NavigationViewItem;
			xamlUserType24.StaticInitializer = StaticInitializer_45_NavigationViewItem;
			xamlUserType24.AddMemberName("Icon");
			xamlUserType24.AddMemberName("CompactPaneLength");
			xamlUserType24.AddMemberName("HasUnrealizedChildren");
			xamlUserType24.AddMemberName("InfoBadge");
			xamlUserType24.AddMemberName("IsChildSelected");
			xamlUserType24.AddMemberName("IsExpanded");
			xamlUserType24.AddMemberName("MenuItems");
			xamlUserType24.AddMemberName("MenuItemsSource");
			xamlUserType24.AddMemberName("SelectsOnInvoked");
			result = xamlUserType24;
			break;
		}
		case 46:
		{
			XamlUserType xamlUserType23 = new XamlUserType(this, fullName, type, GetXamlTypeByName("Microsoft.UI.Xaml.Controls.ContentControl"));
			xamlUserType23.StaticInitializer = StaticInitializer_46_NavigationViewItemBase;
			xamlUserType23.AddMemberName("IsSelected");
			result = xamlUserType23;
			break;
		}
		case 47:
		{
			XamlUserType xamlUserType22 = new XamlUserType(this, fullName, type, GetXamlTypeByName("Microsoft.UI.Xaml.Controls.Control"));
			xamlUserType22.StaticInitializer = StaticInitializer_47_InfoBadge;
			xamlUserType22.SetIsReturnTypeStub();
			result = xamlUserType22;
			break;
		}
		case 48:
		{
			XamlUserType xamlUserType21 = new XamlUserType(this, fullName, type, GetXamlTypeByName("Microsoft.UI.Xaml.Controls.Control"));
			xamlUserType21.Activator = Activate_48_BreadcrumbBar;
			xamlUserType21.StaticInitializer = StaticInitializer_48_BreadcrumbBar;
			xamlUserType21.AddMemberName("ItemTemplate");
			xamlUserType21.AddMemberName("ItemsSource");
			result = xamlUserType21;
			break;
		}
		case 49:
			result = new XamlUserType(this, fullName, type, GetXamlTypeByName("System.ValueType"))
			{
				StaticInitializer = StaticInitializer_49_FontWeight
			};
			break;
		case 50:
		{
			XamlUserType xamlUserType20 = new XamlUserType(this, fullName, type, GetXamlTypeByName("System.ValueType"));
			xamlUserType20.StaticInitializer = StaticInitializer_50_Thickness;
			xamlUserType20.AddMemberName("Left");
			xamlUserType20.AddMemberName("Top");
			xamlUserType20.AddMemberName("Right");
			xamlUserType20.AddMemberName("Bottom");
			result = xamlUserType20;
			break;
		}
		case 51:
		{
			XamlUserType xamlUserType19 = new XamlUserType(this, fullName, type, GetXamlTypeByName("Microsoft.UI.Xaml.Window"));
			xamlUserType19.Activator = Activate_51_MainWindow;
			xamlUserType19.StaticInitializer = StaticInitializer_51_MainWindow;
			xamlUserType19.AddMemberName("ViewModel");
			xamlUserType19.SetIsLocalType();
			result = xamlUserType19;
			break;
		}
		case 52:
			result = new XamlSystemBaseType(fullName, type);
			break;
		case 53:
		{
			XamlUserType xamlUserType18 = new XamlUserType(this, fullName, type, GetXamlTypeByName("NekoVRC.WinUI.Observable"));
			xamlUserType18.StaticInitializer = StaticInitializer_53_MainViewModel;
			xamlUserType18.SetIsReturnTypeStub();
			xamlUserType18.SetIsLocalType();
			result = xamlUserType18;
			break;
		}
		case 54:
		{
			XamlUserType xamlUserType17 = new XamlUserType(this, fullName, type, GetXamlTypeByName("Object"));
			xamlUserType17.Activator = Activate_54_Observable;
			xamlUserType17.StaticInitializer = StaticInitializer_54_Observable;
			xamlUserType17.SetIsLocalType();
			result = xamlUserType17;
			break;
		}
		case 55:
		{
			XamlUserType xamlUserType16 = new XamlUserType(this, fullName, type, GetXamlTypeByName("Microsoft.UI.Xaml.Controls.Page"));
			xamlUserType16.Activator = Activate_55_AboutPage;
			xamlUserType16.StaticInitializer = StaticInitializer_55_AboutPage;
			xamlUserType16.AddMemberName("ReleaseVersion");
			xamlUserType16.SetIsLocalType();
			result = xamlUserType16;
			break;
		}
		case 56:
			result = new XamlSystemBaseType(fullName, type);
			break;
		case 57:
		{
			XamlUserType xamlUserType15 = new XamlUserType(this, fullName, type, GetXamlTypeByName("Microsoft.UI.Xaml.Controls.Page"));
			xamlUserType15.Activator = Activate_57_CurvePage;
			xamlUserType15.StaticInitializer = StaticInitializer_57_CurvePage;
			xamlUserType15.SetIsLocalType();
			result = xamlUserType15;
			break;
		}
		case 58:
		{
			XamlUserType xamlUserType14 = new XamlUserType(this, fullName, type, GetXamlTypeByName("Microsoft.UI.Xaml.Controls.Page"));
			xamlUserType14.Activator = Activate_58_DebugPage;
			xamlUserType14.StaticInitializer = StaticInitializer_58_DebugPage;
			xamlUserType14.SetIsLocalType();
			result = xamlUserType14;
			break;
		}
		case 59:
		{
			XamlUserType xamlUserType13 = new XamlUserType(this, fullName, type, GetXamlTypeByName("Microsoft.UI.Xaml.Controls.UserControl"));
			xamlUserType13.Activator = Activate_59_DeviceView;
			xamlUserType13.StaticInitializer = StaticInitializer_59_DeviceView;
			xamlUserType13.SetIsLocalType();
			result = xamlUserType13;
			break;
		}
		case 60:
		{
			XamlUserType xamlUserType12 = new XamlUserType(this, fullName, type, GetXamlTypeByName("Microsoft.UI.Xaml.Controls.Page"));
			xamlUserType12.Activator = Activate_60_DevicePage;
			xamlUserType12.StaticInitializer = StaticInitializer_60_DevicePage;
			xamlUserType12.SetIsLocalType();
			result = xamlUserType12;
			break;
		}
		case 61:
		{
			XamlUserType xamlUserType11 = new XamlUserType(this, fullName, type, GetXamlTypeByName("Microsoft.UI.Xaml.Controls.Control"));
			xamlUserType11.Activator = Activate_61_SettingsExpander;
			xamlUserType11.StaticInitializer = StaticInitializer_61_SettingsExpander;
			xamlUserType11.SetContentPropertyName("CommunityToolkit.WinUI.Controls.SettingsExpander.Content");
			xamlUserType11.AddMemberName("Content");
			xamlUserType11.AddMemberName("Header");
			xamlUserType11.AddMemberName("Description");
			xamlUserType11.AddMemberName("IsExpanded");
			xamlUserType11.AddMemberName("Items");
			xamlUserType11.AddMemberName("ItemsSource");
			xamlUserType11.AddMemberName("ItemTemplate");
			xamlUserType11.AddMemberName("ItemContainerStyleSelector");
			xamlUserType11.AddMemberName("HeaderIcon");
			xamlUserType11.AddMemberName("ItemsHeader");
			xamlUserType11.AddMemberName("ItemsFooter");
			result = xamlUserType11;
			break;
		}
		case 62:
		{
			XamlUserType xamlUserType10 = new XamlUserType(this, fullName, type, GetXamlTypeByName("Microsoft.UI.Xaml.Controls.Slider"));
			xamlUserType10.Activator = Activate_62_StrengthSlider;
			xamlUserType10.StaticInitializer = StaticInitializer_62_StrengthSlider;
			xamlUserType10.AddMemberName("CalculatedStrength");
			xamlUserType10.SetIsLocalType();
			result = xamlUserType10;
			break;
		}
		case 63:
			result = new XamlSystemBaseType(fullName, type);
			break;
		case 64:
		{
			XamlUserType xamlUserType9 = new XamlUserType(this, fullName, type, GetXamlTypeByName("Microsoft.UI.Xaml.Controls.Page"));
			xamlUserType9.Activator = Activate_64_GeneralPage;
			xamlUserType9.StaticInitializer = StaticInitializer_64_GeneralPage;
			xamlUserType9.SetIsLocalType();
			result = xamlUserType9;
			break;
		}
		case 65:
		{
			XamlUserType xamlUserType8 = new XamlUserType(this, fullName, type, GetXamlTypeByName("Microsoft.UI.Xaml.Controls.Page"));
			xamlUserType8.Activator = Activate_65_ParametersPage;
			xamlUserType8.StaticInitializer = StaticInitializer_65_ParametersPage;
			xamlUserType8.SetIsLocalType();
			result = xamlUserType8;
			break;
		}
		case 66:
		{
			XamlUserType xamlUserType7 = new XamlUserType(this, fullName, type, GetXamlTypeByName("Microsoft.UI.Xaml.Controls.Primitives.RangeBase"));
			xamlUserType7.Activator = Activate_66_ProgressBar;
			xamlUserType7.StaticInitializer = StaticInitializer_66_ProgressBar;
			xamlUserType7.AddMemberName("IsIndeterminate");
			xamlUserType7.AddMemberName("ShowError");
			xamlUserType7.AddMemberName("ShowPaused");
			xamlUserType7.AddMemberName("TemplateSettings");
			result = xamlUserType7;
			break;
		}
		case 67:
			result = new XamlSystemBaseType(fullName, type);
			break;
		case 68:
		{
			XamlUserType xamlUserType6 = new XamlUserType(this, fullName, type, GetXamlTypeByName("Microsoft.UI.Xaml.DependencyObject"));
			xamlUserType6.StaticInitializer = StaticInitializer_68_ProgressBarTemplateSettings;
			xamlUserType6.SetIsReturnTypeStub();
			result = xamlUserType6;
			break;
		}
		case 69:
		{
			XamlUserType xamlUserType5 = new XamlUserType(this, fullName, type, GetXamlTypeByName("Microsoft.UI.Xaml.Controls.Page"));
			xamlUserType5.Activator = Activate_69_PlaybackPage;
			xamlUserType5.StaticInitializer = StaticInitializer_69_PlaybackPage;
			xamlUserType5.SetIsLocalType();
			result = xamlUserType5;
			break;
		}
		case 70:
		{
			XamlUserType xamlUserType4 = new XamlUserType(this, fullName, type, GetXamlTypeByName("Microsoft.UI.Xaml.Controls.Page"));
			xamlUserType4.Activator = Activate_70_WaveformsPage;
			xamlUserType4.StaticInitializer = StaticInitializer_70_WaveformsPage;
			xamlUserType4.AddMemberName("LoadTask");
			xamlUserType4.SetIsLocalType();
			result = xamlUserType4;
			break;
		}
		case 71:
		{
			XamlUserType xamlUserType3 = new XamlUserType(this, fullName, type, GetXamlTypeByName("Object"));
			xamlUserType3.StaticInitializer = StaticInitializer_71_Task;
			xamlUserType3.SetIsReturnTypeStub();
			result = xamlUserType3;
			break;
		}
		case 72:
		{
			XamlUserType xamlUserType2 = new XamlUserType(this, fullName, type, GetXamlTypeByName("Microsoft.UI.Xaml.DependencyObject"));
			xamlUserType2.Activator = Activate_72_TreeViewNode;
			xamlUserType2.StaticInitializer = StaticInitializer_72_TreeViewNode;
			xamlUserType2.AddMemberName("Children");
			xamlUserType2.AddMemberName("Content");
			xamlUserType2.AddMemberName("Depth");
			xamlUserType2.AddMemberName("HasChildren");
			xamlUserType2.AddMemberName("HasUnrealizedChildren");
			xamlUserType2.AddMemberName("IsExpanded");
			xamlUserType2.AddMemberName("Parent");
			xamlUserType2.SetIsBindable();
			result = xamlUserType2;
			break;
		}
		case 73:
		{
			XamlUserType xamlUserType = new XamlUserType(this, fullName, type, null);
			xamlUserType.StaticInitializer = StaticInitializer_73_IList;
			xamlUserType.CollectionAdd = VectorAdd_73_IList;
			xamlUserType.SetIsReturnTypeStub();
			result = xamlUserType;
			break;
		}
		case 74:
			result = new XamlSystemBaseType(fullName, type);
			break;
		}
		return result;
	}

	private IXamlType CheckOtherMetadataProvidersForName(string typeName)
	{
		IXamlType xamlType = null;
		IXamlType result = null;
		foreach (IXamlMetadataProvider otherProvider in OtherProviders)
		{
			xamlType = otherProvider.GetXamlType(typeName);
			if (xamlType != null)
			{
				if (xamlType.IsConstructible)
				{
					return xamlType;
				}
				result = xamlType;
			}
		}
		return result;
	}

	private IXamlType CheckOtherMetadataProvidersForType(Type type)
	{
		IXamlType xamlType = null;
		IXamlType result = null;
		foreach (IXamlMetadataProvider otherProvider in OtherProviders)
		{
			xamlType = otherProvider.GetXamlType(type);
			if (xamlType != null)
			{
				if (xamlType.IsConstructible)
				{
					return xamlType;
				}
				result = xamlType;
			}
		}
		return result;
	}

	private object get_0_XamlControlsResources_UseCompactResources(object instance)
	{
		return ((XamlControlsResources)instance).UseCompactResources;
	}

	private void set_0_XamlControlsResources_UseCompactResources(object instance, object Value)
	{
		((XamlControlsResources)instance).UseCompactResources = (bool)Value;
	}

	private object get_1_SettingsCard_ContentAlignment(object instance)
	{
		return ((SettingsCard)instance).ContentAlignment;
	}

	private void set_1_SettingsCard_ContentAlignment(object instance, object Value)
	{
		((SettingsCard)instance).ContentAlignment = (ContentAlignment)Value;
	}

	private object get_2_SettingsCard_Header(object instance)
	{
		return ((SettingsCard)instance).Header;
	}

	private void set_2_SettingsCard_Header(object instance, object Value)
	{
		((SettingsCard)instance).Header = Value;
	}

	private object get_3_SettingsCard_Description(object instance)
	{
		return ((SettingsCard)instance).Description;
	}

	private void set_3_SettingsCard_Description(object instance, object Value)
	{
		((SettingsCard)instance).Description = Value;
	}

	private object get_4_SettingsCard_HeaderIcon(object instance)
	{
		return ((SettingsCard)instance).HeaderIcon;
	}

	private void set_4_SettingsCard_HeaderIcon(object instance, object Value)
	{
		((SettingsCard)instance).HeaderIcon = (IconElement)Value;
	}

	private object get_5_SettingsCard_ActionIcon(object instance)
	{
		return ((SettingsCard)instance).ActionIcon;
	}

	private void set_5_SettingsCard_ActionIcon(object instance, object Value)
	{
		((SettingsCard)instance).ActionIcon = (IconElement)Value;
	}

	private object get_6_SettingsCard_ActionIconToolTip(object instance)
	{
		return ((SettingsCard)instance).ActionIconToolTip;
	}

	private void set_6_SettingsCard_ActionIconToolTip(object instance, object Value)
	{
		((SettingsCard)instance).ActionIconToolTip = (string)Value;
	}

	private object get_7_SettingsCard_IsClickEnabled(object instance)
	{
		return ((SettingsCard)instance).IsClickEnabled;
	}

	private void set_7_SettingsCard_IsClickEnabled(object instance, object Value)
	{
		((SettingsCard)instance).IsClickEnabled = (bool)Value;
	}

	private object get_8_SettingsCard_IsActionIconVisible(object instance)
	{
		return ((SettingsCard)instance).IsActionIconVisible;
	}

	private void set_8_SettingsCard_IsActionIconVisible(object instance, object Value)
	{
		((SettingsCard)instance).IsActionIconVisible = (bool)Value;
	}

	private object get_9_RangeSlider_Minimum(object instance)
	{
		return ((RangeSlider)instance).Minimum;
	}

	private void set_9_RangeSlider_Minimum(object instance, object Value)
	{
		((RangeSlider)instance).Minimum = (double)Value;
	}

	private object get_10_RangeSlider_Maximum(object instance)
	{
		return ((RangeSlider)instance).Maximum;
	}

	private void set_10_RangeSlider_Maximum(object instance, object Value)
	{
		((RangeSlider)instance).Maximum = (double)Value;
	}

	private object get_11_RangeSlider_StepFrequency(object instance)
	{
		return ((RangeSlider)instance).StepFrequency;
	}

	private void set_11_RangeSlider_StepFrequency(object instance, object Value)
	{
		((RangeSlider)instance).StepFrequency = (double)Value;
	}

	private object get_12_RangeSlider_MinimumRange(object instance)
	{
		return ((RangeSlider)instance).MinimumRange;
	}

	private void set_12_RangeSlider_MinimumRange(object instance, object Value)
	{
		((RangeSlider)instance).MinimumRange = (double)Value;
	}

	private object get_13_RangeSlider_LowerValue(object instance)
	{
		return ((RangeSlider)instance).LowerValue;
	}

	private void set_13_RangeSlider_LowerValue(object instance, object Value)
	{
		((RangeSlider)instance).LowerValue = (double)Value;
	}

	private object get_14_RangeSlider_UpperValue(object instance)
	{
		return ((RangeSlider)instance).UpperValue;
	}

	private void set_14_RangeSlider_UpperValue(object instance, object Value)
	{
		((RangeSlider)instance).UpperValue = (double)Value;
	}

	private object get_15_RangeSlider_LowerLabel(object instance)
	{
		return ((RangeSlider)instance).LowerLabel;
	}

	private void set_15_RangeSlider_LowerLabel(object instance, object Value)
	{
		((RangeSlider)instance).LowerLabel = (string)Value;
	}

	private object get_16_RangeSlider_UpperLabel(object instance)
	{
		return ((RangeSlider)instance).UpperLabel;
	}

	private void set_16_RangeSlider_UpperLabel(object instance, object Value)
	{
		((RangeSlider)instance).UpperLabel = (string)Value;
	}

	private object get_17_RangeSlider_Unit(object instance)
	{
		return ((RangeSlider)instance).Unit;
	}

	private void set_17_RangeSlider_Unit(object instance, object Value)
	{
		((RangeSlider)instance).Unit = (string)Value;
	}

	private object get_18_RangeSlider_IsTime(object instance)
	{
		return ((RangeSlider)instance).IsTime;
	}

	private void set_18_RangeSlider_IsTime(object instance, object Value)
	{
		((RangeSlider)instance).IsTime = (bool)Value;
	}

	private object get_19_DepthCurveEditor_Values(object instance)
	{
		return ((DepthCurveEditor)instance).Values;
	}

	private void set_19_DepthCurveEditor_Values(object instance, object Value)
	{
		((DepthCurveEditor)instance).Values = Value;
	}

	private object get_20_InfoBar_Content(object instance)
	{
		return ((InfoBar)instance).Content;
	}

	private void set_20_InfoBar_Content(object instance, object Value)
	{
		((InfoBar)instance).Content = Value;
	}

	private object get_21_InfoBar_IsOpen(object instance)
	{
		return ((InfoBar)instance).IsOpen;
	}

	private void set_21_InfoBar_IsOpen(object instance, object Value)
	{
		((InfoBar)instance).IsOpen = (bool)Value;
	}

	private object get_22_InfoBar_IsClosable(object instance)
	{
		return ((InfoBar)instance).IsClosable;
	}

	private void set_22_InfoBar_IsClosable(object instance, object Value)
	{
		((InfoBar)instance).IsClosable = (bool)Value;
	}

	private object get_23_InfoBar_Severity(object instance)
	{
		return ((InfoBar)instance).Severity;
	}

	private void set_23_InfoBar_Severity(object instance, object Value)
	{
		((InfoBar)instance).Severity = (InfoBarSeverity)Value;
	}

	private object get_24_InfoBar_Title(object instance)
	{
		return ((InfoBar)instance).Title;
	}

	private void set_24_InfoBar_Title(object instance, object Value)
	{
		((InfoBar)instance).Title = (string)Value;
	}

	private object get_25_InfoBar_Message(object instance)
	{
		return ((InfoBar)instance).Message;
	}

	private void set_25_InfoBar_Message(object instance, object Value)
	{
		((InfoBar)instance).Message = (string)Value;
	}

	private object get_26_InfoBar_ActionButton(object instance)
	{
		return ((InfoBar)instance).ActionButton;
	}

	private void set_26_InfoBar_ActionButton(object instance, object Value)
	{
		((InfoBar)instance).ActionButton = (ButtonBase)Value;
	}

	private object get_27_InfoBar_CloseButtonCommand(object instance)
	{
		return ((InfoBar)instance).CloseButtonCommand;
	}

	private void set_27_InfoBar_CloseButtonCommand(object instance, object Value)
	{
		((InfoBar)instance).CloseButtonCommand = (ICommand)Value;
	}

	private object get_28_InfoBar_CloseButtonCommandParameter(object instance)
	{
		return ((InfoBar)instance).CloseButtonCommandParameter;
	}

	private void set_28_InfoBar_CloseButtonCommandParameter(object instance, object Value)
	{
		((InfoBar)instance).CloseButtonCommandParameter = Value;
	}

	private object get_29_InfoBar_CloseButtonStyle(object instance)
	{
		return ((InfoBar)instance).CloseButtonStyle;
	}

	private void set_29_InfoBar_CloseButtonStyle(object instance, object Value)
	{
		((InfoBar)instance).CloseButtonStyle = (Style)Value;
	}

	private object get_30_InfoBar_ContentTemplate(object instance)
	{
		return ((InfoBar)instance).ContentTemplate;
	}

	private void set_30_InfoBar_ContentTemplate(object instance, object Value)
	{
		((InfoBar)instance).ContentTemplate = (DataTemplate)Value;
	}

	private object get_31_InfoBar_IconSource(object instance)
	{
		return ((InfoBar)instance).IconSource;
	}

	private void set_31_InfoBar_IconSource(object instance, object Value)
	{
		((InfoBar)instance).IconSource = (IconSource)Value;
	}

	private object get_32_InfoBar_IsIconVisible(object instance)
	{
		return ((InfoBar)instance).IsIconVisible;
	}

	private void set_32_InfoBar_IsIconVisible(object instance, object Value)
	{
		((InfoBar)instance).IsIconVisible = (bool)Value;
	}

	private object get_33_InfoBar_TemplateSettings(object instance)
	{
		return ((InfoBar)instance).TemplateSettings;
	}

	private object get_34_MicaBackdrop_Kind(object instance)
	{
		return ((MicaBackdrop)instance).Kind;
	}

	private void set_34_MicaBackdrop_Kind(object instance, object Value)
	{
		((MicaBackdrop)instance).Kind = (MicaKind)Value;
	}

	private object get_35_TitleBar_Content(object instance)
	{
		return ((TitleBar)instance).Content;
	}

	private void set_35_TitleBar_Content(object instance, object Value)
	{
		((TitleBar)instance).Content = (UIElement)Value;
	}

	private object get_36_TitleBar_Title(object instance)
	{
		return ((TitleBar)instance).Title;
	}

	private void set_36_TitleBar_Title(object instance, object Value)
	{
		((TitleBar)instance).Title = (string)Value;
	}

	private object get_37_TitleBar_IsBackButtonVisible(object instance)
	{
		return ((TitleBar)instance).IsBackButtonVisible;
	}

	private void set_37_TitleBar_IsBackButtonVisible(object instance, object Value)
	{
		((TitleBar)instance).IsBackButtonVisible = (bool)Value;
	}

	private object get_38_TitleBar_IsPaneToggleButtonVisible(object instance)
	{
		return ((TitleBar)instance).IsPaneToggleButtonVisible;
	}

	private void set_38_TitleBar_IsPaneToggleButtonVisible(object instance, object Value)
	{
		((TitleBar)instance).IsPaneToggleButtonVisible = (bool)Value;
	}

	private object get_39_TitleBar_IconSource(object instance)
	{
		return ((TitleBar)instance).IconSource;
	}

	private void set_39_TitleBar_IconSource(object instance, object Value)
	{
		((TitleBar)instance).IconSource = (IconSource)Value;
	}

	private object get_40_TitleBar_IsBackButtonEnabled(object instance)
	{
		return ((TitleBar)instance).IsBackButtonEnabled;
	}

	private void set_40_TitleBar_IsBackButtonEnabled(object instance, object Value)
	{
		((TitleBar)instance).IsBackButtonEnabled = (bool)Value;
	}

	private object get_41_TitleBar_LeftHeader(object instance)
	{
		return ((TitleBar)instance).LeftHeader;
	}

	private void set_41_TitleBar_LeftHeader(object instance, object Value)
	{
		((TitleBar)instance).LeftHeader = (UIElement)Value;
	}

	private object get_42_TitleBar_RightHeader(object instance)
	{
		return ((TitleBar)instance).RightHeader;
	}

	private void set_42_TitleBar_RightHeader(object instance, object Value)
	{
		((TitleBar)instance).RightHeader = (UIElement)Value;
	}

	private object get_43_TitleBar_Subtitle(object instance)
	{
		return ((TitleBar)instance).Subtitle;
	}

	private void set_43_TitleBar_Subtitle(object instance, object Value)
	{
		((TitleBar)instance).Subtitle = (string)Value;
	}

	private object get_44_TitleBar_TemplateSettings(object instance)
	{
		return ((TitleBar)instance).TemplateSettings;
	}

	private object get_45_NavigationView_IsSettingsVisible(object instance)
	{
		return ((NavigationView)instance).IsSettingsVisible;
	}

	private void set_45_NavigationView_IsSettingsVisible(object instance, object Value)
	{
		((NavigationView)instance).IsSettingsVisible = (bool)Value;
	}

	private object get_46_NavigationView_IsBackButtonVisible(object instance)
	{
		return ((NavigationView)instance).IsBackButtonVisible;
	}

	private void set_46_NavigationView_IsBackButtonVisible(object instance, object Value)
	{
		((NavigationView)instance).IsBackButtonVisible = (NavigationViewBackButtonVisible)Value;
	}

	private object get_47_NavigationView_IsPaneToggleButtonVisible(object instance)
	{
		return ((NavigationView)instance).IsPaneToggleButtonVisible;
	}

	private void set_47_NavigationView_IsPaneToggleButtonVisible(object instance, object Value)
	{
		((NavigationView)instance).IsPaneToggleButtonVisible = (bool)Value;
	}

	private object get_48_NavigationView_OpenPaneLength(object instance)
	{
		return ((NavigationView)instance).OpenPaneLength;
	}

	private void set_48_NavigationView_OpenPaneLength(object instance, object Value)
	{
		((NavigationView)instance).OpenPaneLength = (double)Value;
	}

	private object get_49_NavigationView_ExpandedModeThresholdWidth(object instance)
	{
		return ((NavigationView)instance).ExpandedModeThresholdWidth;
	}

	private void set_49_NavigationView_ExpandedModeThresholdWidth(object instance, object Value)
	{
		((NavigationView)instance).ExpandedModeThresholdWidth = (double)Value;
	}

	private object get_50_NavigationView_AlwaysShowHeader(object instance)
	{
		return ((NavigationView)instance).AlwaysShowHeader;
	}

	private void set_50_NavigationView_AlwaysShowHeader(object instance, object Value)
	{
		((NavigationView)instance).AlwaysShowHeader = (bool)Value;
	}

	private object get_51_NavigationView_MenuItems(object instance)
	{
		return ((NavigationView)instance).MenuItems;
	}

	private object get_52_NavigationView_FooterMenuItems(object instance)
	{
		return ((NavigationView)instance).FooterMenuItems;
	}

	private object get_53_NavigationView_AutoSuggestBox(object instance)
	{
		return ((NavigationView)instance).AutoSuggestBox;
	}

	private void set_53_NavigationView_AutoSuggestBox(object instance, object Value)
	{
		((NavigationView)instance).AutoSuggestBox = (AutoSuggestBox)Value;
	}

	private object get_54_NavigationView_CompactModeThresholdWidth(object instance)
	{
		return ((NavigationView)instance).CompactModeThresholdWidth;
	}

	private void set_54_NavigationView_CompactModeThresholdWidth(object instance, object Value)
	{
		((NavigationView)instance).CompactModeThresholdWidth = (double)Value;
	}

	private object get_55_NavigationView_CompactPaneLength(object instance)
	{
		return ((NavigationView)instance).CompactPaneLength;
	}

	private void set_55_NavigationView_CompactPaneLength(object instance, object Value)
	{
		((NavigationView)instance).CompactPaneLength = (double)Value;
	}

	private object get_56_NavigationView_ContentOverlay(object instance)
	{
		return ((NavigationView)instance).ContentOverlay;
	}

	private void set_56_NavigationView_ContentOverlay(object instance, object Value)
	{
		((NavigationView)instance).ContentOverlay = (UIElement)Value;
	}

	private object get_57_NavigationView_DisplayMode(object instance)
	{
		return ((NavigationView)instance).DisplayMode;
	}

	private object get_58_NavigationView_FooterMenuItemsSource(object instance)
	{
		return ((NavigationView)instance).FooterMenuItemsSource;
	}

	private void set_58_NavigationView_FooterMenuItemsSource(object instance, object Value)
	{
		((NavigationView)instance).FooterMenuItemsSource = Value;
	}

	private object get_59_NavigationView_Header(object instance)
	{
		return ((NavigationView)instance).Header;
	}

	private void set_59_NavigationView_Header(object instance, object Value)
	{
		((NavigationView)instance).Header = Value;
	}

	private object get_60_NavigationView_HeaderTemplate(object instance)
	{
		return ((NavigationView)instance).HeaderTemplate;
	}

	private void set_60_NavigationView_HeaderTemplate(object instance, object Value)
	{
		((NavigationView)instance).HeaderTemplate = (DataTemplate)Value;
	}

	private object get_61_NavigationView_IsBackEnabled(object instance)
	{
		return ((NavigationView)instance).IsBackEnabled;
	}

	private void set_61_NavigationView_IsBackEnabled(object instance, object Value)
	{
		((NavigationView)instance).IsBackEnabled = (bool)Value;
	}

	private object get_62_NavigationView_IsPaneOpen(object instance)
	{
		return ((NavigationView)instance).IsPaneOpen;
	}

	private void set_62_NavigationView_IsPaneOpen(object instance, object Value)
	{
		((NavigationView)instance).IsPaneOpen = (bool)Value;
	}

	private object get_63_NavigationView_IsPaneVisible(object instance)
	{
		return ((NavigationView)instance).IsPaneVisible;
	}

	private void set_63_NavigationView_IsPaneVisible(object instance, object Value)
	{
		((NavigationView)instance).IsPaneVisible = (bool)Value;
	}

	private object get_64_NavigationView_IsTitleBarAutoPaddingEnabled(object instance)
	{
		return ((NavigationView)instance).IsTitleBarAutoPaddingEnabled;
	}

	private void set_64_NavigationView_IsTitleBarAutoPaddingEnabled(object instance, object Value)
	{
		((NavigationView)instance).IsTitleBarAutoPaddingEnabled = (bool)Value;
	}

	private object get_65_NavigationView_MenuItemContainerStyle(object instance)
	{
		return ((NavigationView)instance).MenuItemContainerStyle;
	}

	private void set_65_NavigationView_MenuItemContainerStyle(object instance, object Value)
	{
		((NavigationView)instance).MenuItemContainerStyle = (Style)Value;
	}

	private object get_66_NavigationView_MenuItemContainerStyleSelector(object instance)
	{
		return ((NavigationView)instance).MenuItemContainerStyleSelector;
	}

	private void set_66_NavigationView_MenuItemContainerStyleSelector(object instance, object Value)
	{
		((NavigationView)instance).MenuItemContainerStyleSelector = (StyleSelector)Value;
	}

	private object get_67_NavigationView_MenuItemTemplate(object instance)
	{
		return ((NavigationView)instance).MenuItemTemplate;
	}

	private void set_67_NavigationView_MenuItemTemplate(object instance, object Value)
	{
		((NavigationView)instance).MenuItemTemplate = (DataTemplate)Value;
	}

	private object get_68_NavigationView_MenuItemTemplateSelector(object instance)
	{
		return ((NavigationView)instance).MenuItemTemplateSelector;
	}

	private void set_68_NavigationView_MenuItemTemplateSelector(object instance, object Value)
	{
		((NavigationView)instance).MenuItemTemplateSelector = (DataTemplateSelector)Value;
	}

	private object get_69_NavigationView_MenuItemsSource(object instance)
	{
		return ((NavigationView)instance).MenuItemsSource;
	}

	private void set_69_NavigationView_MenuItemsSource(object instance, object Value)
	{
		((NavigationView)instance).MenuItemsSource = Value;
	}

	private object get_70_NavigationView_OverflowLabelMode(object instance)
	{
		return ((NavigationView)instance).OverflowLabelMode;
	}

	private void set_70_NavigationView_OverflowLabelMode(object instance, object Value)
	{
		((NavigationView)instance).OverflowLabelMode = (NavigationViewOverflowLabelMode)Value;
	}

	private object get_71_NavigationView_PaneCustomContent(object instance)
	{
		return ((NavigationView)instance).PaneCustomContent;
	}

	private void set_71_NavigationView_PaneCustomContent(object instance, object Value)
	{
		((NavigationView)instance).PaneCustomContent = (UIElement)Value;
	}

	private object get_72_NavigationView_PaneDisplayMode(object instance)
	{
		return ((NavigationView)instance).PaneDisplayMode;
	}

	private void set_72_NavigationView_PaneDisplayMode(object instance, object Value)
	{
		((NavigationView)instance).PaneDisplayMode = (NavigationViewPaneDisplayMode)Value;
	}

	private object get_73_NavigationView_PaneFooter(object instance)
	{
		return ((NavigationView)instance).PaneFooter;
	}

	private void set_73_NavigationView_PaneFooter(object instance, object Value)
	{
		((NavigationView)instance).PaneFooter = (UIElement)Value;
	}

	private object get_74_NavigationView_PaneHeader(object instance)
	{
		return ((NavigationView)instance).PaneHeader;
	}

	private void set_74_NavigationView_PaneHeader(object instance, object Value)
	{
		((NavigationView)instance).PaneHeader = (UIElement)Value;
	}

	private object get_75_NavigationView_PaneTitle(object instance)
	{
		return ((NavigationView)instance).PaneTitle;
	}

	private void set_75_NavigationView_PaneTitle(object instance, object Value)
	{
		((NavigationView)instance).PaneTitle = (string)Value;
	}

	private object get_76_NavigationView_PaneToggleButtonStyle(object instance)
	{
		return ((NavigationView)instance).PaneToggleButtonStyle;
	}

	private void set_76_NavigationView_PaneToggleButtonStyle(object instance, object Value)
	{
		((NavigationView)instance).PaneToggleButtonStyle = (Style)Value;
	}

	private object get_77_NavigationView_SelectedItem(object instance)
	{
		return ((NavigationView)instance).SelectedItem;
	}

	private void set_77_NavigationView_SelectedItem(object instance, object Value)
	{
		((NavigationView)instance).SelectedItem = Value;
	}

	private object get_78_NavigationView_SelectionFollowsFocus(object instance)
	{
		return ((NavigationView)instance).SelectionFollowsFocus;
	}

	private void set_78_NavigationView_SelectionFollowsFocus(object instance, object Value)
	{
		((NavigationView)instance).SelectionFollowsFocus = (NavigationViewSelectionFollowsFocus)Value;
	}

	private object get_79_NavigationView_SettingsItem(object instance)
	{
		return ((NavigationView)instance).SettingsItem;
	}

	private object get_80_NavigationView_ShoulderNavigationEnabled(object instance)
	{
		return ((NavigationView)instance).ShoulderNavigationEnabled;
	}

	private void set_80_NavigationView_ShoulderNavigationEnabled(object instance, object Value)
	{
		((NavigationView)instance).ShoulderNavigationEnabled = (NavigationViewShoulderNavigationEnabled)Value;
	}

	private object get_81_NavigationView_TemplateSettings(object instance)
	{
		return ((NavigationView)instance).TemplateSettings;
	}

	private object get_82_NavigationViewItem_Icon(object instance)
	{
		return ((NavigationViewItem)instance).Icon;
	}

	private void set_82_NavigationViewItem_Icon(object instance, object Value)
	{
		((NavigationViewItem)instance).Icon = (IconElement)Value;
	}

	private object get_83_NavigationViewItem_CompactPaneLength(object instance)
	{
		return ((NavigationViewItem)instance).CompactPaneLength;
	}

	private object get_84_NavigationViewItem_HasUnrealizedChildren(object instance)
	{
		return ((NavigationViewItem)instance).HasUnrealizedChildren;
	}

	private void set_84_NavigationViewItem_HasUnrealizedChildren(object instance, object Value)
	{
		((NavigationViewItem)instance).HasUnrealizedChildren = (bool)Value;
	}

	private object get_85_NavigationViewItem_InfoBadge(object instance)
	{
		return ((NavigationViewItem)instance).InfoBadge;
	}

	private void set_85_NavigationViewItem_InfoBadge(object instance, object Value)
	{
		((NavigationViewItem)instance).InfoBadge = (InfoBadge)Value;
	}

	private object get_86_NavigationViewItem_IsChildSelected(object instance)
	{
		return ((NavigationViewItem)instance).IsChildSelected;
	}

	private void set_86_NavigationViewItem_IsChildSelected(object instance, object Value)
	{
		((NavigationViewItem)instance).IsChildSelected = (bool)Value;
	}

	private object get_87_NavigationViewItem_IsExpanded(object instance)
	{
		return ((NavigationViewItem)instance).IsExpanded;
	}

	private void set_87_NavigationViewItem_IsExpanded(object instance, object Value)
	{
		((NavigationViewItem)instance).IsExpanded = (bool)Value;
	}

	private object get_88_NavigationViewItem_MenuItems(object instance)
	{
		return ((NavigationViewItem)instance).MenuItems;
	}

	private object get_89_NavigationViewItem_MenuItemsSource(object instance)
	{
		return ((NavigationViewItem)instance).MenuItemsSource;
	}

	private void set_89_NavigationViewItem_MenuItemsSource(object instance, object Value)
	{
		((NavigationViewItem)instance).MenuItemsSource = Value;
	}

	private object get_90_NavigationViewItem_SelectsOnInvoked(object instance)
	{
		return ((NavigationViewItem)instance).SelectsOnInvoked;
	}

	private void set_90_NavigationViewItem_SelectsOnInvoked(object instance, object Value)
	{
		((NavigationViewItem)instance).SelectsOnInvoked = (bool)Value;
	}

	private object get_91_NavigationViewItemBase_IsSelected(object instance)
	{
		return ((NavigationViewItemBase)instance).IsSelected;
	}

	private void set_91_NavigationViewItemBase_IsSelected(object instance, object Value)
	{
		((NavigationViewItemBase)instance).IsSelected = (bool)Value;
	}

	private object get_92_BreadcrumbBar_ItemTemplate(object instance)
	{
		return ((BreadcrumbBar)instance).ItemTemplate;
	}

	private void set_92_BreadcrumbBar_ItemTemplate(object instance, object Value)
	{
		((BreadcrumbBar)instance).ItemTemplate = Value;
	}

	private object get_93_BreadcrumbBar_ItemsSource(object instance)
	{
		return ((BreadcrumbBar)instance).ItemsSource;
	}

	private void set_93_BreadcrumbBar_ItemsSource(object instance, object Value)
	{
		((BreadcrumbBar)instance).ItemsSource = Value;
	}

	private object get_94_Thickness_Left(object instance)
	{
		return ((Thickness)instance).Left;
	}

	private void set_94_Thickness_Left(object instance, object Value)
	{
		Thickness thickness = (Thickness)instance;
		thickness.Left = (double)Value;
	}

	private object get_95_Thickness_Top(object instance)
	{
		return ((Thickness)instance).Top;
	}

	private void set_95_Thickness_Top(object instance, object Value)
	{
		Thickness thickness = (Thickness)instance;
		thickness.Top = (double)Value;
	}

	private object get_96_Thickness_Right(object instance)
	{
		return ((Thickness)instance).Right;
	}

	private void set_96_Thickness_Right(object instance, object Value)
	{
		Thickness thickness = (Thickness)instance;
		thickness.Right = (double)Value;
	}

	private object get_97_Thickness_Bottom(object instance)
	{
		return ((Thickness)instance).Bottom;
	}

	private void set_97_Thickness_Bottom(object instance, object Value)
	{
		Thickness thickness = (Thickness)instance;
		thickness.Bottom = (double)Value;
	}

	private object get_98_MainWindow_ViewModel(object instance)
	{
		return ((MainWindow)instance).ViewModel;
	}

	private object get_99_AboutPage_ReleaseVersion(object instance)
	{
		return ((AboutPage)instance).ReleaseVersion;
	}

	private object get_100_SettingsExpander_Content(object instance)
	{
		return ((SettingsExpander)instance).Content;
	}

	private void set_100_SettingsExpander_Content(object instance, object Value)
	{
		((SettingsExpander)instance).Content = Value;
	}

	private object get_101_SettingsExpander_Header(object instance)
	{
		return ((SettingsExpander)instance).Header;
	}

	private void set_101_SettingsExpander_Header(object instance, object Value)
	{
		((SettingsExpander)instance).Header = Value;
	}

	private object get_102_SettingsExpander_Description(object instance)
	{
		return ((SettingsExpander)instance).Description;
	}

	private void set_102_SettingsExpander_Description(object instance, object Value)
	{
		((SettingsExpander)instance).Description = Value;
	}

	private object get_103_SettingsExpander_IsExpanded(object instance)
	{
		return ((SettingsExpander)instance).IsExpanded;
	}

	private void set_103_SettingsExpander_IsExpanded(object instance, object Value)
	{
		((SettingsExpander)instance).IsExpanded = (bool)Value;
	}

	private object get_104_SettingsExpander_Items(object instance)
	{
		return ((SettingsExpander)instance).Items;
	}

	private void set_104_SettingsExpander_Items(object instance, object Value)
	{
		((SettingsExpander)instance).Items = (IList<object>)Value;
	}

	private object get_105_SettingsExpander_ItemsSource(object instance)
	{
		return ((SettingsExpander)instance).ItemsSource;
	}

	private void set_105_SettingsExpander_ItemsSource(object instance, object Value)
	{
		((SettingsExpander)instance).ItemsSource = Value;
	}

	private object get_106_SettingsExpander_ItemTemplate(object instance)
	{
		return ((SettingsExpander)instance).ItemTemplate;
	}

	private void set_106_SettingsExpander_ItemTemplate(object instance, object Value)
	{
		((SettingsExpander)instance).ItemTemplate = Value;
	}

	private object get_107_SettingsExpander_ItemContainerStyleSelector(object instance)
	{
		return ((SettingsExpander)instance).ItemContainerStyleSelector;
	}

	private void set_107_SettingsExpander_ItemContainerStyleSelector(object instance, object Value)
	{
		((SettingsExpander)instance).ItemContainerStyleSelector = (StyleSelector)Value;
	}

	private object get_108_SettingsExpander_HeaderIcon(object instance)
	{
		return ((SettingsExpander)instance).HeaderIcon;
	}

	private void set_108_SettingsExpander_HeaderIcon(object instance, object Value)
	{
		((SettingsExpander)instance).HeaderIcon = (IconElement)Value;
	}

	private object get_109_SettingsExpander_ItemsHeader(object instance)
	{
		return ((SettingsExpander)instance).ItemsHeader;
	}

	private void set_109_SettingsExpander_ItemsHeader(object instance, object Value)
	{
		((SettingsExpander)instance).ItemsHeader = (UIElement)Value;
	}

	private object get_110_SettingsExpander_ItemsFooter(object instance)
	{
		return ((SettingsExpander)instance).ItemsFooter;
	}

	private void set_110_SettingsExpander_ItemsFooter(object instance, object Value)
	{
		((SettingsExpander)instance).ItemsFooter = (UIElement)Value;
	}

	private object get_111_StrengthSlider_CalculatedStrength(object instance)
	{
		return ((StrengthSlider)instance).CalculatedStrength;
	}

	private void set_111_StrengthSlider_CalculatedStrength(object instance, object Value)
	{
		((StrengthSlider)instance).CalculatedStrength = (double)Value;
	}

	private object get_112_ProgressBar_IsIndeterminate(object instance)
	{
		return ((ProgressBar)instance).IsIndeterminate;
	}

	private void set_112_ProgressBar_IsIndeterminate(object instance, object Value)
	{
		((ProgressBar)instance).IsIndeterminate = (bool)Value;
	}

	private object get_113_ProgressBar_ShowError(object instance)
	{
		return ((ProgressBar)instance).ShowError;
	}

	private void set_113_ProgressBar_ShowError(object instance, object Value)
	{
		((ProgressBar)instance).ShowError = (bool)Value;
	}

	private object get_114_ProgressBar_ShowPaused(object instance)
	{
		return ((ProgressBar)instance).ShowPaused;
	}

	private void set_114_ProgressBar_ShowPaused(object instance, object Value)
	{
		((ProgressBar)instance).ShowPaused = (bool)Value;
	}

	private object get_115_ProgressBar_TemplateSettings(object instance)
	{
		return ((ProgressBar)instance).TemplateSettings;
	}

	private object get_116_WaveformsPage_LoadTask(object instance)
	{
		return ((WaveformsPage)instance).LoadTask;
	}

	private object get_117_TreeViewNode_Children(object instance)
	{
		return ((TreeViewNode)instance).Children;
	}

	private object get_118_TreeViewNode_Content(object instance)
	{
		return ((TreeViewNode)instance).Content;
	}

	private void set_118_TreeViewNode_Content(object instance, object Value)
	{
		((TreeViewNode)instance).Content = Value;
	}

	private object get_119_TreeViewNode_Depth(object instance)
	{
		return ((TreeViewNode)instance).Depth;
	}

	private object get_120_TreeViewNode_HasChildren(object instance)
	{
		return ((TreeViewNode)instance).HasChildren;
	}

	private object get_121_TreeViewNode_HasUnrealizedChildren(object instance)
	{
		return ((TreeViewNode)instance).HasUnrealizedChildren;
	}

	private void set_121_TreeViewNode_HasUnrealizedChildren(object instance, object Value)
	{
		((TreeViewNode)instance).HasUnrealizedChildren = (bool)Value;
	}

	private object get_122_TreeViewNode_IsExpanded(object instance)
	{
		return ((TreeViewNode)instance).IsExpanded;
	}

	private void set_122_TreeViewNode_IsExpanded(object instance, object Value)
	{
		((TreeViewNode)instance).IsExpanded = (bool)Value;
	}

	private object get_123_TreeViewNode_Parent(object instance)
	{
		return ((TreeViewNode)instance).Parent;
	}

	private IXamlMember CreateXamlMember(string longMemberName)
	{
		XamlMember xamlMember = null;
		switch (longMemberName)
		{
		case "Microsoft.UI.Xaml.Controls.XamlControlsResources.UseCompactResources":
			_ = (XamlUserType)GetXamlTypeByName("Microsoft.UI.Xaml.Controls.XamlControlsResources");
			xamlMember = new XamlMember(this, "UseCompactResources", "Boolean");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_0_XamlControlsResources_UseCompactResources;
			xamlMember.Setter = set_0_XamlControlsResources_UseCompactResources;
			break;
		case "CommunityToolkit.WinUI.Controls.SettingsCard.ContentAlignment":
			_ = (XamlUserType)GetXamlTypeByName("CommunityToolkit.WinUI.Controls.SettingsCard");
			xamlMember = new XamlMember(this, "ContentAlignment", "CommunityToolkit.WinUI.Controls.ContentAlignment");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_1_SettingsCard_ContentAlignment;
			xamlMember.Setter = set_1_SettingsCard_ContentAlignment;
			break;
		case "CommunityToolkit.WinUI.Controls.SettingsCard.Header":
			_ = (XamlUserType)GetXamlTypeByName("CommunityToolkit.WinUI.Controls.SettingsCard");
			xamlMember = new XamlMember(this, "Header", "Object");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_2_SettingsCard_Header;
			xamlMember.Setter = set_2_SettingsCard_Header;
			break;
		case "CommunityToolkit.WinUI.Controls.SettingsCard.Description":
			_ = (XamlUserType)GetXamlTypeByName("CommunityToolkit.WinUI.Controls.SettingsCard");
			xamlMember = new XamlMember(this, "Description", "Object");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_3_SettingsCard_Description;
			xamlMember.Setter = set_3_SettingsCard_Description;
			break;
		case "CommunityToolkit.WinUI.Controls.SettingsCard.HeaderIcon":
			_ = (XamlUserType)GetXamlTypeByName("CommunityToolkit.WinUI.Controls.SettingsCard");
			xamlMember = new XamlMember(this, "HeaderIcon", "Microsoft.UI.Xaml.Controls.IconElement");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_4_SettingsCard_HeaderIcon;
			xamlMember.Setter = set_4_SettingsCard_HeaderIcon;
			break;
		case "CommunityToolkit.WinUI.Controls.SettingsCard.ActionIcon":
			_ = (XamlUserType)GetXamlTypeByName("CommunityToolkit.WinUI.Controls.SettingsCard");
			xamlMember = new XamlMember(this, "ActionIcon", "Microsoft.UI.Xaml.Controls.IconElement");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_5_SettingsCard_ActionIcon;
			xamlMember.Setter = set_5_SettingsCard_ActionIcon;
			break;
		case "CommunityToolkit.WinUI.Controls.SettingsCard.ActionIconToolTip":
			_ = (XamlUserType)GetXamlTypeByName("CommunityToolkit.WinUI.Controls.SettingsCard");
			xamlMember = new XamlMember(this, "ActionIconToolTip", "String");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_6_SettingsCard_ActionIconToolTip;
			xamlMember.Setter = set_6_SettingsCard_ActionIconToolTip;
			break;
		case "CommunityToolkit.WinUI.Controls.SettingsCard.IsClickEnabled":
			_ = (XamlUserType)GetXamlTypeByName("CommunityToolkit.WinUI.Controls.SettingsCard");
			xamlMember = new XamlMember(this, "IsClickEnabled", "Boolean");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_7_SettingsCard_IsClickEnabled;
			xamlMember.Setter = set_7_SettingsCard_IsClickEnabled;
			break;
		case "CommunityToolkit.WinUI.Controls.SettingsCard.IsActionIconVisible":
			_ = (XamlUserType)GetXamlTypeByName("CommunityToolkit.WinUI.Controls.SettingsCard");
			xamlMember = new XamlMember(this, "IsActionIconVisible", "Boolean");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_8_SettingsCard_IsActionIconVisible;
			xamlMember.Setter = set_8_SettingsCard_IsActionIconVisible;
			break;
		case "NekoVRC.WinUI.Controls.RangeSlider.Minimum":
			_ = (XamlUserType)GetXamlTypeByName("NekoVRC.WinUI.Controls.RangeSlider");
			xamlMember = new XamlMember(this, "Minimum", "Double");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_9_RangeSlider_Minimum;
			xamlMember.Setter = set_9_RangeSlider_Minimum;
			break;
		case "NekoVRC.WinUI.Controls.RangeSlider.Maximum":
			_ = (XamlUserType)GetXamlTypeByName("NekoVRC.WinUI.Controls.RangeSlider");
			xamlMember = new XamlMember(this, "Maximum", "Double");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_10_RangeSlider_Maximum;
			xamlMember.Setter = set_10_RangeSlider_Maximum;
			break;
		case "NekoVRC.WinUI.Controls.RangeSlider.StepFrequency":
			_ = (XamlUserType)GetXamlTypeByName("NekoVRC.WinUI.Controls.RangeSlider");
			xamlMember = new XamlMember(this, "StepFrequency", "Double");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_11_RangeSlider_StepFrequency;
			xamlMember.Setter = set_11_RangeSlider_StepFrequency;
			break;
		case "NekoVRC.WinUI.Controls.RangeSlider.MinimumRange":
			_ = (XamlUserType)GetXamlTypeByName("NekoVRC.WinUI.Controls.RangeSlider");
			xamlMember = new XamlMember(this, "MinimumRange", "Double");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_12_RangeSlider_MinimumRange;
			xamlMember.Setter = set_12_RangeSlider_MinimumRange;
			break;
		case "NekoVRC.WinUI.Controls.RangeSlider.LowerValue":
			_ = (XamlUserType)GetXamlTypeByName("NekoVRC.WinUI.Controls.RangeSlider");
			xamlMember = new XamlMember(this, "LowerValue", "Double");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_13_RangeSlider_LowerValue;
			xamlMember.Setter = set_13_RangeSlider_LowerValue;
			break;
		case "NekoVRC.WinUI.Controls.RangeSlider.UpperValue":
			_ = (XamlUserType)GetXamlTypeByName("NekoVRC.WinUI.Controls.RangeSlider");
			xamlMember = new XamlMember(this, "UpperValue", "Double");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_14_RangeSlider_UpperValue;
			xamlMember.Setter = set_14_RangeSlider_UpperValue;
			break;
		case "NekoVRC.WinUI.Controls.RangeSlider.LowerLabel":
			_ = (XamlUserType)GetXamlTypeByName("NekoVRC.WinUI.Controls.RangeSlider");
			xamlMember = new XamlMember(this, "LowerLabel", "String");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_15_RangeSlider_LowerLabel;
			xamlMember.Setter = set_15_RangeSlider_LowerLabel;
			break;
		case "NekoVRC.WinUI.Controls.RangeSlider.UpperLabel":
			_ = (XamlUserType)GetXamlTypeByName("NekoVRC.WinUI.Controls.RangeSlider");
			xamlMember = new XamlMember(this, "UpperLabel", "String");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_16_RangeSlider_UpperLabel;
			xamlMember.Setter = set_16_RangeSlider_UpperLabel;
			break;
		case "NekoVRC.WinUI.Controls.RangeSlider.Unit":
			_ = (XamlUserType)GetXamlTypeByName("NekoVRC.WinUI.Controls.RangeSlider");
			xamlMember = new XamlMember(this, "Unit", "String");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_17_RangeSlider_Unit;
			xamlMember.Setter = set_17_RangeSlider_Unit;
			break;
		case "NekoVRC.WinUI.Controls.RangeSlider.IsTime":
			_ = (XamlUserType)GetXamlTypeByName("NekoVRC.WinUI.Controls.RangeSlider");
			xamlMember = new XamlMember(this, "IsTime", "Boolean");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_18_RangeSlider_IsTime;
			xamlMember.Setter = set_18_RangeSlider_IsTime;
			break;
		case "NekoVRC.WinUI.Controls.DepthCurveEditor.Values":
			_ = (XamlUserType)GetXamlTypeByName("NekoVRC.WinUI.Controls.DepthCurveEditor");
			xamlMember = new XamlMember(this, "Values", "Object");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_19_DepthCurveEditor_Values;
			xamlMember.Setter = set_19_DepthCurveEditor_Values;
			break;
		case "Microsoft.UI.Xaml.Controls.InfoBar.Content":
			_ = (XamlUserType)GetXamlTypeByName("Microsoft.UI.Xaml.Controls.InfoBar");
			xamlMember = new XamlMember(this, "Content", "Object");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_20_InfoBar_Content;
			xamlMember.Setter = set_20_InfoBar_Content;
			break;
		case "Microsoft.UI.Xaml.Controls.InfoBar.IsOpen":
			_ = (XamlUserType)GetXamlTypeByName("Microsoft.UI.Xaml.Controls.InfoBar");
			xamlMember = new XamlMember(this, "IsOpen", "Boolean");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_21_InfoBar_IsOpen;
			xamlMember.Setter = set_21_InfoBar_IsOpen;
			break;
		case "Microsoft.UI.Xaml.Controls.InfoBar.IsClosable":
			_ = (XamlUserType)GetXamlTypeByName("Microsoft.UI.Xaml.Controls.InfoBar");
			xamlMember = new XamlMember(this, "IsClosable", "Boolean");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_22_InfoBar_IsClosable;
			xamlMember.Setter = set_22_InfoBar_IsClosable;
			break;
		case "Microsoft.UI.Xaml.Controls.InfoBar.Severity":
			_ = (XamlUserType)GetXamlTypeByName("Microsoft.UI.Xaml.Controls.InfoBar");
			xamlMember = new XamlMember(this, "Severity", "Microsoft.UI.Xaml.Controls.InfoBarSeverity");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_23_InfoBar_Severity;
			xamlMember.Setter = set_23_InfoBar_Severity;
			break;
		case "Microsoft.UI.Xaml.Controls.InfoBar.Title":
			_ = (XamlUserType)GetXamlTypeByName("Microsoft.UI.Xaml.Controls.InfoBar");
			xamlMember = new XamlMember(this, "Title", "String");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_24_InfoBar_Title;
			xamlMember.Setter = set_24_InfoBar_Title;
			break;
		case "Microsoft.UI.Xaml.Controls.InfoBar.Message":
			_ = (XamlUserType)GetXamlTypeByName("Microsoft.UI.Xaml.Controls.InfoBar");
			xamlMember = new XamlMember(this, "Message", "String");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_25_InfoBar_Message;
			xamlMember.Setter = set_25_InfoBar_Message;
			break;
		case "Microsoft.UI.Xaml.Controls.InfoBar.ActionButton":
			_ = (XamlUserType)GetXamlTypeByName("Microsoft.UI.Xaml.Controls.InfoBar");
			xamlMember = new XamlMember(this, "ActionButton", "Microsoft.UI.Xaml.Controls.Primitives.ButtonBase");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_26_InfoBar_ActionButton;
			xamlMember.Setter = set_26_InfoBar_ActionButton;
			break;
		case "Microsoft.UI.Xaml.Controls.InfoBar.CloseButtonCommand":
			_ = (XamlUserType)GetXamlTypeByName("Microsoft.UI.Xaml.Controls.InfoBar");
			xamlMember = new XamlMember(this, "CloseButtonCommand", "System.Windows.Input.ICommand");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_27_InfoBar_CloseButtonCommand;
			xamlMember.Setter = set_27_InfoBar_CloseButtonCommand;
			break;
		case "Microsoft.UI.Xaml.Controls.InfoBar.CloseButtonCommandParameter":
			_ = (XamlUserType)GetXamlTypeByName("Microsoft.UI.Xaml.Controls.InfoBar");
			xamlMember = new XamlMember(this, "CloseButtonCommandParameter", "Object");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_28_InfoBar_CloseButtonCommandParameter;
			xamlMember.Setter = set_28_InfoBar_CloseButtonCommandParameter;
			break;
		case "Microsoft.UI.Xaml.Controls.InfoBar.CloseButtonStyle":
			_ = (XamlUserType)GetXamlTypeByName("Microsoft.UI.Xaml.Controls.InfoBar");
			xamlMember = new XamlMember(this, "CloseButtonStyle", "Microsoft.UI.Xaml.Style");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_29_InfoBar_CloseButtonStyle;
			xamlMember.Setter = set_29_InfoBar_CloseButtonStyle;
			break;
		case "Microsoft.UI.Xaml.Controls.InfoBar.ContentTemplate":
			_ = (XamlUserType)GetXamlTypeByName("Microsoft.UI.Xaml.Controls.InfoBar");
			xamlMember = new XamlMember(this, "ContentTemplate", "Microsoft.UI.Xaml.DataTemplate");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_30_InfoBar_ContentTemplate;
			xamlMember.Setter = set_30_InfoBar_ContentTemplate;
			break;
		case "Microsoft.UI.Xaml.Controls.InfoBar.IconSource":
			_ = (XamlUserType)GetXamlTypeByName("Microsoft.UI.Xaml.Controls.InfoBar");
			xamlMember = new XamlMember(this, "IconSource", "Microsoft.UI.Xaml.Controls.IconSource");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_31_InfoBar_IconSource;
			xamlMember.Setter = set_31_InfoBar_IconSource;
			break;
		case "Microsoft.UI.Xaml.Controls.InfoBar.IsIconVisible":
			_ = (XamlUserType)GetXamlTypeByName("Microsoft.UI.Xaml.Controls.InfoBar");
			xamlMember = new XamlMember(this, "IsIconVisible", "Boolean");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_32_InfoBar_IsIconVisible;
			xamlMember.Setter = set_32_InfoBar_IsIconVisible;
			break;
		case "Microsoft.UI.Xaml.Controls.InfoBar.TemplateSettings":
			_ = (XamlUserType)GetXamlTypeByName("Microsoft.UI.Xaml.Controls.InfoBar");
			xamlMember = new XamlMember(this, "TemplateSettings", "Microsoft.UI.Xaml.Controls.InfoBarTemplateSettings");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_33_InfoBar_TemplateSettings;
			xamlMember.SetIsReadOnly();
			break;
		case "Microsoft.UI.Xaml.Media.MicaBackdrop.Kind":
			_ = (XamlUserType)GetXamlTypeByName("Microsoft.UI.Xaml.Media.MicaBackdrop");
			xamlMember = new XamlMember(this, "Kind", "Microsoft.UI.Composition.SystemBackdrops.MicaKind");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_34_MicaBackdrop_Kind;
			xamlMember.Setter = set_34_MicaBackdrop_Kind;
			break;
		case "Microsoft.UI.Xaml.Controls.TitleBar.Content":
			_ = (XamlUserType)GetXamlTypeByName("Microsoft.UI.Xaml.Controls.TitleBar");
			xamlMember = new XamlMember(this, "Content", "Microsoft.UI.Xaml.UIElement");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_35_TitleBar_Content;
			xamlMember.Setter = set_35_TitleBar_Content;
			break;
		case "Microsoft.UI.Xaml.Controls.TitleBar.Title":
			_ = (XamlUserType)GetXamlTypeByName("Microsoft.UI.Xaml.Controls.TitleBar");
			xamlMember = new XamlMember(this, "Title", "String");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_36_TitleBar_Title;
			xamlMember.Setter = set_36_TitleBar_Title;
			break;
		case "Microsoft.UI.Xaml.Controls.TitleBar.IsBackButtonVisible":
			_ = (XamlUserType)GetXamlTypeByName("Microsoft.UI.Xaml.Controls.TitleBar");
			xamlMember = new XamlMember(this, "IsBackButtonVisible", "Boolean");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_37_TitleBar_IsBackButtonVisible;
			xamlMember.Setter = set_37_TitleBar_IsBackButtonVisible;
			break;
		case "Microsoft.UI.Xaml.Controls.TitleBar.IsPaneToggleButtonVisible":
			_ = (XamlUserType)GetXamlTypeByName("Microsoft.UI.Xaml.Controls.TitleBar");
			xamlMember = new XamlMember(this, "IsPaneToggleButtonVisible", "Boolean");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_38_TitleBar_IsPaneToggleButtonVisible;
			xamlMember.Setter = set_38_TitleBar_IsPaneToggleButtonVisible;
			break;
		case "Microsoft.UI.Xaml.Controls.TitleBar.IconSource":
			_ = (XamlUserType)GetXamlTypeByName("Microsoft.UI.Xaml.Controls.TitleBar");
			xamlMember = new XamlMember(this, "IconSource", "Microsoft.UI.Xaml.Controls.IconSource");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_39_TitleBar_IconSource;
			xamlMember.Setter = set_39_TitleBar_IconSource;
			break;
		case "Microsoft.UI.Xaml.Controls.TitleBar.IsBackButtonEnabled":
			_ = (XamlUserType)GetXamlTypeByName("Microsoft.UI.Xaml.Controls.TitleBar");
			xamlMember = new XamlMember(this, "IsBackButtonEnabled", "Boolean");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_40_TitleBar_IsBackButtonEnabled;
			xamlMember.Setter = set_40_TitleBar_IsBackButtonEnabled;
			break;
		case "Microsoft.UI.Xaml.Controls.TitleBar.LeftHeader":
			_ = (XamlUserType)GetXamlTypeByName("Microsoft.UI.Xaml.Controls.TitleBar");
			xamlMember = new XamlMember(this, "LeftHeader", "Microsoft.UI.Xaml.UIElement");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_41_TitleBar_LeftHeader;
			xamlMember.Setter = set_41_TitleBar_LeftHeader;
			break;
		case "Microsoft.UI.Xaml.Controls.TitleBar.RightHeader":
			_ = (XamlUserType)GetXamlTypeByName("Microsoft.UI.Xaml.Controls.TitleBar");
			xamlMember = new XamlMember(this, "RightHeader", "Microsoft.UI.Xaml.UIElement");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_42_TitleBar_RightHeader;
			xamlMember.Setter = set_42_TitleBar_RightHeader;
			break;
		case "Microsoft.UI.Xaml.Controls.TitleBar.Subtitle":
			_ = (XamlUserType)GetXamlTypeByName("Microsoft.UI.Xaml.Controls.TitleBar");
			xamlMember = new XamlMember(this, "Subtitle", "String");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_43_TitleBar_Subtitle;
			xamlMember.Setter = set_43_TitleBar_Subtitle;
			break;
		case "Microsoft.UI.Xaml.Controls.TitleBar.TemplateSettings":
			_ = (XamlUserType)GetXamlTypeByName("Microsoft.UI.Xaml.Controls.TitleBar");
			xamlMember = new XamlMember(this, "TemplateSettings", "Microsoft.UI.Xaml.Controls.TitleBarTemplateSettings");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_44_TitleBar_TemplateSettings;
			xamlMember.SetIsReadOnly();
			break;
		case "Microsoft.UI.Xaml.Controls.NavigationView.IsSettingsVisible":
			_ = (XamlUserType)GetXamlTypeByName("Microsoft.UI.Xaml.Controls.NavigationView");
			xamlMember = new XamlMember(this, "IsSettingsVisible", "Boolean");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_45_NavigationView_IsSettingsVisible;
			xamlMember.Setter = set_45_NavigationView_IsSettingsVisible;
			break;
		case "Microsoft.UI.Xaml.Controls.NavigationView.IsBackButtonVisible":
			_ = (XamlUserType)GetXamlTypeByName("Microsoft.UI.Xaml.Controls.NavigationView");
			xamlMember = new XamlMember(this, "IsBackButtonVisible", "Microsoft.UI.Xaml.Controls.NavigationViewBackButtonVisible");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_46_NavigationView_IsBackButtonVisible;
			xamlMember.Setter = set_46_NavigationView_IsBackButtonVisible;
			break;
		case "Microsoft.UI.Xaml.Controls.NavigationView.IsPaneToggleButtonVisible":
			_ = (XamlUserType)GetXamlTypeByName("Microsoft.UI.Xaml.Controls.NavigationView");
			xamlMember = new XamlMember(this, "IsPaneToggleButtonVisible", "Boolean");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_47_NavigationView_IsPaneToggleButtonVisible;
			xamlMember.Setter = set_47_NavigationView_IsPaneToggleButtonVisible;
			break;
		case "Microsoft.UI.Xaml.Controls.NavigationView.OpenPaneLength":
			_ = (XamlUserType)GetXamlTypeByName("Microsoft.UI.Xaml.Controls.NavigationView");
			xamlMember = new XamlMember(this, "OpenPaneLength", "Double");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_48_NavigationView_OpenPaneLength;
			xamlMember.Setter = set_48_NavigationView_OpenPaneLength;
			break;
		case "Microsoft.UI.Xaml.Controls.NavigationView.ExpandedModeThresholdWidth":
			_ = (XamlUserType)GetXamlTypeByName("Microsoft.UI.Xaml.Controls.NavigationView");
			xamlMember = new XamlMember(this, "ExpandedModeThresholdWidth", "Double");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_49_NavigationView_ExpandedModeThresholdWidth;
			xamlMember.Setter = set_49_NavigationView_ExpandedModeThresholdWidth;
			break;
		case "Microsoft.UI.Xaml.Controls.NavigationView.AlwaysShowHeader":
			_ = (XamlUserType)GetXamlTypeByName("Microsoft.UI.Xaml.Controls.NavigationView");
			xamlMember = new XamlMember(this, "AlwaysShowHeader", "Boolean");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_50_NavigationView_AlwaysShowHeader;
			xamlMember.Setter = set_50_NavigationView_AlwaysShowHeader;
			break;
		case "Microsoft.UI.Xaml.Controls.NavigationView.MenuItems":
			_ = (XamlUserType)GetXamlTypeByName("Microsoft.UI.Xaml.Controls.NavigationView");
			xamlMember = new XamlMember(this, "MenuItems", "System.Collections.Generic.IList`1<Object>");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_51_NavigationView_MenuItems;
			xamlMember.SetIsReadOnly();
			break;
		case "Microsoft.UI.Xaml.Controls.NavigationView.FooterMenuItems":
			_ = (XamlUserType)GetXamlTypeByName("Microsoft.UI.Xaml.Controls.NavigationView");
			xamlMember = new XamlMember(this, "FooterMenuItems", "System.Collections.Generic.IList`1<Object>");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_52_NavigationView_FooterMenuItems;
			xamlMember.SetIsReadOnly();
			break;
		case "Microsoft.UI.Xaml.Controls.NavigationView.AutoSuggestBox":
			_ = (XamlUserType)GetXamlTypeByName("Microsoft.UI.Xaml.Controls.NavigationView");
			xamlMember = new XamlMember(this, "AutoSuggestBox", "Microsoft.UI.Xaml.Controls.AutoSuggestBox");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_53_NavigationView_AutoSuggestBox;
			xamlMember.Setter = set_53_NavigationView_AutoSuggestBox;
			break;
		case "Microsoft.UI.Xaml.Controls.NavigationView.CompactModeThresholdWidth":
			_ = (XamlUserType)GetXamlTypeByName("Microsoft.UI.Xaml.Controls.NavigationView");
			xamlMember = new XamlMember(this, "CompactModeThresholdWidth", "Double");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_54_NavigationView_CompactModeThresholdWidth;
			xamlMember.Setter = set_54_NavigationView_CompactModeThresholdWidth;
			break;
		case "Microsoft.UI.Xaml.Controls.NavigationView.CompactPaneLength":
			_ = (XamlUserType)GetXamlTypeByName("Microsoft.UI.Xaml.Controls.NavigationView");
			xamlMember = new XamlMember(this, "CompactPaneLength", "Double");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_55_NavigationView_CompactPaneLength;
			xamlMember.Setter = set_55_NavigationView_CompactPaneLength;
			break;
		case "Microsoft.UI.Xaml.Controls.NavigationView.ContentOverlay":
			_ = (XamlUserType)GetXamlTypeByName("Microsoft.UI.Xaml.Controls.NavigationView");
			xamlMember = new XamlMember(this, "ContentOverlay", "Microsoft.UI.Xaml.UIElement");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_56_NavigationView_ContentOverlay;
			xamlMember.Setter = set_56_NavigationView_ContentOverlay;
			break;
		case "Microsoft.UI.Xaml.Controls.NavigationView.DisplayMode":
			_ = (XamlUserType)GetXamlTypeByName("Microsoft.UI.Xaml.Controls.NavigationView");
			xamlMember = new XamlMember(this, "DisplayMode", "Microsoft.UI.Xaml.Controls.NavigationViewDisplayMode");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_57_NavigationView_DisplayMode;
			xamlMember.SetIsReadOnly();
			break;
		case "Microsoft.UI.Xaml.Controls.NavigationView.FooterMenuItemsSource":
			_ = (XamlUserType)GetXamlTypeByName("Microsoft.UI.Xaml.Controls.NavigationView");
			xamlMember = new XamlMember(this, "FooterMenuItemsSource", "Object");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_58_NavigationView_FooterMenuItemsSource;
			xamlMember.Setter = set_58_NavigationView_FooterMenuItemsSource;
			break;
		case "Microsoft.UI.Xaml.Controls.NavigationView.Header":
			_ = (XamlUserType)GetXamlTypeByName("Microsoft.UI.Xaml.Controls.NavigationView");
			xamlMember = new XamlMember(this, "Header", "Object");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_59_NavigationView_Header;
			xamlMember.Setter = set_59_NavigationView_Header;
			break;
		case "Microsoft.UI.Xaml.Controls.NavigationView.HeaderTemplate":
			_ = (XamlUserType)GetXamlTypeByName("Microsoft.UI.Xaml.Controls.NavigationView");
			xamlMember = new XamlMember(this, "HeaderTemplate", "Microsoft.UI.Xaml.DataTemplate");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_60_NavigationView_HeaderTemplate;
			xamlMember.Setter = set_60_NavigationView_HeaderTemplate;
			break;
		case "Microsoft.UI.Xaml.Controls.NavigationView.IsBackEnabled":
			_ = (XamlUserType)GetXamlTypeByName("Microsoft.UI.Xaml.Controls.NavigationView");
			xamlMember = new XamlMember(this, "IsBackEnabled", "Boolean");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_61_NavigationView_IsBackEnabled;
			xamlMember.Setter = set_61_NavigationView_IsBackEnabled;
			break;
		case "Microsoft.UI.Xaml.Controls.NavigationView.IsPaneOpen":
			_ = (XamlUserType)GetXamlTypeByName("Microsoft.UI.Xaml.Controls.NavigationView");
			xamlMember = new XamlMember(this, "IsPaneOpen", "Boolean");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_62_NavigationView_IsPaneOpen;
			xamlMember.Setter = set_62_NavigationView_IsPaneOpen;
			break;
		case "Microsoft.UI.Xaml.Controls.NavigationView.IsPaneVisible":
			_ = (XamlUserType)GetXamlTypeByName("Microsoft.UI.Xaml.Controls.NavigationView");
			xamlMember = new XamlMember(this, "IsPaneVisible", "Boolean");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_63_NavigationView_IsPaneVisible;
			xamlMember.Setter = set_63_NavigationView_IsPaneVisible;
			break;
		case "Microsoft.UI.Xaml.Controls.NavigationView.IsTitleBarAutoPaddingEnabled":
			_ = (XamlUserType)GetXamlTypeByName("Microsoft.UI.Xaml.Controls.NavigationView");
			xamlMember = new XamlMember(this, "IsTitleBarAutoPaddingEnabled", "Boolean");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_64_NavigationView_IsTitleBarAutoPaddingEnabled;
			xamlMember.Setter = set_64_NavigationView_IsTitleBarAutoPaddingEnabled;
			break;
		case "Microsoft.UI.Xaml.Controls.NavigationView.MenuItemContainerStyle":
			_ = (XamlUserType)GetXamlTypeByName("Microsoft.UI.Xaml.Controls.NavigationView");
			xamlMember = new XamlMember(this, "MenuItemContainerStyle", "Microsoft.UI.Xaml.Style");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_65_NavigationView_MenuItemContainerStyle;
			xamlMember.Setter = set_65_NavigationView_MenuItemContainerStyle;
			break;
		case "Microsoft.UI.Xaml.Controls.NavigationView.MenuItemContainerStyleSelector":
			_ = (XamlUserType)GetXamlTypeByName("Microsoft.UI.Xaml.Controls.NavigationView");
			xamlMember = new XamlMember(this, "MenuItemContainerStyleSelector", "Microsoft.UI.Xaml.Controls.StyleSelector");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_66_NavigationView_MenuItemContainerStyleSelector;
			xamlMember.Setter = set_66_NavigationView_MenuItemContainerStyleSelector;
			break;
		case "Microsoft.UI.Xaml.Controls.NavigationView.MenuItemTemplate":
			_ = (XamlUserType)GetXamlTypeByName("Microsoft.UI.Xaml.Controls.NavigationView");
			xamlMember = new XamlMember(this, "MenuItemTemplate", "Microsoft.UI.Xaml.DataTemplate");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_67_NavigationView_MenuItemTemplate;
			xamlMember.Setter = set_67_NavigationView_MenuItemTemplate;
			break;
		case "Microsoft.UI.Xaml.Controls.NavigationView.MenuItemTemplateSelector":
			_ = (XamlUserType)GetXamlTypeByName("Microsoft.UI.Xaml.Controls.NavigationView");
			xamlMember = new XamlMember(this, "MenuItemTemplateSelector", "Microsoft.UI.Xaml.Controls.DataTemplateSelector");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_68_NavigationView_MenuItemTemplateSelector;
			xamlMember.Setter = set_68_NavigationView_MenuItemTemplateSelector;
			break;
		case "Microsoft.UI.Xaml.Controls.NavigationView.MenuItemsSource":
			_ = (XamlUserType)GetXamlTypeByName("Microsoft.UI.Xaml.Controls.NavigationView");
			xamlMember = new XamlMember(this, "MenuItemsSource", "Object");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_69_NavigationView_MenuItemsSource;
			xamlMember.Setter = set_69_NavigationView_MenuItemsSource;
			break;
		case "Microsoft.UI.Xaml.Controls.NavigationView.OverflowLabelMode":
			_ = (XamlUserType)GetXamlTypeByName("Microsoft.UI.Xaml.Controls.NavigationView");
			xamlMember = new XamlMember(this, "OverflowLabelMode", "Microsoft.UI.Xaml.Controls.NavigationViewOverflowLabelMode");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_70_NavigationView_OverflowLabelMode;
			xamlMember.Setter = set_70_NavigationView_OverflowLabelMode;
			break;
		case "Microsoft.UI.Xaml.Controls.NavigationView.PaneCustomContent":
			_ = (XamlUserType)GetXamlTypeByName("Microsoft.UI.Xaml.Controls.NavigationView");
			xamlMember = new XamlMember(this, "PaneCustomContent", "Microsoft.UI.Xaml.UIElement");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_71_NavigationView_PaneCustomContent;
			xamlMember.Setter = set_71_NavigationView_PaneCustomContent;
			break;
		case "Microsoft.UI.Xaml.Controls.NavigationView.PaneDisplayMode":
			_ = (XamlUserType)GetXamlTypeByName("Microsoft.UI.Xaml.Controls.NavigationView");
			xamlMember = new XamlMember(this, "PaneDisplayMode", "Microsoft.UI.Xaml.Controls.NavigationViewPaneDisplayMode");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_72_NavigationView_PaneDisplayMode;
			xamlMember.Setter = set_72_NavigationView_PaneDisplayMode;
			break;
		case "Microsoft.UI.Xaml.Controls.NavigationView.PaneFooter":
			_ = (XamlUserType)GetXamlTypeByName("Microsoft.UI.Xaml.Controls.NavigationView");
			xamlMember = new XamlMember(this, "PaneFooter", "Microsoft.UI.Xaml.UIElement");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_73_NavigationView_PaneFooter;
			xamlMember.Setter = set_73_NavigationView_PaneFooter;
			break;
		case "Microsoft.UI.Xaml.Controls.NavigationView.PaneHeader":
			_ = (XamlUserType)GetXamlTypeByName("Microsoft.UI.Xaml.Controls.NavigationView");
			xamlMember = new XamlMember(this, "PaneHeader", "Microsoft.UI.Xaml.UIElement");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_74_NavigationView_PaneHeader;
			xamlMember.Setter = set_74_NavigationView_PaneHeader;
			break;
		case "Microsoft.UI.Xaml.Controls.NavigationView.PaneTitle":
			_ = (XamlUserType)GetXamlTypeByName("Microsoft.UI.Xaml.Controls.NavigationView");
			xamlMember = new XamlMember(this, "PaneTitle", "String");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_75_NavigationView_PaneTitle;
			xamlMember.Setter = set_75_NavigationView_PaneTitle;
			break;
		case "Microsoft.UI.Xaml.Controls.NavigationView.PaneToggleButtonStyle":
			_ = (XamlUserType)GetXamlTypeByName("Microsoft.UI.Xaml.Controls.NavigationView");
			xamlMember = new XamlMember(this, "PaneToggleButtonStyle", "Microsoft.UI.Xaml.Style");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_76_NavigationView_PaneToggleButtonStyle;
			xamlMember.Setter = set_76_NavigationView_PaneToggleButtonStyle;
			break;
		case "Microsoft.UI.Xaml.Controls.NavigationView.SelectedItem":
			_ = (XamlUserType)GetXamlTypeByName("Microsoft.UI.Xaml.Controls.NavigationView");
			xamlMember = new XamlMember(this, "SelectedItem", "Object");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_77_NavigationView_SelectedItem;
			xamlMember.Setter = set_77_NavigationView_SelectedItem;
			break;
		case "Microsoft.UI.Xaml.Controls.NavigationView.SelectionFollowsFocus":
			_ = (XamlUserType)GetXamlTypeByName("Microsoft.UI.Xaml.Controls.NavigationView");
			xamlMember = new XamlMember(this, "SelectionFollowsFocus", "Microsoft.UI.Xaml.Controls.NavigationViewSelectionFollowsFocus");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_78_NavigationView_SelectionFollowsFocus;
			xamlMember.Setter = set_78_NavigationView_SelectionFollowsFocus;
			break;
		case "Microsoft.UI.Xaml.Controls.NavigationView.SettingsItem":
			_ = (XamlUserType)GetXamlTypeByName("Microsoft.UI.Xaml.Controls.NavigationView");
			xamlMember = new XamlMember(this, "SettingsItem", "Object");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_79_NavigationView_SettingsItem;
			xamlMember.SetIsReadOnly();
			break;
		case "Microsoft.UI.Xaml.Controls.NavigationView.ShoulderNavigationEnabled":
			_ = (XamlUserType)GetXamlTypeByName("Microsoft.UI.Xaml.Controls.NavigationView");
			xamlMember = new XamlMember(this, "ShoulderNavigationEnabled", "Microsoft.UI.Xaml.Controls.NavigationViewShoulderNavigationEnabled");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_80_NavigationView_ShoulderNavigationEnabled;
			xamlMember.Setter = set_80_NavigationView_ShoulderNavigationEnabled;
			break;
		case "Microsoft.UI.Xaml.Controls.NavigationView.TemplateSettings":
			_ = (XamlUserType)GetXamlTypeByName("Microsoft.UI.Xaml.Controls.NavigationView");
			xamlMember = new XamlMember(this, "TemplateSettings", "Microsoft.UI.Xaml.Controls.NavigationViewTemplateSettings");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_81_NavigationView_TemplateSettings;
			xamlMember.SetIsReadOnly();
			break;
		case "Microsoft.UI.Xaml.Controls.NavigationViewItem.Icon":
			_ = (XamlUserType)GetXamlTypeByName("Microsoft.UI.Xaml.Controls.NavigationViewItem");
			xamlMember = new XamlMember(this, "Icon", "Microsoft.UI.Xaml.Controls.IconElement");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_82_NavigationViewItem_Icon;
			xamlMember.Setter = set_82_NavigationViewItem_Icon;
			break;
		case "Microsoft.UI.Xaml.Controls.NavigationViewItem.CompactPaneLength":
			_ = (XamlUserType)GetXamlTypeByName("Microsoft.UI.Xaml.Controls.NavigationViewItem");
			xamlMember = new XamlMember(this, "CompactPaneLength", "Double");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_83_NavigationViewItem_CompactPaneLength;
			xamlMember.SetIsReadOnly();
			break;
		case "Microsoft.UI.Xaml.Controls.NavigationViewItem.HasUnrealizedChildren":
			_ = (XamlUserType)GetXamlTypeByName("Microsoft.UI.Xaml.Controls.NavigationViewItem");
			xamlMember = new XamlMember(this, "HasUnrealizedChildren", "Boolean");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_84_NavigationViewItem_HasUnrealizedChildren;
			xamlMember.Setter = set_84_NavigationViewItem_HasUnrealizedChildren;
			break;
		case "Microsoft.UI.Xaml.Controls.NavigationViewItem.InfoBadge":
			_ = (XamlUserType)GetXamlTypeByName("Microsoft.UI.Xaml.Controls.NavigationViewItem");
			xamlMember = new XamlMember(this, "InfoBadge", "Microsoft.UI.Xaml.Controls.InfoBadge");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_85_NavigationViewItem_InfoBadge;
			xamlMember.Setter = set_85_NavigationViewItem_InfoBadge;
			break;
		case "Microsoft.UI.Xaml.Controls.NavigationViewItem.IsChildSelected":
			_ = (XamlUserType)GetXamlTypeByName("Microsoft.UI.Xaml.Controls.NavigationViewItem");
			xamlMember = new XamlMember(this, "IsChildSelected", "Boolean");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_86_NavigationViewItem_IsChildSelected;
			xamlMember.Setter = set_86_NavigationViewItem_IsChildSelected;
			break;
		case "Microsoft.UI.Xaml.Controls.NavigationViewItem.IsExpanded":
			_ = (XamlUserType)GetXamlTypeByName("Microsoft.UI.Xaml.Controls.NavigationViewItem");
			xamlMember = new XamlMember(this, "IsExpanded", "Boolean");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_87_NavigationViewItem_IsExpanded;
			xamlMember.Setter = set_87_NavigationViewItem_IsExpanded;
			break;
		case "Microsoft.UI.Xaml.Controls.NavigationViewItem.MenuItems":
			_ = (XamlUserType)GetXamlTypeByName("Microsoft.UI.Xaml.Controls.NavigationViewItem");
			xamlMember = new XamlMember(this, "MenuItems", "System.Collections.Generic.IList`1<Object>");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_88_NavigationViewItem_MenuItems;
			xamlMember.SetIsReadOnly();
			break;
		case "Microsoft.UI.Xaml.Controls.NavigationViewItem.MenuItemsSource":
			_ = (XamlUserType)GetXamlTypeByName("Microsoft.UI.Xaml.Controls.NavigationViewItem");
			xamlMember = new XamlMember(this, "MenuItemsSource", "Object");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_89_NavigationViewItem_MenuItemsSource;
			xamlMember.Setter = set_89_NavigationViewItem_MenuItemsSource;
			break;
		case "Microsoft.UI.Xaml.Controls.NavigationViewItem.SelectsOnInvoked":
			_ = (XamlUserType)GetXamlTypeByName("Microsoft.UI.Xaml.Controls.NavigationViewItem");
			xamlMember = new XamlMember(this, "SelectsOnInvoked", "Boolean");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_90_NavigationViewItem_SelectsOnInvoked;
			xamlMember.Setter = set_90_NavigationViewItem_SelectsOnInvoked;
			break;
		case "Microsoft.UI.Xaml.Controls.NavigationViewItemBase.IsSelected":
			_ = (XamlUserType)GetXamlTypeByName("Microsoft.UI.Xaml.Controls.NavigationViewItemBase");
			xamlMember = new XamlMember(this, "IsSelected", "Boolean");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_91_NavigationViewItemBase_IsSelected;
			xamlMember.Setter = set_91_NavigationViewItemBase_IsSelected;
			break;
		case "Microsoft.UI.Xaml.Controls.BreadcrumbBar.ItemTemplate":
			_ = (XamlUserType)GetXamlTypeByName("Microsoft.UI.Xaml.Controls.BreadcrumbBar");
			xamlMember = new XamlMember(this, "ItemTemplate", "Object");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_92_BreadcrumbBar_ItemTemplate;
			xamlMember.Setter = set_92_BreadcrumbBar_ItemTemplate;
			break;
		case "Microsoft.UI.Xaml.Controls.BreadcrumbBar.ItemsSource":
			_ = (XamlUserType)GetXamlTypeByName("Microsoft.UI.Xaml.Controls.BreadcrumbBar");
			xamlMember = new XamlMember(this, "ItemsSource", "Object");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_93_BreadcrumbBar_ItemsSource;
			xamlMember.Setter = set_93_BreadcrumbBar_ItemsSource;
			break;
		case "Microsoft.UI.Xaml.Thickness.Left":
			_ = (XamlUserType)GetXamlTypeByName("Microsoft.UI.Xaml.Thickness");
			xamlMember = new XamlMember(this, "Left", "Double");
			xamlMember.Getter = get_94_Thickness_Left;
			xamlMember.Setter = set_94_Thickness_Left;
			break;
		case "Microsoft.UI.Xaml.Thickness.Top":
			_ = (XamlUserType)GetXamlTypeByName("Microsoft.UI.Xaml.Thickness");
			xamlMember = new XamlMember(this, "Top", "Double");
			xamlMember.Getter = get_95_Thickness_Top;
			xamlMember.Setter = set_95_Thickness_Top;
			break;
		case "Microsoft.UI.Xaml.Thickness.Right":
			_ = (XamlUserType)GetXamlTypeByName("Microsoft.UI.Xaml.Thickness");
			xamlMember = new XamlMember(this, "Right", "Double");
			xamlMember.Getter = get_96_Thickness_Right;
			xamlMember.Setter = set_96_Thickness_Right;
			break;
		case "Microsoft.UI.Xaml.Thickness.Bottom":
			_ = (XamlUserType)GetXamlTypeByName("Microsoft.UI.Xaml.Thickness");
			xamlMember = new XamlMember(this, "Bottom", "Double");
			xamlMember.Getter = get_97_Thickness_Bottom;
			xamlMember.Setter = set_97_Thickness_Bottom;
			break;
		case "NekoVRC.WinUI.MainWindow.ViewModel":
			_ = (XamlUserType)GetXamlTypeByName("NekoVRC.WinUI.MainWindow");
			xamlMember = new XamlMember(this, "ViewModel", "NekoVRC.WinUI.MainViewModel");
			xamlMember.Getter = get_98_MainWindow_ViewModel;
			xamlMember.SetIsReadOnly();
			break;
		case "NekoVRC.WinUI.Views.AboutPage.ReleaseVersion":
			_ = (XamlUserType)GetXamlTypeByName("NekoVRC.WinUI.Views.AboutPage");
			xamlMember = new XamlMember(this, "ReleaseVersion", "String");
			xamlMember.Getter = get_99_AboutPage_ReleaseVersion;
			xamlMember.SetIsReadOnly();
			break;
		case "CommunityToolkit.WinUI.Controls.SettingsExpander.Content":
			_ = (XamlUserType)GetXamlTypeByName("CommunityToolkit.WinUI.Controls.SettingsExpander");
			xamlMember = new XamlMember(this, "Content", "Object");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_100_SettingsExpander_Content;
			xamlMember.Setter = set_100_SettingsExpander_Content;
			break;
		case "CommunityToolkit.WinUI.Controls.SettingsExpander.Header":
			_ = (XamlUserType)GetXamlTypeByName("CommunityToolkit.WinUI.Controls.SettingsExpander");
			xamlMember = new XamlMember(this, "Header", "Object");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_101_SettingsExpander_Header;
			xamlMember.Setter = set_101_SettingsExpander_Header;
			break;
		case "CommunityToolkit.WinUI.Controls.SettingsExpander.Description":
			_ = (XamlUserType)GetXamlTypeByName("CommunityToolkit.WinUI.Controls.SettingsExpander");
			xamlMember = new XamlMember(this, "Description", "Object");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_102_SettingsExpander_Description;
			xamlMember.Setter = set_102_SettingsExpander_Description;
			break;
		case "CommunityToolkit.WinUI.Controls.SettingsExpander.IsExpanded":
			_ = (XamlUserType)GetXamlTypeByName("CommunityToolkit.WinUI.Controls.SettingsExpander");
			xamlMember = new XamlMember(this, "IsExpanded", "Boolean");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_103_SettingsExpander_IsExpanded;
			xamlMember.Setter = set_103_SettingsExpander_IsExpanded;
			break;
		case "CommunityToolkit.WinUI.Controls.SettingsExpander.Items":
			_ = (XamlUserType)GetXamlTypeByName("CommunityToolkit.WinUI.Controls.SettingsExpander");
			xamlMember = new XamlMember(this, "Items", "System.Collections.Generic.IList`1<Object>");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_104_SettingsExpander_Items;
			xamlMember.Setter = set_104_SettingsExpander_Items;
			break;
		case "CommunityToolkit.WinUI.Controls.SettingsExpander.ItemsSource":
			_ = (XamlUserType)GetXamlTypeByName("CommunityToolkit.WinUI.Controls.SettingsExpander");
			xamlMember = new XamlMember(this, "ItemsSource", "Object");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_105_SettingsExpander_ItemsSource;
			xamlMember.Setter = set_105_SettingsExpander_ItemsSource;
			break;
		case "CommunityToolkit.WinUI.Controls.SettingsExpander.ItemTemplate":
			_ = (XamlUserType)GetXamlTypeByName("CommunityToolkit.WinUI.Controls.SettingsExpander");
			xamlMember = new XamlMember(this, "ItemTemplate", "Object");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_106_SettingsExpander_ItemTemplate;
			xamlMember.Setter = set_106_SettingsExpander_ItemTemplate;
			break;
		case "CommunityToolkit.WinUI.Controls.SettingsExpander.ItemContainerStyleSelector":
			_ = (XamlUserType)GetXamlTypeByName("CommunityToolkit.WinUI.Controls.SettingsExpander");
			xamlMember = new XamlMember(this, "ItemContainerStyleSelector", "Microsoft.UI.Xaml.Controls.StyleSelector");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_107_SettingsExpander_ItemContainerStyleSelector;
			xamlMember.Setter = set_107_SettingsExpander_ItemContainerStyleSelector;
			break;
		case "CommunityToolkit.WinUI.Controls.SettingsExpander.HeaderIcon":
			_ = (XamlUserType)GetXamlTypeByName("CommunityToolkit.WinUI.Controls.SettingsExpander");
			xamlMember = new XamlMember(this, "HeaderIcon", "Microsoft.UI.Xaml.Controls.IconElement");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_108_SettingsExpander_HeaderIcon;
			xamlMember.Setter = set_108_SettingsExpander_HeaderIcon;
			break;
		case "CommunityToolkit.WinUI.Controls.SettingsExpander.ItemsHeader":
			_ = (XamlUserType)GetXamlTypeByName("CommunityToolkit.WinUI.Controls.SettingsExpander");
			xamlMember = new XamlMember(this, "ItemsHeader", "Microsoft.UI.Xaml.UIElement");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_109_SettingsExpander_ItemsHeader;
			xamlMember.Setter = set_109_SettingsExpander_ItemsHeader;
			break;
		case "CommunityToolkit.WinUI.Controls.SettingsExpander.ItemsFooter":
			_ = (XamlUserType)GetXamlTypeByName("CommunityToolkit.WinUI.Controls.SettingsExpander");
			xamlMember = new XamlMember(this, "ItemsFooter", "Microsoft.UI.Xaml.UIElement");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_110_SettingsExpander_ItemsFooter;
			xamlMember.Setter = set_110_SettingsExpander_ItemsFooter;
			break;
		case "NekoVRC.WinUI.Controls.StrengthSlider.CalculatedStrength":
			_ = (XamlUserType)GetXamlTypeByName("NekoVRC.WinUI.Controls.StrengthSlider");
			xamlMember = new XamlMember(this, "CalculatedStrength", "Double");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_111_StrengthSlider_CalculatedStrength;
			xamlMember.Setter = set_111_StrengthSlider_CalculatedStrength;
			break;
		case "Microsoft.UI.Xaml.Controls.ProgressBar.IsIndeterminate":
			_ = (XamlUserType)GetXamlTypeByName("Microsoft.UI.Xaml.Controls.ProgressBar");
			xamlMember = new XamlMember(this, "IsIndeterminate", "Boolean");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_112_ProgressBar_IsIndeterminate;
			xamlMember.Setter = set_112_ProgressBar_IsIndeterminate;
			break;
		case "Microsoft.UI.Xaml.Controls.ProgressBar.ShowError":
			_ = (XamlUserType)GetXamlTypeByName("Microsoft.UI.Xaml.Controls.ProgressBar");
			xamlMember = new XamlMember(this, "ShowError", "Boolean");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_113_ProgressBar_ShowError;
			xamlMember.Setter = set_113_ProgressBar_ShowError;
			break;
		case "Microsoft.UI.Xaml.Controls.ProgressBar.ShowPaused":
			_ = (XamlUserType)GetXamlTypeByName("Microsoft.UI.Xaml.Controls.ProgressBar");
			xamlMember = new XamlMember(this, "ShowPaused", "Boolean");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_114_ProgressBar_ShowPaused;
			xamlMember.Setter = set_114_ProgressBar_ShowPaused;
			break;
		case "Microsoft.UI.Xaml.Controls.ProgressBar.TemplateSettings":
			_ = (XamlUserType)GetXamlTypeByName("Microsoft.UI.Xaml.Controls.ProgressBar");
			xamlMember = new XamlMember(this, "TemplateSettings", "Microsoft.UI.Xaml.Controls.ProgressBarTemplateSettings");
			xamlMember.Getter = get_115_ProgressBar_TemplateSettings;
			xamlMember.SetIsReadOnly();
			break;
		case "NekoVRC.WinUI.Views.WaveformsPage.LoadTask":
			_ = (XamlUserType)GetXamlTypeByName("NekoVRC.WinUI.Views.WaveformsPage");
			xamlMember = new XamlMember(this, "LoadTask", "System.Threading.Tasks.Task");
			xamlMember.Getter = get_116_WaveformsPage_LoadTask;
			xamlMember.SetIsReadOnly();
			break;
		case "Microsoft.UI.Xaml.Controls.TreeViewNode.Children":
			_ = (XamlUserType)GetXamlTypeByName("Microsoft.UI.Xaml.Controls.TreeViewNode");
			xamlMember = new XamlMember(this, "Children", "System.Collections.Generic.IList`1<Microsoft.UI.Xaml.Controls.TreeViewNode>");
			xamlMember.Getter = get_117_TreeViewNode_Children;
			xamlMember.SetIsReadOnly();
			break;
		case "Microsoft.UI.Xaml.Controls.TreeViewNode.Content":
			_ = (XamlUserType)GetXamlTypeByName("Microsoft.UI.Xaml.Controls.TreeViewNode");
			xamlMember = new XamlMember(this, "Content", "Object");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_118_TreeViewNode_Content;
			xamlMember.Setter = set_118_TreeViewNode_Content;
			break;
		case "Microsoft.UI.Xaml.Controls.TreeViewNode.Depth":
			_ = (XamlUserType)GetXamlTypeByName("Microsoft.UI.Xaml.Controls.TreeViewNode");
			xamlMember = new XamlMember(this, "Depth", "Int32");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_119_TreeViewNode_Depth;
			xamlMember.SetIsReadOnly();
			break;
		case "Microsoft.UI.Xaml.Controls.TreeViewNode.HasChildren":
			_ = (XamlUserType)GetXamlTypeByName("Microsoft.UI.Xaml.Controls.TreeViewNode");
			xamlMember = new XamlMember(this, "HasChildren", "Boolean");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_120_TreeViewNode_HasChildren;
			xamlMember.SetIsReadOnly();
			break;
		case "Microsoft.UI.Xaml.Controls.TreeViewNode.HasUnrealizedChildren":
			_ = (XamlUserType)GetXamlTypeByName("Microsoft.UI.Xaml.Controls.TreeViewNode");
			xamlMember = new XamlMember(this, "HasUnrealizedChildren", "Boolean");
			xamlMember.Getter = get_121_TreeViewNode_HasUnrealizedChildren;
			xamlMember.Setter = set_121_TreeViewNode_HasUnrealizedChildren;
			break;
		case "Microsoft.UI.Xaml.Controls.TreeViewNode.IsExpanded":
			_ = (XamlUserType)GetXamlTypeByName("Microsoft.UI.Xaml.Controls.TreeViewNode");
			xamlMember = new XamlMember(this, "IsExpanded", "Boolean");
			xamlMember.SetIsDependencyProperty();
			xamlMember.Getter = get_122_TreeViewNode_IsExpanded;
			xamlMember.Setter = set_122_TreeViewNode_IsExpanded;
			break;
		case "Microsoft.UI.Xaml.Controls.TreeViewNode.Parent":
			_ = (XamlUserType)GetXamlTypeByName("Microsoft.UI.Xaml.Controls.TreeViewNode");
			xamlMember = new XamlMember(this, "Parent", "Microsoft.UI.Xaml.Controls.TreeViewNode");
			xamlMember.Getter = get_123_TreeViewNode_Parent;
			xamlMember.SetIsReadOnly();
			break;
		}
		return xamlMember;
	}
}
