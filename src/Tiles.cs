using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;

// The thinking behind tiling, free of any window calls so it can be tested on its own (springs, split tree, drop zones, keys),
// followed by the two things you see: the drop preview and the layout panel.
namespace Halo
{
    // Critically damped spring, solved exactly: the path is the same at 60, 75 or 165 Hz and with uneven frames.
    public class TileSpring
    {
        public double Pos, Vel, Goal;
        public void Jump(double p) { Pos = Goal = p; Vel = 0; }
        public void Step(double dt, double w)
        {
            double d = Pos - Goal, b = Vel + w * d, e = Math.Exp(-w * dt);
            Pos = Goal + (d + b * dt) * e; Vel = (Vel - w * b * dt) * e;
        }
        public bool Near(double w) { return Math.Abs(Pos - Goal) < 0.6 && Math.Abs(Vel) < 0.6 * w; }
        // How stiff, so that 98% of the way takes this many milliseconds.
        public static double Speed(int ms) { return 5830.0 / Math.Max(1, ms); }
    }

    // One window on its way. The size changes exactly once per target: growing at the start, shrinking when nearly there,
    // always so that the bigger of the two rectangles contains the smaller. No edge ever leaves the space between old and new place.
    public class Motion
    {
        readonly TileSpring x = new TileSpring(), y = new TileSpring(); int w, h; RECT to; double wait = -1; public bool Resized;
        public RECT To { get { return to; } }
        public Motion(RECT now) { x.Jump(now.L); y.Jump(now.T); w = now.W; h = now.H; to = now; }
        public RECT Now { get { int l = (int)Math.Round(x.Pos), t = (int)Math.Round(y.Pos); return new RECT(l, t, l + w, t + h); } }
        public void Aim(RECT t, double speed)
        {
            to = t; wait = -1; if (t.W == w && t.H == h) { x.Goal = t.L; y.Goal = t.T; return; }
            if (t.W <= w && t.H <= h) { wait = 2.2 / speed; x.Goal = Clamp(x.Pos, t.R - w, t.L); y.Goal = Clamp(y.Pos, t.B - h, t.T); }
            else Resize();
        }
        void Resize()
        {
            Fit(x, ref w, to.W, to.L); Fit(y, ref h, to.H, to.T); wait = -1; Resized = true;
        }
        static void Fit(TileSpring s, ref int len, int want, int goal)
        {
            if (len != want)
            {
                double a = s.Pos, b = s.Pos + len - want, p = Clamp(goal, Math.Min(a, b), Math.Max(a, b));
                if (p == goal) s.Vel = 0; s.Pos = p; len = want;
            }
            s.Goal = goal;
        }
        public bool Step(double dt, double speed)   // true = arrived
        {
            if (wait >= 0) { double a = Math.Min(dt, wait); x.Step(a, speed); y.Step(a, speed); dt -= a; wait -= a; if (wait > 0) return false; Resize(); }
            x.Step(dt, speed); y.Step(dt, speed);
            if (!x.Near(speed) || !y.Near(speed)) return false;
            x.Jump(to.L); y.Jump(to.T); return true;
        }
        static double Clamp(double v, double a, double b) { return v < a ? a : v > b ? b : v; }
    }

    public enum Side { Swap, Left, Top, Right, Bottom, Fill, Stay }

    // A window, or a split with children next to (Wide) or below each other. Size holds each child's share.
    public class Node
    {
        public IntPtr H; public int MinW, MinH; public List<Node> Kids; public List<double> Size;
        public bool Wide, Auto, Main; public Node Up; public RECT Cell;   // Auto: direction follows the shape of the space; Main: big window + stack
        public Node(IntPtr h) { H = h; }
        public Node(bool wide, bool auto) { Wide = wide; Auto = auto; Kids = new List<Node>(); Size = new List<double>(); }
        public bool Leaf { get { return Kids == null; } }
        public void Add(int at, Node n, double size) { n.Up = this; Kids.Insert(at, n); Size.Insert(at, size); }
        public Node Copy()
        {
            var n = new Node(H) { MinW = MinW, MinH = MinH, Wide = Wide, Auto = Auto, Main = Main, Cell = Cell };
            if (!Leaf) { n.Kids = new List<Node>(); n.Size = new List<double>(); for (int i = 0; i < Kids.Count; i++) n.Add(i, Kids[i].Copy(), Size[i]); }
            return n;
        }
    }

    // The split tree of one workspace. Every divider keeps its own ratio until you drag it or its windows are gone.
    public class Tree
    {
        class Slot { public Node Near, Parent; public int Index; public bool Before, Wide, Auto, Seat; public double Share; public Dictionary<Node, bool> Ways; }   // where a minimised window comes back
        public class Grip { public Node Split; public int I; }   // the divider between child I and I + 1
        public static readonly string[] Kinds = { "dwindle", "master", "columns", "monocle" };
        public Node Root; public string Kind; public RECT Area; public int Gap; bool wide = true; readonly Dictionary<IntPtr, Slot> slots = new Dictionary<IntPtr, Slot>();
        public Tree(string kind) { Kind = kind; }

        public Tree Copy() { return new Tree(Kind) { Root = Root == null ? null : Root.Copy(), Area = Area, Gap = Gap, wide = wide }; }
        public List<Node> Leaves() { var o = new List<Node>(); Walk(Root, o); return o; }
        static void Walk(Node n, List<Node> o) { if (n == null) return; if (n.Leaf) o.Add(n); else foreach (Node k in n.Kids) Walk(k, o); }
        public Node Find(IntPtr h) { return Leaves().Find(n => n.H == h); }
        bool Attached(Node n) { for (; n != null; n = n.Up) if (n == Root) return true; return false; }

