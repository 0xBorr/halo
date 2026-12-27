using System; using System.Collections.Generic; using System.Threading; using System.Windows;
namespace Halo
{
    static partial class SetPages
    {
        // Settings > Lock screen: everything about locking in one place.
        public static void LockPage(SetPage p)
        {
            Action save = p.View.Save; p.Section("Lock screen"); int[] idle = { 0, 5, 10, 15, 30, 60 };
            p.Card(p.Switch("\uE72E", "Living lock screen", "Clock, weather and music. It stays until you press a key or click. Your PIN is asked by Windows either way", () => K.LockShow, v => { K.LockShow = v; save(); LockShow.Apply(); if (v) LockArt.Prepare(); }),
                new SetLine("\uE916", "Start by itself", "After nobody touched the PC. Films and games hold it back", new SetDrop(new[] { "Never", "5 minutes", "10 minutes", "15 minutes", "30 minutes", "1 hour" }, Math.Max(0, Array.IndexOf(idle, K.LockIdle)), n => { K.LockIdle = idle[n]; save(); if (K.LockShow) LockShow.Apply(); })),
                new SetLine("\uE7B3", "Lock now", "Win + L locks at once too, with the picture of the sign-in screen below", SetTap.Button("Lock", LockShow.Lock, 0)));
            p.Section("What it shows"); var l = new List<UIElement>(); string[] ids = { "greeting", "weather", "hours", "music", "battery", "seconds", "stars", "light", "status" }, icons = { "\uE77B", "\uE753", "\uE916", "\uE8D6", "\uE83F", "\uE917", "\uE734", "\uE706", "\uE950" };
            for (int i = 0; i < ids.Length; i++) { string id = ids[i]; int a = Array.IndexOf(LockShow.Parts, id), b = Array.IndexOf(LockShow.More, id); l.Add(p.Switch(icons[i], a >= 0 ? LockShow.Names[a] : LockShow.MoreNames[b], id == "battery" ? "Only on a laptop" : id == "music" ? "With buttons for the previous and next song" : null, () => LockShow.Has(id), v => { LockShow.Set(id, v); save(); })); } p.Card(l.ToArray());
            SignInFeed.Card(p); SetLine pic = null; pic = new SetLine("\uE790", "Halo picture at the PIN box", "Also on the lock screen of Windows. It follows the light outside; your old picture is kept", new SetToggle(() => K.LockMore.Picture, v =>
            {
                K.LockMore.Picture = v; save(); if (App.Preview) return; pic.Say("One moment\u2026"); ThreadPool.QueueUserWorkItem(delegate { string s = v ? LockPicture.Take() : LockPicture.Give(); p.Dispatcher.BeginInvoke(new Action(delegate { if (!p.Dead) pic.Say(s != "" ? s : v ? "Halo\u2019s picture is there" : "Your old picture is back"); })); });
            })); p.Card(pic);
        }
    }
}
