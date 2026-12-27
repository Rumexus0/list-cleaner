using System;
using System.Threading;
using System.Windows;

namespace ListCleaner
{
    public static class Program
    {
        private const string MutexName = "Global\\ListCleaner_SingleInstanceMutex";
        private const string PurgeEventName = "Global\\ListCleaner_PurgeEvent";

        [STAThread]
        public static void Main(string[] args)
        {
            bool argMinimized = false;
            bool argRunOnce = false;
            bool argPurgeOnly = false;
            string argPolling = null;
            string argListSize = null;
            string argFreeMem = null;

            for (int i = 0; i < args.Length; i++)
            {
                string a = (args[i] ?? "").Trim().ToLowerInvariant();
                if (a == "-minimized")
                {
                    argMinimized = true;
                }
                else if (a == "-runonce")
                {
                    argRunOnce = true;
                }
                else if (a == "-purge")
                {
                    argPurgeOnly = true;
                }
                else if (a == "-polling" && i + 1 < args.Length)
                {
                    argPolling = args[++i];
                }
                else if (a == "-listsize" && i + 1 < args.Length)
                {
                    argListSize = args[++i];
                }
                else if (a == "-freememory" && i + 1 < args.Length)
                {
                    argFreeMem = args[++i];
                }
            }

            NativeMethods.EnablePrivilege(NativeMethods.SE_PROFILE_SINGLE_PROCESS_NAME);
            NativeMethods.EnablePrivilege(NativeMethods.SE_INCREASE_QUOTA_NAME);
            NativeMethods.EnableHighQoS();

            // Standalone -purge command works even if List Cleaner is already running
            if (argPurgeOnly)
            {
                try
                {
                    EventWaitHandle existingEvent;
                    if (EventWaitHandle.TryOpenExisting(PurgeEventName, out existingEvent))
                    {
                        existingEvent.Set();
                        existingEvent.Close();
                        return;
                    }
                }
                catch { }

                uint ntStatus;
                NativeMethods.PurgeStandbyList(out ntStatus);
                return;
            }

            AppConfig config = ConfigManager.Load();
            Loc.Init(config.Language);
            if (!string.IsNullOrEmpty(argPolling))
                config.PollingRateSTR = argPolling;
            if (!string.IsNullOrEmpty(argListSize) && !string.IsNullOrEmpty(argFreeMem))
            {
                config.StandbyListValue = argListSize;
                config.FreeMemoryValue = argFreeMem;
            }

            if (argRunOnce)
            {
                using (MonitoringEngine onceEngine = new MonitoringEngine(config))
                {
                    MemorySnapshot snap = onceEngine.TakeSnapshot();
                    onceEngine.EvaluateAndPurgeIfNeeded(snap);
                }
                return;
            }

            bool createdNew = false;
            Mutex mutex = null;
            try
            {
                mutex = new Mutex(true, MutexName, out createdNew);
            }
            catch
            {
                createdNew = true;
            }

            if (!createdNew)
            {
                return;
            }

            MonitoringEngine engine = new MonitoringEngine(config);

            EventWaitHandle purgeEvent = null;
            CancellationTokenSource ipcCts = new CancellationTokenSource();
            try
            {
                purgeEvent = new EventWaitHandle(false, EventResetMode.AutoReset, PurgeEventName);
                Thread ipcThread = new Thread(delegate()
                {
                    WaitHandle[] handles = new WaitHandle[] { purgeEvent, ipcCts.Token.WaitHandle };
                    while (!ipcCts.IsCancellationRequested)
                    {
                        int idx = WaitHandle.WaitAny(handles);
                        if (idx == 0)
                            engine.PurgeNow();
                        else
                            break;
                    }
                });
                ipcThread.IsBackground = true;
                ipcThread.Start();
            }
            catch { }

            Application app = new Application();
            app.ShutdownMode = ShutdownMode.OnMainWindowClose;
            MainWindow mainWindow = new MainWindow(config, engine, argMinimized);
            app.Run(mainWindow);

            ipcCts.Cancel();
            if (purgeEvent != null) purgeEvent.Close();
            if (mutex != null) mutex.ReleaseMutex();
        }
    }
}
