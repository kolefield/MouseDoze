using System;
using System.Drawing;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Text;
using MouseDoze;

class Checks : IHardware, IStore
{
    [StructLayout(LayoutKind.Sequential)]
    struct Entry { public IntPtr Handle; public uint Type; }
    [DllImport("user32.dll")]
    static extern uint GetRawInputDeviceList([Out] Entry[] data, ref uint count, uint size);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)]
    static extern uint GetRawInputDeviceInfoW(IntPtr device, uint command, StringBuilder data, ref uint size);
    static void CheckPaths(List<Device> devices)
    {
        uint count = 0, size = (uint)Marshal.SizeOf(typeof(Entry));
        GetRawInputDeviceList(null, ref count, size);
        var entries = new Entry[count];
        Assert(GetRawInputDeviceList(entries, ref count, size) == count, "raw device list");
        int found = 0;
        foreach (var e in entries.Where(x => x.Type == 1)) {
            uint len = 1024;
            var name = new StringBuilder(1024);
            GetRawInputDeviceInfoW(e.Handle, 0x20000007, name, ref len);
            string id = KeyboardCheck.Instance(name.ToString());
            if (devices.Any(d => d.Keyboard && d.Id == id)) found++;
        }
        Assert(found > 0, "matched keyboard paths: " + found);
    }
    public string[] Selected { get; set; }
    public string[] Owned { get; set; }
    public string Status { get; set; }
    public string LastCycle { get; set; }
    public long RefusalTime { get; set; }
    string refuse;
    readonly List<Device> inputs = new List<Device>();
    string failOn;
    int calls;
    public List<Device> Scan() { return inputs; }
    public void SetEnabled(string id, bool enabled)
    {
        var d = inputs.Single(x => x.Id == id);
        if (d.Keyboard || d.Container != "receiver") throw new Exception("Unsafe target");
        calls++;
        if (!enabled && id == refuse) throw new DeviceRefused(0x17);
        if (id == failOn) throw new Exception("device failure");
        d.Ready = enabled;
        d.Disabled = !enabled;
    }
    static void Assert(bool value, string name)
    {
        if (!value) throw new Exception(name);
        Console.WriteLine("PASS " + name);
    }

    void Simulate()
    {
        var retry = new WakePolicy();
        Assert(!retry.Wake(1,true), "startup allows wake");
        retry.Off(10);
        Assert(!retry.Wake(8,true), "ignore earlier refusals");
        retry.Off(20);
        retry.Key();
        Assert(!retry.Wake(21,true), "keyboard wakes even after a veto");
        retry.Off(30);
        Assert(!retry.Wake(31,false), "no retry if keyboard unavailable");
        retry.Off(40);
        Assert(retry.Wake(41,true), "retry unsolicited wake after veto");
        retry.Off(50);
        Assert(!retry.Wake(51,true), "no second retry or lockout");
        retry.Off(60);
        Assert(retry.Wake(61,true), "next manual cycle re-arms");
        var mouse = new Device {Id="M", Container="receiver", Ready=true, CanDisable=true};
        var media = new Device {Id="C", Container="receiver", Ready=true, Media=true, CanDisable=true};
        var key = new Device {Id="K", Container="keyboard", Ready=true, Keyboard=true};
        var same = new Device {Id="S", Container="receiver", Ready=true, Keyboard=true};
        var spare = new Device {Id="O", Container="spare", Ready=true, CanDisable=true};
        inputs.AddRange(new[]{mouse, media, same, key, spare});
        Selected = new[]{"K","M","C"};
        Owned = new string[0];
        var e = new Engine(this, this);
        e.Step(true);
        Assert(calls == 0, "start with dark display leaves input alone");
        e.Step(false);
        e.Step(true);
        e.Step(true);
        Assert(calls == 2 && mouse.Disabled && media.Disabled && same.Ready && key.Ready && spare.Ready, "only chosen devices paused");
        e.Step(false);
        Assert(calls == 4 && mouse.Ready && media.Ready && Owned.Length == 0, "display wake");
        e.Step(true);
        key.Ready = false;
        e.Step(true);
        Assert(mouse.Ready && media.Ready, "verified keyboard disconnect restores mouse");
        key.Ready = true;
        e.Step(true);
        Assert(mouse.Ready, "failure stays disarmed until display on");
        Selected = new[]{"S","M"};
        e.Step(false); e.Step(true);
        Assert(mouse.Ready, "shared keyboard rejected");
        Selected = new[]{"K","S","M"};
        e.Step(false); e.Step(true);
        Assert(mouse.Ready && same.Ready, "keyboard as target rejected");
        Selected = new[]{"K","M","C"};
        refuse = "M";
        e.Step(false); e.Step(true); e.Step(true);
        Assert(mouse.Ready && media.Disabled && Owned.SequenceEqual(new[]{"C"}), "keep media protected on vendor veto");
        e.Step(false);
        Assert(media.Ready && !e.NeedsRestore && Status.Contains("Blocked") && RefusalTime > 0, "restore successful subset and retain veto report");
        e.Step(true);
        key.Ready = false;
        e.Step(true);
        Assert(media.Ready && !e.NeedsRestore && RefusalTime == 0, "keyboard disconnect cancels retry during partial protection");
        key.Ready = true;
        refuse = null;
        failOn = "M";
        e.Step(false); e.Step(true);
        Assert(mouse.Ready && Owned.Length == 0, "partial failure rollback");
        failOn = null;
        e.Step(false); e.Step(true);
        e = new Engine(this, this);
        e.Step(true);
        Assert(mouse.Ready && media.Ready && !e.NeedsRestore, "crash journal recovery");
        e.Step(false); e.Step(true);
        failOn = "M";
        e.Step(false);
        Assert(media.Ready && e.NeedsRestore, "one failed restore does not strand other devices");
        failOn = null;
        e.Step(false);
        Assert(mouse.Ready && !e.NeedsRestore, "restore retried");
        e.Step(true);
        Selected = new string[0];
        e.Step(true);
        Assert(mouse.Ready && media.Ready, "pause during display off");
        Selected = new[]{"K","M","C"};
        mouse.Disabled = true; mouse.Ready = false;
        e.Step(false); e.Step(true); e.Step(false);
        Assert(mouse.Disabled && media.Ready, "pre-disabled device preserved");
        Assert(KeyboardCheck.Instance(@"\\?\HID#VID_9999&PID_1111#A&1#{guid}") == @"HID\VID_9999&PID_1111\A&1",
            "keyboard path conversion");
    }

    [STAThread]
    static int Main(string[] args)
    {
        try {
            new Checks().Simulate();
            if (args.Contains("retry-installed")) {
                // Read the installed selection during a real partial cycle. No power commands.
                int requests = 0;
                using (var helper = new Wake(() => requests++, key => 3L)) {
                    helper.Transition(false, 1);
                    for (int i = 0; i < 2; i++) {
                        helper.Transition(true, 2);
                        helper.Transition(false, DateTime.UtcNow.Ticks);
                        var until = DateTime.UtcNow.AddMilliseconds(700);
                        while (DateTime.UtcNow < until) {
                            Application.DoEvents();
                            Thread.Sleep(10);
                        }
                        Assert(requests == 1, i == 0 ? "live selection retry dispatch" : "no retry loop");
                    }
                }
            }
            if (args.Contains("local")) {
                using (var tray = new Tray()) {
                    var menu = tray.Menu;
                    tray.Update(true, false, false, "");
                    Assert(!menu.Items[3].Enabled, "unconfigured mouse cannot resume");
                    tray.Update(true, true, true, "");
                    Assert(menu.Items[3].Enabled && menu.Items[3].Text == "Resume protection", "resume available when paused");
                    tray.Update(true, true, false, "Blocked");
                    Assert(menu.Items[0].Text.Contains("partial") && menu.Items[3].Text == "Pause protection", "tray shows partial protection");
                    menu.Size = menu.GetPreferredSize(Size.Empty);
                    using (var bitmap = new Bitmap(menu.Width, menu.Height)) {
                        menu.DrawToBitmap(bitmap, menu.ClientRectangle);
                        bitmap.Save("out/tray.png");
                    }
                }
                var devices = new Hardware().Scan();
                CheckPaths(devices);
                foreach (var group in devices.GroupBy(x => x.Container))
                    Console.WriteLine("Group {0} mouse {1} media {2} keyboard {3} can pause {4}",
                        group.Key == null ? "unknown" : "identified", group.Count(x => x.Mouse),
                        group.Count(x => x.Media), group.Count(x => x.Keyboard), group.Count(x => x.CanDisable));
                Assert(devices.Any(m => m.Mouse && m.CanDisable && devices.Any(k => k.Keyboard &&
                    Engine.Safe(devices, new[]{m.Id}, k.Id))), "separate hardware present");
                using (var ready = new ManualResetEvent(false))
                using (var monitor = new Display(off => { Console.WriteLine("Display off = " + off); ready.Set(); }))
                    Assert(ready.WaitOne(5000), "initial power notification");
                Application.EnableVisualStyles();
                using (var form = new Window()) {
                    form.Populate(devices, new[]{"K",devices.First(d => d.Mouse && d.CanDisable).Id}, "Protection paused");
                    using (var image = new Bitmap(form.Width, form.Height)) {
                        var h = form.Handle;
                        foreach (Control c in form.Controls) h = c.Handle;
                        form.DrawToBitmap(image, new Rectangle(Point.Empty, form.Size));
                        image.Save("out/preview.png");
                    }
                }
            }
            return 0;
        } catch (Exception e) { Console.Error.WriteLine(e); return 1; }
    }
}
