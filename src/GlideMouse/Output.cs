using System;
using System.Runtime.InteropServices;

namespace GlideMouse;

internal static class Output
{
    // INPUT is 40 bytes on x64. Only keyboard events are emitted.
    [StructLayout(LayoutKind.Explicit, Size = 40)]
    struct Input
    {
        [FieldOffset(0)] public int Type;
        [FieldOffset(8)] public ushort Key;
        [FieldOffset(12)] public uint Flags;
    }
    [DllImport("user32.dll")] static extern uint SendInput(uint count, Input[] inputs, int size);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    public static bool Down(int key) => (GetAsyncKeyState(key) & 0x8000) != 0;
    public static bool Modified => Down(16) || Down(17) || Down(18) || Down(91) || Down(92);
    internal static ushort[] KeysFor(Command c) => c switch
    {
        Command.PrevDesk => [91, 17, 37],
        Command.NextDesk => [91, 17, 39],
        Command.Desktop => [91, 68],
        Command.TaskView => [91, 9],
        Command.Back => [166],
        Command.Forward => [167],
        _ => []
    };
    static Input Key(ushort key, bool up) => new()
    {
        Type = 1,
        Key = key,
        Flags = (key is 37 or 39 or 91 or 166 or 167 ? 1u : 0u) | (up ? 2u : 0u)
    };
    public static bool Send(Command command)
    {
        var keys = KeysFor(command);
        if (keys.Length == 0 || Modified || Array.Exists(keys, k => Down(k)))
            return false;
        var inputs = new Input[2 * keys.Length];
        for (int i = 0; i < keys.Length; i++)
        {
            inputs[i] = Key(keys[i], false);
            inputs[inputs.Length - i - 1] = Key(keys[i], true);
        }
        uint sent = SendInput((uint)inputs.Length, inputs, 40);
        if (sent == inputs.Length)
            return true;
        // If Windows only inserted part of the batch, release just our pending keys.
        if (sent > 0)
        {
            int held = Math.Min((int)sent, inputs.Length - (int)sent);
            if (held > 0)
                SendInput((uint)held, inputs[^held..], 40);
        }
        return false;
    }
}
