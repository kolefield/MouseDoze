using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using System.ServiceProcess;
using System.Collections.Generic;

namespace MouseDoze
{
    internal sealed class Window : Form
    {
        readonly Hardware hardware = new Hardware();
        readonly ComboBox mice = new ComboBox {DropDownStyle = ComboBoxStyle.DropDownList};
        readonly CheckBox media = new CheckBox {Text = "Include this mouse’s media buttons", AutoSize = true};
        readonly CheckBox retry = new CheckBox {Text = "Retry once if Windows blocks a pause", AutoSize = true, Checked = true};
        readonly Label detail = new Label(), status = new Label(), safety = new Label();
        readonly Button save = new Button {Text = "Enable"}, pause = new Button {Text = "Pause && restore"};
        readonly Color ink = Color.FromArgb(25, 42, 58), teal = Color.FromArgb(0, 102, 98);
        List<Device> devices;
        string keyboard;
        bool listening;

        [STAThread]
        static int Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            if (args.Length == 1 && (args[0] == "--pause" || args[0] == "--resume")) {
                try {
                    using (var config = new Settings()) {
                        var pauseNow = args[0] == "--pause";
                        var saved = config.Saved;
                        if (!pauseNow && (saved.Length < 2 ||
                            !Engine.Safe(new Hardware().Scan(), saved.Skip(1).ToArray(), saved[0]))) {
                            throw new InvalidOperationException("Reconnect your mouse and verified keyboard, or open MouseDoze settings to set them up again.");
                        }
                        SetPaused(config, pauseNow);
                    }
                    return 0;
                } catch (Exception e) {
                    MessageBox.Show(e.Message, "MouseDoze", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return 1;
                }
            }
            Application.Run(new Window());
            return 0;
        }

        static void SetPaused(Settings config, bool paused)
        {
            using (var service = new ServiceController("MouseDoze")) {
                if (service.Status == ServiceControllerStatus.Stopped) service.Start();
                service.WaitForStatus(ServiceControllerStatus.Running, TimeSpan.FromSeconds(8));
                config.Paused = paused;
                service.ExecuteCommand(128);
            }
        }

        void Place(Control c, int y, int w, int h, int x = 26)
        {
            c.SetBounds(x, y, w, h);
            Controls.Add(c);
        }

        internal Window()
        {
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            Text = "MouseDoze";
            Font = new Font("Segoe UI", 10);
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScaleDimensions = new SizeF(96, 96);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            BackColor = Color.White;
            ForeColor = ink;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(534, 496);
            Place(new Label {Text = "MouseDoze", Font = new Font("Segoe UI", 19, FontStyle.Bold)}, 17, 480, 42);
            status.ForeColor = teal;
            Place(status, 64, 484, 47);
            Place(new Label {Text = "Mouse to pause while the displays are off", Font = new Font(Font, FontStyle.Bold)}, 117, 480, 24);
            Place(mice, 145, 480, 30);
            Place(detail, 180, 480, 27);
            Place(media, 208, 480, 28);
            Place(retry, 240, 480, 28);
            Place(new Label { Text = "If the screens wake without your verified keyboard, turn them back off once. You may see a brief flash." }, 269, 456, 55, 46);
            Place(new Label {Text = "Keyboard safety check", Font = new Font(Font, FontStyle.Bold)}, 334, 480, 24);
            Place(safety, 363, 480, 66);
            Place(pause, 436, 153, 39);
            Place(save, 436, 147, 39, 359);
            save.FlatStyle = FlatStyle.Flat;
            save.BackColor = teal;
            save.ForeColor = Color.White;
            mice.SelectedIndexChanged += delegate { Changed(); };
            save.Click += delegate { Apply(true); };
            pause.Click += delegate { Apply(false); };
            Shown += delegate { LoadDevices(); };
            FormClosed += delegate { if (listening) KeyboardCheck.Listen(IntPtr.Zero); };
        }

        internal void LoadDevices()
        {
            try {
                using (var config = new Settings()) {
                    retry.Checked = config.Retry;
                    Populate(hardware.Scan(), config.Saved, config.Paused ? "Protection paused" : config.Status);
                }
            } catch (Exception e) { Error(e.Message); }
        }

