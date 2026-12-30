using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace BssOverlay;

// Siderne Boost, Wax og Macro.
public sealed partial class MenuWindow
{
    // ---------- Boost ----------

    private readonly Dictionary<string, TextBlock> _boostLines = [];
    private readonly Spark[] _boostCurves = [new(BoostWindow.Gold), new(BoostWindow.White)];
    private StackPanel? _boostList;
    private string _boostState = "";
    private TextBlock? _fieldPick, _fieldLive;

    /// <summary>F8 eller den store knap: start boostet, eller stop det og gem det.</summary>
    internal void ToggleBoost() { _overlay.ToggleBoost(); UpdateStatus(); }

    private UIElement BoostPage()
    {
        var page = new StackPanel();
        _boost.Button.Margin = new Thickness(0, 2, 0, 4); page.Children.Add(_boost.Button);

        var rates = new UniformGrid { Columns = 2, Margin = new Thickness(-2, 0, -2, 0) };
        for (int i = 0; i < 2; i++)
        {
            string id = i == 0 ? "honey" : "pollen"; var side = new StackPanel();
            side.Children.Add(new MenuText(i == 0 ? "Honey per second" : "Pollen per second", 18, FontWeights.Black));
            foreach (string name in new[] { "Average", "Peak" }) side.Children.Add(Line(name, name + " " + id, 16));
            // Kurven ligger på mørk bund, så den kan ses i alle temaer.
            if (_boostCurves[i].Parent is Border old) old.Child = null;
            side.Children.Add(new Border { Child = _boostCurves[i], Background = Tile.Frozen(0x22, 0x2E, 0x37), CornerRadius = new CornerRadius(5), Padding = new Thickness(5, 4, 5, 3), Margin = new Thickness(0, 4, 0, 3) });
            var card = CardOf(side); card.Margin = new Thickness(2); rates.Children.Add(card);
        }
        page.Children.Add(rates);
        page.Children.Add(Hint("Peak honey is the most you made in one second."));

        var honey = new StackPanel(); foreach (string name in new[] { "You made", "Start honey", "End honey", "Time" }) honey.Children.Add(Line(name, name, 16));
        page.Children.Add(CardOf(honey));
        page.Children.Add(Hint("Stop it after you have turned your pollen into honey. Then all of it counts."));
        page.Children.Add(Heading("Field Boost tracker")); page.Children.Add(FieldPart());
        _boostList = new StackPanel();
        var clear = TextButton("Clear the list", () => { _overlay.Boosts.Clear(); _boostState = ""; ShowBoost(); }); clear.HorizontalAlignment = HorizontalAlignment.Left; clear.Margin = new Thickness(0, 5, 0, 0);
        page.Children.Add(More(Heading("Your last boosts"), _boostList, clear));
        _boostState = ""; ShowBoost(); ShowFields();
        return PowerBoard("Boost", page);

        UIElement Line(string name, string id, double size)
        {
            var row = new DockPanel { Margin = new Thickness(0, 2, 0, 1) }; var value = Label("-", size, FontWeights.Bold);
            var text = Label(name, 16); text.VerticalAlignment = VerticalAlignment.Center;
            DockPanel.SetDock(value, Dock.Right); row.Children.Add(value); row.Children.Add(text); _boostLines[id] = value; return row;
        }
    }

