using System;
using System.ComponentModel;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace MilkFrog
{
    // Wait on the stop event, the next frame, and the Windows message queue on
    // the same STA. Animation frames do not accumulate behind a busy UI thread.
    internal static class FrameClock
    {
        internal const int AnimationMs = 8;
        [StructLayout(LayoutKind.Sequential)]
        private struct Msg
        {
            public IntPtr Window; public uint Message; public UIntPtr WParam; public IntPtr LParam;
            public uint Time; public Point Point; public uint Private;
        }
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern SafeWaitHandle CreateWaitableTimerExW(IntPtr attributes, IntPtr name, uint flags, uint access);
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetWaitableTimerEx(SafeWaitHandle timer, ref long due, int period,
            IntPtr callback, IntPtr arg, IntPtr context, uint tolerableDelay);
        [DllImport("user32.dll", SetLastError = true)]
        private static extern uint MsgWaitForMultipleObjectsEx(uint count, IntPtr[] handles, uint timeout, uint mask, uint flags);
        [DllImport("user32.dll")]
        private static extern bool PeekMessageW(out Msg msg, IntPtr window, uint first, uint last, uint remove);
        [DllImport("user32.dll")] private static extern bool TranslateMessage(ref Msg msg);
        [DllImport("user32.dll")] private static extern IntPtr DispatchMessageW(ref Msg msg);

        internal static SafeWaitHandle OpenTimer(bool highResolution)
        {
            // Early Windows 10 releases reject the high-resolution flag (introduced in 1803).
            if (highResolution)
            {
                SafeWaitHandle high = CreateWaitableTimerExW(IntPtr.Zero, IntPtr.Zero, 2, 0x100002);
                if (!high.IsInvalid) return high;
                high.Dispose();
            }
            return CreateWaitableTimerExW(IntPtr.Zero, IntPtr.Zero, 0, 0x100002);
        }

        internal static void Run(EventWaitHandle stop, Func<int> tick, Action onReady = null)
        {
            using (SafeWaitHandle timer = OpenTimer(true))
            {
                if (timer.IsInvalid) throw new Win32Exception(Marshal.GetLastWin32Error());
                IntPtr[] handles = { stop.SafeWaitHandle.DangerousGetHandle(), timer.DangerousGetHandle() };
                int interval = 0;
                bool sample = true;
                while (true)
                {
                    if (sample)
                    {
                        int next = tick();
                        if (next != interval)
                        {
                            long due = -10000L * next;
                            if (!SetWaitableTimerEx(timer, ref due, next, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 0))
                                throw new Win32Exception(Marshal.GetLastWin32Error());
                            interval = next;
                        }
                        if (onReady != null) { onReady(); onReady = null; }
                    }
                    uint ready = MsgWaitForMultipleObjectsEx(2, handles, UInt32.MaxValue, 0x04ff, 4);
                    if (ready == 0) return;
                    sample = ready == 1;
                    if (ready == 2 || sample)
                    {
                        // Consume input notifications before allowing another animation sample.
                        Msg msg;
                        int drained = 0;
                        while (drained++ < 512 && PeekMessageW(out msg, IntPtr.Zero, 0, 0, 1))
                        {
                            if (msg.Message == 0x12) return;
                            TranslateMessage(ref msg);
                            DispatchMessageW(ref msg);
                        }
                    }
                    else if (!sample) throw new Win32Exception(Marshal.GetLastWin32Error());
                }
            }
        }
    }
}
