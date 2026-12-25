using System;
using System.Linq;
using System.Buffers.Binary;

namespace GlideMouse;

public readonly record struct Touch(int Id, int X, int Y);
public record Frame(long Time, int Buttons, int Dx, int Dy, Touch[] Fingers, bool Lifted = false)
{
    public static Frame? Parse(ReadOnlySpan<byte> b, long time)
    {
        if (b.Length < 8 || b[0] != 0x12 || (b.Length != 8 && (b.Length < 14 || (b.Length - 14) % 8 != 0 || b.Length > 126)))
            return null;
        Span<Touch> points = stackalloc Touch[14];
        int n = 0, seen = 0;
        for (int i = 14; i < b.Length; i += 8)
        {
            var t = b.Slice(i, 8);
            if ((t[7] & 240) is not (48 or 64))
                continue;
            int id = (t[5] >> 6) | ((t[6] & 3) << 2);
            if ((seen & (1 << id)) != 0)
                return null;
            seen |= 1 << id;
            int x = t[0] + ((t[1] & 15) << 8), y = (t[1] >> 4) + (t[2] << 4);
            points[n++] = new(id, x >= 2048 ? x - 4096 : x, y >= 2048 ? y - 4096 : y);
        }
        return new(time, b[1] & 3, BinaryPrimitives.ReadInt16LittleEndian(b[2..]), BinaryPrimitives.ReadInt16LittleEndian(b[4..]), points[..n].ToArray());
    }
}

