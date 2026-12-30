using System;
using System.Threading;
using System.Windows;

// Windows' egne filer hentes kun fra Windows-mappen, så en falsk dll ved siden af BSS Boost Overlay aldrig bliver brugt.
[assembly: System.Runtime.InteropServices.DefaultDllImportSearchPaths(System.Runtime.InteropServices.DllImportSearchPath.System32)]

namespace BssOverlay;

public static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        using var mutex = new Mutex(true, "BssBoostOverlay.SingleInstance", out bool first);
        if (!first)
        {
            MessageBox.Show("BSS Boost Overlay is already open. Check your taskbar.", "BSS Boost Overlay");
            return;
        }

        var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
        var settings = Settings.Load();
        var profiles = ProfileStore.Load(settings);
        using var reader = new BuffReader();
        var overlay = new Overlay(settings, reader);
        var menu = new MenuWindow(settings, overlay, reader, profiles);
        if (settings.AskHive) menu.AskHive();
        app.MainWindow = menu;
        menu.Show();
        overlay.Refresh();
        app.Run();
        settings.Save(); profiles.Save(settings);
    }
}
