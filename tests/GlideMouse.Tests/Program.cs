using GlideMouse;
using System.Buffers.Binary;
using System.Text.Json;
int passed = 0;
void Check(bool condition, string name)
{
    if (!condition)
        throw new Exception(name);
    Console.WriteLine("PASS " + name);
    passed++;
}
var p = new Profile();
var events = new List<(Command cmd, int value)>();
var engine = new Gestures((c, v) => events.Add((c, v)));
Touch A(int x, int y = 500) => new(0, x, y);
Touch B(int x, int y = 500) => new(1, x, y);
Touch C(int x, int y = 500) => new(2, x, y);
void Start()
{
    engine.Reset();
    events.Clear();
    p = new Profile { ReverseNav = false };
}
void FrameAt(long t, params Touch[] fingers) => engine.Feed(new(10000 + t, 0, 0, 0, fingers), p);
void Press(long t, params Touch[] fingers) => engine.Feed(new(10000 + t, 1, 0, 0, fingers), p);
void Expect(string name, params Command[] cmds) => Check(events.Select(e => e.cmd).SequenceEqual(cmds), name);
byte[] b = new byte[30];
b[0] = 18;
b[1] = 2;
b[2] = 0xef;
b[3] = 0xff;
b[14] = 0x18;
b[15] = 0x8c;
b[16] = 0x3e;
b[19] = 0xc0;
b[20] = 3;
b[21] = 0x41;
b[29] = 0x30;
var f = Frame.Parse(b, 0)!;
Check(f.Buttons == 2 && f.Dx == -17 && f.Fingers.Length == 2 && f.Fingers[0] == new Touch(15, -1000, 1000), "12-bit coordinates, contact ID, buttons and signed delta");
b[29] = 0x60;
Check(Frame.Parse(b, 0)!.Fingers.Length == 1, "lifting contact excluded");
b[29] = 0x40;
b[27] = 0xc0;
b[28] = 3;
Check(Frame.Parse(b, 0) == null, "duplicate IDs rejected");
Check(Frame.Parse(b.AsSpan(0, 29), 0) == null && Frame.Parse(b.AsSpan(0, 8), 0) != null, "truncation rejected and short packet accepted");
var r = new Random(100);
for (int i = 0; i < 10000; i++)
{
    var bytes = new byte[r.Next(155)];
    r.NextBytes(bytes);
    if (bytes.Length > 0)
        bytes[0] = 18;
    if (Frame.Parse(bytes, i) is Frame frame)
        engine.Feed(frame, p);
}
Check(true, "10,000 arbitrary input frames parsed without exception");
Start();
FrameAt(0, A(0));
FrameAt(30, A(-300));
FrameAt(60, A(-600));
FrameAt(80);
Expect("single back once", Command.Back);
Start();
p.ReverseNav = true;
FrameAt(0, A(0));
FrameAt(30, A(-300));
FrameAt(40);
Expect("inverted navigation", Command.Forward);
Start();
FrameAt(0, A(-300), B(300));
FrameAt(70, A(0), B(600));
FrameAt(80, B(600));
FrameAt(90);
Expect("two-finger desktop, staggered release", Command.NextDesk);
Start();
p.Up = p.Down = true;
FrameAt(0, A(-300), B(300));
FrameAt(70, A(-300, 800), B(300, 800));
FrameAt(80);
Expect("Task View", Command.TaskView);
Start();
p.Down = true;
FrameAt(0, A(-300), B(300));
FrameAt(50, A(-300, 200), B(300, 200));
FrameAt(80);
Expect("show desktop", Command.Desktop);
Start();
FrameAt(0, A(0));
FrameAt(130, A(0, 0));
FrameAt(140);
Check(events.Count == 1 && events[0].cmd == Command.Wheel && events[0].value > 0 && events[0].value % 120 == 0, "stepped wheel and reverse direction");
Start();
p.Smooth = true;
FrameAt(0, A(0));
FrameAt(20, A(0, 420));
FrameAt(35);
engine.Tick(10050, p);
Check(events.Count == 2 && events[0].value is > 0 and < 120, "fine wheel and decaying momentum");
FrameAt(60, A(0));
engine.Tick(10100, p);
Check(events.Count == 2, "touch stops momentum");
Start();
p.VerticalOnly = false;
FrameAt(0, A(0));
FrameAt(190, A(500, 510));
FrameAt(200);
Expect("slow lateral scroll locks axis", Command.Horizontal);
Start();
p.StopOnMove = true;
FrameAt(0, A(0));
engine.Feed(new(10010, 0, 8, 0, [A(0, 0)]), p);
FrameAt(20);
Expect("movement suppression");
Start();
p.ScrollFingers = 2;
FrameAt(0, A(0));
FrameAt(80, A(0, 0));
FrameAt(110);
Expect("two-finger-only scroll");
Start();
p.Single = true;
FrameAt(0, A(-600));
FrameAt(120);
Expect("tap left", Command.LeftDown, Command.LeftUp);
Start();
p.Single = true;
FrameAt(0, A(600));
FrameAt(120);
Expect("tap right", Command.RightDown, Command.RightUp);
Start();
p.Single = true;
FrameAt(0, A(1230));
FrameAt(50);
FrameAt(500, A(-600, -1400));
FrameAt(600);
Expect("edge and palm ignored");
Start();
p.Single = true;
FrameAt(0, A(600));
Press(20, A(600));
FrameAt(70);
Expect("native click never doubles as tap");
Start();
p.Two = Tap.Right;
p.Three = Tap.Middle;
FrameAt(0, A(-400));
FrameAt(10, A(-400), B(400));
FrameAt(40, A(-400));
FrameAt(80);
Expect("two-finger tap", Command.RightDown, Command.RightUp);
Start();
p.Three = Tap.Middle;
FrameAt(0, A(-400), B(0), C(400));
FrameAt(40);
Expect("three-finger tap", Command.MiddleDown, Command.MiddleUp);
Start();
p.Single = p.Drag = true;
FrameAt(0, A(-500));
FrameAt(80);
FrameAt(190, A(-500));
FrameAt(240, A(-50));
FrameAt(500);
Expect("double-tap drag", Command.LeftDown, Command.LeftUp, Command.LeftDown, Command.LeftUp);
Start();
p.Middle = ClickMode.Center;
Press(0, A(0));
FrameAt(30);
Expect("center press", Command.MiddleDown, Command.MiddleUp);
Start();
p.Middle = ClickMode.Wide;
Press(0, A(-750), B(750));
FrameAt(30);
Expect("wide press", Command.MiddleDown, Command.MiddleUp);
Start();
p.Both = true;
Press(0, A(-200), B(200));
engine.Reset();
Expect("reset releases both buttons", Command.LeftDown, Command.RightDown, Command.LeftUp, Command.RightUp);
Start();
p.Middle = ClickMode.Three;
Press(0, A(-300), B(0), C(300));
engine.Tick(12000, p);
Expect("lost release recovers", Command.MiddleDown, Command.MiddleUp);
Start();
p.Speed = 67;
Check(JsonSerializer.Deserialize<Profile>(JsonSerializer.Serialize(p)) == p, "settings round-trip");
Start();
p.Middle = ClickMode.Center;
Press(0);
engine.Tick(12000, p);
Expect("short button packet watchdog", Command.LeftDown, Command.LeftUp);
Start();
p.Single = p.Drag = true;
FrameAt(0, A(-500));
FrameAt(80);
FrameAt(190, A(-500));
Press(240, A(-500));
FrameAt(260);
Expect("physical click cancels drag", Command.LeftDown, Command.LeftUp, Command.LeftDown, Command.LeftUp);
foreach (var type in new[] { typeof(SystemMouse), typeof(MouseStream), typeof(Output) })
    foreach (var m in type.GetMethods(System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static))
    {
        if (Attribute.GetCustomAttribute(m, typeof(System.Runtime.InteropServices.DllImportAttribute)) is not System.Runtime.InteropServices.DllImportAttribute dll)
            continue;
        var handle = System.Runtime.InteropServices.NativeLibrary.Load(dll.Value);
        try
        {
            _ = System.Runtime.InteropServices.NativeLibrary.GetExport(handle, dll.EntryPoint ?? m.Name);
        }
        finally { System.Runtime.InteropServices.NativeLibrary.Free(handle); }
    }