        // ---- building
        public static Tree Build(string kind, IEnumerable<IntPtr> windows, RECT area, int gap)
        {
            var t = new Tree(kind) { Area = area, Gap = gap, wide = area.W >= area.H }; IntPtr last = IntPtr.Zero;
            foreach (IntPtr h in windows) { t.Insert(h, last); last = h; t.Layout(area, gap); }
            return t;
        }
        // A new window opens next to the given one; the others keep their place and ratios.
        public void Insert(IntPtr h, IntPtr next)
        {
            var n = new Node(h); Slot s; if (slots.TryGetValue(h, out s)) { slots.Remove(h); if (Return(n, s)) return; }
            if (Root == null) { Root = n; return; }
            Node by = Find(next); bool w = wide;
            if (Kind == "columns")
            {
                if (Root.Leaf) { Split(Root, n, false, w, false, 0.5); return; }
                if (!Root.Auto && Root.Wide == w) { Node top = by; while (top != null && top.Up != Root) top = top.Up; Root.Add(top == null ? Root.Kids.Count : Root.Kids.IndexOf(top) + 1, n, Root.Size.Sum() / Root.Kids.Count); return; }
            }
            if (Kind == "master")
            {
                if (Root.Leaf) { Split(Root, n, false, w, false, 0.5); return; }
                if (Root.Main) { Node st = Root.Kids[1]; int at = 0; if (!st.Leaf && by != null) { Node top = by; while (top != null && top.Up != st) top = top.Up; if (top != null) at = st.Kids.IndexOf(top) + 1; } else if (st == by) at = 1; Stack(n, at); return; }
            }
            if (by == null || !Room(by)) { Node big = null; foreach (Node l in Leaves()) if (big == null || (long)l.Cell.W * l.Cell.H >= (long)big.Cell.W * big.Cell.H) big = l; if (by == null || !Room(by) && Room(big)) by = big; }
            Split(by, n, false, by.Cell.W >= by.Cell.H, true, 0.5);
        }
        bool Room(Node n) { int a = Math.Max(n.Cell.W, n.Cell.H) - Gap, m = n.Cell.W >= n.Cell.H ? n.MinW : n.MinH; return a >= 640 && a - Math.Max(320, m) >= 320; }
        void Stack(Node n, int at)
        {
            Node st = Root.Kids[1];
            if (st.Leaf || st.Wide == Root.Wide) Split(st, n, at == 0, !Root.Wide, false, 0.5); else st.Add(at, n, st.Size.Sum() / st.Kids.Count);
        }
        // Puts a split where `at` was, holding `at` and the new window.
        void Split(Node at, Node n, bool before, bool w, bool auto, double share)
        {
            var s = new Node(w, auto) { Cell = at.Cell }; Swap(at, s); s.Add(0, at, 1 - share); s.Add(before ? 0 : 1, n, share); if (Kind == "master" && s == Root && w == wide && !auto) s.Main = true;
        }
        void Swap(Node was, Node now) { Node p = was.Up; now.Up = p; if (p == null) Root = now; else p.Kids[p.Kids.IndexOf(was)] = now; was.Up = null; }
        bool Return(Node n, Slot s)
        {
            if (s.Seat) { if (Root == null || !Root.Main) return false; Node m = Root.Kids[0]; Swap(m, n); Stack(m, 0); return true; }
            if (s.Parent != null) { if (!Attached(s.Parent)) return false; double sum = s.Parent.Size.Sum(); s.Parent.Add(Math.Min(s.Index, s.Parent.Kids.Count), n, sum * s.Share / (1 - s.Share)); return true; }
            if (!Attached(s.Near)) return false; Split(s.Near, n, s.Before, s.Wide, s.Auto, s.Share); foreach (var k in s.Ways) if (k.Key.Auto) k.Key.Wide = k.Value; return true;
        }

        public void Remove(IntPtr h, bool remember)
        {
            slots.Remove(h); Node n = Find(h); if (n == null) return; Node p = n.Up; if (p == null) { Root = null; slots.Clear(); return; }
            int i = p.Kids.IndexOf(n); var s = new Slot { Wide = p.Wide, Auto = p.Auto, Before = i == 0, Share = p.Size[i] / p.Size.Sum() };
            if (p.Kids.Count > 2) { s.Parent = p; s.Index = i; p.Kids.RemoveAt(i); p.Size.RemoveAt(i); }
            else if (p.Main && i == 0 && !p.Kids[1].Leaf && p.Kids[1].Wide != p.Wide && p.Kids[1].Kids[0].Leaf)
            {   // the big window left: the top of the stack takes its seat
                s.Seat = true; Node st = p.Kids[1], first = st.Kids[0]; st.Kids.RemoveAt(0); st.Size.RemoveAt(0); p.Kids[0] = first; first.Up = p; if (st.Kids.Count == 1) Collapse(st);
            }
            else { Node other = p.Kids[1 - i]; s.Near = other; p.Kids.RemoveAt(i); p.Size.RemoveAt(i); s.Ways = new Dictionary<Node, bool>(); Ways(other, s.Ways); Collapse(p); if (!other.Leaf) Orient(other, other.Cell = p.Cell); }
            n.Up = null; if (remember) slots[h] = s;
        }
        static void Ways(Node n, Dictionary<Node, bool> o) { if (n.Leaf) return; o[n] = n.Wide; foreach (Node k in n.Kids) Ways(k, o); }
        void Collapse(Node p)   // a split with one child left makes way for that child
        {
            Node only = p.Kids[0]; Swap(p, only); if (p.Main && !only.Leaf) only.Main = false;
            foreach (Slot s in slots.Values) { if (s.Near == p) s.Near = only; if (s.Parent == p) { s.Ways = new Dictionary<Node, bool>(); s.Near = only; s.Parent = null; s.Before = s.Index == 0; } }
        }
        public void Forget(Func<IntPtr, bool> gone) { foreach (IntPtr h in slots.Keys.Where(gone).ToList()) slots.Remove(h); }

