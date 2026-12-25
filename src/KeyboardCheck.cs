using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;

namespace MouseDoze
{
    // Read only the input header (source handle), never the key data.
    static class KeyboardCheck
    {
        [StructLayout(LayoutKind.Sequential)]
        struct Registration { public ushort Page, Usage; public uint Flags; public IntPtr Window; }
        [StructLayout(LayoutKind.Sequential)]
        struct Header { public uint Type, Size; public IntPtr Device, Param; }

        [DllImport("user32.dll", SetLastError=true)]
        static extern bool RegisterRawInputDevices(ref Registration entry, uint count, uint size);
        [DllImport("user32.dll")]
        static extern uint GetRawInputData(IntPtr input, uint command, out Header header, ref uint size, uint headerSize);
        [DllImport("user32.dll", CharSet=CharSet.Unicode)]
        static extern uint GetRawInputDeviceInfoW(IntPtr device, uint command, StringBuilder data, ref uint size);

        internal static void Listen(IntPtr window, bool whileDark = false)
        {
            var entry = new Registration {Page = 1, Usage = 6, Window = window,
                Flags = window == IntPtr.Zero ? 1u : (whileDark ? 0x100u : 0u)};
            if (!RegisterRawInputDevices(ref entry, 1, (uint)Marshal.SizeOf(entry)))
                throw new Win32Exception(Marshal.GetLastWin32Error());
        }

        internal static string Instance(string path)
        {
            int end = path.LastIndexOf("#{", StringComparison.Ordinal);
            if (!path.StartsWith(@"\\?\HID#", StringComparison.OrdinalIgnoreCase) || end < 9) return null;
            return path.Substring(4, end - 4).Replace('#', '\\').ToUpperInvariant();
        }

        internal static string Identify(IntPtr input)
        {
            uint size = (uint)Marshal.SizeOf(typeof(Header));
            Header header;
            if (GetRawInputData(input, 0x10000005, out header, ref size, size) != size ||
                header.Type != 1 || header.Device == IntPtr.Zero) return null;
            size = 1024;
            var name = new StringBuilder((int)size);
            if (GetRawInputDeviceInfoW(header.Device, 0x20000007, name, ref size) == uint.MaxValue) return null;
            return Instance(name.ToString());
        }
    }
}
