using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.ServiceProcess;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace MouseDoze
{
    // At most one retry for a display-off cycle. Never re-arm on our own command.
    internal sealed class WakePolicy
    {
        bool ignoreNextOff;
        long offTime;
        bool keyboard;
        internal bool Armed { get { return offTime != 0; } }

        internal void Off(long now)
        {
            offTime = ignoreNextOff ? 0 : now;
            ignoreNextOff = false;
            keyboard = false;
        }
        internal void Key() { keyboard = true; }
        internal bool Wake(long refusal, bool safe)
        {
            bool retry = Armed && safe && !keyboard && refusal >= offTime;
            offTime = 0;
            ignoreNextOff = retry;
            return retry;
        }
    }

    // Runs in the interactive session without elevation. The service alone controls devices.
    internal sealed class Wake : Form
    {
        readonly WakePolicy policy = new WakePolicy();
        readonly System.Windows.Forms.Timer settle = new System.Windows.Forms.Timer { Interval = 300 };
        Display display;
        bool listening;
        bool? dark;
        string[] config;
        long wakeTime;
        readonly Action turnOff;
        readonly Func<RegistryKey,long> getRefusal;

        internal Wake(Action turnOff, Func<RegistryKey,long> getRefusal)
        {
            this.turnOff = turnOff;
            this.getRefusal = getRefusal;
            settle.Tick += delegate { FinishWake(); };
        }

        [DllImport("user32.dll")]
        static extern IntPtr SendMessageTimeout(IntPtr hwnd, uint msg, UIntPtr param,
            IntPtr value, uint flags, uint timeout, out UIntPtr result);
        [DllImport("kernel32.dll")]
        static extern uint WTSGetActiveConsoleSessionId();

        [STAThread]
        static void Main()
        {
            bool first;
            using (var mutex = new Mutex(true, @"Local\MouseDoze.Wake", out first)) {
                if (!first) return;
                Application.EnableVisualStyles();
                using (var tray = new Tray())
                using (var window = new Wake(TurnOff, key => (long)key.GetValue("RefusalTime", 0L))) {
                    window.StartListening();
                    tray.Show();
                    Application.Run();
                }
            }
        }

        internal void StartListening()
        {
            var handle = Handle;
            display = new Display(off => {
                long now = DateTime.UtcNow.Ticks;
                try { BeginInvoke(new Action(() => Transition(off, now))); }
                catch (InvalidOperationException) { } // window already closed
            });
        }

        static string[] Selection(RegistryKey key)
        {
            if (key == null || Object.Equals(key.GetValue("Paused"), 1) ||
                !Object.Equals(key.GetValue("Retry", 1), 1)) return new string[0];
            return key.GetValue("Selected") as string[] ?? new string[0];
        }

        internal void Transition(bool off, long now)
        {
            if (dark == off) return;
            bool initial = !dark.HasValue;
            dark = off;
            if (initial) return; // do not intercept the first wake after starting in darkness
            settle.Stop();
            if (off) {
                Unlisten();
                policy.Off(now);
                if (!policy.Armed) return;
                try {
                    using (var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\MouseDoze"))
                        config = Selection(key);
                    if (config.Length < 2) return;
                    KeyboardCheck.Listen(Handle, true);
                    listening = true;
                } catch (Exception) { Unlisten(); }
            } else if (listening) {
                wakeTime = now;
                settle.Start();
            }
        }

        protected override void WndProc(ref Message message)
        {
            if (listening && message.Msg == 0xff) {
                try {
                    string input = KeyboardCheck.Identify(message.LParam);
                    if (input == null || input == config[0]) policy.Key();
                } catch (Exception) { policy.Key(); }
            }
            base.WndProc(ref message);
        }

        void FinishWake()
        {
            settle.Stop();
            try {
                if (dark != false || !listening) return;
                using (var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\MouseDoze"))
                using (var watcher = new ServiceController("MouseDoze")) {
                    if (!Selection(key).SequenceEqual(config) || watcher.Status != ServiceControllerStatus.Running) return;
                    long refusal = getRefusal(key);
                    if (refusal == 0 || refusal > wakeTime) return;
                    var devices = new Hardware().Scan();
                    bool safe = Engine.Safe(devices, config.Skip(1).ToArray(), config[0]) &&
                        WTSGetActiveConsoleSessionId() == System.Diagnostics.Process.GetCurrentProcess().SessionId &&
                        DateTime.UtcNow.Ticks - wakeTime < TimeSpan.FromSeconds(3).Ticks;
                    if (!policy.Wake(refusal, safe)) return;
                    turnOff();
                }
            } catch (Exception) { /* allow wake on any error */ }
            finally { Unlisten(); }
        }

        static void TurnOff()
        {
            UIntPtr result;
            SendMessageTimeout((IntPtr)0xffff, 0x112, (UIntPtr)0xf170, (IntPtr)2, 2, 500, out result);
        }

        void Unlisten()
        {
            if (!listening) return;
            listening = false;
            try { KeyboardCheck.Listen(IntPtr.Zero); }
            catch (Exception) { Application.ExitThread(); }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) {
                settle.Dispose();
                Unlisten();
                if (display != null) display.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
