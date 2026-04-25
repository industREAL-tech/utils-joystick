#if WINDOWS
using SharpDX.DirectInput;
using System;
using System.Linq;
using System.Threading;

namespace industREAL.Utils
{

public class JoystickBackendWindows : IDisposable
{
    public Action<int, int, int>? OnState;

    private DirectInput? _directInput;
    private Joystick? _joystick;
    private Thread? _thread;
    private volatile bool _running;

    // Known virtual / software devices to skip
    private static readonly string[] _blacklist = new[]
    {
        "vjoy",
        "virtual",
        "vjoystick",
        "ppjoy",
        "xbox 360 for windows",   // remove if you want Xbox
        "xinput",
    };

    public void Start()
    {
        _running = true;
        _thread = new Thread(Loop)
        {
            IsBackground = true,
            Name = "JoystickWin"
        };
        _thread.Start();
    }

    private void Loop()
    {
        _directInput = new DirectInput();

        while (_running)
        {
            if (_joystick == null)
            {
                var devices = _directInput
                    .GetDevices(DeviceClass.GameControl, DeviceEnumerationFlags.AttachedOnly);

                // Print all detected devices for debugging
                foreach (var d in devices)
                    Console.WriteLine($"[DI] Found: '{d.ProductName}' / '{d.InstanceName}' ({d.InstanceGuid})");

                // Pick first device that is NOT in the blacklist
                var deviceInfo = devices.FirstOrDefault(d =>
                {
                    var name = (d.ProductName ?? d.InstanceName ?? "").ToLowerInvariant();
                    return !_blacklist.Any(b => name.Contains(b));
                });

                if (deviceInfo != null)
                {
                    Console.WriteLine($"[DI] Using: '{deviceInfo.ProductName}'");
                    _joystick = new Joystick(_directInput, deviceInfo.InstanceGuid);
                    _joystick.Properties.BufferSize = 128;
                    _joystick.Acquire();
                }
                else
                {
                    Console.WriteLine("[DI] No suitable joystick found, retrying...");
                    Thread.Sleep(1000);
                    continue;
                }
            }

            try
            {
                _joystick.Poll();
                var state = _joystick.GetCurrentState();

                int x = state.X - 32768;
                int y = state.Y - 32768;
                int col = state.Sliders.Length > 0
                                    ? state.Sliders[0] - 32768
                                    : 0;

                OnState?.Invoke(x, y, col);
            }
            catch (SharpDX.SharpDXException)
            {
                Console.WriteLine("[DI] Joystick disconnected, retrying...");
                _joystick?.Dispose();
                _joystick = null;
            }

            Thread.Sleep(16); // ~60hz
        }
    }

    public void Stop() => _running = false;

    public void Dispose()
    {
        Stop();
        _joystick?.Dispose();
        _directInput?.Dispose();
    }
}
}
#endif