using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace MilkFrog
{
    internal sealed class InputGuard : NativeWindow, IDisposable
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct Device { public ushort Page, Usage; public uint Flags; public IntPtr Target; }
        [StructLayout(LayoutKind.Sequential)]
        private struct Header { public uint Type, Size; public IntPtr Device, Param; }
        [StructLayout(LayoutKind.Sequential)]
        private struct GuiThread
        {
            public uint Size, Flags;
            public IntPtr Active, Focus, Capture, Menu, MoveSize, Caret;
            public int Left, Top, Right, Bottom;
        }
        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool RegisterRawInputDevices(Device[] devices, uint count, uint size);
        [DllImport("user32.dll", SetLastError = true)]
        private static extern uint GetRawInputData(IntPtr input, uint command, IntPtr data, ref uint bytes, uint header);
        [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int key);
        [DllImport("user32.dll")] private static extern bool GetGUIThreadInfo(uint thread, ref GuiThread gui);
        private static readonly uint headerBytes = (uint)Marshal.SizeOf(typeof(Header));
        private readonly Action activity;
        private IntPtr buffer;

        internal InputGuard(Action onOperation)
        {
            activity = onOperation;
            CreateHandle(new CreateParams { Caption = "MilkFrog input activity", Parent = new IntPtr(-3) });
            buffer = Marshal.AllocHGlobal(128);
            if (!Register(0x100, Handle))  // RIDEV_INPUTSINK: other applications receive their input normally.
            {
                int error = Marshal.GetLastWin32Error();
                Dispose();
                throw new Win32Exception(error);
            }
        }

        private static bool Register(uint flags, IntPtr target)
        {
            Device[] devices = {
                new Device { Page = 1, Usage = 2, Flags = flags, Target = target }, // Mouse
                new Device { Page = 1, Usage = 6, Flags = flags, Target = target }  // Keyboard activity
            };
            return RegisterRawInputDevices(devices, 2, (uint)Marshal.SizeOf(typeof(Device)));
        }

        internal static bool Interrupts(int deviceType, int buttons)
        {
            // Six pairs of flags cover the five buttons plus vertical and horizontal wheels.
            return deviceType == 1 || (deviceType == 0 && (buttons & 0xfff) != 0);
        }

        protected override void WndProc(ref Message message)
        {
            if (message.Msg == 0xff && buffer != IntPtr.Zero)
            {
                uint bytes = headerBytes;
                if (GetRawInputData(message.LParam, 0x10000005, buffer, ref bytes, headerBytes) == headerBytes)
                {
                    int type = Marshal.ReadInt32(buffer);
                    int buttons = 0;
                    if (type == 0)
                    {
                        bytes = 128;
                        uint copied = GetRawInputData(message.LParam, 0x10000003, buffer, ref bytes, headerBytes);
                        if (copied != UInt32.MaxValue && copied >= headerBytes + 6)
                            buttons = (ushort)Marshal.ReadInt16(buffer, (int)headerBytes + 4);
                    }
                    // Keyboard notifications are consumed by device type alone; no key payload is read.
                    if (Interrupts(type, buttons)) activity();
                }
            }
            base.WndProc(ref message);
        }

        internal static bool ControlInUse()
        {
            // Called only for a candidate shake or a currently enlarged cursor.
            // Also covers a long-held button or key that predates the motion window.
            for (int key = 1; key < 255; key++)
                if (GetAsyncKeyState(key) < 0) return true;
            var gui = new GuiThread { Size = (uint)Marshal.SizeOf(typeof(GuiThread)) };
            return GetGUIThreadInfo(0, ref gui) &&
                (gui.Capture != IntPtr.Zero || gui.MoveSize != IntPtr.Zero || (gui.Flags & 0x1e) != 0);
        }

        public void Dispose()
        {
            if (buffer == IntPtr.Zero) return;
            Register(1, IntPtr.Zero); // RIDEV_REMOVE
            Marshal.FreeHGlobal(buffer);
            buffer = IntPtr.Zero;
            if (Handle != IntPtr.Zero) DestroyHandle();
        }
    }
}
