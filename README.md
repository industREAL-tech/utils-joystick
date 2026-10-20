# industREAL.Utils.Joystick

Joystick and keypad input for industREAL HMI applications, on Linux (`/dev/input/js*`) and
Windows. Published on nuget.org as `industREAL.Utils.Joystick`.

```csharp
using var js = new JoystickManager();
js.OnState = (a, b, c) => { /* state callback */ };
js.Start();
```

Licence: LGPL-3.0-only (see `COPYING.LESSER`). Source of truth: git.industreal.tech
`industREAL.Utils/joystickreader`; GitHub `industREAL-tech/utils-joystick` is a mirror.