        public void Exchange(IntPtr a, IntPtr b)
        {
            Node x = Find(a), y = Find(b); if (x == null || y == null) return;
            IntPtr h = x.H; int w = x.MinW, t = x.MinH; x.H = y.H; x.MinW = y.MinW; x.MinH = y.MinH; y.H = h; y.MinW = w; y.MinH = t;
        }
        public void Replace(IntPtr old, IntPtr h) { Node x = Find(old); if (x != null) { x.H = h; x.MinW = x.MinH = 0; } }
        public void InsertAt(IntPtr over, IntPtr h, Side s)
        {
            Node o = Find(over), n = new Node(h); if (o == null) { Insert(h, IntPtr.Zero); return; }
            Split(o, n, s == Side.Left || s == Side.Top, s == Side.Left || s == Side.Right, false, 0.5);
        }
        // Moves a window that is already here next to another one. Nothing changes when it is on that side already.
        public void MoveTo(IntPtr h, IntPtr over, Side s)
        {
            Node a = Find(h), b = Find(over); if (a == null || b == null || a == b) return; bool w = s == Side.Left || s == Side.Right;
            if (a.Up == b.Up && a.Up.Wide == w && a.Up.Kids.IndexOf(a) - a.Up.Kids.IndexOf(b) == (s == Side.Left || s == Side.Top ? -1 : 1)) return;
            int mw = a.MinW, mh = a.MinH; Remove(h, false); Layout(Area, Gap); InsertAt(over, h, s); a = Find(h); a.MinW = mw; a.MinH = mh;
        }

        // ---- measuring
        public void Layout(RECT a, int g)
        {
            bool w = a.W >= a.H; Area = a; Gap = g; if (w != wide) { wide = w; Turn(Root); foreach (Slot s in slots.Values) { s.Wide = !s.Wide; if (s.Ways != null) foreach (Node k in s.Ways.Keys.ToList()) s.Ways[k] = !s.Ways[k]; } }
            if (Root != null) Put(Root, a);
        }
        void Turn(Node n) { if (n == null || n.Leaf) return; n.Wide = !n.Wide; foreach (Node k in n.Kids) Turn(k); }   // the screen was rotated
        void Orient(Node n, RECT r) { if (n.Leaf) { n.Cell = r; return; } if (n.Auto) n.Wide = r.W >= r.H; RECT[] c = Divide(n, r); for (int i = 0; i < c.Length; i++) Orient(n.Kids[i], c[i]); }
        void Put(Node n, RECT r) { n.Cell = r; if (n.Leaf) return; RECT[] c = Divide(n, r); for (int i = 0; i < c.Length; i++) Put(n.Kids[i], c[i]); }
        int Least(Node n, bool w)
        {
            if (n.Leaf) return w ? Math.Max(n.MinW, Math.Min(200, Area.W / 10)) : Math.Max(n.MinH, Math.Min(120, Area.H / 10)); int o = 0;   // no slivers
            foreach (Node k in n.Kids) { int m = Least(k, w); o = n.Wide == w ? o + m : Math.Max(o, m); }
            return n.Wide == w ? o + Gap * (n.Kids.Count - 1) : o;
        }
        public bool Fits(RECT a) { return Root == null || Least(Root, true) <= a.W + 4 && Least(Root, false) <= a.H + 4; }
        // Shares the space by ratio, but gives a window that refuses to get small the room it needs first.
        RECT[] Divide(Node n, RECT r)
        {
            int k = n.Kids.Count; double space = Math.Max(0, (n.Wide ? r.W : r.H) - Gap * (k - 1)); var len = new double[k]; var least = new double[k];
            for (int i = 0; i < k; i++) least[i] = Least(n.Kids[i], n.Wide);
            if (least.Sum() > space) for (int i = 0; i < k; i++) len[i] = space * least[i] / least.Sum();
            else
            {
                var done = new bool[k]; double left = space, sum = n.Size.Sum(); bool again = true;
                while (again)
                {
                    again = false;
                    for (int i = 0; i < k; i++) if (!done[i] && left * n.Size[i] / sum < least[i]) { done[i] = again = true; len[i] = least[i]; left -= least[i]; sum -= n.Size[i]; break; }
                }
                for (int i = 0; i < k; i++) if (!done[i]) len[i] = sum <= 0 ? 0 : left * n.Size[i] / sum;
            }
            var o = new RECT[k]; double at = 0;
            for (int i = 0; i < k; i++)
            {
                int a = (int)Math.Round(at) + Gap * i, b = (int)Math.Round(at + len[i]) + Gap * i; at += len[i];
                o[i] = n.Wide ? new RECT(r.L + a, r.T, r.L + b, r.B) : new RECT(r.L, r.T + a, r.R, r.T + b);
            }
            return o;
        }

        // ---- dividers
        public Grip GripAt(IntPtr h, Side s)
        {
            Node n = Find(h); bool w = s == Side.Left || s == Side.Right, first = s == Side.Left || s == Side.Top;
            for (; n != null && n.Up != null; n = n.Up)
            {
                int i = n.Up.Kids.IndexOf(n); if (n.Up.Wide != w) continue;
                if (first && i > 0) return new Grip { Split = n.Up, I = i - 1 }; if (!first && i < n.Up.Kids.Count - 1) return new Grip { Split = n.Up, I = i };
            }
            return null;
        }
        public static int Edge(Grip g) { RECT c = g.Split.Kids[g.I].Cell; return g.Split.Wide ? c.R : c.B; }
        public bool Drag(Grip g, int edge)   // edge = where child I should end
        {
            Node n = g.Split; if (!Attached(n) || g.I + 1 >= n.Kids.Count) return false; bool w = n.Wide; double total = 0;
            for (int i = 0; i < n.Kids.Count; i++) { RECT c = n.Kids[i].Cell; n.Size[i] = Math.Max(1, w ? c.W : c.H); total += n.Size[i]; }
            double pair = n.Size[g.I] + n.Size[g.I + 1], floor = Math.Min(pair * 0.4, total * 0.1), lo = Math.Max(floor, Least(n.Kids[g.I], w)), hi = pair - Math.Max(floor, Least(n.Kids[g.I + 1], w));
            if (lo > hi) return false; RECT f = n.Kids[g.I].Cell; double v = Math.Max(lo, Math.Min(hi, edge - (w ? f.L : f.T)));
            n.Size[g.I] = v; n.Size[g.I + 1] = pair - v; Put(n, n.Cell); return true;
        }
        public bool Grow(IntPtr h, double by)
        {
            Node n = Find(h); if (n == null || n.Up == null) return false; int i = n.Up.Kids.IndexOf(n); bool last = i == n.Up.Kids.Count - 1;
            var g = new Grip { Split = n.Up, I = last ? i - 1 : i }; int d = (int)((n.Up.Wide ? n.Up.Cell.W : n.Up.Cell.H) * by); return Drag(g, Edge(g) + (last ? -d : d));
        }
        public Node At(int x, int y)   // the window under this point, or the closest one
        {
            Node best = null; double d = double.MaxValue;
            foreach (Node n in Leaves()) { double dx = Math.Max(0, Math.Max(n.Cell.L - x, x - n.Cell.R)), dy = Math.Max(0, Math.Max(n.Cell.T - y, y - n.Cell.B)), q = dx * dx + dy * dy; if (q < d) { d = q; best = n; } }
            return best;
        }
        // The outer quarter of a window means "next to it", the middle "swap". The zone you are in is a little sticky, so the preview never flickers.
        public static Side Zone(RECT c, int x, int y, Side was)
        {
            double fx = c.W < 1 ? 0.5 : (double)(x - c.L) / c.W, fy = c.H < 1 ? 0.5 : (double)(y - c.T) / c.H; var d = new[] { fx, fy, 1 - fx, 1 - fy }; var s = new[] { Side.Left, Side.Top, Side.Right, Side.Bottom };
            int b = 0; for (int i = 0; i < 4; i++) { if (s[i] == was) d[i] -= 0.03; if (d[i] < d[b]) b = i; }
            return d[b] < 0.25 ? s[b] : Side.Swap;
        }
    }

