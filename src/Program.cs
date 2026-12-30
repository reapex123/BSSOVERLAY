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
#if DEV
        if (args.Length >= 3 && args[0] == "--test") { DevTests.Images(args[1], args[2..]); return; }
        if (args.Length == 7 && args[0] == "--glyphs") { DevTests.Glyphs(args[1], args[2], int.Parse(args[3]), int.Parse(args[4]), int.Parse(args[5]), int.Parse(args[6])); return; }
        if (args.Length == 3 && args[0] == "--icons") { DevTests.Icons(args[1], args[2]); return; }
        if (args.Length == 3 && args[0] == "--timer") { DevTests.Timer(args[1], args[2]); return; }
        if (args.Length == 2 && args[0] == "--grab") { DevTests.Grab(args[1]); return; }
        if (args.Length == 2 && args[0] == "--tracker") { DevTests.Tracker(args[1]); return; }
        if (args.Length == 3 && args[0] == "--record") { DevTests.Record(args[1], double.Parse(args[2])); return; }
        if (args.Length == 3 && args[0] == "--replay") { DevTests.Replay(args[1], args[2]); return; }
        if (args.Length == 3 && args[0] == "--counters") { DevTests.Counters(args[1], args[2]); return; }
        if (args.Length == 5 && args[0] == "--whole") { DevTests.Whole(args[1], args[2], args[3], args[4]); return; }
        if (args.Length == 2 && args[0] == "--boosttime") { DevTests.BoostTime(args[1]); return; }
        if (args.Length == 3 && args[0] == "--recent") { DevTests.Recent(args[1], args[2]); return; }
        if (args.Length == 4 && args[0] == "--cut") { DevTests.Cut(args[1], args[2], args[3]); return; }
        if (args.Length == 3 && args[0] == "--honey") { DevTests.Honey(args[1], args[2]); return; }
        if (args.Length == 3 && args[0] == "--say") { DevTests.Say(args[1], args[2]); return; }
        if (args.Length == 3 && args[0] == "--scorch") { DevTests.Scorch(args[1], args[2]); return; }
        if (args.Length >= 3 && args[0] == "--smiley") { DevTests.Smiley(args[1], args[2..]); return; }
        if (args.Length == 2 && args[0] == "--voice") { DevTests.Voice(args[1]); return; }
        if (args.Length == 2 && args[0] == "--settings") { System.IO.File.WriteAllText(args[1], System.Text.Json.JsonSerializer.Serialize(Settings.Load())); return; } // læser kun
        if (args.Length >= 4 && args[0] == "--known") { DevTests.Known(args[1], args[2], args[3..]); return; }
        if (args.Length >= 3 && args[0] == "--delay") { DevTests.Row(args[1], args[2..], true); return; }
        if (args.Length >= 3 && args[0] == "--row") { DevTests.Row(args[1], args[2..]); return; }
        if (args.Length == 3 && args[0] == "--bench") { DevTests.Bench(args[1], args[2]); return; }
        if (args.Length == 4 && args[0] == "--load") { DevTests.Play(args[3]); DevTests.Load(args[1], double.Parse(args[2])); return; }
        if (args.Length == 3 && args[0] == "--load") { DevTests.Load(args[1], double.Parse(args[2])); return; }
        if (args.Length == 3 && args[0] == "--watch") { DevTests.Watch(args[1], double.Parse(args[2])); return; }
        if (args.Length == 3 && args[0] == "--live") { DevTests.Live(args[1], double.Parse(args[2])); return; }
        if (args.Length >= 3 && args[0] == "--big") { DevTests.Big(args[1], args[2..]); return; }
        if (args.Length >= 3 && args[0] == "--prompt") { DevTests.Prompts(args[1], args[2..]); return; }
        if (args.Length >= 3 && args[0] == "--xflame") { DevTests.XFlames(args[1], args[2..]); return; }
        if (args.Length >= 2 && args[0] == "--timers") { DevTests.Timers(args[1], args[2..]); return; }
        if (args.Length >= 4 && args[0] == "--white") { DevTests.White(args[1], args[2], args[3..]); return; }
        if (args.Length >= 3 && args[0] == "--gummy") { DevTests.Gummy(args[1], args[2], args[3..]); return; }
        if (args.Length >= 4 && args[0] == "--drinks") { DevTests.Drinks(args[1], args[2], args[3..]); return; }
        if (args.Length == 2 && args[0] == "--stinger") { DevTests.Stinger(args[1]); return; }
        if (args.Length == 2 && args[0] == "--turn") { DevTests.Turn(args[1]); return; }
        if (args.Length >= 3 && args[0] == "--prices") { DevTests.Prices(args[1], args[2..]); return; }
        if (args.Length == 3 && args[0] == "--bloat") { DevTests.Bloat(args[1], args[2]); return; }
        if (args.Length == 3 && args[0] == "--behind") { DevTests.Live(args[1], int.Parse(args[2])); return; }
        if (args.Length == 3 && args[0] == "--alone") { DevTests.Alone(args[1], args[2]); return; }
        if (args.Length == 4 && args[0] == "--wax") { DevTests.Wax(args[1], args[2], int.Parse(args[3])); return; }
        if (args.Length >= 3 && args[0] == "--fields") { DevTests.Fields(args[1], args[2..]); return; }
        if (args.Length == 3 && args[0] == "--loot") { DevTests.Loot(args[1], args[2]); return; }
        if (args.Length == 3 && args[0] == "--messages") { DevTests.Messages(args[1], args[2]); return; }
        if (args.Length == 3 && args[0] == "--shots") { DevTests.Shots(args[1], args[2]); return; }
        if (args.Length > 0 && args[0] != "--quiet") return; // ukendt testkommando: åbn ikke programmet
#endif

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
#if DEV
        // Udvikler-test: åbn menuen uden for skærmen, så den ikke forstyrrer et spil i gang.
        if (args.Length == 1 && args[0] == "--quiet")
        {
            menu.ShowActivated = false; menu.WindowStartupLocation = WindowStartupLocation.Manual; menu.Left = -9000; menu.Top = 100;
        }
        else
#endif
        if (settings.AskHive) menu.AskHive();
        app.MainWindow = menu;
        menu.Show();
        overlay.Refresh();
        app.Run();
        settings.Save(); profiles.Save(settings);
    }
}
