using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Text;

namespace GlideMouse;

internal readonly record struct WheelReport(int Buttons, int Vertical, int Horizontal)
{
    public static bool TryParse(ReadOnlySpan<byte> data, out WheelReport report)
    {
        report = default;
        const int packetSize = 48;
        if (data.Length < packetSize || BitConverter.ToUInt32(data) != 0 ||
           BitConverter.ToUInt32(data[4..]) != packetSize)
            return false;
        int flags = BitConverter.ToUInt16(data[28..]);
        int delta = BitConverter.ToInt16(data[30..]);
        if ((flags & 0xc00) == 0xc00)
            return false;
        report = new(flags & 0x3ff, (flags & 0x400) != 0 ? delta : 0, (flags & 0x800) != 0 ? delta : 0);
        return true;
    }

    public static bool IsTarget(string path)
    {
        // Require the whole Bluetooth hardware ID at a path segment boundary.
        var parts = path.Split('#');
        return parts.Length >= 3 && parts[0].Equals(@"\\?\HID", StringComparison.OrdinalIgnoreCase)
            && (parts[1].Equals(SystemMouse.Hardware, StringComparison.OrdinalIgnoreCase)
              || parts[1].StartsWith(SystemMouse.Hardware + "&Col", StringComparison.OrdinalIgnoreCase));
    }
}

internal sealed class MouseStream : NativeWindow, IDisposable
{
    [StructLayout(LayoutKind.Sequential)]
    struct Registration
    {
        public ushort Page, Usage; public uint Flags; public IntPtr Window;
    }
    [DllImport("user32.dll", SetLastError = true)] static extern bool RegisterRawInputDevices(Registration[] devices, uint count, uint size);
    [DllImport("user32.dll")] static extern uint GetRawInputData(IntPtr data, uint command, [Out] byte[] buf, ref uint size, uint header);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)] static extern uint GetRawInputDeviceInfoW(IntPtr device, uint command, StringBuilder buffer, ref uint size);
    readonly Dictionary<IntPtr, bool> known = new();
    readonly byte[] buf = new byte[128];
    public long Buttons, Vertical, Horizontal;
    public event Action<WheelReport>? Report;
    public event Action? DevicesChanged;

    public MouseStream()
    {
        CreateHandle(new CreateParams { Caption = "GlideMouse device events", Parent = new IntPtr(-3) });
        // INPUTSINK | DEVNOTIFY. Never suppress native mouse or wheel delivery.
        if (!Register(0x2100, Handle))
        {
            var error = new Win32Exception(Marshal.GetLastWin32Error());
            DestroyHandle();
            throw error;
        }
    }
    static bool Register(uint flags, IntPtr hwnd) => RegisterRawInputDevices([new() { Page = 1, Usage = 2, Flags = flags, Window = hwnd }], 1, (uint)Marshal.SizeOf<Registration>());
    [StructLayout(LayoutKind.Sequential)]
    struct Device
    {
        public IntPtr Handle; public uint Type;
    }
    [DllImport("user32.dll")]
    static extern uint GetRawInputDeviceList([Out] Device[]? devices, ref uint count, uint size);
    internal bool TargetPresent()
    {
        uint count = 0, size = (uint)Marshal.SizeOf<Device>();
        if (GetRawInputDeviceList(null, ref count, size) != 0 || count > 4096)
            return false;
        var items = new Device[count];
        uint read = GetRawInputDeviceList(items, ref count, size);
        if (read > items.Length)
            return false;
        for (int i = 0; i < read; i++)
            if (items[i].Type == 0 && Match(items[i].Handle))
                return true;
        return false;
    }
    bool Match(IntPtr h)
    {
        if (h == IntPtr.Zero)
            return false;
        if (known.TryGetValue(h, out bool match))
            return match;
        uint size = 1024;
        var path = new StringBuilder(1024);
        if (GetRawInputDeviceInfoW(h, 0x20000007, path, ref size) == uint.MaxValue)
            return false;
        return known[h] = WheelReport.IsTarget(path.ToString());
    }
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0xFE)
        {
            known.Clear();
            DevicesChanged?.Invoke();
        }
        if (m.Msg == 0xff)
        {
            uint size = (uint)buf.Length;
            var len = GetRawInputData(m.LParam, 0x10000003, buf, ref size, 24);
            if (len <= buf.Length && WheelReport.TryParse(buf.AsSpan(0, (int)len), out var r)
                && r != default && Match(new IntPtr(BitConverter.ToInt64(buf, 8))))
            {
                if (r.Buttons != 0)
                    Buttons++;
                if (r.Vertical != 0)
                    Vertical++;
                if (r.Horizontal != 0)
                    Horizontal++;
                Report?.Invoke(r);
            }
        }
        base.WndProc(ref m);
    }
    public override string ToString() => $"Buttons {Buttons}   Vertical {Vertical}   Horizontal {Horizontal}";
    public void Dispose()
    {
        if (Handle == 0)
            return;
        Register(1, 0);
        DestroyHandle();
    }
}
