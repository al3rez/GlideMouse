using System;

namespace GlideMouse;

internal static class WheelPolicy
{
    // Windows also accepts 0 (disable) and UINT_MAX (page mode). Neither is
    // a valid line count from our slider. Reading either must not change Windows.
    public static int SliderValue(int current) => current <= 0 ? 3 : Math.Min(current, 12);
    public static uint LinesToWrite(int value) => value is >= 1 and <= 12
        ? (uint)value
        : throw new ArgumentOutOfRangeException(nameof(value), "Choose between 1 and 12 lines.");
    public static string Describe(int current) => current switch
    {
        0 => "Windows off",
        -1 => "Page mode",
        1 => "1 line",
        _ => $"{current} lines"
    };
}
