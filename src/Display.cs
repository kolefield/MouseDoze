using System;
using System.ComponentModel;
using System.Runtime.InteropServices;

namespace MouseDoze
{
    internal sealed class Display : IDisposable
    {
        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        delegate uint Notify(IntPtr context, uint type, IntPtr info);
        [StructLayout(LayoutKind.Sequential)]
        struct Subscription { public Notify Callback; public IntPtr Context; }

        [DllImport("powrprof.dll")]
        static extern uint PowerSettingRegisterNotification(ref Guid key, uint flags,
            ref Subscription callback, out IntPtr handle);
        [DllImport("powrprof.dll")]
        static extern uint PowerSettingUnregisterNotification(IntPtr handle);

        static readonly Guid ConsoleState = new Guid("6FE69556-704A-47A0-8F24-C28D936FDA47");
        readonly Action<bool> changed;
        readonly Notify notify;
        IntPtr handle;

        internal Display(Action<bool> changed)
        {
            this.changed = changed;
            notify = OnPower;
            var subscription = new Subscription {Callback = notify};
            var key = ConsoleState;
            uint result = PowerSettingRegisterNotification(ref key, 2, ref subscription, out handle);
            if (result != 0) throw new Win32Exception((int)result);
        }

        uint OnPower(IntPtr context, uint type, IntPtr info)
        {
            if (type == 0x8013 && info != IntPtr.Zero &&
                (Guid)Marshal.PtrToStructure(info, typeof(Guid)) == ConsoleState &&
                Marshal.ReadInt32(info, 16) >= 4) {
                changed(Marshal.ReadInt32(info, 20) == 0);
            }
            return 0;
        }

        public void Dispose()
        {
            if (handle != IntPtr.Zero) PowerSettingUnregisterNotification(handle);
            handle = IntPtr.Zero;
            GC.KeepAlive(notify);
        }
    }
}
