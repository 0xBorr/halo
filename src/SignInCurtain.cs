using System;

namespace HaloSignIn
{
    // Decides when the picture is up. It knows only the moment of the last input, where the pointer is, and that a button went down on the picture: never which key.
    // Moving the mouse does nothing: only a key, a click or a touch takes the picture away.
    sealed class Curtain
    {
        public enum State { Waiting, Shown, Leaving, Gone }
        public const int Leave = 340, Grace = 1200, Back = 60000, Settle = 80, Few = 4;
        public State Now = State.Waiting; public long Since; public bool Up { get { return Now == State.Shown || Now == State.Leaving; } }
        bool was, first = true, press, moved; uint seen, last; int px, py, many, steps; readonly bool skip;

        // skip: the user has just left Halo's lock screen with a key, so the PIN box is wanted at once.
        public Curtain(bool skip) { this.skip = skip; }
        public Curtain() { }
        public void Press() { press = true; }   // a click or a touch on the picture

        // now and input are both milliseconds of the Windows tick counter. active: this desktop is the one in front.
        public State Step(uint now, uint input, int x, int y, bool active)
        {
            bool hit = press; press = false; if (!active) { was = false; first = false; if (Up) Set(State.Gone, now); return Now; }   // something else is in front: nothing to cover
            if (!was)
            {
                // At a start there is nothing in front of us, so show. If the Windows picture was just taken away by a key, the PIN box is wanted: stay away.
                was = true; if (skip && first || !first && now - input <= 3000) { seen = input; Set(State.Gone, now); } else Show(now, input, x, y); first = false; return Now;
            }
            uint age = now - (uint)Since;
            if (Now == State.Shown)
            {
                if (age < Grace) { Quiet(input, x, y); return Now; }   // the release of the key that locked the PC
                if (hit) { seen = input; Set(State.Leaving, now); return Now; }
                bool here = x == px && y == py; px = x; py = y; if (!here) moved = true;
                // A mouse sends a message at every look, also when the pointer is stuck at the edge of the screen. A key gives one or two, and fast typing leaves gaps.
                if (many > 0) steps++; if (input != seen) { seen = input; last = now; many++; if (many == 1) steps = 1; if (!moved && many >= 3 && many * 10 < steps * 7) Set(State.Leaving, now); return Now; }
                if (many == 0 || now - last < Settle) return Now; bool key = !moved && many <= Few; many = 0; moved = false; if (key) Set(State.Leaving, now);
            }
            else if (Now == State.Leaving) { if (age >= Leave) Set(State.Gone, now); }
            else if (now - input >= Back && now - input < 0x80000000) Show(now, input, x, y);
            return Now;
        }
        void Quiet(uint input, int x, int y) { seen = input; px = x; py = y; many = steps = 0; moved = false; }
        void Show(uint now, uint input, int x, int y) { Quiet(input, x, y); Set(State.Shown, now); }
        void Set(State s, uint now) { Now = s; Since = now; }
    }
}
