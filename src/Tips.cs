using System; using System.Collections.Generic; using System.IO; using System.Linq; using System.Windows; using System.Windows.Controls; using System.Windows.Data; using System.Windows.Input; using System.Windows.Media;
namespace Halo
{
    // The small text under the pointer. One style for every window of Halo, also for a plain ToolTip = "text"; size, colour, delay and on/off come from the settings.
    static class Tips
    {
        public static readonly string[] Colours = { "Like the theme", "Dark", "Light", "Accent" }; static bool begun;
        static SolidColorBrush back = Of(Colors.Black), text = Of(Colors.White), rim = Of(Colors.Gray); static SolidColorBrush Of(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }
        static TipSet S { get { return Config.Now.Tip; } }

        // Once, on the UI thread. Halo's windows call it by themselves (Ui.cs).
        public static void Begin()
        {
            if (begun || Application.Current == null) return; begun = true; Paint(); Application.Current.Resources[typeof(ToolTip)] = Look();
            EventManager.RegisterClassHandler(typeof(FrameworkElement), FrameworkElement.ToolTipOpeningEvent, new ToolTipEventHandler(delegate(object s, ToolTipEventArgs e) { if (!S.On && !Keep(s as FrameworkElement)) e.Handled = true; }));
            EventManager.RegisterClassHandler(typeof(FrameworkElement), Mouse.MouseEnterEvent, new MouseEventHandler(delegate(object s, MouseEventArgs e) { var f = (FrameworkElement)s; if (f.ToolTip != null && ToolTipService.GetInitialShowDelay(f) != S.Wait) ToolTipService.SetInitialShowDelay(f, S.Wait); }), true);
            EventManager.RegisterClassHandler(typeof(ToolTip), ToolTip.OpenedEvent, new RoutedEventHandler(delegate(object s, RoutedEventArgs e) { Dress((ToolTip)s); }));
        }
        // A tip that says why something cannot be used is always shown.
        static bool Keep(FrameworkElement f) { return f != null && ToolTipService.GetShowOnDisabled(f); }
        public static void Paint()
        {
            Color a = Ui.Accent; TipSet s = S; Color b = s.Colour == 1 ? Color.FromRgb(16, 17, 22) : s.Colour == 2 ? Color.FromRgb(240, 242, 247) : s.Colour == 3 ? a : Themes.Part(250, 37, 39, 48), t = s.Colour >= 2 ? Themes.Ink(b) : Color.FromRgb(240, 241, 245); back = Of(b); text = Of(t); rim = Of(s.Colour >= 2 ? Color.FromArgb(40, 0, 0, 0) : Color.FromArgb(50, 255, 255, 255));
            if (begun) { ResourceDictionary r = Application.Current.Resources; r["HaloTipBack"] = back; r["HaloTipText"] = text; r["HaloTipRim"] = rim; }   // a style may not hold a colour that still changes
        }
        static Style Look()
        {
            var st = new Style(typeof(ToolTip)); Action<DependencyProperty, object> set = (p, v) => st.Setters.Add(new Setter(p, v)); set(Control.TemplateProperty, Shape()); set(Control.ForegroundProperty, new DynamicResourceExtension("HaloTipText")); set(ToolTip.HasDropShadowProperty, false); set(FrameworkElement.OverridesDefaultStyleProperty, true); set(Control.PaddingProperty, new Thickness(10, 5, 10, 6)); set(TextOptions.TextFormattingModeProperty, TextFormattingMode.Display); return st;
        }
        static ControlTemplate Shape()
        {
            var b = new FrameworkElementFactory(typeof(Border)); b.SetResourceReference(Border.BackgroundProperty, "HaloTipBack"); b.SetResourceReference(Border.BorderBrushProperty, "HaloTipRim"); b.SetValue(Border.BorderThicknessProperty, new Thickness(1)); b.SetValue(Border.CornerRadiusProperty, new CornerRadius(8)); b.SetValue(FrameworkElement.MarginProperty, new Thickness(2)); b.SetBinding(Border.PaddingProperty, new Binding("Padding") { RelativeSource = RelativeSource.TemplatedParent }); b.SetValue(UIElement.SnapsToDevicePixelsProperty, true);
            var c = new FrameworkElementFactory(typeof(ContentPresenter)); b.AppendChild(c); return new ControlTemplate(typeof(ToolTip)) { VisualTree = b };
        }
        static string stale; static string Mark { get { return Themes.Mark + S.Colour; } }
        // Every time one opens: the size and the colours of now, also inside texts that were made with their own.
        static void Dress(ToolTip t)
        {
            if (stale != Mark) { stale = Mark; Paint(); } if (t.ReadLocalValue(Control.TemplateProperty) == DependencyProperty.UnsetValue) { t.FontSize = S.Size; t.FontFamily = Ui.Font; t.Foreground = text; t.Padding = new Thickness(S.Size * 0.8, S.Size * 0.4, S.Size * 0.8, S.Size * 0.45); var one = t.Content as TextBlock; if (one != null) { one.FontSize = S.Size; one.Foreground = text; Long(one); } else if (t.Content is string) { var b = new TextBlock { Text = (string)t.Content, FontSize = S.Size, Foreground = text }; Long(b); t.Content = b; } }
            if (Config.Now.AnimationMs > 0) t.BeginAnimation(UIElement.OpacityProperty, Ui.From(0, 1, 0, 140));
        }
        static void Long(TextBlock b) { b.TextWrapping = TextWrapping.Wrap; b.TextTrimming = TextTrimming.None; b.MaxWidth = 30 * S.Size; }

