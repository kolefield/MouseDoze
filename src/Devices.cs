using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace MouseDoze
{
    internal sealed class DeviceRefused : Exception
    {
        internal DeviceRefused(uint result) : base("Blocked (0x" + result.ToString("X2") + ").") {}
    }

    internal class Device
    {
        internal string Id, Name, Container;
        internal bool Ready, Disabled, CanDisable, Keyboard, Media;
        internal bool Mouse { get { return !Keyboard && !Media; } }
    }

    internal interface IHardware
    {
        List<Device> Scan();
        void SetEnabled(string id, bool enabled);
    }

    internal sealed class Hardware : IHardware
    {
        const string Mouse = "{4d36e96f-e325-11ce-bfc1-08002be10318}";
        const string Keyboard = "{4d36e96b-e325-11ce-bfc1-08002be10318}";
        const string Hid = "{745a17a0-74d3-11d0-b6fe-00a0c90f57da}";

        [StructLayout(LayoutKind.Sequential)]
        struct PropertyKey { public Guid Set; public uint Property; }

        [DllImport("cfgmgr32.dll", CharSet=CharSet.Unicode)]
        static extern uint CM_Get_Device_ID_List_SizeW(out uint length, string filter, uint flags);
        [DllImport("cfgmgr32.dll", CharSet=CharSet.Unicode)]
        static extern uint CM_Get_Device_ID_ListW(string filter, [Out] char[] data, uint length, uint flags);
        [DllImport("cfgmgr32.dll", CharSet=CharSet.Unicode)]
        static extern uint CM_Locate_DevNodeW(out uint node, string id, uint flags);
        [DllImport("cfgmgr32.dll")]
        static extern uint CM_Get_DevNode_Status(out uint status, out uint problem, uint node, uint flags);
        [DllImport("cfgmgr32.dll", CharSet=CharSet.Unicode)]
        static extern uint CM_Get_DevNode_Registry_PropertyW(uint node, uint key, out uint type,
            [Out] byte[] data, ref uint bytes, uint flags);
        [DllImport("cfgmgr32.dll", CharSet=CharSet.Unicode)]
        static extern uint CM_Get_DevNode_PropertyW(uint node, ref PropertyKey key, out uint type,
            [Out] byte[] data, ref uint bytes, uint flags);
        [DllImport("cfgmgr32.dll")]
        static extern uint CM_Disable_DevNode(uint node, uint flags);
        [DllImport("cfgmgr32.dll")]
        static extern uint CM_Enable_DevNode(uint node, uint flags);

        static void Check(uint error)
        {
            if (error != 0) throw new InvalidOperationException("Windows device error 0x" + error.ToString("X2"));
        }

        static string Read(uint node, uint key)
        {
            byte[] data = new byte[2048];
            uint size = (uint)data.Length, type;
            if (CM_Get_DevNode_Registry_PropertyW(node, key, out type, data, ref size, 0) != 0 ||
                type != (key == 2 ? 7u : 1u))
                return "";
            return Encoding.Unicode.GetString(data, 0, (int)size).TrimEnd('\0');
        }

        static string Container(uint node)
        {
            var key = new PropertyKey {Set = new Guid("8c7ed206-3f8a-4827-b3ab-ae9e1faefc6c"), Property = 2};
            byte[] data = new byte[16];
            uint size = 16, type;
            if (CM_Get_DevNode_PropertyW(node, ref key, out type, data, ref size, 0) == 0 && type == 13) {
                Guid value = new Guid(data);
                if (value != Guid.Empty && value != new Guid("00000000-0000-0000-ffff-ffffffffffff"))
                    return value.ToString();
            }
            return null;
        }

        static string[] Ids(string deviceClass)
        {
            // CM_GETIDLIST_FILTER_CLASS | CM_GETIDLIST_FILTER_PRESENT
            const uint flags = 0x300;
            for (int i = 0; i < 3; i++) {
                uint size;
                Check(CM_Get_Device_ID_List_SizeW(out size, deviceClass, flags));
                char[] data = new char[size];
                uint result = CM_Get_Device_ID_ListW(deviceClass, data, size, flags);
                if (result == 0x1A) continue;
                Check(result);
                return new string(data).Split(new[]{'\0'}, StringSplitOptions.RemoveEmptyEntries);
            }
            throw new InvalidOperationException("The list of input devices keeps changing.");
        }

        static Device Inspect(string id, out uint node)
        {
            node = 0;
            uint status, problem;
            if (!id.StartsWith(@"HID\", StringComparison.OrdinalIgnoreCase) ||
                CM_Locate_DevNodeW(out node, id, 0) != 0 ||
                CM_Get_DevNode_Status(out status, out problem, node, 0) != 0)
                return null;
            string deviceClass = Read(node, 9);
            bool keyboard = Keyboard.Equals(deviceClass, StringComparison.OrdinalIgnoreCase);
            bool media = Hid.Equals(deviceClass, StringComparison.OrdinalIgnoreCase) &&
                Read(node, 2).Split('\0').Contains("HID_DEVICE_UP:000C_U:0001", StringComparer.OrdinalIgnoreCase);
            if (!keyboard && !media && !Mouse.Equals(deviceClass, StringComparison.OrdinalIgnoreCase)) return null;
            string name = Read(node, 13);
            if (name.Length == 0) name = Read(node, 1);
            return new Device {
                Id = id.ToUpperInvariant(), Name = name, Container = Container(node), Keyboard = keyboard, Media = media,
                Ready = (status & 8) != 0 && problem == 0,
                Disabled = problem == 22, CanDisable = (status & 0x2000) != 0
            };
        }

        public List<Device> Scan()
        {
            uint node;
            return Ids(Mouse).Concat(Ids(Keyboard)).Concat(Ids(Hid)).Select(id => Inspect(id, out node))
                .Where(d => d != null).ToList();
        }

        public void SetEnabled(string id, bool enabled)
        {
            uint node;
            Device d = Inspect(id, out node);
            if (d == null || d.Keyboard || (enabled ? !d.Disabled : (!d.Ready || !d.CanDisable)))
                throw new InvalidOperationException("Mouse state changed. Check your connection.");
            // CM_DISABLE_UI_NOT_OK, deliberately omit CM_DISABLE_PERSIST.
            if (enabled) Check(CM_Enable_DevNode(node, 0));
            else {
                uint result = CM_Disable_DevNode(node, 4);
                if (result != 0) throw new DeviceRefused(result);
            }
        }
    }
}
