using Flight;
using Grpc.Core;
using Grpc.Net.Client;
using SharpDX.DirectInput;
using Google.Protobuf;
using System.Runtime.InteropServices;

class Program
{
    internal static string Title => $"CitizenFFB v{Application.ProductVersion}";
    [DllImport("kernel32.dll")]
    static extern bool AttachConsole(uint processId);
    [DllImport("kernel32.dll")]
    static extern bool AllocConsole();
    [DllImport("kernel32.dll")]
    static extern nint GetStdHandle(int handle);
    [DllImport("user32.dll")]
    internal static extern short GetAsyncKeyState(int key);

    [STAThread]
    static int Main(string[] args)
    {
        bool gui=args.Length==0 || args.Contains("--gui");
        try
        {
            if (gui)
            {
                ApplicationConfiguration.Initialize();
                Application.Run(new Dashboard());
                return 0;
            }
            // Keep redirected output intact when started by scripts.
            if (GetStdHandle(-11) is 0 or -1 && !AttachConsole(uint.MaxValue) && args.Contains("--console"))
                AllocConsole();
            if (args.Contains("--version")) { Console.WriteLine(Title); return 0; }
            if (args.Contains("--test")) { Test(); Dashboard.Check(); return 0; }
            using var input = new DirectInput();
            var devices = Controllers.List(input);
            Console.WriteLine($"DirectInput controllers: {devices.Length}");
            foreach (var d in devices) Console.WriteLine(Controllers.Describe(d));
            if (args.Contains("--list")) return 0;
            Console.WriteLine("CitizenFFB | M = monitor only, F = enable AB6 effects, anything else = exit");
            var mode = Console.ReadKey(true).Key;
            if (mode != ConsoleKey.M && mode != ConsoleKey.F) return 0;
            Guid selected=Guid.Empty;
            int gain = 0;
            bool yaw = false;
            if (mode == ConsoleKey.F)
            {
                var ports=devices.Where(Controllers.Matches).Select(d=>Controllers.Probe(input,d))
                    .Where(p=>p.Ffb && p.Axes>=2).ToArray();
                if(ports.Length==0) throw new Exception("No AB6 with two axes and FFB. Check Devices in the GUI.");
                int index=0;
                if(ports.Length>1)
                {
                    for(int i=0;i<ports.Length;i++) Console.WriteLine($"{i+1}. {ports[i].Id} · {ports[i].Info}");
                    Console.Write("Select AB6 number: ");
                    if(!int.TryParse(Console.ReadLine(),out int number) || number<1 || number>ports.Length) return 1;
                    index=number-1;
                }
                selected=ports[index].Id;
                Console.Write("Horizontal axis [R = roll, Y = yaw, default roll]: ");
                yaw = Console.ReadLine()?.Trim().ToUpperInvariant() == "Y";
                Console.Write("Strength per effect 1-25% [5]: ");
                var line = Console.ReadLine();
                gain = string.IsNullOrWhiteSpace(line) ? 5 : int.Parse(line);
                if (gain < 1 || gain > 25) throw new Exception("Strength outside allowed range.");
            }
            Console.Write("Game Telemetry Passphrase (hidden): ");
            string secret = "";
            while (true)
            {
                var k = Console.ReadKey(true);
                if (k.Key == ConsoleKey.Enter) break;
                if (k.Key == ConsoleKey.Escape) return 0;
                if (k.Key == ConsoleKey.Backspace && secret.Length > 0) secret = secret[..^1];
                if (k.KeyChar >= ' ' && k.KeyChar <= '~') secret += k.KeyChar;
            }
            if (secret.Length is 0 or > 128) throw new Exception("Invalid passphrase length.");
            Console.WriteLine("\nConnecting locally. Hold F12 to quit and stop effects.");
            using var window = new Form();
            using var stick = gain == 0 ? null : new Joystick(input, selected);
            using var output = new Output(stick);
            if (stick != null)
            {
                stick.SetCooperativeLevel(window.Handle, CooperativeLevel.Background | CooperativeLevel.Exclusive);
                stick.Acquire();
                output.Initialize();
            }
            using var channel = GrpcChannel.ForAddress("http://127.0.0.1:2942",
                new GrpcChannelOptions { HttpHandler = new SocketsHttpHandler { UseProxy = false } });
            using var call = new GameTelemetryService.GameTelemetryServiceClient(channel)
                .TelemetryStream(new Request(), new Metadata { { "authorization", "Bearer " + secret } });
            var stream = call.ResponseStream;
            var pending = stream.MoveNext(CancellationToken.None);
            ulong? last = null;
            long received = Environment.TickCount64;
            while ((GetAsyncKeyState(0x7B) & 0x8000) == 0)
            {
                Application.DoEvents();
                if (Environment.TickCount64 - received > (last == null ? 8000 : 300))
                    throw new Exception("Telemetry timed out. Check Game Telemetry and restart.");
                if (!pending.IsCompleted) { Thread.Sleep(5); continue; }
                if (!pending.GetAwaiter().GetResult()) break;
                var frame = stream.Current;
                if (frame.Header != null && (last == null || frame.Header.Sequence > last))
                {
                    last = frame.Header.Sequence;
                    received = Environment.TickCount64;
                    var f = frame.ForceFeedback;
                    var levels=Map(f,yaw,gain);
                    output.Apply(Recoil.InNav(frame.Vehicle?.State)?levels with {Gun=0}:levels);
                    string Pair(Axis a) => $"{a?.Resistance ?? 0:F2}/{a?.Damping ?? 0:F2}";
                    Console.Write(("\r" + last + (f == null ? " No FFB data" :
                        $" Pitch {Pair(f.Angular?.X)} Roll {Pair(f.Angular?.Y)} Yaw {Pair(f.Angular?.Z)} Gun {f.Gunfire:F2} Shake {f.StickShaker:F2}")).PadRight(105));
                }
                pending = stream.MoveNext(CancellationToken.None);
            }
            return 0;
        }
        catch (Exception ex)
        {
            if(gui) MessageBox.Show(ex.Message,Title,MessageBoxButtons.OK,MessageBoxIcon.Error);
            else Console.WriteLine("\nStopped: " + ex.Message);
            return 1;
        }
    }