    private void ShowBoost()
    {
        if (_boostList is null) return;
        var meter = _reader.Meter; bool on = meter.Running; _reader.WatchRates = _shownName == "Boost" && WindowState != WindowState.Minimized;
        _boost.Set(on ? IcoStop : IcoPlay, on ? "Stop boost" : "Start boost", (_boostKey ? "In the game: press F8" : "Click here") + (on ? " when it is over" : " when it begins"), on);
        // Før det første boost vises det sidste, der er gemt.
        var run = meter.Any ? meter.Now(_reader.Now) : _overlay.Boosts.All.FirstOrDefault(); var live = meter.Live(_reader.Now);
        string state = $"{run}|{live.Hps}|{live.Pps}|{live.GameHps}|{live.GamePps}|{on}|{_overlay.Boosts.All.Count}"; if (state == _boostState) return;
        bool list = !_boostState.EndsWith($"|{on}|{_overlay.Boosts.All.Count}", StringComparison.Ordinal); _boostState = state;
        void Put(string name, string text) => _boostLines[name].Text = text;
        Put("Start honey", on && run?.Start is null ? _reader.RobloxFound ? "Looking for it" : "Waiting for Roblox" : BoostRun.Full(run?.Start)); Put("End honey", BoostRun.Full(run?.End));
        Put("You made", run?.Earned is { } e ? $"+{BoostRun.Full(e)}" + (run.Spent > 0 ? $"  (spent {BoostRun.Short(run.Spent)})" : "") : "-"); Put("Time", run is null ? "-" : BoostRun.Time(run.Seconds));
        Put("Average honey", BoostRun.PerSecond(run?.AvgHoney ?? 0)); Put("Peak honey", BoostRun.PerSecond(run?.PeakHoney ?? 0));
        Put("Average pollen", BoostRun.PerSecond(run?.AvgPollen ?? 0)); Put("Peak pollen", BoostRun.PerSecond(run?.PeakPollen ?? 0));

        _boostCurves[0].Show(live.Honey); _boostCurves[1].Show(live.Pollen);
        if (!list) return;
        _boostList.Children.Clear();
        foreach (var b in _overlay.Boosts.All)
        {
            var row = new DockPanel(); var when = Label(b.When.ToString("d MMM HH:mm", CultureInfo.InvariantCulture) + "  ·  " + BoostRun.Time(b.Seconds), 14); when.VerticalAlignment = VerticalAlignment.Center;
            var made = Label($"+{BoostRun.Short(b.Earned)} honey", 15, FontWeights.Bold); DockPanel.SetDock(made, Dock.Right); row.Children.Add(made); row.Children.Add(when);
            string Of(long average, long peak) => $"{(average > 0 ? BoostRun.Short(average) : "-")} average, {(peak > 0 ? BoostRun.Short(peak) : "-")} peak";
            var rate = Label($"Honey per second: {Of(b.AvgHoney, b.PeakHoney)}\nPollen per second: {Of(b.AvgPollen, b.PeakPollen)}", 13.5);
            var both = new StackPanel(); both.Children.Add(row); both.Children.Add(rate); _boostList.Children.Add(CardOf(both));
        }
        if (_overlay.Boosts.All.Count == 0) _boostList.Children.Add(Hint("No boosts yet."));
    }

    // ---------- Field boost ----------