public enum Command
{
    Back, Forward, PrevDesk, NextDesk, TaskView, Desktop, Wheel, Horizontal, LeftDown, LeftUp, RightDown, RightUp, MiddleDown, MiddleUp
}
public class Gestures(Action<Command, int> emit)
{
    int count, peak, ids, ox, oy, px, py, drift, held, axis;
    bool blocked, scrolling, dragging, physical;
    long start, prev, lastTap = -10000, lastSwipe = -10000, coast;
    double rx, ry, vx, vy;
    public bool NeedsTick => coast != 0 || count > 0 || held != 0; public void Reset()
    {
        Hold(0);
        count = peak = ids = drift = axis = 0;
        blocked = scrolling = dragging = physical = false;
        lastTap = lastSwipe = -10000;
        vx = vy = rx = ry = 0;
        coast = 0;
        prev = 0;
    }
    void Fire(Command c) => emit(c, 0);
    void Hold(int buttons)
    {
        int changed = buttons ^ held;
        for (int i = 0; i < 3; i++)
            if (((changed >> i) & 1) != 0)
                Fire((Command)((int)Command.LeftDown + 2 * i + (((buttons >> i) & 1) == 0 ? 1 : 0)));
        held = buttons;
    }
    void Click(Tap action)
    {
        switch (action)
        {
            case Tap.Middle:
                Hold(4);
                Hold(0);
                break;
            case Tap.Left:
                Hold(1);
                Hold(0);
                break;
            case Tap.Right:
                Hold(2);
                Hold(0);
                break;
            case Tap.Back:
                Fire(Command.Back);
                break;
            case Tap.Forward:
                Fire(Command.Forward);
                break;
            case Tap.TaskView:
                Fire(Command.TaskView);
                break;
            case Tap.Desktop:
                Fire(Command.Desktop);
                break;
        }
    }
    void Wheel(double dx, double dy, bool smooth)
    {
        int step = smooth ? 1 : 120;
        rx += dx;
        ry += dy;
        int x = (int)(rx / step) * step, y = (int)(ry / step) * step;
        rx -= x;
        ry -= y;
        if (x != 0)
            emit(Command.Horizontal, x);
        if (y != 0)
            emit(Command.Wheel, y);
    }
    public void Tick(long now, Profile p)
    {
        if ((count > 0 || held != 0) && now - prev > 1500)
        {
            Reset();
            return;
        }
        if (coast == 0 || now <= coast)
            return;
        var ms = Math.Min(50, now - coast);
        double decay = Math.Exp(-ms / 165.0);
        Wheel(vx * 165 * (1 - decay), vy * 165 * (1 - decay), p.Smooth);
        vx *= decay;
        vy *= decay;
        coast = now;
        if (Math.Abs(vx) + Math.Abs(vy) < 0.035)
            coast = 0;
    }
    public void Feed(Frame f, Profile p)
    {
        if (f.Lifted && p.IgnoreLift)
        {
            Reset();
            return;
        }
        long now = f.Time;
        if (now < prev || now - prev > 1500)
            Reset();
        long dt = Math.Max(1, now - prev);
        prev = now;
        int n = 0, x = 0, y = 0, mask = 0, min = 2048, max = -2048;
        int edge = f.Fingers.Length > 1 ? Math.Min(80, p.Edge) : p.Edge;
        foreach (var t in f.Fingers)
        {
            if (t.X < -1100 + edge || t.X > 1258 - edge || t.Y < -2047 + p.Bottom)
                continue;
            x += t.X;
            y += t.Y;
            n++;
            mask |= 1 << t.Id;
            min = Math.Min(min, t.X);
            max = Math.Max(max, t.X);
        }
        if (n > 0)
        {
            x /= n;
            y /= n;
            coast = 0;
        }
        else if (coast != 0 && f.Buttons == 0)
            Tick(now, p);
        bool move = Math.Abs(f.Dx) + Math.Abs(f.Dy) > 2;
        if (move && p.StopOnMove)
        {
            coast = 0;
            if (n != 0 || count != 0)
                blocked = true;
        }
        if (f.Buttons != 0)
        {
            blocked = true;
            coast = 0;
            lastTap = -10000;
            if (dragging)
            {
                Hold(0);
                dragging = false;
            }
            if (!physical && p.Remap)
            {
                bool middle = p.Middle switch
                {
                    ClickMode.Center => n == 1 && Math.Abs(x - 79) <= 409,
                    ClickMode.Two => n == 2,
                    ClickMode.Wide => n == 2 && max - min >= 1228,
                    ClickMode.Three => n == 3,
                    _ => false
                };
                int buttons = p.Both && n == 2 ? 3 : middle ? 4 : f.Buttons;
                Hold(p.Swap && buttons is 1 or 2 ? 3 - buttons : buttons);
            }
            physical = true;
        }
        else if (physical)
        {
            physical = false;
            Hold(0);
        }
        if (n == 0)
        {
            if (dragging)
            {
                Hold(0);
                dragging = false;
            }
            if (count > 0 && !blocked && !physical)
            {
                if (scrolling && p.Smooth && p.Inertia && dt <= 70 && Math.Abs(vx) + Math.Abs(vy) > .12)
                    coast = now;
                else if (!scrolling && now - start <= p.TapTime && drift <= p.Drift)
                {
                    Tap tap = peak switch
                    {
                        1 when p.Single && oy >= 1589 - p.TopArea => ox < -330 ? p.TapLeft : ox > 488 ? p.TapRight : p.TapCenter,
                        2 => p.Two,
                        3 => p.Three,
                        _ => Tap.Off
                    };
                    Click(tap);
                    lastTap = tap == Tap.Left && peak == 1 ? now : -10000;
                }
            }
            count = peak = ids = drift = axis = 0;
            blocked = physical;
            scrolling = false;
            return;
        }
        if (count == 0)
        {
            start = now;
            vx = vy = rx = ry = 0;
            if (p.Drag && n == 1 && now - lastTap is >= 50 and <= 240 && !blocked)
            {
                dragging = blocked = true;
                Hold(1);
                lastTap = -10000;
            }
        }
        if (mask != ids)
        {
            if (scrolling || n > 3 || (count > 0 && n == count))
                blocked = true;
            peak = Math.Max(peak, n);
            count = n;
            ids = mask;
            ox = px = x;
            oy = py = y;
            return;
        }
        if (blocked || n < peak)
            return;
        int dx = x - ox, dy = y - oy;
        int ax = Math.Abs(dx), ay = Math.Abs(dy);
        drift = Math.Max(drift, Math.Max(ax, ay));
        long age = now - start;
        if (!scrolling && age <= 155 && now - lastSwipe >= 300)
        {
            Command? swipe = null;
            if (n == 1 && ax >= p.Sense * 3 && ax > ay * 2 && (dx < 0 ? p.Left : p.Right))
                swipe = (dx < 0) ^ p.ReverseNav ? Command.Back : Command.Forward;
            if (n == 2 && ax >= p.SenseTwo * 4 && ax > ay * 1.5 && (dx < 0 ? p.DesksLeft : p.DesksRight))
                swipe = (dx < 0) ^ p.ReverseDesks ? Command.PrevDesk : Command.NextDesk;
            if (n == 2 && ay >= p.SenseVertical * 4 && ay > ax * 1.5 && (dy > 0 ? p.Up : p.Down))
                swipe = dy > 0 ? Command.TaskView : Command.Desktop;
            if (swipe.HasValue)
            {
                Fire(swipe.Value);
                blocked = true;
                lastSwipe = now;
                return;
            }
        }
        if (!p.Scroll || n > 2 || (p.ScrollFingers != 0 && n != p.ScrollFingers))
            return;
        if (!scrolling)
        {
            bool couldSwipe = ax > ay ? (n == 1 ? (dx < 0 ? p.Left : p.Right) : (dx < 0 ? p.DesksLeft : p.DesksRight)) : n == 2 && (dy > 0 ? p.Up : p.Down);
            if (drift < 32 || (age < 95 && couldSwipe))
                return;
            if (ax > ay && p.VerticalOnly)
                return;
            axis = ax > ay ? 1 : 2;
            scrolling = true;
            dt = Math.Max(1, age);
        }
        double sx = x - px, sy = y - py;
        px = x;
        py = y;
        if (p.VerticalOnly || (p.AxisLock && axis == 2))
            sx = 0;
        if (p.AxisLock && axis == 1)
            sy = 0;
        double scale = (.12 + .007 * p.Speed) * (p.Accel ? 1 + Math.Min(1.8, (Math.Abs(sx) + Math.Abs(sy)) / dt / 8) * p.Acceleration / 5.0 : 1);
        sx *= scale * (p.ReverseX ? -1 : 1);
        sy *= scale * (p.ReverseY ? -1 : 1);
        vx = .55 * vx + .45 * sx / dt;
        vy = .55 * vy + .45 * sy / dt;
        Wheel(sx, sy, p.Smooth);
    }
}
