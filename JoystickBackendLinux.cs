#if !WINDOWS
using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

namespace industREAL.Utils
{
    public class JoystickBackendLinux : IDisposable
    {
        public Action<int, int, int>? OnState;

        private Thread? _thread;
        private volatile bool _running;

        private int _axisX, _axisY, _axisCollective;

        // evdev input_event struct (24 bytes on 64-bit ARM)
        [StructLayout(LayoutKind.Sequential)]
        private struct InputEvent
        {
            public long TvSec;
            public long TvUsec;
            public short Type;
            public short Code;
            public int Value;
        }

        private const short EV_ABS = 0x03;
        private const short ABS_X = 0x00;
        private const short ABS_Y = 0x01;
        private const short ABS_THROTTLE = 0x06;

        public void Start()
        {
            _running = true;
            _thread = new Thread(Loop)
            {
                IsBackground = true,
                Name = "JoystickLinux"
            };
            _thread.Start();
        }

        private void Loop()
        {
            while (_running)
            {
                var device = FindEventDevice();

                if (device == null)
                {
                    Console.WriteLine("[Linux] No joystick found, retrying in 2s...");
                    Thread.Sleep(2000);
                    continue;
                }

                try
                {
                    if (device.Contains("/js"))
                        ReadJsDevice(device);
                    else
                        ReadEventDevice(device);
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[Linux] Read error: {ex.Message}, retrying...");
                    Thread.Sleep(1000);
                }
            }
        }

        private static string? FindEventDevice()
        {
            try
            {
                var lines = File.ReadAllLines("/proc/bus/input/devices");

                string? identLine = null;
                string? nameLine = null;
                string? handlerLine = null;

                foreach (var line in lines)
                {
                    if (line.StartsWith("I:"))
                    {
                        var result = TryMatch(identLine, nameLine, handlerLine);
                        if (result != null) return result;

                        identLine = line;
                        nameLine = null;
                        handlerLine = null;
                        continue;
                    }

                    if (line.StartsWith("N:")) { nameLine = line; continue; }
                    if (line.StartsWith("H:")) { handlerLine = line; continue; }
                }

                // Check last block
                return TryMatch(identLine, nameLine, handlerLine);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Linux] Error reading /proc/bus/input/devices: {ex.Message}");
                return null;
            }
        }

        private static string? TryMatch(string? identLine, string? nameLine, string? handlerLine)
        {
            if (identLine == null || handlerLine == null) return null;

            // Match by VID/PID
            bool isKnown =
                identLine.Contains("044f", StringComparison.OrdinalIgnoreCase) &&
                identLine.Contains("b10a", StringComparison.OrdinalIgnoreCase);

            // Match by name fallback
            bool isGeneric = (nameLine ?? "").ToLowerInvariant().Contains("thrustmaster")
                          || (nameLine ?? "").ToLowerInvariant().Contains("t.16000")
                          || (nameLine ?? "").ToLowerInvariant().Contains("joystick");

            if (!isKnown && !isGeneric) return null;

            // Strip "H: Handlers=" prefix then split on spaces
            var handlersPart = handlerLine
                .Replace("H: Handlers=", "")
                .Replace("H:Handlers=", "")
                .Trim();

            var parts = handlersPart.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var jsPart = parts.FirstOrDefault(p => p.StartsWith("js"));
            var eventPart = parts.FirstOrDefault(p => p.StartsWith("event"));
            var handler = jsPart ?? eventPart;

            if (handler == null)
            {
                Console.WriteLine($"[Linux] Matched device but no handler found in: '{handlerLine}'");
                return null;
            }

            var path = $"/dev/input/{handler.Trim()}";
            Console.WriteLine($"[Linux] Matched '{nameLine}' → {path}");
            return path;
        }

        // ── evdev reader ─────────────────────────────────────────────────

        private void ReadEventDevice(string device)
        {
            Console.WriteLine($"[Linux] Reading evdev: {device}");

            int structSize = Marshal.SizeOf<InputEvent>();
            var buf = new byte[structSize];

            using var fs = new FileStream(
                device,
                FileMode.Open,
                FileAccess.Read,
                FileShare.ReadWrite);

            while (_running)
            {
                fs.ReadExactly(buf, 0, structSize);
                var e = MemoryMarshal.Read<InputEvent>(buf);

                if (e.Type != EV_ABS) continue;

                switch (e.Code)
                {
                    case ABS_X: _axisX = e.Value; break;
                    case ABS_Y: _axisY = e.Value; break;
                    case ABS_THROTTLE: _axisCollective = e.Value; break;
                }

                // T.16000M raw ranges → remap to -32768..32767
                // ABS_X / ABS_Y  : 0..16383
                // ABS_THROTTLE   : 0..255
                int x = (_axisX * 65535 / 16383) - 32768;
                int y = (_axisY * 65535 / 16383) - 32768;
                int col = (_axisCollective * 65535 / 255) - 32768;

                OnState?.Invoke(x, y, col);
            }
        }

        // ── js reader (if joydev ever becomes available) ──────────────────

        [StructLayout(LayoutKind.Sequential)]
        private struct JsEvent
        {
            public uint Time;
            public short Value;
            public byte Type;
            public byte Number;
        }

        private const byte JS_EVENT_AXIS = 0x02;
        private const byte JS_EVENT_INIT = 0x80;

        private void ReadJsDevice(string device)
        {
            Console.WriteLine($"[Linux] Reading jsdev: {device}");

            using var fs = new FileStream(
                device,
                FileMode.Open,
                FileAccess.Read,
                FileShare.ReadWrite);

            var buf = new byte[8];

            while (_running)
            {
                fs.ReadExactly(buf, 0, 8);
                var e = MemoryMarshal.Read<JsEvent>(buf);

                if ((e.Type & JS_EVENT_INIT) != 0) continue;
                if ((e.Type & JS_EVENT_AXIS) == 0) continue;

                switch (e.Number)
                {
                    case 0: _axisX = e.Value; break;
                    case 1: _axisY = e.Value; break;
                    case 2: _axisCollective = e.Value; break;
                }

                // js protocol already gives -32768..32767
                OnState?.Invoke(_axisX, _axisY, _axisCollective);
            }
        }

        public void Stop() => _running = false;

        public void Dispose() => Stop();
    }
}
#endif