        internal void Populate(List<Device> inputs, string[] config, string state)
        {
            devices = inputs;
            keyboard = null;
            status.Text = state;
            mice.Items.Clear();
            foreach (var group in devices.Where(d => d.Mouse && d.Container != null && d.Ready && d.CanDisable)
                                          .GroupBy(d => d.Container)) {
                Device d = group.OrderByDescending(x => x.Name.Length).First();
                int index = mice.Items.Add(new Choice {Name = d.Name + "  ·  " + d.Id.Split('\\')[1].Split('&').Take(2)
                    .Aggregate((a,b) => a + " " + b), Container = group.Key});
                if (group.Any(x => config.Skip(1).Contains(x.Id))) mice.SelectedIndex = index;
            }
            if (mice.SelectedIndex < 0 && mice.Items.Count == 1) mice.SelectedIndex = 0;
            Changed();
            media.Checked = devices.Any(d => d.Media && config.Contains(d.Id));
            pause.Enabled = true;
        }

        sealed class Choice
        {
            internal string Name, Container;
            public override string ToString() { return Name; }
        }

        Device[] Group()
        {
            var choice = mice.SelectedItem as Choice;
            return choice == null ? new Device[0] : devices.Where(d => !d.Keyboard && d.Container == choice.Container &&
                d.Ready && d.CanDisable).ToArray();
        }

        void Changed()
        {
            var group = Group();
            media.Enabled = group.Any(d => d.Media);
            media.Checked = false;
            detail.Text = group.Length == 0 ? (mice.Items.Count > 0 ? "Choose a mouse from the list." :
                "No supported mouse found. Connect it and reopen MouseDoze.") :
                "Mouse interfaces: " + group.Count(d => d.Mouse) + "     Media controls: " + group.Count(d => d.Media);
            keyboard = null;
            save.Enabled = false;
            safety.Text = "Select a mouse first. A separate USB or Bluetooth keyboard is required.";
            if (group.Length == 0) return;
            safety.Text = "Press Shift on a separate keyboard, then choose Enable. MouseDoze checks the device identity only. No keys are saved.";
            if (Visible && !listening) {
                KeyboardCheck.Listen(Handle);
                listening = true;
            }
        }

        protected override void WndProc(ref Message m)
        {
            if (listening && m.Msg == 0xff && keyboard == null && mice.SelectedItem != null) {
                var id = KeyboardCheck.Identify(m.LParam);
                var group = Group();
                if (Engine.Safe(devices, group.Select(d => d.Id).ToArray(), id)) {
                    keyboard = id;
                    KeyboardCheck.Listen(IntPtr.Zero);
                    listening = false;
                    safety.Text = "Separate keyboard verified. Press a key to wake the displays. If the keyboard disconnects, MouseDoze releases the mouse.";
                    save.Enabled = true;
                } else safety.Text = "Use a separate physical keyboard. A shared receiver or virtual keyboard cannot pass this check.";
            }
            base.WndProc(ref m);
        }

        void Error(string message) { MessageBox.Show(this, message, "MouseDoze", MessageBoxButtons.OK, MessageBoxIcon.Warning); }

        void Apply(bool enable)
        {
            try {
                var ids = Group().Where(d => d.Mouse || media.Checked).Select(d => d.Id).ToArray();
                if (enable && !Engine.Safe(hardware.Scan(), ids, keyboard)) {
                    Error("Devices changed. Reopen MouseDoze and check your keyboard.");
                    return;
                }
                using (var config = new Settings()) {
                    if (enable) {
                        config.Retry = retry.Checked;
                        config.Selected = new[]{keyboard}.Concat(ids).ToArray();
                    }
                    SetPaused(config, !enable);
                    status.Text = enable ? "Enabled. You can close this window. MouseDoze starts with Windows." :
                        "Paused. MouseDoze will release any devices it controls.";
                    pause.Enabled = enable;
                }
            } catch (Exception e) { Error(e.Message); }
        }
    }
}