Check(true, "native input, device and timing entry points resolve");
var nav = new Navigation();
var apple = new Profile { SwipeSteps = 3, DeskSteps = 2, ReverseNav = false };
Check(nav.Feed(5000, 0, -240, apple) == null && nav.Feed(5020, 0, -120, apple) == Command.Back, "Apple horizontal threshold");
Check(nav.Feed(5040, 0, -720, apple) == null, "one navigation per burst");
Check(nav.Feed(6000, 120, 0, apple) == null && nav.Feed(6040, 0, 720, apple) == null, "vertical scroll cannot trigger accidental Back");
Check(nav.Feed(7000, 0, 240, apple, true) == Command.NextDesk, "alternate horizontal action");
Check(nav.Feed(8000, 0, 360, apple) == Command.Forward, "default horizontal action");
Check(WheelPolicy.SliderValue(0) == 3 && WheelPolicy.Describe(0) == "Windows off", "disabled Windows setting detected");
Check(WheelPolicy.LinesToWrite(3) == 3 && WheelPolicy.SliderValue(-1) == 3, "wheel default and page mode");
foreach (var invalid in new[] { -1, 0, 13 })
{
    try
    {
        WheelPolicy.LinesToWrite(invalid);
        throw new Exception("Unsafe wheel write accepted");
    }
    catch (ArgumentOutOfRangeException) { Check(true, $"reject invalid system wheel count {invalid}"); }
}

