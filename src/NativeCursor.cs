using System;
using System.Drawing;
using System.Runtime.InteropServices;

namespace MilkFrog
{
    internal static class Native
    {
        [StructLayout(LayoutKind.Sequential)]
        internal struct CursorInfo { public int Size, Flags; public IntPtr Handle; public Point Position; }
        [StructLayout(LayoutKind.Sequential)]
        private struct IconInfo { public int IsIcon, X, Y; public IntPtr Mask, Color; }
        [StructLayout(LayoutKind.Sequential)]
        private struct BitmapInfo { public int Kind, Width, Height, Stride; public ushort Planes, Bpp; public IntPtr Data; }
        [StructLayout(LayoutKind.Sequential)]
        internal struct DibHeader
        {
            public int Size, Width, Height; public ushort Planes, Bpp;
            public uint Compression, DataSize; public int Xppm, Yppm; public uint Colors, Important;
        }
        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        internal struct Blend { public byte Op, Flags, Opacity, Format; }
        internal struct Geometry
        {
            public int Width, Height, X, Y;
        }
        [DllImport("user32.dll")] internal static extern bool GetCursorInfo(ref CursorInfo info);
        [DllImport("user32.dll")] internal static extern IntPtr LoadCursorW(IntPtr instance, IntPtr name);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] internal static extern IntPtr LoadImageW(IntPtr instance,
            string name, uint type, int width, int height, uint flags);
        [DllImport("user32.dll")] internal static extern IntPtr CopyImage(IntPtr image, uint type, int width, int height, uint flags);
        [DllImport("user32.dll")] internal static extern bool DestroyCursor(IntPtr handle);
        [DllImport("user32.dll")] internal static extern bool SetSystemCursor(IntPtr handle, uint id);
        [DllImport("user32.dll")] private static extern bool GetIconInfo(IntPtr handle, out IconInfo info);
        [DllImport("gdi32.dll")] private static extern int GetObjectW(IntPtr obj, int length, out BitmapInfo info);
        [DllImport("gdi32.dll")] internal static extern bool DeleteObject(IntPtr obj);
        [DllImport("user32.dll")] internal static extern bool SetProcessDpiAwarenessContext(IntPtr value);
        [DllImport("user32.dll")] internal static extern IntPtr MonitorFromPoint(Point point, uint flags);
        [DllImport("shcore.dll")] internal static extern int GetDpiForMonitor(IntPtr monitor, int kind, out uint x, out uint y);
        [DllImport("user32.dll")] internal static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int w, int h, uint flags);
        [DllImport("user32.dll")] internal static extern bool ShowWindow(IntPtr window, int command);
        [DllImport("user32.dll")] internal static extern bool DrawIconEx(IntPtr dc, int x, int y, IntPtr cursor,
            int width, int height, int frame, IntPtr brush, uint flags);
        [DllImport("user32.dll")] internal static extern bool UpdateLayeredWindow(IntPtr window, IntPtr screen,
            ref Point pos, ref Size size, IntPtr source, ref Point origin, int key, ref Blend blend, int flags);
        [DllImport("gdi32.dll")] internal static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] internal static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")] internal static extern IntPtr CreateDIBSection(IntPtr dc, ref DibHeader header,
            uint colorMode, out IntPtr bits, IntPtr section, uint offset);
        [DllImport("gdi32.dll")] internal static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);
        [DllImport("gdi32.dll")] internal static extern bool GdiFlush();

        internal static bool Measure(IntPtr handle, out Geometry result)
        {
            result = new Geometry();
            IconInfo icon;
            if (handle == IntPtr.Zero || !GetIconInfo(handle, out icon)) return false;
            try
            {
                BitmapInfo bitmap;
                bool mono = icon.Color == IntPtr.Zero;
                if (GetObjectW(mono ? icon.Mask : icon.Color, Marshal.SizeOf(typeof(BitmapInfo)), out bitmap) == 0) return false;
                result.Width = bitmap.Width;
                result.Height = mono ? bitmap.Height / 2 : bitmap.Height;
                result.X = icon.X; result.Y = icon.Y;
                return result.Width > 0 && result.Height > 0;
            }
            finally
            {
                if (icon.Color != IntPtr.Zero) DeleteObject(icon.Color);
                if (icon.Mask != IntPtr.Zero) DeleteObject(icon.Mask);
            }
        }
    }
}