        // Locks a part of a page and says why, instead of letting it do nothing.
        public static void Lock(FrameworkElement e, string why)
        {
            e.IsEnabled = false; e.Opacity = 0.42; e.ToolTip = SetPaint.Tip(why); ToolTipService.SetShowOnDisabled(e, true); e.Cursor = Cursors.No;
        }
        internal static FrameworkElement Sample() { Paint(); var t = new TextBlock { Text = "This is how it looks", FontSize = S.Size, Foreground = text }; return new Border { Child = t, Background = back, BorderBrush = rim, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = new Thickness(S.Size * 0.8, S.Size * 0.4, S.Size * 0.8, S.Size * 0.45), HorizontalAlignment = HorizontalAlignment.Left }; }

        internal static void Checks(Dictionary<string, Action> all)
        {
            all["tips-check"] = delegate
            {
                var o = new List<string>(); Action<string, bool> Is = (n, ok) => o.Add((ok ? "ok    " : "FAIL  ") + n); TipSet was = Config.Now.Tip; try
                {
                    Begin(); Is("one style for all", Application.Current.TryFindResource(typeof(ToolTip)) is Style); for (int i = 0; i < Colours.Length; i++) { Config.Now.Tip = new TipSet { Colour = i }; Paint(); Is(Colours[i] + " can be read: " + Themes.Contrast(back.Color, text.Color).ToString("0.0"), Themes.Contrast(back.Color, text.Color) >= 4.5); }
                    Config.Now.Tip = new TipSet { Size = 16 }; var t = new ToolTip { Content = "Plain text" }; Dress(t); Is("a plain text gets the size", t.Content is TextBlock && ((TextBlock)t.Content).FontSize == 16); t = SetPaint.Tip("Made earlier"); Dress(t); Is("one that was made with its own size too", ((TextBlock)t.Content).FontSize == 16);
                    Config.Now.Tip = new TipSet { Size = 99, Wait = -4, Colour = 77 }; Is("nonsense is put right", Config.Now.Tip.Size == 12 && Config.Now.Tip.Wait == 600 && Config.Now.Tip.Colour == 0); var b = new Border(); Lock(b, "No"); Is("a locked part says why", !b.IsEnabled && ToolTipService.GetShowOnDisabled(b) && b.ToolTip is ToolTip);
                }
                catch (Exception e) { Is(e.ToString(), false); }
                finally { Config.Now.Tip = was; Paint(); } o.Add(o.Exists(l => l.StartsWith("FAIL")) ? "NOT GOOD" : "ALL PASSED"); File.WriteAllLines(Path.Combine(App.outDir, "tips-check.txt"), o);
            };
        }
    }

    static partial class SetPages
    {
        // Settings > Personalise: the small explanations
        public static void TipCards(SetPage p)
        {
            Action save = p.View.Save; p.Section("Explanations under the pointer"); var see = new Border { Child = Tips.Sample(), Padding = new Thickness(52, 0, 16, 16), Tag = "joined" }; Action again = delegate { save(); see.Child = Tips.Sample(); };
            p.Card(p.Switch("\uE946", "Show explanations", "The small text when you rest on a button of Halo. One that says why something is locked always shows", () => K.Tip.On, v => { K.Tip.On = v; save(); }),
                p.Slide("\uE8E9", "Letters", null, 10, 20, 1, K.Tip.Size, v => (int)v + " px", v => { K.Tip.Size = (int)v; again(); }, null), p.Slide("\uE916", "Wait", "How long you rest before it comes", 0, 2000, 100, K.Tip.Wait, v => v == 0 ? "None" : (v / 1000).ToString("0.0") + " s", v => { K.Tip.Wait = (int)v; save(); }, null),
                new SetLine("\uE771", "Colour of explanations", null, new SetDrop(Tips.Colours, K.Tip.Colour, n => { K.Tip.Colour = n; again(); })), see);
        }
    }
}