var packet = new byte[48];
packet[4] = 48;
packet[29] = 4;
BinaryPrimitives.WriteInt16LittleEndian(packet.AsSpan(30), -120);
Check(WheelReport.TryParse(packet, out var wheel) && wheel == new WheelReport(0, -120, 0), "vertical delta sign");
packet[29] = 8;
Check(WheelReport.TryParse(packet, out wheel) && wheel == new WheelReport(0, 0, -120), "horizontal delta sign");
packet[29] = 12;
Check(!WheelReport.TryParse(packet, out _) && !WheelReport.TryParse(packet.AsSpan(0, 47), out _), "reject ambiguous or truncated packets");
packet[29] = 4;
packet[0] = 1;
Check(!WheelReport.TryParse(packet, out _), "ignore keyboard input");
var path = @"\\?\HID#" + SystemMouse.Hardware;
Check(WheelReport.IsTarget(path.ToLowerInvariant() + "#test") && WheelReport.IsTarget(path + "&COL01#example"), "match Magic Mouse 2 and collections");
Check(!WheelReport.IsTarget(path + "0#test") && !WheelReport.IsTarget(@"\\?\HID#VID_OTHER#" + path), "ignore unrelated devices");
Check(nav.Feed(9000, 0, -240, apple) == null && nav.Feed(9100, 0, 120, apple) == null, "direction change resets threshold");
Check(nav.Feed(10000, 0, -240, apple) == null && nav.Feed(10200, 0, -120, apple) == null, "slow scroll stays below threshold");
apple.Up = apple.Down = true;
Check(nav.Feed(11000, 120, 0, apple, true) == Command.TaskView && nav.Feed(11050, 120, 0, apple, true) == null, "alternate vertical fires once");
Check(nav.Feed(12000, -120, 0, apple) == null && nav.Feed(12030, -120, 0, apple, true) == null, "ignore modifier change mid-burst");
Check(nav.Feed(13000, -120, 0, apple, true) == Command.Desktop, "alternate down");
Check(Output.KeysFor(Command.Wheel).Length == 0 && Output.KeysFor(Command.LeftDown).Length == 0, "preview cannot inject clicks or wheel events");
Check(Output.KeysFor(Command.NextDesk).SequenceEqual(new ushort[] { 91, 17, 39 }), "desktop key order");
var dir = Directory.CreateTempSubdirectory("GlideMouse-tests-");
try
{
    var file = Path.Combine(dir.FullName, "profile.json");
    Check(ProfileStore.Read(file) == new Profile(), "missing profile uses defaults");
    ProfileStore.Write(file, apple);
    ProfileStore.Write(file, new Profile { Speed = 123, Two = (Tap)100 });
    var saved = ProfileStore.Read(file);
    Check(saved.Speed == 100 && saved.Two == Tap.Off, "clamp numeric and enum values");
    File.WriteAllText(file, "{");
    Check(ProfileStore.Read(file) == apple, "recover broken profile from backup");
    ProfileStore.Write(file, new Profile());
    File.WriteAllBytes(file, new byte[65537]);
    Check(ProfileStore.Read(file) == apple, "oversized profile rejected and last good backup preserved");
    Check(!Directory.EnumerateFiles(dir.FullName, "*.tmp").Any(), "no leftover temporary files");
}
finally { dir.Delete(true); }
for (int kind = 0; kind < 15; kind++) Check(MainWindow.Simulate(apple, kind).Length > 0, "preview " + kind);
Console.WriteLine($"{passed} passed");
