using System;
namespace GlideMouse;

// The Apple driver supplies wheel deltas, not individual contacts.
// Keep each burst on one axis and emit at most one command until the next pause.
public sealed class Navigation
{
    const int QuietMs = 230, WindowMs = 175, CooldownMs = 350;
    long last = -10000, first = -10000, lastAction = -10000;
    int sum;
    bool verticalBurst, consumed, alternate;
    public Command? Feed(long time, int vertical, int horizontal, Profile p, bool alternative = false)
    {
        if (vertical == 0 && horizontal == 0)
            return null;
        if (time < last || time - last > QuietMs)
        {
            first = time;
            sum = 0;
            verticalBurst = vertical != 0;
            consumed = false;
            alternate = alternative;
        }
        last = time;
        if (alternate != alternative || verticalBurst != (vertical != 0))
            consumed = true;
        if (consumed || time - lastAction < CooldownMs)
            return null;
        if (verticalBurst)
        {
            if (!alternative || !(vertical > 0 ? p.Up : p.Down))
                return null;
            lastAction = time;
            consumed = true;
            return vertical > 0 ? Command.TaskView : Command.Desktop;
        }
        if (time - first > WindowMs || Math.Sign(horizontal) != Math.Sign(sum))
        {
            sum = 0;
            first = time;
        }
        // A WM_INPUT wheel delta is a signed 16-bit quantity.
        sum += Math.Clamp(horizontal, short.MinValue, short.MaxValue);
        bool desktop = alternative ^ p.DesktopMode;
        int threshold = desktop ? p.DeskSteps : p.SwipeSteps;
        if (Math.Abs(sum) < 120 * Math.Clamp(threshold, 1, 10))
            return null;
        consumed = true;
        bool left = sum < 0;
        if (desktop && !(left ? p.DesksLeft : p.DesksRight))
            return null;
        if (!desktop && !(left ? p.Left : p.Right))
            return null;
        lastAction = time;
        return desktop ? ((left ^ p.ReverseDesks) ? Command.PrevDesk : Command.NextDesk)
                       : ((left ^ p.ReverseNav) ? Command.Back : Command.Forward);
    }
}
