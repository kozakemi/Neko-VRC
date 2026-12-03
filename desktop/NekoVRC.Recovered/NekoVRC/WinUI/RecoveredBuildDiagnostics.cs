using System;
using System.IO;
using Microsoft.UI.Xaml;

namespace NekoVRC.WinUI;

// Enabled only for an explicit isolated smoke-test profile.
internal static class RecoveredBuildDiagnostics
{
    internal static void Record(string message)
    {
        if (App.TestDirectory is not string directory) return;
        Directory.CreateDirectory(directory);
        File.AppendAllText(Path.Combine(directory, "xaml-build.log"), message + Environment.NewLine);
    }

    internal static void Load(object instance, Uri uri, Microsoft.UI.Xaml.Controls.Primitives.ComponentResourceLocation? location = null)
    {
        Record("Loading " + uri);
        try
        {
            if (location.HasValue) Application.LoadComponent(instance, uri, location.Value);
            else Application.LoadComponent(instance, uri);
            Record("Loaded " + uri);
        }
        catch (Exception error)
        {
            Record($"Failed {uri}: 0x{error.HResult:X8} {error} {error.StackTrace}");
            throw new InvalidOperationException($"Loading {uri} failed (0x{error.HResult:X8})", error);
        }
    }
    private static Window? probe;

    internal static bool TryProbe()
    {
        string mode = App.Arguments.Length == 2 ? App.Arguments[0] : "";
        if (!mode.StartsWith("--probe-", StringComparison.Ordinal)) return false;
        Record("Starting probe " + mode);
        if (mode.StartsWith("--probe-main-", StringComparison.Ordinal))
        {
            var main = new MainWindow();
            main.PrepareLayoutProbe(mode);
            probe = main;
            probe.Activate();
            _ = FinishProbe();
            return true;
        }
        probe = new Window();
        var grid = new Microsoft.UI.Xaml.Controls.Grid();
        switch (mode)
        {
            case "--probe-empty": break;
            case "--probe-title":
                var title = new Microsoft.UI.Xaml.Controls.TitleBar { Title = "Neko-VRC" };
                grid.Children.Add(title);
                probe.ExtendsContentIntoTitleBar = true;
                probe.SetTitleBar(title);
                break;
            case "--probe-navigation":
                var navigation = new Microsoft.UI.Xaml.Controls.NavigationView();
                navigation.MenuItems.Add(new Microsoft.UI.Xaml.Controls.NavigationViewItem { Content = "General" });
                grid.Children.Add(navigation);
                break;
            case "--probe-breadcrumb":
                grid.Children.Add(new Microsoft.UI.Xaml.Controls.BreadcrumbBar { ItemsSource = new string[] { "General" } });
                break;
            case "--probe-guide":
                var model = new MainViewModel(new NekoVRC.Desktop.BackendClient());
                typeof(MainViewModel).GetProperty(nameof(MainViewModel.GuideVisible))!.SetValue(model, true);
                grid.Children.Add(new Controls.OnboardingGuide { DataContext = model });
                break;
            default: throw new ArgumentException("Unknown layout probe");
        }
        probe.Content = grid;
        probe.Activate();
        _ = FinishProbe();
        return true;
    }

    private static async System.Threading.Tasks.Task FinishProbe()
    {
        await System.Threading.Tasks.Task.Delay(1200);
        Record("Probe activated successfully");
        File.WriteAllText(Path.Combine(App.TestDirectory!, "result.txt"), "Layout probe passed");
        Environment.Exit(0);
    }

}
