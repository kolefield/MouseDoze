using System;
using System.Linq;
using System.Collections.Generic;
[assembly: System.Reflection.AssemblyVersion("1.2.0.0")]

namespace MouseDoze
{
    internal interface IStore
    {
        string[] Selected { get; set; }
        string[] Owned { get; set; }
        string Status { set; }
        string LastCycle { get; set; }
        long RefusalTime { get; set; }
    }

    // Called on one worker thread. The callback only publishes display state.
    internal sealed class Engine
    {
        readonly IHardware hardware;
        readonly IStore store;
        readonly HashSet<string> owned;
        bool armed, active;
        string[] activeConfig;
        internal bool NeedsRestore { get { return owned.Count > 0; } }

        internal Engine(IHardware hardware, IStore store)
        {
            this.hardware = hardware;
            this.store = store;
            owned = new HashSet<string>(store.Owned);
        }

        internal static bool Safe(List<Device> devices, string[] selected, string keyboard)
        {
            var targets = devices.Where(d => selected.Contains(d.Id)).ToList();
            if (targets.Count != selected.Length || !targets.Any(d => d.Mouse)) return false;
            var group = targets[0].Container;
            return group != null && targets.All(d => !d.Keyboard && d.Container == group) &&
                devices.Any(d => d.Id == keyboard && d.Keyboard && d.Ready && d.Container != null && d.Container != group);
        }

        void Remember() { store.Owned = owned.ToArray(); }

        void Report(string result)
        {
            store.LastCycle = "Last cycle at " + DateTime.Now.ToString("HH:mm:ss") + ": " + result;
            store.Status = store.LastCycle;
        }

        internal void Restore()
        {
            active = armed = false;
            if (!NeedsRestore) return;
            var devices = hardware.Scan();
            foreach (var id in owned.ToArray()) {
                var d = devices.Find(x => x.Id == id && !x.Keyboard);
                // A reconnected device normally comes back enabled. Keep the record until seen.
                if (d == null) continue;
                try {
                    if (d.Disabled) hardware.SetEnabled(id, true);
                    else if (!d.Ready) continue;
                    owned.Remove(id);
                    Remember();
                } catch (Exception) { /* retry on next pass, including after service restart */ }
            }
        }

        internal void Step(bool off)
        {
            try {
                var config = store.Selected;
                var selected = config.Skip(1).ToArray();
                if (!off || selected.Length == 0) {
                    Restore();
                    if (selected.Length == 0) store.RefusalTime = 0;
                    armed = !off && !NeedsRestore && selected.Length > 0;
                    store.Status = NeedsRestore ? "Waiting to restore a device. Reconnect it or restart Windows." :
                        armed ? ("Ready for display off. " + store.LastCycle).Trim() : "Protection paused";
                    return;
                }
                if (!armed) {
                    Restore();
                    if (NeedsRestore) store.Status = "Waiting to restore a device.";
                    return;
                }
                var devices = hardware.Scan();
                var targets = devices.Where(x => selected.Contains(x.Id)).ToList();
                if (!Safe(devices, selected, config[0]) || (active ?
                    !activeConfig.SequenceEqual(config) || targets.Any(d => owned.Contains(d.Id) && !d.Disabled) :
                    targets.Any(d => !d.Ready))) {
                    Restore();
                    store.RefusalTime = 0;
                    Report("Protection stopped. Check your mouse and keyboard.");
                    return;
                }
                if (active) return;
                store.RefusalTime = 0;
                int mice = 0, media = 0;
                string refusal = "";
                // A vendor app may hold one interface open. Protect the independent
                // media controls first and keep the successful pauses on a veto.
                foreach (var device in targets.OrderByDescending(d => d.Media)) {
                    if (!device.CanDisable) { refusal = "Unavailable"; continue; }
                    // Write ahead in case the service stops between the native call and its return.
                    owned.Add(device.Id);
                    Remember();
                    try {
                        hardware.SetEnabled(device.Id, false);
                    } catch (DeviceRefused ex) {
                        var current = hardware.Scan();
                        if (!Safe(current, selected, config[0]) ||
                            !current.Any(d => d.Id == device.Id && d.Ready)) throw;
                        owned.Remove(device.Id);
                        Remember();
                        refusal = ex.Message;
                        continue;
                    }
                    if (device.Media) media++; else mice++;
                }
                activeConfig = config;
                active = armed = NeedsRestore;
                if (refusal.Length != 0) store.RefusalTime = DateTime.UtcNow.Ticks;
                Report(String.Format("Paused {0}/{1} mouse, {2}/{3} media. {4}",
                    mice, targets.Count(d => d.Mouse), media, targets.Count(d => d.Media), refusal).Trim());
            } catch (Exception ex) {
                Restore();
                store.RefusalTime = 0;
                Report("Protection stopped. " + ex.Message);
            }
        }
    }
}
