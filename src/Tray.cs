using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.ServiceProcess;
using System.Windows.Forms;
using Microsoft.Win32;

namespace MouseDoze
{
    // Owned by the existing per-user helper. No elevated process stays in the tray.
    internal sealed class Tray : IDisposable
    {
        readonly ContextMenuStrip menu = new ContextMenuStrip();
        readonly NotifyIcon icon = new NotifyIcon();
        readonly Icon image;
        readonly ToolStripMenuItem status, toggle;
        readonly System.Windows.Forms.Timer refresh = new System.Windows.Forms.Timer { Interval = 5000 };
        bool paused;

        internal Tray()
        {
            image = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            status = new ToolStripMenuItem("MouseDoze", image.ToBitmap()) { Enabled = false };
            menu.Items.Add(status);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Open settings", null, delegate { Launch(""); });
            toggle = new ToolStripMenuItem("Pause protection", null,
                delegate { Launch(paused ? "--resume" : "--pause"); });
            menu.Items.Add(toggle);
            menu.Opening += delegate { Refresh(); };
            icon.Icon = image;
            icon.ContextMenuStrip = menu;
            icon.MouseClick += (sender, e) => {
                if (e.Button == MouseButtons.Left) Launch("");
            };
            refresh.Tick += delegate { Refresh(); };
            Refresh();
        }

        internal void Show()
        {
            icon.Visible = true;
            refresh.Start();
        }

        internal void Refresh()
        {
            try {
                using (var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\MouseDoze"))
                using (var service = new ServiceController("MouseDoze")) {
                    var selected = key == null ? null : key.GetValue("Selected") as string[];
                    Update(service.Status == ServiceControllerStatus.Running,
                        selected != null && selected.Length > 1,
                        key != null && Object.Equals(key.GetValue("Paused"), 1),
                        key == null ? "" : key.GetValue("LastCycle", "").ToString());
                }
            } catch (Exception) { Update(false, false, false, ""); }
        }

        internal void Update(bool running, bool configured, bool isPaused, string lastCycle)
        {
            paused = isPaused;
            string label = !running ? "Service unavailable" : !configured ? "Setup required" :
                paused ? "Paused" : lastCycle.Contains("Blocked") ? "Enabled · Last pause was partial" : "Enabled";
            status.Text = "MouseDoze  ·  " + label;
            icon.Text = "MouseDoze — " + label;
            toggle.Text = paused ? "Resume protection" : "Pause protection";
            toggle.Enabled = running && configured;
        }

        internal ContextMenuStrip Menu { get { return menu; } }

        void Launch(string command)
        {
            try {
                string settings = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "MouseDoze.exe");
                using (Process.Start(new ProcessStartInfo(settings, command) { UseShellExecute = true, Verb = "runas" })) {}
            } catch (Win32Exception e) {
                if (e.NativeErrorCode != 1223) MessageBox.Show(e.Message, "MouseDoze");
            }
        }

        public void Dispose()
        {
            refresh.Dispose();
            icon.Visible = false;
            icon.Dispose();
            status.Image.Dispose();
            menu.Dispose();
            image.Dispose();
        }
    }
}