    internal record struct Levels(int X, int Y, int DX, int DY, int Gun, int Shake, int Spring=0);
    internal static Levels Map(Feedback f, bool yaw, int gain)
    {
        int Scale(float? v) => v is float x && float.IsFinite(x)
            ? (int)Math.Round(Math.Clamp(x, 0, 1) * gain * 100) : 0;
        var horizontal = yaw ? f?.Angular?.Z : f?.Angular?.Y;
        var vertical = f?.Angular?.X;
        return new(Scale(horizontal?.Resistance), Scale(vertical?.Resistance),
            Scale(horizontal?.Damping), Scale(vertical?.Damping), Scale(f?.Gunfire), Scale(f?.StickShaker));
    }

    static void Test()
    {
        var frame = Frame.Parser.ParseFrom(Convert.FromHexString("0A0208013A0E12070A050D0000803F250000003F"));
        if (frame.Header.Sequence != 1 || Map(frame.ForceFeedback,false,5) != new Levels(0,500,0,0,250,0))
            throw new Exception("SDK decoding failed");
        var f = new Feedback { Angular = new Axes { Y = new Axis { Resistance = 2 },
            Z = new Axis { Damping = .5f } }, Gunfire = float.NaN, StickShaker = -1 };
        if (Map(f,true,10) != new Levels(0,0,500,0,0,0) || Map(f,false,10).X != 1000 || Map(null,true,5) != default)
            throw new Exception("Mapping failed");
        Console.WriteLine("Wire format, mapping and limits passed.");
    }
}
