using System;
using System.Linq;
using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32;


namespace GlideMouse;

internal static class SystemMouse
{
    [DllImport("user32.dll", SetLastError = true, EntryPoint = "SystemParametersInfoW")]
    static extern bool Query(uint action, uint param, out int value, uint flags);
    [DllImport("user32.dll", SetLastError = true, EntryPoint = "SystemParametersInfoW")]
    static extern bool Set(uint action, uint param, nint value, uint flags);
    public static int Speed => Query(0x70, 0, out int speed, 0) ? speed : 10;
    public static int Lines => Query(0x68, 0, out int lines, 0) ? lines : 3;
    public static void SetSpeed(int value)
    {
        if (!Set(0x71, 0, Math.Clamp(value, 1, 20), 3))
            throw new Win32Exception();
    }
    public static void SetLines(int value)
    {
        if (!Set(0x69, WheelPolicy.LinesToWrite(value), 0, 3))
            throw new Win32Exception();
    }
    public static void Swap(bool swap)
    {
        if (!Set(0x21, swap ? 1u : 0u, 0, 3))
            throw new Win32Exception();
    }
    const string Apple = @"Software\Apple Inc.\Mouse";
    public static bool Secondary
    {
        get => Registry.GetValue(@"HKEY_CURRENT_USER\" + Apple, "EnableTwoButtonClick", 0) is int v && v != 0;
        set
        {
            using var key = Registry.CurrentUser.CreateSubKey(Apple);
            key.SetValue("EnableTwoButtonClick", value ? 1 : 0, RegistryValueKind.DWord);
        }
    }
    public const string Hardware = "{00001124-0000-1000-8000-00805f9b34fb}_VID&0001004C_PID&0269";
    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    static extern uint CM_Locate_DevNodeW(out uint node, string id, uint flags);

    public static (string Name, string Driver, string Version, bool Apple) Identify()
    {
        const string root = @"SYSTEM\CurrentControlSet\Enum\BTHENUM";
        using var bth = Registry.LocalMachine.OpenSubKey(root);
        string name = "Magic Mouse 2", driver = "Windows HID", version = "";
        using var cls = bth?.OpenSubKey(Hardware);
        if (cls != null && bth != null)
        {
            foreach (string dev in cls.GetSubKeyNames())
            {
                if (CM_Locate_DevNodeW(out _, @"BTHENUM\" + Hardware + @"\" + dev, 0) != 0)
                    continue;
                using var k = cls.OpenSubKey(dev);
                if (k?.GetValue("Driver") is not string target)
                    continue;
                using var cl = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\" + target);
                version = cl?.GetValue("DriverVersion") as string ?? "";
                driver = cl?.GetValue("DriverDesc") as string ?? "Windows HID";
                string address = dev.Split('&').Last().Split('_')[0];
                if (address.Length == 12)
                {
                    using var parent = bth.OpenSubKey("Dev_" + address);
                    if (parent?.GetSubKeyNames().FirstOrDefault() is string child)
                    {
                        using var detail = parent.OpenSubKey(child);
                        name = detail?.GetValue("FriendlyName") as string ?? name;
                    }
                }
                if (k.GetValue("LowerFilters") is string[] filters &&
                    filters.Contains("applewirelessmouse", StringComparer.OrdinalIgnoreCase))
                    return (name, driver, version, true);
            }
        }
        return (name, driver, version, false);
    }
}
