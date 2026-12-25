using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.Json;

using Microsoft.Win32;

namespace GlideMouse;

public enum ClickMode
{
    Off, Center, Two, Wide, Three
}
public enum Tap
{
    Off, Left, Right, Middle, Back, Forward, TaskView, Desktop
}
public sealed record Profile
{
    public bool IgnoreLift { get; set; } = true;
    public bool SecondaryClick { get; set; } = true;
    public int Acceleration { get; set; } = 5;
    public int SwipeSteps { get; set; } = 4;
    public int DeskSteps { get; set; } = 4;
    public bool DesktopMode
    {
        get; set;
    }
    public int ShellColor
    {
        get; set;
    }
    public bool Scroll { get; set; } = true;
    public bool Smooth
    {
        get; set;
    }
    public bool Inertia { get; set; } = true;
    public bool Accel { get; set; } = true;
    public bool ReverseY { get; set; } = true;
    public bool ReverseX { get; set; } = true;
    public bool AxisLock { get; set; } = true;
    public bool VerticalOnly { get; set; } = true;
    public bool StopOnMove
    {
        get; set;
    }
    public int Speed { get; set; } = 60;
    public int ScrollFingers
    {
        get; set;
    }
    public int Pointer { get; set; } = 100;
    public bool Swap
    {
        get; set;
    }
    public bool Both
    {
        get; set;
    }
    public ClickMode Middle
    {
        get; set;
    }
    public bool Left { get; set; } = true;
    public bool Right { get; set; } = true;
    public bool ReverseNav { get; set; } = true;
    public bool DesksLeft { get; set; } = true;
    public bool DesksRight { get; set; } = true;
    public bool ReverseDesks
    {
        get; set;
    }
    public bool Up
    {
        get; set;
    }
    public bool Down
    {
        get; set;
    }
    public int Sense { get; set; } = 75;
    public int SenseTwo { get; set; } = 35;
    public int SenseVertical { get; set; } = 40;
    public bool Single
    {
        get; set;
    }
    public Tap TapLeft { get; set; } = Tap.Left;
    public Tap TapCenter
    {
        get; set;
    }
    public Tap TapRight { get; set; } = Tap.Right;
    public Tap Two
    {
        get; set;
    }
    public Tap Three
    {
        get; set;
    }
    public bool Drag
    {
        get; set;
    }
    public int TapTime { get; set; } = 200;
    public int Drift { get; set; } = 80;
    public int Edge { get; set; } = 150;
    public int Bottom { get; set; } = 900;
    public int TopArea { get; set; } = 1600;
    public bool Tray { get; set; } = true;
    public bool Remap => Both || Middle != ClickMode.Off;
    public static string Folder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GlideMouse");
    public static string PathFor(int year) => Path.Combine(Folder, year switch { 2009 => "mouse-2009.json", 2015 => "settings.json", 2024 => "mouse-2024.json", _ => throw new ArgumentOutOfRangeException(nameof(year)) });
    public void Save(int year = 2015) => ProfileStore.Write(PathFor(year), this);
    public static Profile Load(int year = 2015) => ProfileStore.Read(PathFor(year));

