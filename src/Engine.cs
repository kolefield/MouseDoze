using System;
using System.Linq;
using System.Collections.Generic;

namespace MouseDoze
{
    internal interface IStore
    {
        string[] Selected { get; set; }
        string[] Owned { get; set; }
        string Status { set; }
    }

    // Called on one worker thread. The callback only publishes display state.
    internal sealed class Engine
    {
        readonly IHardware hardware;
        readonly IStore store;
        readonly HashSet<string> owned;
        bool armed, active;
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
                    armed = !off && !NeedsRestore && selected.Length > 0;
                    store.Status = NeedsRestore ? "Waiting to restore a device. Reconnect it or restart Windows." :
                        armed ? "Ready for display off" : "Protection paused";
                    return;
                }
                if (!armed) {
                    Restore();
                    store.Status = "Waiting for the display to turn on";
                    return;
                }
                var devices = hardware.Scan();
                var targets = devices.Where(x => selected.Contains(x.Id)).ToList();
                if (!Safe(devices, selected, config[0]) || (active ?
                    !owned.SetEquals(selected) || targets.Any(d => !d.Disabled) :
                    targets.Any(d => !d.Ready || !d.CanDisable))) {
                    Restore();
                    store.Status = "Skipped this cycle. Check your mouse and separate keyboard.";
                    return;
                }
                if (active) return;
                foreach (var device in targets) {
                    // Write ahead in case the service stops between the native call and its return.
                    owned.Add(device.Id);
                    Remember();
                    hardware.SetEnabled(device.Id, false);
                }
                active = true;
                store.Status = "Display off. Selected mouse paused.";
            } catch (Exception ex) {
                Restore();
                store.Status = "Protection stopped. " + ex.Message;
            }
        }
    }
}
