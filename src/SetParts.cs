using System; using System.Collections.Generic; using System.Linq; using System.Windows; using System.Windows.Controls;
namespace Halo
{
    // A long page of the settings as a short list: every heading is a drop-down that says what is in it. What you opened stays open until Halo closes.
    class SetPart
    {
        static readonly HashSet<string> open = new HashSet<string>(), shut = new HashSet<string>(); readonly string id; readonly SetPage page; readonly TextBlock arrow = SetPaint.Icon("\uE70D", 11, Ui.B(205, 255, 255, 255)); public readonly StackPanel Body = new StackPanel(); public readonly Border Head; readonly SetLine line; public bool Opened { get; private set; }
        public SetPart(SetPage p, string name, bool first)
        {
            page = p; id = p.Id + "/" + p.Title + "/" + name; line = new SetLine(null, name, null, arrow) { MinHeight = 52, Tap = () => Open(!Opened, true), Focusable = true }; line.Title.FontWeight = FontWeights.SemiBold; Head = new Border { Child = line, Background = SetHalo.Glass, BorderBrush = SetHalo.Rim, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(16), Margin = new Thickness(0, 0, 0, 12), ClipToBounds = true }; Body.Tag = this; Opened = (first || name == "More") && !shut.Contains(id) || open.Contains(id);   // More: the doors to other pages stay in sight
            Show(false); Body.Margin = new Thickness(0, 0, 0, 6);
        }
        public void Open(bool on, bool byHand) { if (on == Opened) return; Opened = on; if (byHand) { if (on) { open.Add(id); shut.Remove(id); } else { open.Remove(id); shut.Add(id); } } Show(true); }
        void Show(bool move) { arrow.Text = Opened ? "\uE70E" : "\uE70D"; Body.Visibility = Opened ? Visibility.Visible : Visibility.Collapsed; if (Opened && move) SetMo.Enter(Body, -6, 0); Words(); }
        internal static string Words(List<string> l) { return l.Count == 0 ? null : string.Join(", ", l.Take(3)) + (l.Count > 3 ? " and more" : ""); }
        public void Words() { var l = page.Lines.Where(x => Inside(x)).Select(x => x.Title.Text).Where(t => !string.IsNullOrEmpty(t)).Distinct().ToList(); line.Say(Opened ? null : Words(l)); }
        bool Inside(DependencyObject x) { for (; x != null && x != page; x = LogicalTreeHelper.GetParent(x)) if (x == Body) return true; return false; }
        public static SetPart Of(DependencyObject x) { var f = x as StackPanel; return f == null ? null : f.Tag as SetPart; }
    }
}