    // Layout of one workspace on one screen.
    public class Desk
    {
        public string Kind; public Tree Tree, Shown;   // Shown differs from Tree only while some app is too big for the chosen layout
        public Desk(string kind) { Kind = Array.IndexOf(Tree.Kinds, kind) < 0 ? "dwindle" : kind; Tree = Shown = new Tree(Base(Kind)); }
        static string Base(string k) { return k == "monocle" ? "dwindle" : k; }
        public Desk Copy() { return new Desk(Kind) { Tree = Tree.Copy(), Shown = null }; }
        public void Adopt() { if (Shown != null && Shown != Tree) Tree = Shown; Shown = Tree; }
        public void Set(string kind)   // choosing the same layout again evens everything out
        {
            if (Array.IndexOf(Tree.Kinds, kind) < 0) return; bool one = Kind == "monocle" || kind == "monocle"; string b = kind == "monocle" ? Tree.Kind : Base(kind);
            if (!one || Tree.Kind != b) { var mins = Tree.Leaves(); Tree = Tree.Build(b, mins.Select(n => n.H), Tree.Area, Tree.Gap); foreach (Node n in mins) { Node x = Tree.Find(n.H); x.MinW = n.MinW; x.MinH = n.MinH; } }
            Kind = kind; Shown = Tree;
        }
        public Dictionary<IntPtr, RECT> Cells(RECT a, int g)
        {
            var o = new Dictionary<IntPtr, RECT>(); Tree.Layout(a, g); Shown = Tree;
            if (Kind == "monocle") { foreach (Node n in Tree.Leaves()) o[n.H] = a; return o; }
            if (!Tree.Fits(a))
            {
                var all = Tree.Leaves();
                foreach (string k in new[] { "columns", "master", "dwindle" })
                {
                    Tree t = Tree.Build(k, all.Select(n => n.H), a, g); foreach (Node n in all) { Node x = t.Find(n.H); x.MinW = n.MinW; x.MinH = n.MinH; }
                    if (!t.Fits(a)) continue; t.Layout(a, g); Shown = t; break;
                }
            }
            foreach (Node n in Shown.Leaves())
            {   // still too small: keep it whole and on its own screen, even if it overlaps
                RECT c = n.Cell; int w = Math.Min(a.W, Math.Max(c.W, n.MinW)), h = Math.Min(a.H, Math.Max(c.H, n.MinH)), x = Math.Max(a.L, Math.Min(a.R - w, c.L)), y = Math.Max(a.T, Math.Min(a.B - h, c.T));
                o[n.H] = new RECT(x, y, x + w, y + h);
            }
            return o;
        }
        // Carries out a drop. The preview runs this on copies, the release on the real thing, so both always agree.
        public static void Drop(Desk from, Desk to, IntPtr h, IntPtr over, Side s, int minW, int minH)
        {
            if (s == Side.Stay) return;
            if (from == to)
            {
                if (s == Side.Fill) return; to.Adopt();
                if (s == Side.Swap) to.Tree.Exchange(h, over); else to.Tree.MoveTo(h, over, s); to.Shown = to.Tree; return;
            }
            to.Adopt(); from.Adopt();
            if (s == Side.Swap)
            {
                Node o = to.Tree.Find(over); int w = o == null ? 0 : o.MinW, t = o == null ? 0 : o.MinH;
                to.Tree.Replace(over, h); from.Tree.Replace(h, over); o = from.Tree.Find(over); if (o != null) { o.MinW = w; o.MinH = t; }
            }
            else { from.Tree.Remove(h, false); if (s == Side.Fill) to.Tree.Insert(h, IntPtr.Zero); else to.Tree.InsertAt(over, h, s); }
            Node n = to.Tree.Find(h); if (n != null) { n.MinW = minW; n.MinH = minH; } to.Shown = to.Tree; from.Shown = from.Tree;
        }
    }

