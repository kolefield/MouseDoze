using System;
using System.ServiceProcess;
using System.Threading;

namespace MouseDoze
{
    internal sealed class Watcher : ServiceBase
    {
        readonly AutoResetEvent signal = new AutoResetEvent(false);
        volatile bool stopping;
        volatile int state = -1;
        Display display;
        Thread worker;

        Watcher()
        {
            ServiceName = "MouseDoze";
            CanShutdown = true;
            AutoLog = false;
        }

        static void Main() { Run(new Watcher()); }

        protected override void OnStart(string[] args)
        {
            stopping = false;
            state = -1;
            display = new Display(off => { state = off ? 0 : 1; signal.Set(); });
            worker = new Thread(Watch);
            worker.Start();
        }

        void Watch()
        {
            using (var settings = new Settings()) {
                var engine = new Engine(new Hardware(), settings);
                try {
                    while (!stopping) {
                        int snapshot = state;
                        if (snapshot == -1) engine.Restore();
                        else engine.Step(snapshot == 0);
                        signal.WaitOne(engine.NeedsRestore ? 2500 : Timeout.Infinite);
                    }
                } finally {
                    for (int i = 0; i < 3 && engine.NeedsRestore; i++) {
                        engine.Restore();
                        if (engine.NeedsRestore) Thread.Sleep(300);
                    }
                }
            }
        }

        protected override void OnCustomCommand(int command) { if (command == 128) signal.Set(); }

        protected override void OnStop()
        {
            stopping = true;
            display.Dispose();
            signal.Set();
            worker.Join();
        }

        protected override void OnShutdown() { OnStop(); }
    }
}
