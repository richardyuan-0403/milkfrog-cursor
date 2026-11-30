using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace MilkFrog
{
    // Custom application cursors have no system role. Their temporary enlarged
    // image follows the real hotspot in a click-through, nonactivating window.
    internal sealed class CursorOverlay : NativeWindow, IDisposable
    {
        private IntPtr lastCursor;
        private Size lastSize;
        private bool visible;

        internal CursorOverlay()
        {
            CreateHandle(new CreateParams {
                Caption = "MilkFrog cursor magnification", Style = unchecked((int)0x80000000),
                ExStyle = 0x08000000 | 0x80000 | 0x80 | 0x20 | 0x8, Width = 1, Height = 1
            });
        }

        protected override void WndProc(ref Message msg)
        {
            if (msg.Msg == 0x84) { msg.Result = new IntPtr(-1); return; } // HTTRANSPARENT
            if (msg.Msg == 0x21) { msg.Result = new IntPtr(3); return; }  // MA_NOACTIVATE
            base.WndProc(ref msg);
        }

        internal bool ShowCursor(IntPtr cursor, Native.Geometry original, Point position, Size size)
        {
            position.Offset(-(int)Math.Round(original.X * size.Width / (double)original.Width),
                            -(int)Math.Round(original.Y * size.Height / (double)original.Height));
            if (!visible || lastCursor != cursor || lastSize != size)
            {
                if (!PaintCursor(cursor, position, size)) { Hide(); return false; }
                lastCursor = cursor; lastSize = size;
            }
            visible = Native.SetWindowPos(Handle, new IntPtr(-1), position.X, position.Y, 0, 0, 0x51);
            return visible;
        }

        private bool PaintCursor(IntPtr cursor, Point position, Size size)
        {
            var header = new Native.DibHeader { Size = 40, Width = size.Width, Height = -size.Height, Planes = 1, Bpp = 32 };
            IntPtr dc = Native.CreateCompatibleDC(IntPtr.Zero);
            if (dc == IntPtr.Zero) return false;
            IntPtr bits, old = IntPtr.Zero;
            IntPtr dib = Native.CreateDIBSection(dc, ref header, 0, out bits, IntPtr.Zero, 0);
            try
            {
                if (dib == IntPtr.Zero) return false;
                old = Native.SelectObject(dc, dib);
                int bytes = size.Width * size.Height * 4;
                byte[] dark = new byte[bytes], light = new byte[bytes];
                Marshal.Copy(dark, 0, bits, bytes);
                if (!Native.DrawIconEx(dc, 0, 0, cursor, size.Width, size.Height, 0, IntPtr.Zero, 3)) return false;
                Native.GdiFlush();
                Marshal.Copy(bits, dark, 0, bytes);
                for (int i = 0; i < bytes; i++) light[i] = 255;
                Marshal.Copy(light, 0, bits, bytes);
                if (!Native.DrawIconEx(dc, 0, 0, cursor, size.Width, size.Height, 0, IntPtr.Zero, 3)) return false;
                Native.GdiFlush();
                Marshal.Copy(bits, light, 0, bytes);
                // Recover premultiplied alpha for both ARGB and classic masked cursors.
                for (int i = 0; i < bytes; i += 4)
                    dark[i + 3] = (byte)Math.Max(0, Math.Min(255, 255 - (light[i] - dark[i])));
                Marshal.Copy(dark, 0, bits, bytes);
                var origin = Point.Empty;
                var blend = new Native.Blend { Opacity = 255, Format = 1 };
                return Native.UpdateLayeredWindow(Handle, IntPtr.Zero, ref position, ref size, dc, ref origin, 0, ref blend, 2);
            }
            finally
            {
                if (old != IntPtr.Zero) Native.SelectObject(dc, old);
                if (dib != IntPtr.Zero) Native.DeleteObject(dib);
                Native.DeleteDC(dc);
            }
        }

        internal void Hide()
        {
            if (visible) Native.ShowWindow(Handle, 0);
            visible = false; lastCursor = IntPtr.Zero;
        }
        public void Dispose() { Hide(); DestroyHandle(); }
    }

    internal sealed class CursorZoom : IDisposable
    {
        private sealed class Role
        {
            internal uint Id;
            internal string Name;
            internal Role(uint id, string name) { Id = id; Name = name; }
        }
        private static readonly Role[] roles = {
            new Role(32512,"Arrow"), new Role(32513,"IBeam"), new Role(32514,"Wait"), new Role(32515,"Crosshair"),
            new Role(32516,"UpArrow"), new Role(32631,"NWPen"), new Role(32642,"SizeNWSE"), new Role(32643,"SizeNESW"),
            new Role(32644,"SizeWE"), new Role(32645,"SizeNS"), new Role(32646,"SizeAll"), new Role(32648,"No"),
            new Role(32649,"Hand"), new Role(32650,"AppStarting"), new Role(32651,"Help"), new Role(32671,"Pin"),
            new Role(32672,"Person")
        };
        private readonly Dictionary<IntPtr, Role> standard = new Dictionary<IntPtr, Role>();
        private IntPtr source, saved, fullSize;
        private Native.Geometry normal;
        private Role role;
        private string originalFile;
        private Size applied;
        private CursorOverlay overlay;

        internal CursorZoom()
        {
            foreach (Role item in roles)
            {
                IntPtr handle = Native.LoadCursorW(IntPtr.Zero, new IntPtr(item.Id));
                if (handle != IntPtr.Zero) standard[handle] = item;
            }
        }

        private static string ConfiguredFile(Role item)
        {
            using (RegistryKey cursors = Registry.CurrentUser.OpenSubKey(@"Control Panel\Cursors"))
            {
                string value = cursors == null ? null : cursors.GetValue(item.Name) as string;
                if (String.IsNullOrWhiteSpace(value) || value.StartsWith(@"\\", StringComparison.Ordinal)) return null;
                return Environment.ExpandEnvironmentVariables(value);
            }
        }

        internal void Show(IntPtr cursor, Point position, double scale)
        {
            if (source != cursor)
            {
                Restore();
                if (!Native.Measure(cursor, out normal)) return;
                source = cursor;
                if (standard.TryGetValue(cursor, out role))
                {
                    saved = Native.CopyImage(cursor, 2, normal.Width, normal.Height, 0);
                    if (saved == IntPtr.Zero) role = null;
                    else
                    {
                        originalFile = ConfiguredFile(role);
                        if (originalFile != null && originalFile.EndsWith(".cur", StringComparison.OrdinalIgnoreCase))
                            fullSize = Native.LoadImageW(IntPtr.Zero, originalFile, 2, Math.Min(768, normal.Width * 3),
                                Math.Min(768, normal.Height * 3), 0x10);
                    }
                }
            }
            if (source == IntPtr.Zero) return;
            var size = new Size(Math.Max(1, (int)Math.Min(768, Math.Round(normal.Width * scale))),
                                Math.Max(1, (int)Math.Min(768, Math.Round(normal.Height * scale))));
            if (role != null)
            {
                if (size == applied) return;
                IntPtr zoomed = IntPtr.Zero;
                if (fullSize != IntPtr.Zero)
                    zoomed = Native.CopyImage(fullSize, 2, size.Width, size.Height, 0);
                else if (originalFile != null)
                    zoomed = Native.LoadImageW(IntPtr.Zero, originalFile, 2, size.Width, size.Height, 0x10);
                if (zoomed == IntPtr.Zero)
                    zoomed = Native.CopyImage(saved, 2, size.Width, size.Height, 0);
                if (zoomed != IntPtr.Zero)
                {
                    if (Native.SetSystemCursor(zoomed, role.Id)) { applied = size; return; }
                    Native.DestroyCursor(zoomed);
                }
                RestoreSystem();
                role = null;
            }
            if (overlay == null) overlay = new CursorOverlay();
            overlay.ShowCursor(cursor, normal, position, size);
        }

        private void RestoreSystem()
        {
            if (fullSize != IntPtr.Zero) { Native.DestroyCursor(fullSize); fullSize = IntPtr.Zero; }
            if (saved == IntPtr.Zero) return;
            Native.Geometry current;
            if (!applied.IsEmpty && role != null && Native.Measure(source, out current)
                && current.Width == applied.Width && current.Height == applied.Height
                && String.Equals(originalFile, ConfiguredFile(role), StringComparison.OrdinalIgnoreCase))
            {
                if (Native.SetSystemCursor(saved, role.Id)) saved = IntPtr.Zero;
            }
            if (saved != IntPtr.Zero) Native.DestroyCursor(saved);
            saved = IntPtr.Zero; applied = Size.Empty;
        }

        internal void Restore()
        {
            RestoreSystem();
            if (overlay != null) overlay.Hide();
            source = IntPtr.Zero; role = null; originalFile = null;
        }

        public void Dispose() { Restore(); if (overlay != null) overlay.Dispose(); }
    }
}