    // Decides what each key press means. Knows nothing about hooks: Held asks for the real key state before this event.
    public class KeyBrain
    {
        public Func<int, bool> Held; public Action<string, int> Do; public Action Mask; public Func<int> Spaces; public Func<bool> Desk = () => false;   // Desk: the bare desktop is in front
        public const uint TapMs = 600; bool press, alone, keyed; uint since; readonly Dictionary<uint, uint> eaten = new Dictionary<uint, uint>();
        public bool WinHeld { get { return Held(0x5B) || Held(0x5C); } }
        public void Reset() { press = alone = keyed = false; eaten.Clear(); }
        public void Mouse() { alone = false; }
        public bool Eaten(uint vk) { return eaten.ContainsKey(vk); }
        public void Eat(uint vk, uint time) { eaten[vk] = time; }
        public bool Key(uint vk, bool down, uint time)   // true = keep this key away from Windows. The Windows key itself always passes, so it can never stick.
        {
            if (vk == 0x5B || vk == 0x5C)
            {
                bool other = Held(vk == 0x5B ? 0x5C : 0x5B);
                if (down)
                {
                    if (Held((int)vk)) return false;   // auto-repeat
                    if (other) { alone = false; return false; }
                    press = true; keyed = false; since = time; alone = !Held(0x10) && !Held(0x11) && !Held(0x12); return false;
                }
                if (!press) return false;
                if (other) { alone = false; if (!keyed) Mask(); return false; }
                press = false; if (keyed) return false;
                if (!Parts.On("search")) return false; Mask(); if (alone && unchecked(time - since) <= TapMs) Do("start", 0);   // the harmless tap keeps Microsoft's Start closed
                return false;
            }
            if (vk == 0xAD && down && WinHeld && !eaten.ContainsKey(vk)) { eaten[vk] = time; keyed = true; Mask(); Do("guide", 0); return true; }   // many laptops send "mute" for F1: Win + F1 is the guide there too
            if (vk == 0xAD && !down && eaten.ContainsKey(vk) && !Parts.On("volume")) return eaten.Remove(vk);
            if (vk >= 0xAD && vk <= 0xAF && Parts.On("volume")) { uint was; bool again = eaten.TryGetValue(vk, out was) && unchecked(time - was) < 1200; if (!down) eaten.Remove(vk); else { eaten[vk] = time; if (vk != 0xAD || !again) Do(vk == 0xAF ? "volup" : vk == 0xAE ? "voldown" : "volmute", 0); } return true; }   // volume keys
            if (!down) return eaten.Remove(vk);
            uint last;
            if (eaten.TryGetValue(vk, out last)) { if (unchecked(time - last) < 1200) { eaten[vk] = time; return true; } eaten.Remove(vk); }   // held down: act once. An old entry means its release got lost (screen locked)
            keyed = true;
            if (vk == 0x1B && !WinHeld && Held(0x11) && Held(0x10) && !Held(0x12) && Parts.On("tasks")) { eaten[vk] = time; Do("tasks", 0); return true; }   // Ctrl+Shift+Esc
            if (vk == 0x1B && !WinHeld && Held(0x11) && !Held(0x10) && !Held(0x12) && Parts.On("search")) { eaten[vk] = time; Do("start", 0); return true; }   // Ctrl+Esc, the old way to Start
            if (vk == 0x73 && !WinHeld && Held(0x12) && !Held(0x11) && !Held(0x10) && Desk()) { eaten[vk] = time; Do("power", 0); return true; }   // Alt+F4 on the desktop: Halo's own choice to shut down
            if (vk == 0x2C && !WinHeld && !Held(0x12) && Parts.On("snip")) { eaten[vk] = time; Do("snip", 0); return true; }   // Print Screen; with Alt or Win it stays with Windows
            if (!WinHeld || !Parts.Key(vk, Held(0x10), Held(0x11)) || !Map(vk, Held(0x10), Held(0x11), Held(0x12))) return false;
            eaten[vk] = time; Mask(); return true;
        }
        bool Map(uint vk, bool shift, bool ctrl, bool alt)
        {
            if (alt) return false;
            if (vk == 0x30 || vk >= 0x31 && vk <= 0x39 && ctrl) return true;   // these belong to the taskbar of Windows, which is not there
            if (vk >= 0x31 && vk <= 0x39) { int n = (int)vk - 0x30; if (n > Spaces()) return true; Do(shift ? "send" : "space", n); return true; }
            if (vk >= 0x25 && vk <= 0x28)
            {
                int d = (int)vk - 0x25;
                if (ctrl && !shift) { Do(d == 0 ? "prev" : d == 2 ? "next" : d == 1 ? "grow" : "shrink", 0); return true; }
                if (!ctrl) { Do(shift ? "swap" : "focus", d); return true; }
                return false;
            }
            if (vk == 0x54 && shift && !ctrl) { Do("tiling", 0); return true; }   // Win+Shift+T
            if (vk == 0x53 && shift && !ctrl) { Do("snip", 0); return true; }   // Win+Shift+S
            if (ctrl && !shift && (vk == 0x44 || vk == 0x73)) { Do(vk == 0x44 ? "next" : "prev", 0); return true; }   // Win+Ctrl+D and F4: Halo has its own workspaces
            if (ctrl && !shift && vk == 0x56) { Do("sounds", 0); return true; }   // Win+Ctrl+V
            if (shift && !ctrl && vk == 0x56) { Do("notify", 0); return true; }   // Win+Shift+V
            if (shift && !ctrl && vk == 0x86) { Do("launcher", 0); return true; }   // the Copilot key
            if (ctrl || shift) return false;
            switch (vk)
            {
                case 0x09: Do("overview", 0); return true;   // Win+Tab
                case 0xBE: case 0xBA: Do("emoji", 0); return true;   // Win+. and Win+;
                case 0x42: Do("tray", 0); return true;       // Win+B
                case 0x20: case 0x53: case 0x43: Do("launcher", 0); return true;   // Win+Space, Win+S, Win+C
                case 0x56: Do("clips", 0); return true;      // Win+V
                case 0x50: Do("project", 0); return true;    // Win+P
                case 0x4B: Do("devices", 0); return true;    // Win+K
                case 0x55: Do("access", 0); return true;     // Win+U
                case 0x13: Do("about", 0); return true;      // Win+Pause
                case 0x70: case 0xBF: Do("guide", 0); return true;   // Win+F1 and Win+/
                case 0x5A: Do("layout", 0); return true;     // Win+Z
                case 0x0D: Do("terminal", 0); return true;   // Win+Enter
                case 0x51: Do("close", 0); return true;      // Win+Q
                case 0x46: Do("max", 0); return true;        // Win+F
                case 0x54: Do("float", 0); return true;      // Win+T
                case 0x4A: Do("layout", 0); return true;     // Win+J
                case 0x57: Do("overview", 0); return true;   // Win+W
                case 0x45: Do("files", 0); return true;      // Win+E
                case 0x49: Do("settings", 0); return true;   // Win+I
                case 0x4E: Do("notify", 0); return true;     // Win+N
                case 0x52: Do("run", 0); return true;        // Win+R
                case 0x58: Do("power", 0); return true;      // Win+X
                case 0x41: Do("quick", 0); return true;      // Win+A
            }
            return false;
        }
    }