    /// <summary>Vælg, hvilke fields der skal følges. Har man ikke valgt nogen, følges det med det højeste boost.</summary>
    private UIElement FieldPart()
    {
        var all = new StackPanel();
        _fieldPick = Label("", 16, FontWeights.Bold); _fieldPick.TextWrapping = TextWrapping.Wrap; _fieldLive = Label("", 14); _fieldLive.TextWrapping = TextWrapping.Wrap;
        var text = new StackPanel(); text.Children.Add(_fieldPick); text.Children.Add(_fieldLive); all.Children.Add(CardOf(text));
        var grid = new UniformGrid { Columns = 3, Margin = new Thickness(-2, 2, -2, 0) }; var boxes = new List<(string Name, ToggleButton Box)>();
        void Set() { foreach (var (name, box) in boxes) box.IsChecked = name.Length == 0 ? _settings.BoostFields.Count == 0 : _settings.BoostFields.Contains(name); }
        Add("", "Highest boost", null);
        foreach (string name in FieldBoosts.Names) Add(name, name, RowIcons.BuiltInBoosts.First(i => i.Name == name));
        Set(); all.Children.Add(grid);
        all.Children.Add(Hint("Highest boost always shows the field with the most stacks. Pick one or more fields to track only those."));
        return all;

        void Add(string name, string label, RowIcon? icon)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            FrameworkElement picture = icon is null ? Glyph(IcoBoost, 20, Ink)
                : new Image { Source = System.Windows.Media.Imaging.BitmapSource.Create(RowIcon.Size, RowIcon.Size, 96, 96, PixelFormats.Bgr32, null, icon.Pixels, RowIcon.Size * 4), Width = 26, Height = 26, Stretch = Stretch.Fill };
            RenderOptions.SetBitmapScalingMode(picture, BitmapScalingMode.HighQuality);
            var t = Label(label, 14.5, FontWeights.Bold); t.Margin = new Thickness(7, 3, 0, 0); t.VerticalAlignment = VerticalAlignment.Center;
            row.Children.Add(picture); row.Children.Add(t);
            var box = new ToggleButton { Content = row, Style = (Style)Resources["Pick"], Margin = new Thickness(2) }; System.Windows.Automation.AutomationProperties.SetName(box, "Track " + label);
            box.Click += (_, _) =>
            {
                if (name.Length == 0) _settings.BoostFields.Clear(); else if (!_settings.BoostFields.Remove(name)) _settings.BoostFields.Add(name);
                Set(); Changed(); _overlay.Refresh(); ShowFields();
            };
            boxes.Add((name, box)); grid.Children.Add(box);
        }
    }

    private void ShowFields()
    {
        if (_fieldPick is null || _fieldLive is null) return;
        var picked = _settings.BoostFields.Order(StringComparer.Ordinal).ToArray();
        _fieldPick.Text = "Tracking: " + (picked.Length == 0 ? "the highest boost" : picked.Length == 1 ? picked[0] : "the highest of " + string.Join(", ", picked)) + (_settings is { ShowFieldBoost: true, ShowRate: true, ShowOverlay: true } ? "" : "  (Field Boost is turned off)");
        double now = _reader.Now; var on = _reader.AllBoosts;
        _fieldLive.Text = !_reader.RobloxFound ? "Waiting for Roblox" : on.Length == 0 ? "No field boost right now"
            : "Right now: " + string.Join("  ·  ", on.OrderByDescending(b => b.Stacks ?? 1).ThenByDescending(b => b.Seconds ?? 0).Select(b => $"{b.Name} x{b.Stacks ?? 1}" + (b.Left(now) is { } left ? " " + IconCard.Text(left, b.Duration, b.Exact, b.Doubt) : "")));
    }

    /// <summary>Kan beskederne i højre side læses lige nu?</summary>
    private (string Text, Brush Color) MessageState(bool on, string off) => !on ? (off, Grey) : _reader.Messages switch
    {
        BuffReader.LootState.Reading when _reader.MineOnMessages => ("A BSS Boost Overlay window is on top of the messages. Click Move things and drag it away.", Yellow),
        BuffReader.LootState.Reading => ("Reading the messages", Green),
        BuffReader.LootState.Covered => ("A window covers the messages on the right side", Yellow),
        BuffReader.LootState.NoText => ("Windows can't read text on this PC. Add English in Windows' language settings, then open BSS Boost Overlay again.", Yellow),
        _ => ("Waiting for Roblox", Grey)
    };

    // ---------- Timere ----------

    private const string TimeHelp = "Type the time that is left: 45 is 45 minutes, 1:30 is 1 hour 30 minutes, and 30s is 30 seconds. Press Enter to save.";
    private UIElement? _timerHelp; private StackPanel? _timerRows; private TextBlock? _timerStatus; private readonly System.Windows.Shapes.Ellipse _timerDot = new() { Width = 12, Height = 12, VerticalAlignment = VerticalAlignment.Center, Stroke = Tile.Frozen(0x16, 0x22, 0x2B), StrokeThickness = 1.5 };
    private readonly Dictionary<string, TextBlock> _timerLines = []; private string _timerOrder = "";

    /// <summary>Timere for dispensere: dem, man følger, med knapper til at starte og slette, og derunder alle dem, man kan vælge.</summary>
    private UIElement TimersPage()
    {
        var page = new StackPanel(); (_timerDot.Parent as Panel)?.Children.Remove(_timerDot); _timerOrder = "";
        _timerStatus = Label("", 15, FontWeights.Bold); _timerStatus.TextWrapping = TextWrapping.Wrap; _timerStatus.Margin = new Thickness(9, 3, 0, 0);
        var status = new DockPanel(); status.Children.Add(_timerDot); status.Children.Add(_timerStatus); page.Children.Add(CardOf(status));
        page.Children.Add(Hint("Take a dispenser in the game, and its timer starts by itself. Walk past one, and BSS Boost Overlay reads the real time from the box at the top of the game. Is a time wrong? Click Set and type it yourself."));
        // Ét flueben for hele Beesmas. Under det kan man stadig fjerne dem, man ikke bruger.
        var bees = TimerPicks(true); bees.Visibility = _settings.TimerItems.Overlaps(TimerBoard.Beesmas) ? Visibility.Visible : Visibility.Collapsed; var beesHead = Heading("Beesmas"); beesHead.Visibility = bees.Visibility;
        page.Children.Add(Switch("Beesmas (adds all Beesmas dispensers)", bees.Visibility == Visibility.Visible, on =>
        {
            foreach (string name in TimerBoard.Beesmas) if (on) _settings.TimerItems.Add(name); else _settings.TimerItems.Remove(name);
            foreach (ToggleButton box in ((UniformGrid)bees).Children) box.IsChecked = on;
            bees.Visibility = beesHead.Visibility = on ? Visibility.Visible : Visibility.Collapsed; ShowTimers(); _overlay.Refresh();
        }));
        page.Children.Add(Heading("Your timers")); _timerHelp = Hint(TimeHelp); _timerHelp.Visibility = Visibility.Collapsed; page.Children.Add(_timerHelp); _timerRows = new StackPanel(); page.Children.Add(_timerRows);
        page.Children.Add(Heading("Pick what you want a timer for")); page.Children.Add(TimerPicks(false));
        page.Children.Add(beesHead); page.Children.Add(bees);
        ShowTimers();
        return PowerBoard("Timers", page);
    }

    private UIElement TimerPicks(bool beesmas)
    {
        var grid = new UniformGrid { Columns = 3, Margin = new Thickness(-2, 0, -2, 0) };
        foreach (var t in TimerBoard.All.Where(t => t.Beesmas == beesmas))
        {
            var words = new StackPanel { Margin = new Thickness(7, 2, 0, 0), VerticalAlignment = VerticalAlignment.Center }; words.Children.Add(Label(t.Name, 13.5, FontWeights.Bold)); words.Children.Add(Label(t.Wait, 12));
            var line = new StackPanel { Orientation = Orientation.Horizontal }; line.Children.Add(TimerBoard.Icon(t, 26)); line.Children.Add(words);
            var box = new ToggleButton { Content = line, IsChecked = _settings.TimerItems.Contains(t.Name), Style = (Style)Resources["Pick"], Margin = new Thickness(2) }; System.Windows.Automation.AutomationProperties.SetName(box, "Timer " + t.Name);
            box.Click += (_, _) => { if (box.IsChecked == true) _settings.TimerItems.Add(t.Name); else _settings.TimerItems.Remove(t.Name); Changed(); ShowTimers(); };
            grid.Children.Add(box);
        }
        return grid;
    }

    private void ShowTimers()
    {
        if (_timerRows is null || _timerStatus is null) return;
        var (text, color) = MessageState(_settings.ShowTimers, "The timers are off. Turn them on at the top."); _timerStatus.Text = text; _timerDot.Fill = color;
        // Rækkefølgen her er fast, så knapperne ikke flytter sig, mens man skal til at klikke.
        var mine = TimerBoard.All.Where(t => _settings.TimerItems.Contains(t.Name)).ToArray(); string order = string.Join('|', mine.Select(t => t.Name));
        if (order != _timerOrder || _timerRows.Children.Count == 0)
        {
            _timerOrder = order; _timerRows.Children.Clear(); _timerLines.Clear();
            foreach (var t in mine)
            {
                var row = new DockPanel();
                var clear = TextButton("Clear", () => { _reader.Timers.Clear(t); ShowTimers(); _overlay.Refresh(); }); System.Windows.Automation.AutomationProperties.SetName(clear, "Clear timer " + t.Name);
                var start = TextButton("Start", () => { _reader.Timers.Start(t); ShowTimers(); _overlay.Refresh(); }); System.Windows.Automation.AutomationProperties.SetName(start, "Start timer " + t.Name);
                var time = _timerLines[t.Name] = Label("", 16, FontWeights.Bold); time.VerticalAlignment = VerticalAlignment.Center; time.Margin = new Thickness(0, 3, 6, 0);
                // Skriv selv, hvor længe der er igen. Enter eller Save gemmer, og Esc fortryder.
                var type = new TextBox { Width = 92, FontSize = 15, Padding = new Thickness(6, 3, 6, 2), VerticalAlignment = VerticalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center, Visibility = Visibility.Collapsed, Margin = new Thickness(0, 0, 2, 0), MaxLength = 20 }; System.Windows.Automation.AutomationProperties.SetName(type, "Time left " + t.Name);
                Button set = null!; void Close() { type.Visibility = Visibility.Collapsed; time.Visibility = Visibility.Visible; set.Content = "Set"; }
                void Save() { if (TimerBoard.Written(type.Text) is { } left) { _reader.Timers.SetLeft(t, left); Close(); ShowTimers(); _overlay.Refresh(); } else { type.Text = ""; type.ToolTip = TimeHelp; type.BorderBrush = Tile.Frozen(0xE5, 0x3E, 0x4C); type.BorderThickness = new Thickness(2); type.Focus(); if (_timerHelp is not null) _timerHelp.Visibility = Visibility.Visible; } }
                set = TextButton("Set", () => { if (type.Visibility == Visibility.Visible) { Save(); return; } type.Text = ""; type.ClearValue(Control.BorderBrushProperty); type.ClearValue(Control.BorderThicknessProperty); type.Visibility = Visibility.Visible; time.Visibility = Visibility.Collapsed; set.Content = "Save"; if (_timerHelp is not null) _timerHelp.Visibility = Visibility.Visible; type.Focus(); }); System.Windows.Automation.AutomationProperties.SetName(set, "Set timer " + t.Name);
                type.KeyDown += (_, e) => { if (e.Key == System.Windows.Input.Key.Enter) { e.Handled = true; Save(); } else if (e.Key == System.Windows.Input.Key.Escape) { e.Handled = true; Close(); } };
                foreach (UIElement part in new UIElement[] { clear, set, start, time, type }) { DockPanel.SetDock(part, Dock.Right); row.Children.Add(part); }
                var pic = TimerBoard.Icon(t, 26); pic.Margin = new Thickness(0, 0, 9, 0); DockPanel.SetDock(pic, Dock.Left); row.Children.Add(pic);
                var name = Label(t.Name, 15, FontWeights.Bold); name.VerticalAlignment = VerticalAlignment.Center; name.Margin = new Thickness(0, 3, 0, 0); row.Children.Add(name); _timerRows.Children.Add(CardOf(row));
            }
            if (mine.Length == 0) _timerRows.Children.Add(Hint("Nothing picked yet. Pick some below."));
        }
        foreach (var t in mine) _timerLines[t.Name].Text = _reader.Timers.Left(t) is { } left ? TimerBoard.Text(left) : "Not started";
    }

    // ---------- Puffshroom og Macro ----------

    private LootPart? _wax, _macro;

    private UIElement PuffPage()
    {
        _wax = new LootPart(this, _reader.Loot, false); var page = new StackPanel();
        page.Children.Add(Switch("Show it on screen", _settings.ShowWax, v => _settings.ShowWax = v));
        _wax.AddTo(page); _wax.Show();
        return PowerBoard("Wax", page);
    }

    private Button? _stingerGo; private TextBlock? _stingerText;

    /// <summary>Hotbar macro: hvilket slot, hvor tit, og start eller stop.</summary>
    private UIElement StingerPage()
    {
        var page = new StackPanel();
        _stingerGo = TextButton("", ToggleStinger); _stingerGo.MinWidth = 130;
        _stingerText = Label("", 15, FontWeights.Bold); _stingerText.VerticalAlignment = VerticalAlignment.Center; _stingerText.TextWrapping = TextWrapping.Wrap; _stingerText.Margin = new Thickness(0, 3, 8, 0);
        var row = new DockPanel(); DockPanel.SetDock(_stingerGo, Dock.Right); row.Children.Add(_stingerGo); row.Children.Add(_stingerText); page.Children.Add(CardOf(row));
        page.Children.Add(Heading("Which slot should it press?"));
        var slots = new UniformGrid { Columns = StingerMacro.Slots, Margin = new Thickness(-2, 0, -2, 0) };
        for (int i = 1; i <= StingerMacro.Slots; i++)
        {
            int slot = i; var number = Label(i.ToString(), 17, FontWeights.Bold); number.HorizontalAlignment = HorizontalAlignment.Center; number.Margin = new Thickness(0, 3, 0, 0);
            var box = new RadioButton { Content = number, GroupName = "stingerslot", IsChecked = _settings.AutoStingerSlot == i, Style = (Style)Resources["Choice"], Margin = new Thickness(2) };
            System.Windows.Automation.AutomationProperties.SetName(box, "Macro slot " + i);
            box.Checked += (_, _) => { _settings.AutoStingerSlot = slot; Changed(); };
            slots.Children.Add(box);
        }
        page.Children.Add(slots);
        page.Children.Add(Heading("How often?"));
        page.Children.Add(Slide("Press it every", StingerMacro.Shortest, StingerMacro.Longest, 1, _settings.AutoStingerEvery, v => $"{v:0} sec", v => _settings.AutoStingerEvery = (int)Math.Round(v)));
        page.Children.Add(Hint("BSS Boost Overlay presses your slot key for you, and only while Roblox is in front. It is always off when BSS Boost Overlay opens. Made for Stingers, but it works for anything in your hotbar."));
        page.Children.Add(Hint("Careful: it uses up what is in that slot, and it types the number if you are chatting. Roblox or the game may not allow macros, so use it at your own risk."));
        ShowStinger();
        return Board("Hotbar macro", Scroll(page));
    }

    /// <summary>F9 eller knappen.</summary>
    internal void ToggleStinger() { _overlay.AutoStinger.Toggle(); _overlay.Refresh(); ShowStinger(); }

    private void ShowStinger()
    {
        if (_stingerGo is null || _stingerText is null) return;
        var m = _overlay.AutoStinger; string key = _stingerKey ? " (F9)" : "";
        _stingerGo.Content = (m.On ? "Stop" : "Start") + key;
        System.Windows.Automation.AutomationProperties.SetName(_stingerGo, m.On ? "Stop hotbar macro" : "Start hotbar macro");
        string used = m.Count == 1 ? "Pressed 1 time." : $"Pressed {m.Count} times.";
        _stingerText.Text = _settings.AutoStingerSlot == 0 ? "Pick a slot first." : !m.On ? "It is off." : m.Waiting ? "On, but waiting for Roblox to be in front. " + used : $"On. Next in {Math.Ceiling(m.Left):0} sec. {used}";
    }

    private UIElement MacroPage()
    {
        _macro = new LootPart(this, _reader.Resources, true); var page = new StackPanel();
        page.Children.Add(Switch("Show it on screen", _settings.ShowMacro, v => _settings.ShowMacro = v));
        _macro.AddTo(page); _macro.Show();
        return PowerBoard("Macro", page);
    }

    /// <summary>Det, de to sider har tilfælles: tallene, det sidste, man fik, og knappen, der begynder forfra.</summary>
    private sealed class LootPart(MenuWindow menu, LootLog log, bool macro)
    {
        private readonly TextBlock _status = Label("", 15, FontWeights.Bold), _total = Label("", 15), _other = Label("", 15);
        private readonly System.Windows.Shapes.Ellipse _dot = new() { Width = 12, Height = 12, VerticalAlignment = VerticalAlignment.Center, Stroke = Tile.Frozen(0x16, 0x22, 0x2B), StrokeThickness = 1.5 };
        private readonly UniformGrid _grid = new() { Columns = 3, Margin = new Thickness(-2, 0, -2, 0) }, _picks = new() { Columns = 3, Margin = new Thickness(-2, 2, -2, 0) };
        private readonly StackPanel _recent = new();
        private Button _clear = null!;
        private string _state = "", _choices = ""; private double _asked = double.NegativeInfinity;

        public void AddTo(StackPanel page)
        {
            foreach (var t in new[] { _status, _total, _other }) t.TextWrapping = TextWrapping.Wrap;
            _status.Margin = new Thickness(9, 3, 0, 0);
            var status = new DockPanel(); status.Children.Add(_dot); status.Children.Add(_status); page.Children.Add(CardOf(status));
            page.Children.Add(_grid); page.Children.Add(CardOf(_total));
            if (macro)
            {
                page.Children.Add(Heading("Pick what to track"));
                var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(-6, 0, 0, 0) };
                row.Children.Add(menu.TextButton("All", () => Pick(Choices()))); row.Children.Add(menu.TextButton("None", () => Pick([]))); page.Children.Add(row);
                page.Children.Add(_picks); page.Children.Add(Hint("BSS Boost Overlay counts everything you get. Items you pick later show what you already got."));
            }
            else { page.Children.Add(Heading("Other things from Puffshrooms")); page.Children.Add(CardOf(_other)); }
            page.Children.Add(Heading("Latest messages")); page.Children.Add(CardOf(_recent));
            page.Children.Add(Hint("BSS Boost Overlay reads the messages on the right side of the game. Keep that side free, or it can miss some."));
            // To klik, så man ikke kommer til at slette tallene.
            _clear = menu.TextButton("Start over", () => { if (menu._reader.Now - _asked < 5) { _asked = double.NegativeInfinity; log.Clear(); } else _asked = menu._reader.Now; Show(); });
            _clear.HorizontalAlignment = HorizontalAlignment.Left; _clear.Margin = new Thickness(0, 5, 0, 0); page.Children.Add(_clear);
        }

        /// <summary>Alt, der kan vælges: de kendte ting og nye, som BSS Boost Overlay har set.</summary>
        private string[] Choices() => [.. Gain.Waxes, .. Gain.Items.Order(StringComparer.Ordinal), .. log.Now().Others.Keys.Concat(menu._settings.MacroItems).Distinct().Except(Gain.Items).Except(Gain.Waxes).Order(StringComparer.Ordinal)];

        private void Pick(IEnumerable<string> items) { menu._settings.MacroItems = [.. items]; Done(); }
        private void Done() { _state = ""; menu.Changed(); menu._overlay.Refresh(); Show(); }

        private void ShowChoices()
        {
            var all = Choices(); var picked = menu._settings.MacroItems; string state = string.Join(',', all) + "|" + string.Join(',', picked.Order(StringComparer.Ordinal));
            if (state == _choices) return;
            _choices = state;
            if (_picks.Children.Count == all.Length && _picks.Children.OfType<ToggleButton>().Select(b => (string)b.Tag).SequenceEqual(all)) { foreach (ToggleButton b in _picks.Children) b.IsChecked = picked.Contains((string)b.Tag); return; }
            _picks.Children.Clear();
            foreach (string name in all)
            {
                var text = Label(name, 14, FontWeights.Bold); text.Margin = new Thickness(6, 3, 0, 0); text.VerticalAlignment = VerticalAlignment.Center;
                var line = new StackPanel { Orientation = Orientation.Horizontal }; line.Children.Add(ItemPicture.Of(name, 26)); line.Children.Add(text);
                var box = new ToggleButton { Content = line, Tag = name, IsChecked = picked.Contains(name), Style = (Style)menu.Resources["Pick"], Margin = new Thickness(2) }; System.Windows.Automation.AutomationProperties.SetName(box, "Track item " + name);
                box.Click += (_, _) => { if (!menu._settings.MacroItems.Remove(name)) menu._settings.MacroItems.Add(name); Done(); };
                _picks.Children.Add(box);
            }
        }

        public void Show()
        {
            var reader = menu._reader; bool on = macro ? menu._settings.TrackMacro : menu._settings.TrackWax;
            var (text, color) = menu.MessageState(on, "Counting is off");
            _status.Text = text; _dot.Fill = color;
            _clear.Content = reader.Now - _asked < 5 ? "Click again to delete the numbers" : "Start over";
            string state = $"{log.Version}|{log.Tens}"; if (state == _state) return;
            _state = state; var data = log.Now();
            var list = macro ? data.Tracked(menu._settings.MacroItems) : data.AllWaxes(); long total = list.Sum(i => i.Count), puff = data.PuffWaxes.Values.Sum();
            _total.Text = $"Total: {LootLog.Text(total)} {(macro ? "items" : "wax")}" + (macro || total == puff ? "" : $", {LootLog.Text(puff)} from Puffshrooms")
                + $"  ·  since {data.Since.ToString("d MMM HH:mm", CultureInfo.InvariantCulture)}";
            if (macro) ShowChoices();
            _grid.Children.Clear();
            foreach (var (name, count) in list)
            {
                var row = new StackPanel { Orientation = Orientation.Horizontal }; row.Children.Add(ItemPicture.Comb(name, 50));
                var two = new StackPanel { Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center }; two.Children.Add(Label(name, 14)); two.Children.Add(Label(LootLog.Text(count), 22, FontWeights.Bold)); row.Children.Add(two);
                var card = CardOf(row); card.Margin = new Thickness(2); _grid.Children.Add(card);
            }
            _other.Text = data.Others.Count == 0 ? "Nothing yet" : string.Join("  ·  ", data.Others.OrderByDescending(o => o.Value).Select(o => $"{LootLog.Text(o.Value)} {o.Key}"));
            _recent.Children.Clear();
            foreach (var e in data.Recent.Take(20))
            {
                var row = new DockPanel { Margin = new Thickness(0, 1, 0, 1) }; var when = Label(e.When.ToString("HH:mm:ss", CultureInfo.InvariantCulture), 14); DockPanel.SetDock(when, Dock.Right); row.Children.Add(when);
                var small = ItemPicture.Of(e.Item, 20); small.Margin = new Thickness(0, 0, 7, 0); DockPanel.SetDock(small, Dock.Left); if (e.Amount > 0) row.Children.Add(small);
                var what = Label((e.Amount > 0 ? $"+{LootLog.Text(e.Amount)} " : "") + e.Item + (e.Source.Length > 0 ? $"  ({e.Source})" : ""), 14.5, FontWeights.Bold); what.TextWrapping = TextWrapping.Wrap; row.Children.Add(what); _recent.Children.Add(row);
            }
            if (data.Recent.Count == 0) _recent.Children.Add(Label("Nothing yet", 15));
        }
    }
}
