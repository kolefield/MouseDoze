using System;
using Microsoft.Win32;

namespace MouseDoze
{
    internal sealed class Settings : IStore, IDisposable
    {
        readonly RegistryKey key = Registry.LocalMachine.CreateSubKey(@"SOFTWARE\MouseDoze");
        internal bool Paused {
            get { return Object.Equals(key.GetValue("Paused"), 1); }
            set { key.SetValue("Paused", value ? 1 : 0, RegistryValueKind.DWord); }
        }
        internal string[] Saved { get { return Read("Selected"); } }
        string[] Read(string name) { return key.GetValue(name) as string[] ?? new string[0]; }
        public string[] Selected {
            get { return Paused ? new string[0] : Saved; }
            set { key.SetValue("Selected", value, RegistryValueKind.MultiString); }
        }
        public string[] Owned {
            get { return Read("Owned"); }
            set { key.SetValue("Owned", value, RegistryValueKind.MultiString); }
        }
        public string LastCycle {
            get { return key.GetValue("LastCycle", "").ToString(); }
            set { key.SetValue("LastCycle", value); }
        }
        public long RefusalTime {
            get { return (long)key.GetValue("RefusalTime", 0L); }
            set { if (value != RefusalTime) key.SetValue("RefusalTime", value, RegistryValueKind.QWord); }
        }
        internal bool Retry {
            get { return (int)key.GetValue("Retry", 1) == 1; }
            set { key.SetValue("Retry", value ? 1 : 0, RegistryValueKind.DWord); }
        }
        public string Status {
            get { return key.GetValue("State", "Starting...").ToString(); }
            set { if (Status != value) key.SetValue("State", value); }
        }
        public void Dispose() { key.Dispose(); }
    }
}