    // The light pane that shows where a dragged window will land. Windows draws it (fill, round corners, outline), so gliding costs nothing.
    // Made once on the UI thread, moved by the mover thread; everything below runs inside Mover's lock.
    static class DropPreview
    {
        [DllImport("user32.dll")] static extern bool SetLayeredWindowAttributes(IntPtr h, uint key, byte alpha, uint f);
        [DllImport("gdi32.dll")] static extern IntPtr CreateSolidBrush(uint c);
        [DllImport("user32.dll")] static extern int FillRect(IntPtr dc, ref RECT r, IntPtr brush);
        [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr h, out RECT r);
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct WNDCLASS { public uint Style; public WndProc Proc; public int A, B; public IntPtr Inst, Icon, Cursor, Brush; public string Menu, Name; }
        delegate IntPtr WndProc(IntPtr h, uint m, IntPtr w, IntPtr l);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern ushort RegisterClassW(ref WNDCLASS c);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateWindowExW(uint ex, string c, string t, uint s, int x, int y, int w, int hh, IntPtr p, IntPtr menu, IntPtr inst, IntPtr l);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr DefWindowProcW(IntPtr h, uint m, IntPtr w, IntPtr l);
        [StructLayout(LayoutKind.Sequential)] struct ACCENT { public int State, Flags; public uint Color; public int Anim; }
        [StructLayout(LayoutKind.Sequential)] struct WCA { public int Attr; public IntPtr Data; public int Size; }
        [DllImport("user32.dll")] static extern int SetWindowCompositionAttribute(IntPtr h, ref WCA d);
        const uint SHOW = 0x40, HIDE = 0x80; const double Full = 255; static readonly WndProc proc = Proc;   // kept alive for Windows
        const double Fill = 0.15; static IntPtr h, tint; static uint fill; static readonly Edge l = new Edge(), t = new Edge(), r = new Edge(), b = new Edge(); static readonly TileSpring a = new TileSpring(); static bool shown;
        class Edge { Spring s; public double Goal; public double Pos { get { return s.X; } } public void Jump(double p) { s = new Spring(p); Goal = p; } public void Step(double dt, double w) { s.Go(Goal, w * 0.72, 0.66, dt, 0.3); } public bool Near(double w) { return s.X == Goal && s.V == 0; } }   // lands with a little bounce
        static byte alpha; static RECT last;
        public static IntPtr Handle { get { return h; } }
        public static void Create()   // UI thread
        {
            var c = Ui.Accent; fill = (uint)(c.R | c.G << 8 | c.B << 16); if (h == IntPtr.Zero) { tint = Make(true); h = Make(true); } if (h == IntPtr.Zero || tint == IntPtr.Zero) return; Paint(h, 0, 0); Paint(tint, 255, 1); N.Attr(tint, 34, unchecked((int)0xFFFFFFFE)); N.Attr(tint, 2, 1); foreach (IntPtr x in new[] { h, tint }) N.Attr(x, 33, Themes.Corner);
        }
        static bool known;
        internal static IntPtr Make(bool top)   // a click-through pane without content; Windows draws it
        {
            if (!known) { known = true; var k = new WNDCLASS { Proc = proc, Name = "HaloDropPreview" }; RegisterClassW(ref k); }
            IntPtr n = CreateWindowExW((top ? 0x8u : 0u) | 0x80 | 0x20 | 0x08000000 | 0x80000, "HaloDropPreview", "Halo", 0x80000000, -9000, -9000, 100, 100, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero); if (n == IntPtr.Zero) { Log.Write("light pane could not be made"); return n; }
            N.Attr(n, 33, 2); SetLayeredWindowAttributes(n, 0, 0, 2); return n;
        }
        internal static void Layer(IntPtr w, byte v) { SetLayeredWindowAttributes(w, 0, v, 2); }
        internal static void Paint(IntPtr w, uint a, int state)   // outline in full accent colour, fill the same colour but see-through
        {
            if (w == IntPtr.Zero) return; var c = Ui.Accent; uint col = (uint)(c.R | c.G << 8 | c.B << 16); N.Attr(w, 34, (int)col); var k = new ACCENT { State = state, Color = col | a << 24 }; IntPtr p = Marshal.AllocHGlobal(Marshal.SizeOf(k));
            try { Marshal.StructureToPtr(k, p, false); var d = new WCA { Attr = 19, Data = p, Size = Marshal.SizeOf(k) }; SetWindowCompositionAttribute(w, ref d); } finally { Marshal.FreeHGlobal(p); }
        }
        static IntPtr Proc(IntPtr w, uint m, IntPtr wp, IntPtr lp)
        {
            if (m == 0x14) { RECT c; GetClientRect(w, out c); IntPtr q = CreateSolidBrush(0); FillRect(wp, ref c, q); N.DeleteObject(q); return new IntPtr(1); }
            if (m == 0x84) return new IntPtr(-1);
            return DefWindowProcW(w, m, wp, lp);
        }
        public static void Aim(RECT c)
        {
            if (h == IntPtr.Zero) return;
            l.Jump(c.L); t.Jump(c.T); r.Jump(c.R); b.Jump(c.B); a.Goal = Full; shown = true;   // at its place at once: a pane that grows makes Windows draw all of it again for every picture, and then the window in your hand stutters
            if (Config.Now.AnimationMs == 0) { l.Jump(c.L); t.Jump(c.T); r.Jump(c.R); b.Jump(c.B); a.Jump(Full); }
        }
        public static void Hide() { shown = false; a.Goal = 0; if (Config.Now.AnimationMs == 0) a.Jump(0); }
        public static bool Step(double dt)   // true = still moving
        {
            if (h == IntPtr.Zero || !shown && alpha == 0) return false;
            double w = TileSpring.Speed(Math.Max(60, Config.Now.AnimationMs)); foreach (Edge s in new[] { l, t, r, b }) s.Step(dt, w); a.Step(dt, w);
            bool rest = l.Near(w) && t.Near(w) && r.Near(w) && b.Near(w) && a.Near(w); if (rest) a.Jump(a.Goal);
            byte v = (byte)Math.Max(0, Math.Min(255, Math.Round(a.Pos))); if (v == 0 && !shown) { alpha = 0; a.Jump(0); foreach (IntPtr x in new[] { h, tint }) { SetLayeredWindowAttributes(x, 0, 0, 2); N.SetWindowPos(x, IntPtr.Zero, 0, 0, 0, 0, N.NOSIZE | N.NOMOVE | N.NOZORDER | N.NOACTIVATE | N.ASYNC | HIDE); } return false; }
            var q = new RECT((int)Math.Round(l.Pos), (int)Math.Round(t.Pos), (int)Math.Round(r.Pos), (int)Math.Round(b.Pos));
            if (!q.Same(last) || alpha == 0) foreach (IntPtr x in new[] { tint, h }) N.SetWindowPos(x, new IntPtr(-1), q.L, q.T, Math.Max(1, q.W), Math.Max(1, q.H), N.NOACTIVATE | N.ASYNC | (alpha == 0 ? SHOW : N.NOZORDER));
            if (v != alpha) { SetLayeredWindowAttributes(h, 0, v, 3); Layer(tint, (byte)Math.Round(v * Fill)); } last = q; alpha = v; return !rest;
        }
    }

