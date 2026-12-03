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
}