    public Profile Clamp()
    {
        Acceleration = Math.Clamp(Acceleration, 0, 10);
        SwipeSteps = Math.Clamp(SwipeSteps, 1, 10);
        DeskSteps = Math.Clamp(DeskSteps, 1, 10);
        Speed = Math.Clamp(Speed, 1, 100);
        ScrollFingers = Math.Clamp(ScrollFingers, 0, 2);
        Pointer = Math.Clamp(Pointer, 25, 200);
        Sense = Math.Clamp(Sense, 25, 250);
        SenseTwo = Math.Clamp(SenseTwo, 20, 200);
        SenseVertical = Math.Clamp(SenseVertical, 20, 200);
        Edge = Math.Clamp(Edge, 0, 600);
        Bottom = Math.Clamp(Bottom, 0, 1800);
        TopArea = Math.Clamp(TopArea, 500, 3700);
        TapTime = Math.Clamp(TapTime, 80, 450);
        Drift = Math.Clamp(Drift, 20, 250);
        ShellColor = Math.Clamp(ShellColor, 0, 3);
        if (!Enum.IsDefined(TapLeft))
            TapLeft = Tap.Off;
        if (!Enum.IsDefined(TapCenter))
            TapCenter = Tap.Off;
        if (!Enum.IsDefined(TapRight))
            TapRight = Tap.Off;
        if (!Enum.IsDefined(Two))
            Two = Tap.Off;
        if (!Enum.IsDefined(Three))
            Three = Tap.Off;
        if (!Enum.IsDefined(Middle))
            Middle = ClickMode.Off;
        return this;
    }
    const string Root = @"Software\MagicUtilities\MagicMouse\Devices";
    static string? Key()
    {
        using var root = Registry.CurrentUser.OpenSubKey(Root);
        var names = root?.GetSubKeyNames().Where(s => s.StartsWith("dtMM2-") || s.StartsWith("dtMM3-")).ToArray();
        return names?.Length == 1 ? Root + @"\" + names[0] : null;
    }
    static readonly Dictionary<string, string> Fields = new(){
        {nameof(Scroll),"usScrolling"},{nameof(Smooth),"usScrollingSmooth"},{nameof(Accel),"usScrollAccelerated"},
        {nameof(ReverseY),"usScrollingInverseVerti"},{nameof(ReverseX),"usScrollingInverseHori"},
        {nameof(AxisLock),"usScrollOrthogonalOnly"},{nameof(VerticalOnly),"usScrollingNoHorizontal"},
        {nameof(StopOnMove),"usScrollStopOnMouseMove"},{nameof(Speed),"usScrollSpeed"},
        {nameof(ScrollFingers),"usScrollFingers"},{nameof(Swap),"usSwapLeftRightButtons"},
        {nameof(Left),"usSwipeNavigateLeft"},{nameof(Right),"usSwipeNavigateRight"},{nameof(ReverseNav),"usSwapNavigate"},
        {nameof(DesksLeft),"m2SwipeLeft"},{nameof(DesksRight),"m2SwipeRight"},{nameof(Up),"m2SwipeUp"},{nameof(Down),"m2SwipeDown"},
        {nameof(Both),"usSimultaneousPrimaryAndSecondaryClicks"},{nameof(Single),"m1TapToClick"},
        {nameof(Drag),"m1DoubleTapDrag"},{nameof(Sense),"esSwipeHoriOffset"},{nameof(SenseTwo),"esSwipe2HoriOffset"},
        {nameof(SenseVertical),"esSwipe2VertiOffset"},{nameof(TapTime),"esTapDelay"},{nameof(Drift),"esTapOffsetAllowed"},
        {nameof(Edge),"esIgnoreSideTouchesLeft"},{nameof(Bottom),"esIgnoreBottomTouches"},{nameof(TopArea),"esTapToClickFromTop"},
        {nameof(ReverseDesks),"dasSwapDesktopNavigationDirection"}
    };
    static string Group(string name) => name.StartsWith("es") ? "EngineSettings" : name.StartsWith("das") ? "DeviceAppSettings" : "UserSettings";
    public static Profile? Import()
    {
        if (Key() is not string path)
            return null;
        using var root = Registry.CurrentUser.OpenSubKey(path);
        if (root == null)
            return null;
        var p = new Profile();
        foreach (var field in Fields)
        {
            using var key = root.OpenSubKey(Group(field.Value));
            if (key?.GetValue(field.Value) is int v)
            {
                var prop = typeof(Profile).GetProperty(field.Key)!;
                prop.SetValue(p, prop.PropertyType == typeof(bool) ? (object)(v != 0) : v);
            }
        }
        using var user = root.OpenSubKey("UserSettings");
        int Read(string n) => user?.GetValue(n) is int i ? i : 0;
        Tap GetTap(string n) => Read(n) == 0 ? Tap.Off : Read(n + "Kind") switch
        {
            0 => Tap.Left,
            1 => Tap.Right,
            3 => Tap.Middle,
            _ => Tap.Off
        };
        if (Read("usMiddleClick") != 0)
            p.Middle = (ClickMode)(1 + Read("usMiddleClickKind"));
        p.TapLeft = GetTap("m1TapToClickLeft");
        p.TapCenter = GetTap("m1TapToClickMiddle");
        p.TapRight = GetTap("m1TapToClickRight");
        p.Two = GetTap("m2TapToClick");
        p.Three = GetTap("m3TapToClick");
        return p.Clamp();
    }

}

internal static class ProfileStore
{
    static readonly JsonSerializerOptions Options = new() { WriteIndented = true, IgnoreReadOnlyProperties = true };
    const int MaxBytes = 64 * 1024;

    static Profile? TryRead(string path)
    {
        try
        {
            using var input = File.OpenRead(path);
            if (input.Length > MaxBytes)
                return null;
            return JsonSerializer.Deserialize<Profile>(input, Options)?.Clamp();
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    public static Profile Read(string path) => TryRead(path) ?? TryRead(path + ".bak") ?? new Profile();

    public static void Write(string path, Profile profile)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                JsonSerializer.Serialize(output, profile, Options);
                output.Flush(true);
            }
            if (!File.Exists(path))
                File.Move(temporary, path);
            else
            {
                // Never replace the last readable backup with a broken primary file.
                string? backup = TryRead(path) == null ? null : path + ".bak";
                File.Replace(temporary, path, backup);
            }
        }
        finally
        {
            if (File.Exists(temporary))
                File.Delete(temporary);
        }
    }
}
