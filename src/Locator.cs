using System;
using System.Diagnostics;
using System.Drawing;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("奶蛙甩动放大")]
[assembly: AssemblyDescription("快速来回移动鼠标，短暂放大当前指针")]
[assembly: AssemblyProduct("奶蛙鼠标指针")]
[assembly: AssemblyVersion("1.4.0.0")]

namespace MilkFrog
{
    internal sealed class LocatorEngine : IDisposable
    {
        private readonly ShakeDetector detector = new ShakeDetector();
        private readonly CursorZoom zoom = new CursorZoom();
        private readonly Func<bool> held;
        private const int QuietAfterInputMs = 350;
        private long blockedUntil;
        private const int ReleaseDelayMs = 82, ReturnMs = 228, GrowMs = 104;
        private long lastShake = -1, start;
        private double from = 1, to = 1;
        private int duration;
        private Point lastStrongPoint;
        internal bool Active { get { return lastShake >= 0; } }
        internal LocatorEngine(Func<bool> anyControlHeld = null) { held = anyControlHeld; }
        internal void ResetMotion() { detector.Reset(); }
        internal void OtherInput(long now)
        {
            Cancel();
            blockedUntil = now + QuietAfterInputMs;
        }

        private double ScaleAt(long now)
        {
            if (duration == 0 || now >= start + duration) return to;
            double t = Math.Max(0.0, (now - start) / (double)duration);
            return from + (to - from) * t * t * (3 - 2 * t);
        }

        private void Transition(double target, long when)
        {
            from = ScaleAt(when);
            to = target; start = when;
            int fullDuration = target == 1 ? ReturnMs : GrowMs;
            duration = Math.Max(35, (int)Math.Round(fullDuration * Math.Sqrt(Math.Abs(to - from) / 2)));
        }

        internal void Step(Point point, IntPtr cursor, long now, double dpiScale)
        {
            if (cursor == IntPtr.Zero) { Cancel(); return; }
            if (now < blockedUntil) return;
            if (Active && to == 3 && now >= lastShake + ReleaseDelayMs)
                Transition(1, lastShake + ReleaseDelayMs);
            bool evidence = detector.Add(point, now, dpiScale);
            if ((evidence || Active) && held != null && held()) { OtherInput(now); return; }
            double significant = Math.Max(Math.Abs(point.X - lastStrongPoint.X), Math.Abs(point.Y - lastStrongPoint.Y));
            if (evidence && (!Active || significant >= 4 * dpiScale))
            {
                if (to != 3) Transition(3, now);
                lastShake = now;
                lastStrongPoint = point;
            }
            if (!Active) return;
            if (to == 1 && now >= start + duration) { Cancel(); return; }
            zoom.Show(cursor, point, ScaleAt(now));
        }

        internal void Cancel()
        {
            if (Active) zoom.Restore();
            lastShake = -1; from = to = 1; duration = 0; detector.Reset();
        }
        public void Dispose() { Cancel(); zoom.Dispose(); }
    }

    internal sealed class LocatorContext : IDisposable
    {
        private readonly LocatorEngine engine = new LocatorEngine(InputGuard.ControlInUse);
        private readonly InputGuard guard;
        private readonly Stopwatch time = Stopwatch.StartNew();
        private readonly EventWaitHandle stop;
        private readonly int infoSize = Marshal.SizeOf(typeof(Native.CursorInfo));
        private Point previous;
        private long lastMotion;
        private IntPtr monitor;
        private double dpiScale = 1;

        internal LocatorContext(EventWaitHandle stopping)
        {
            stop = stopping;
            guard = new InputGuard(delegate { engine.OtherInput(time.ElapsedMilliseconds); });
        }

        internal void Run(Action onReady) { FrameClock.Run(stop, Tick, onReady); }

