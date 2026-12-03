using System;
using System.CodeDom.Compiler;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Markup;
using NekoVRC.WinUI.NekoVRC_WinUI_XamlTypeInfo;
using WinRT;
using WinRT.Neko_VRCVtableClasses;

namespace NekoVRC.WinUI;

[WinRTRuntimeClassName("Microsoft.UI.Xaml.IApplicationOverrides")]
[WinRTExposedType(typeof(NekoVRC_WinUI_AppWinRTTypeDetails))]
public class App : Application, IXamlMetadataProvider
{
	private Mutex? _mutex;

	[GeneratedCode("Microsoft.UI.Xaml.Markup.Compiler", " 3.0.0.2608")]
	private bool _contentLoaded;

	[GeneratedCode("Microsoft.UI.Xaml.Markup.Compiler", " 3.0.0.2608")]
	private XamlMetaDataProvider __appProvider;

	public static MainWindow? CurrentWindow { get; private set; }

	public static string[] Arguments { get; } = Environment.GetCommandLineArgs().Skip(1).ToArray();

	public static string? TestDirectory
	{
		get
		{
			bool flag = Arguments.Length == 2;
			if (flag)
			{
				bool flag2;
				switch (Arguments[0])
				{
				case "--probe-main-full":
                case "--probe-main-plain-breadcrumb":
                case "--probe-main-no-backdrop":
                case "--probe-empty":
                case "--probe-title":
                case "--probe-navigation":
                case "--probe-breadcrumb":
                case "--probe-guide":
                case "--preview-ui":
				case "--smoke-test":
				case "--smoke-test-close":
				case "--smoke-waveforms":
				case "--smoke-channel-modes":
				case "--smoke-response-style":
				case "--smoke-panel-layout":
					flag2 = true;
					break;
				default:
					flag2 = false;
					break;
				}
				flag = flag2;
			}
			if (!flag)
			{
				return null;
			}
			return Path.GetFullPath(Arguments[1]);
		}
	}

	internal static string InstanceKey => "NekoVRC.SingleInstance" + ((TestDirectory == null) ? "" : (".WinUITest." + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(TestDirectory.ToUpperInvariant()))).Substring(0, 16)));

	[GeneratedCode("Microsoft.UI.Xaml.Markup.Compiler", " 3.0.0.2608")]
	[DebuggerNonUserCode]
	private XamlMetaDataProvider _AppProvider
	{
		get
		{
			if (__appProvider == null)
			{
				__appProvider = new XamlMetaDataProvider();
			}
			return __appProvider;
		}
	}

	public App()
	{
		DebugSettings.BindingFailed += (_, e) => RecoveredBuildDiagnostics.Record("Binding: " + e.Message);
		DebugSettings.XamlResourceReferenceFailed += (_, e) => RecoveredBuildDiagnostics.Record("Resource: " + e.Message);
		InitializeComponent();
		UnhandledException += (object _, Microsoft.UI.Xaml.UnhandledExceptionEventArgs e) =>
		{
			e.Handled = true;
			if (CurrentWindow != null)
			{
				CurrentWindow.ReportFailure(e.Exception);
			}
			else
			{
				string? obj = TestDirectory ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Neko-VRC");
				Directory.CreateDirectory(obj);
				File.WriteAllText(Path.Combine(obj, "winui-startup-error.txt"), e.Message + Environment.NewLine + $"0x{e.Exception.HResult:X8}" + Environment.NewLine + e.Exception.ToString());
				Environment.ExitCode = 1;
				Exit();
			}
		};
	}

	protected override void OnLaunched(LaunchActivatedEventArgs args)
	{
		RecoveredBuildDiagnostics.Record("OnLaunched entered");
        if (RecoveredBuildDiagnostics.TryProbe()) return;
		string name = "Local\\" + InstanceKey;
		_mutex = new Mutex(initiallyOwned: true, name, out var createdNew);
		if (!createdNew)
		{
			Exit();
			return;
		}
		RecoveredBuildDiagnostics.Record("Creating MainWindow");
		CurrentWindow = new MainWindow();
		CurrentWindow.Closed += (object _, WindowEventArgs _) =>
		{
			_mutex?.Dispose();
			CurrentWindow = null;
		};
		CurrentWindow.Activate();
		Program.RestorePendingWindow();
	}

	[GeneratedCode("Microsoft.UI.Xaml.Markup.Compiler", " 3.0.0.2608")]
	[DebuggerNonUserCode]
	public void InitializeComponent()
	{
		if (!_contentLoaded)
		{
			_contentLoaded = true;
			Uri resourceLocator = new Uri("ms-appx:///App.xaml");
			RecoveredBuildDiagnostics.Load(this, resourceLocator);
		}
	}

	[GeneratedCode("Microsoft.UI.Xaml.Markup.Compiler", " 3.0.0.2608")]
	[DebuggerNonUserCode]
	public IXamlType GetXamlType(Type type)
	{
		return _AppProvider.GetXamlType(type);
	}

	[GeneratedCode("Microsoft.UI.Xaml.Markup.Compiler", " 3.0.0.2608")]
	[DebuggerNonUserCode]
	public IXamlType GetXamlType(string fullName)
	{
		return _AppProvider.GetXamlType(fullName);
	}

	[GeneratedCode("Microsoft.UI.Xaml.Markup.Compiler", " 3.0.0.2608")]
	[DebuggerNonUserCode]
	public XmlnsDefinition[] GetXmlnsDefinitions()
	{
		return _AppProvider.GetXmlnsDefinitions();
	}
}
