using System;
using Microsoft.Win32;

namespace MouseDoze
{
    internal sealed class Settings : IStore, IDisposable
    {
        readonly RegistryKey key = Registry.LocalMachine.CreateSubKey(@"SOFTWARE\MouseDoze");
        string[] Read(string name) { return key.GetValue(name) as string[] ?? new string[0]; }
        public string[] Selected {
            get { return Read("Selected"); }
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
        public string Status {
            get { return key.GetValue("State", "Starting...").ToString(); }
            set { if (Status != value) key.SetValue("State", value); }
        }
        public void Dispose() { key.Dispose(); }
    }
}
