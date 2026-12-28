using System;
using System.Collections.Generic;

namespace HaloSignIn
{
    enum Start { Running, NotReady, Failed }
    interface IPicture { bool Alive { get; } int Code { get; } bool Beat(); void Kill(); }
    interface IWorld
    {
        int Console();              // the session on the screens, -1 = none yet
        bool SignIn(int session);   // is it locked, or is nobody signed in there?
        bool Allowed();             // no Safe Mode, no switch-off file
        IPicture Launch(int session, out Start result);
        void Say(string s);
    }

    // When is there a picture, and is it well? Knows nothing of Windows, so it can be tested. Called from one place at a time.
    sealed class Keeper
    {
        public const int Most = 2, Silent = 4, Born = 20, Patience = 12;   // failures per boot; ticks of half a second: without an answer, before the first answer; tries while Windows is not ready
        readonly IWorld w; readonly Dictionary<int, bool> told = new Dictionary<int, bool>(); IPicture p; int session = -1, quiet, wait, tries; bool alive;
        public int Failures; public bool Running { get { return p != null; } }
        public Keeper(IWorld world) { w = world; }

        // What Windows says about a session. true: sign-in or lock screen; false: somebody works there; null: look again.
        public void Heard(int s, bool? locked) { if (locked.HasValue) told[s] = locked.Value; else told.Remove(s); tries = 0; wait = 0; Look(); }
        bool Wanted(int s) { bool b; return s > 0 && Failures < Most && w.Allowed() && (told.TryGetValue(s, out b) ? b : w.SignIn(s)); }

        // Returns true while it wants to be called again in half a second.
        public bool Look()
        {
            int s = w.Console(); bool want = Wanted(s); if (p != null && (!want || s != session)) Stop();
            if (!want || p != null) return p != null; if (wait > 0) { wait--; return true; }
            Start r; IPicture x = null; try { x = w.Launch(s, out r); } catch (Exception e) { w.Say("start: " + e.Message); r = Start.Failed; }
            if (r == Start.Running && x != null) { p = x; session = s; quiet = 0; alive = false; return true; } return Missed(r == Start.NotReady, "could not start");
        }
        public bool Tick()
        {
            if (p != null)
            {
                if (!p.Alive) { int c = p.Code; bool early = !alive && (c == Display_NoGraphics || c == Display_NoDesktop || c == unchecked((int)0xC0000142)); Drop(); if (!Missed(early, "ended by itself, code " + c)) return false; }
                else if (p.Beat()) { quiet = 0; alive = true; }
                else if (++quiet >= (alive ? Silent : Born)) { Stop(); if (!Missed(false, "did not answer")) return false; }
            }
            return Look();
        }
        const int Display_NoGraphics = 10, Display_NoDesktop = 11;
        // Shortly after the start Windows may not be ready yet; that is no failure, but it is not tried for ever either.
        bool Missed(bool early, string why)
        {
            if (early && ++tries <= Patience) { wait = 2; return true; }
            Failures++; w.Say("picture " + why + " (" + Failures + " of " + Most + ")" + (Failures >= Most ? "; Windows' own sign-in until the next start" : "")); wait = 2; return Failures < Most;
        }
        void Drop() { IPicture x = p; p = null; if (x != null) try { x.Kill(); } catch (Exception e) { w.Say("stop: " + e.Message); } }
        public void Stop() { Drop(); session = -1; }
    }
}