        private int Tick()
        {
            var info = new Native.CursorInfo { Size = infoSize };
            if (!Native.GetCursorInfo(ref info) || (info.Flags & 3) != 1 || info.Handle == IntPtr.Zero)
            {
                engine.Cancel();
                return 48;
            }
            long now = time.ElapsedMilliseconds;
            if (info.Position != previous || monitor == IntPtr.Zero)
            {
                lastMotion = now;
                previous = info.Position;
                IntPtr next = Native.MonitorFromPoint(previous, 2);
                if (monitor != next)
                {
                    uint x, y;
                    monitor = next;
                    dpiScale = Native.GetDpiForMonitor(next, 0, out x, out y) == 0 && x > 0 ? x / 96.0 : 1.0;
                    engine.ResetMotion();
                }
            }
            engine.Step(info.Position, info.Handle, now, dpiScale);
            return engine.Active ? FrameClock.AnimationMs : now - lastMotion < 800 ? 16 : 48;
        }

        public void Dispose() { guard.Dispose(); engine.Dispose(); }
    }

    internal static class Program
    {
        private const string Instance = @"Local\MilkFrog.ShakeLocator.1";
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string RunValue = "MilkFrogShakeLocator";

        private static void AutoStart(bool on)
        {
            string command = "\"" + Application.ExecutablePath + "\"";
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(RunKey))
            {
                if (on) key.SetValue(RunValue, command, RegistryValueKind.String);
                else if (String.Equals(key.GetValue(RunValue) as string, command, StringComparison.OrdinalIgnoreCase))
                    key.DeleteValue(RunValue, false);
            }
        }

        private static bool SignalOrCheck(string suffix, bool signal)
        {
            try
            {
                using (var evt = EventWaitHandle.OpenExisting(Instance + suffix))
                    return signal ? evt.Set() : evt.WaitOne(0);
            }
            catch (WaitHandleCannotBeOpenedException) { return false; }
        }

        private static void SyncMilkFrogPerson()
        {
            // Some Windows builds omit the final role when reloading a cursor scheme.
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Control Panel\Cursors"))
            {
                string file = key == null ? null : key.GetValue("Person") as string;
                string bundled = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Cursors", "Person.cur");
                if (String.IsNullOrEmpty(file) || (file.IndexOf(@"\Cursors\MilkFrog-Laugh\", StringComparison.OrdinalIgnoreCase) < 0 &&
                    !String.Equals(file, bundled, StringComparison.OrdinalIgnoreCase))) return;
                Native.Geometry active, expected;
                if (!Native.Measure(Native.LoadCursorW(IntPtr.Zero, new IntPtr(32672)), out active)) return;
                IntPtr wanted = Native.LoadImageW(IntPtr.Zero, file, 2, active.Width, active.Height, 0x10);
                if (wanted == IntPtr.Zero) return;
                if (Native.Measure(wanted, out expected) && (active.X != expected.X || active.Y != expected.Y)
                    && Native.SetSystemCursor(wanted, 32672)) return;
                Native.DestroyCursor(wanted);
            }
        }

        [STAThread]
        internal static int Main(string[] args)
        {
            string action = args.Length == 0 ? "" : args[0];
            if (action == "--status") return SignalOrCheck(".Ready", false) ? 0 : 1;
            if (action == "--enable") AutoStart(true);
            if (action == "--disable" || action == "--stop")
            {
                if (action == "--disable") AutoStart(false);
                if (SignalOrCheck(".Stop", true))
                {
                    for (int i = 0; i < 70 && SignalOrCheck(".Ready", false); i++) Thread.Sleep(25);
                }
                return 0;
            }
            bool created;
            using (var mutex = new Mutex(true, Instance, out created))
            {
                if (!created) return 0;
                try
                {
                    // The manifest declares both Windows 8.1-style and modern per-monitor DPI awareness.
                    Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
                    SyncMilkFrogPerson();
                    using (var stop = new EventWaitHandle(false, EventResetMode.AutoReset, Instance + ".Stop"))
                    using (var context = new LocatorContext(stop))
                    using (var ready = new EventWaitHandle(false, EventResetMode.ManualReset, Instance + ".Ready"))
                    {
                        try { context.Run(delegate { ready.Set(); }); }
                        finally { ready.Reset(); }
                    }
                }
                finally { mutex.ReleaseMutex(); }
            }
            return 0;
        }
    }
}
