using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace industREAL.Utils
{
    public class JoystickManager : IDisposable
    {
        /// <summary>cyclicX, cyclicY, collective</summary>
        public Action<int, int, int>? OnState;

#if WINDOWS
    private JoystickBackendWindows? _backend;
#else
        private JoystickBackendLinux? _backend;
#endif

        public void Start()
        {
#if WINDOWS
        _backend = new JoystickBackendWindows();
#else
            _backend = new JoystickBackendLinux();
#endif
            _backend.OnState = (x, y, c) => OnState?.Invoke(x, y, c);
            _backend.Start();
        }

        public void Stop() => _backend?.Stop();

        public void Dispose() => _backend?.Dispose();
    }
}