    // Small panel: pick how windows are arranged on this screen's current workspace.
    public static class LayoutPanel
    {
        static readonly string[] names = { "Side by side", "Main + stack", "Columns", "One at a time" };
        public static void Toggle(Bar b, int anchorX)
        {
            if (!Flyout.Toggle("layout")) return; Tiler t = App.Tiler; var grid = new Grid(); var cards = new List<Action>();
            for (int i = 0; i < 2; i++) { grid.ColumnDefinitions.Add(new ColumnDefinition()); grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); }
            for (int i = 0; i < 4; i++) { Border c = Picture(b.M, Tree.Kinds[i], names[i], cards); Grid.SetColumn(c, i % 2); Grid.SetRow(c, i / 2); c.Margin = new Thickness(i % 2 == 0 ? 0 : 4, 0, i % 2 == 0 ? 4 : 0, 8); grid.Children.Add(c); }
            if (!Config.Now.Tiling) { Free(b, anchorX, t); return; }
            Win w = t.Find(t.Active); if (w != null && (w.Mon != b.M.Handle || w.Parked || w.Min || !w.Tileable)) w = null;
            Action look; var tile = Switch("Tile windows", null, () => Config.Now.Tiling, v => { t.SetTiling(v); Config.Save(); foreach (Action a in cards) a(); }, () => true, out look); cards.Add(look);
            var fl = Switch("Float this window", w == null ? "No window" : Bar.Name(w), () => w != null && w.Floating, v => t.Float(w, v), () => w != null && Config.Now.Tiling && t.Find(w.H) == w, out look); cards.Add(look);
            var save = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) }; save.Tick += delegate { save.Stop(); Config.Save(); };
            var gap = Gap(v => { Config.Now.Gap = v; t.Soon(); save.Stop(); save.Start(); });
            var head = Ui.T("Layout", 15, null, true).At(4, 0, 0, 0); var hint = Ui.T("Win + J", 12, Ui.Dim, false); hint.HorizontalAlignment = HorizontalAlignment.Right;
            var top = new Grid { Margin = new Thickness(0, 0, 4, 10) }; top.Children.Add(head); top.Children.Add(hint);
            var last = Ui.Card(Ui.Col(tile, fl, gap)); last.Padding = new Thickness(4, 6, 4, 6); last.Margin = new Thickness(0);
            var body = Ui.Col(top, grid, last); Action all = delegate { foreach (Action a in cards) a(); };
            t.Changed += all; body.Unloaded += delegate { t.Changed -= all; if (save.IsEnabled) { save.Stop(); Config.Save(); } }; all();
            new Flyout(b.M, "layout", body, 316).Drop(anchorX, b.Under, true);
        }
        // Free windows: click a place and the window you are using goes there.
        static void Free(Bar b, int anchorX, Tiler t)
        {
            Win w = t.Find(t.Active); if (w != null && (w.Parked || w.Min)) w = null; var board = new SnapBoard(b.M.Full.W < b.M.Full.H, 3); board.Pick = z => { if (Flyout.Open != null) Flyout.Open.Shut(); if (w != null) t.Snap(w, b.M, z, true); }; if (w == null) { board.Opacity = 0.4; board.IsHitTestVisible = false; }
            var head = Ui.T("Place window", 15, null, true).At(4, 0, 0, 0); var hint = Ui.T("Win + J", 12, Ui.Dim, false); hint.HorizontalAlignment = HorizontalAlignment.Right; var top = new Grid { Margin = new Thickness(0, 0, 4, 2) }; top.Children.Add(head); top.Children.Add(hint); var name = Ui.T(w == null ? "Open a window first" : Bar.Name(w), 12, Ui.Dim, false).At(4, 0, 4, 2); name.TextTrimming = TextTrimming.CharacterEllipsis;
            Action look; var tile = Switch("Tile windows", null, () => Config.Now.Tiling, v => { t.SetTiling(v); Config.Save(); }, () => true, out look); tile.Margin = new Thickness(0, 6, 0, -4);
            board.Margin = new Thickness(-8, 0, -8, -6); board.HorizontalAlignment = HorizontalAlignment.Center; new Flyout(b.M, "layout", Ui.Col(top, name, board, tile), Math.Max(260, board.Width + 12)).Drop(anchorX, b.Under, true);
        }
        static Border Picture(Mon m, string kind, string name, List<Action> cards)
        {
            const int W = 108, H = 62; var c = new Canvas { Width = W, Height = H }; var parts = new List<Border>(); RECT a = new RECT(0, 0, W, H);
            if (kind == "monocle") for (int i = 2; i >= 0; i--) Part(c, parts, new RECT(i * 6, 10 - i * 5, W - i * 6, H - i * 5), i == 0 ? 1 : 0.35);
            else { Tree t = Tree.Build(kind, Enumerable.Range(1, kind == "columns" ? 3 : 4).Select(i => new IntPtr(i)), a, 4); int i2 = 0; foreach (Node n in t.Leaves()) Part(c, parts, n.Cell, i2++ == 0 ? 1 : 0.55); }
            var text = Ui.T(name, 12.5, null, false).At(0, 8, 0, 0); text.HorizontalAlignment = HorizontalAlignment.Center; var bg = new SolidColorBrush(); var edge = new SolidColorBrush();
            var box = new Border { Child = Ui.Col(c, text), Background = bg, BorderBrush = edge, BorderThickness = new Thickness(1.5), CornerRadius = new CornerRadius(10), Padding = new Thickness(8, 12, 8, 9), Cursor = Cursors.Hand };
            box.ToolTip = "Click again to even out the sizes"; ToolTipService.SetInitialShowDelay(box, 900); bool over = false, first = true;
            Action look = delegate
            {
                bool on = App.Tiler.LayoutOf(m) == kind; Color k = Ui.Accent; int ms = first ? 0 : 160; first = false;
                Fade(bg, on ? Color.FromArgb(44, k.R, k.G, k.B) : Color.FromArgb((byte)(over ? 38 : 16), 255, 255, 255), ms); Fade(edge, on ? k : Color.FromArgb(0, k.R, k.G, k.B), ms);
                Brush f = on ? Ui.AccentB : Ui.White; foreach (Border p in parts) p.Background = f; text.Foreground = on ? Ui.White : Ui.B(200, 255, 255, 255); box.Opacity = Config.Now.Tiling ? 1 : 0.45;
            };
            cards.Add(look); box.MouseEnter += delegate { over = true; look(); }; box.MouseLeave += delegate { over = false; look(); };
            box.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; App.Tiler.SetLayout(m, kind); look(); }; return box;
        }
        static void Part(Canvas c, List<Border> parts, RECT r, double o) { var p = new Border { Width = r.W, Height = r.H, CornerRadius = new CornerRadius(4), Opacity = o * 0.85 }; Canvas.SetLeft(p, r.L); Canvas.SetTop(p, r.T); c.Children.Add(p); parts.Add(p); }
        static void Fade(SolidColorBrush b, Color c, int ms) { if (ms == 0) b.Color = c; else b.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(c, Ui.Ms(ms))); }

        static Brush KnobOn { get { Color c = Ui.Accent; return 0.3 * c.R + 0.59 * c.G + 0.11 * c.B > 150 ? Ui.B(255, 24, 26, 32) : Ui.B(255, 255, 255, 255); } }   // dark knob on a light accent
        static Border Switch(string text, string sub, Func<bool> get, Action<bool> set, Func<bool> can, out Action look)
        {
            var move = new TranslateTransform(get() ? 18 : 2, 0); var knob = new Ellipse { Width = 14, Height = 14, HorizontalAlignment = HorizontalAlignment.Left, RenderTransform = move };
            var track = new Border { Width = 34, Height = 18, CornerRadius = new CornerRadius(9), Child = knob }; DockPanel.SetDock(track, System.Windows.Controls.Dock.Right);
            var p = new DockPanel(); p.Children.Add(track); var label = Ui.Row(Ui.T(text, 13, null, false));
            if (sub != null) { var s = Ui.T(sub, 12, Ui.Dim, false).At(8, 0, 8, 0); s.MaxWidth = 100; label.Children.Add(s); }
            p.Children.Add(label); var b = Ui.Button(p, null, null); b.Padding = new Thickness(8, 7, 8, 7); bool was = get();
            Action draw = delegate
            {
                bool v = get(); track.Background = v ? Ui.AccentB : Ui.Hover; knob.Fill = v ? KnobOn : Brushes.White; b.Opacity = can() ? 1 : 0.4; b.IsHitTestVisible = can();
                if (v != was) { was = v; move.BeginAnimation(TranslateTransform.XProperty, Ui.Ease(v ? 18 : 2, 200)); }
            };
            b.MouseLeftButtonUp += delegate { if (!can()) return; set(!get()); draw(); }; look = draw; draw(); return b;
        }
        static FrameworkElement Gap(Action<int> set)
        {
            const double w = 112, max = 30; var fill = new Border { Background = Ui.AccentB, CornerRadius = new CornerRadius(3), Height = 6, HorizontalAlignment = HorizontalAlignment.Left };
            var knob = new Ellipse { Width = 14, Height = 14, Fill = Brushes.White, HorizontalAlignment = HorizontalAlignment.Left }; var track = new Grid { Width = w, Height = 24, Background = Ui.Clear, Cursor = Cursors.Hand };
            track.Children.Add(new Border { Background = Ui.Hover, CornerRadius = new CornerRadius(3), Height = 6 }); track.Children.Add(fill); track.Children.Add(knob);
            var num = Ui.T("", 12, Ui.Dim, false); num.Width = 40; num.TextAlignment = TextAlignment.Right; int now = -1;
            Action<int> draw = v => { double f = Ui.Clamp(v / max, 0, 1); fill.Width = w * f; knob.Margin = new Thickness((w - 14) * f, 0, 0, 0); num.Text = v + " px"; now = v; }; draw(Config.Now.Gap);
            Action<double> pick = x => { int v = (int)Math.Round(max * Ui.Clamp((x - 7) / (w - 14), 0, 1)); if (v == now) return; draw(v); set(v); };
            track.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { track.CaptureMouse(); pick(e.GetPosition(track).X); }; track.MouseMove += delegate(object s, MouseEventArgs e) { if (track.IsMouseCaptured) pick(e.GetPosition(track).X); };
            track.MouseLeftButtonUp += delegate { track.ReleaseMouseCapture(); }; track.MouseWheel += delegate(object s, MouseWheelEventArgs e) { pick(7 + (w - 14) * (now + Math.Sign(e.Delta)) / max); };
            var row = new DockPanel { Margin = new Thickness(8, 3, 8, 3) }; DockPanel.SetDock(num, System.Windows.Controls.Dock.Right); DockPanel.SetDock(track, System.Windows.Controls.Dock.Right); row.Children.Add(num); row.Children.Add(track); row.Children.Add(Ui.T("Gap", 13, null, false)); return row;
        }
    }
}
