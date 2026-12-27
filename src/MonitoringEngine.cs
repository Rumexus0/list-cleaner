using System;
using System.Collections.Generic;
using System.Threading;

namespace ListCleaner
{
    public class MemorySnapshot
    {
        public ulong TotalMemoryMB { get; set; }
        public ulong AvailableMemoryMB { get; set; }
        public ulong StandbyListMB { get; set; }
        public ulong FreeMemoryMB { get; set; }
        public ulong ModifiedListMB { get; set; }
        public ulong TotalPageFileMB { get; set; }
        public ulong UsedPageFileMB { get; set; }
        public uint MemoryLoadPercent { get; set; }
        public float MinTimerMs { get; set; }
        public float MaxTimerMs { get; set; }
        public float CurrentTimerMs { get; set; }
        public string ExcludedAppRunning { get; set; }
    }

    public class MonitoringEngine : IDisposable
    {
        private readonly object _sync = new object();
        private CancellationTokenSource _cts;
        private Thread _workerThread;
        private bool _isActive;
        private bool _timerApplied;
        private float _appliedResolutionMs;
        private int _purgingFlag;
        private AppConfig _config;

        public event Action<MemorySnapshot> SnapshotUpdated;
        public event Action<bool> ActiveStateChanged;
        public event Action<int, ulong, DateTime> PurgeCompleted;

        public int PurgeCount { get; private set; }
        public ulong TotalPurgedMB { get; private set; }
        public DateTime? LastPurgeTime { get; private set; }
        public string PerformanceTimerType { get; private set; }
        public bool IsActive { get { lock (_sync) { return _isActive; } } }
        public string ActiveExcludedApp { get; private set; }

        public MonitoringEngine(AppConfig config)
        {
            _config = config;
            PerformanceTimerType = NativeMethods.GetPerformanceTimerType();
        }

        public void UpdateConfig(AppConfig config)
        {
            lock (_sync)
            {
                _config = config;
                if (_isActive)
                {
                    ApplyOrReleaseTimerLocked();
                }
            }
        }

        public List<string> GetExclusionsSnapshot()
        {
            lock (_sync)
            {
                if (_config == null || _config.ExclusionList == null)
                    return new List<string>();
                return new List<string>(_config.ExclusionList);
            }
        }

        public bool AddExclusion(string name)
        {
            name = (name ?? "").Trim();
            if (name.Length == 0) return false;

            lock (_sync)
            {
                List<string> next = _config.ExclusionList != null
                    ? new List<string>(_config.ExclusionList)
                    : new List<string>();

                for (int i = 0; i < next.Count; i++)
                {
                    if (string.Equals(next[i], name, StringComparison.OrdinalIgnoreCase))
                        return false;
                }
                next.Add(name);
                _config.ExclusionList = next;
            }
            ConfigManager.Save(_config);
            return true;
        }

        public bool RemoveExclusion(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            bool removed = false;
            lock (_sync)
            {
                if (_config.ExclusionList == null) return false;
                List<string> next = new List<string>(_config.ExclusionList);
                for (int i = next.Count - 1; i >= 0; i--)
                {
                    if (string.Equals(next[i], name, StringComparison.OrdinalIgnoreCase))
                    {
                        next.RemoveAt(i);
                        removed = true;
                    }
                }
                if (removed)
                    _config.ExclusionList = next;
            }
            if (removed)
                ConfigManager.Save(_config);
            return removed;
        }

        public MemorySnapshot TakeSnapshot()
        {
            MemorySnapshot snap = new MemorySnapshot();
            NativeMethods.MEMORYSTATUSEX ms = new NativeMethods.MEMORYSTATUSEX();
            if (NativeMethods.GlobalMemoryStatusEx(ms))
            {
                snap.TotalMemoryMB = ms.ullTotalPhys / (1024UL * 1024UL);
                snap.AvailableMemoryMB = ms.ullAvailPhys / (1024UL * 1024UL);
                snap.TotalPageFileMB = ms.ullTotalPageFile / (1024UL * 1024UL);
                ulong availPF = ms.ullAvailPageFile / (1024UL * 1024UL);
                snap.UsedPageFileMB = snap.TotalPageFileMB >= availPF ? (snap.TotalPageFileMB - availPF) : 0;
                snap.MemoryLoadPercent = ms.dwMemoryLoad;
            }

            ulong standbyBytes, freeBytes, modifiedBytes;
            if (NativeMethods.QueryMemoryListInfo(out standbyBytes, out freeBytes, out modifiedBytes))
            {
                snap.StandbyListMB = standbyBytes / (1024UL * 1024UL);
                snap.FreeMemoryMB = freeBytes / (1024UL * 1024UL);
                snap.ModifiedListMB = modifiedBytes / (1024UL * 1024UL);
            }
            else
            {
                snap.FreeMemoryMB = snap.AvailableMemoryMB;
            }

            float minMs, maxMs, curMs;
            NativeMethods.GetTimerResolution(out minMs, out maxMs, out curMs);
            snap.MinTimerMs = minMs;
            snap.MaxTimerMs = maxMs;
            snap.CurrentTimerMs = curMs;

            List<string> exclusions;
            lock (_sync)
            {
                exclusions = _config != null && _config.ExclusionList != null
                    ? new List<string>(_config.ExclusionList)
                    : null;
            }
            snap.ExcludedAppRunning = NativeMethods.FindRunningExcludedApp(exclusions);
            ActiveExcludedApp = snap.ExcludedAppRunning;

            return snap;
        }

        public void Start()
        {
            lock (_sync)
            {
                if (_isActive) return;
                _isActive = true;
                ApplyOrReleaseTimerLocked();

                _cts = new CancellationTokenSource();
                CancellationToken token = _cts.Token;
                _workerThread = new Thread(delegate() { MonitorLoop(token); });
                _workerThread.IsBackground = true;
                _workerThread.Name = "ListCleaner.MonitorLoop";
                _workerThread.Start();
            }

            if (ActiveStateChanged != null)
                ActiveStateChanged(true);
        }

        public void Stop()
        {
            CancellationTokenSource ctsToCancel = null;
            lock (_sync)
            {
                if (!_isActive) return;
                _isActive = false;
                ctsToCancel = _cts;
                _cts = null;

                if (_timerApplied)
                {
                    NativeMethods.ReleaseTimerResolutionMs(_appliedResolutionMs);
                    _timerApplied = false;
                }
            }

            if (ctsToCancel != null)
            {
                try { ctsToCancel.Cancel(); } catch { }
            }

            if (ActiveStateChanged != null)
                ActiveStateChanged(false);
        }

        private void ApplyOrReleaseTimerLocked()
        {
            if (_config != null && _config.CustomTimer)
            {
                float wanted = _config.WantedResolution;
                if (wanted < 0.1f) wanted = 0.1f;
                if (wanted > 15.625f) wanted = 15.625f;

                if (!_timerApplied || Math.Abs(_appliedResolutionMs - wanted) > 0.001f)
                {
                    float oldRes = _appliedResolutionMs;
                    bool hadOld = _timerApplied;

                    // Request new resolution BEFORE releasing old to avoid gap back to 15.625ms
                    float actual;
                    if (NativeMethods.SetTimerResolutionMs(wanted, out actual))
                    {
                        if (hadOld)
                            NativeMethods.ReleaseTimerResolutionMs(oldRes);
                        _appliedResolutionMs = wanted;
                        _timerApplied = true;
                    }
                }
            }
            else if (_timerApplied)
            {
                NativeMethods.ReleaseTimerResolutionMs(_appliedResolutionMs);
                _timerApplied = false;
            }
        }

        public bool PurgeNow()
        {
            if (Interlocked.CompareExchange(ref _purgingFlag, 1, 0) != 0)
                return false;

            try
            {
                MemorySnapshot before = TakeSnapshot();
                ulong standbyBefore = before.StandbyListMB;

                uint ntStatus;
                bool ok = NativeMethods.PurgeStandbyList(out ntStatus);
                if (ok)
                {
                    MemorySnapshot after = TakeSnapshot();
                    ulong reclaimed = standbyBefore > after.StandbyListMB ? (standbyBefore - after.StandbyListMB) : 0;
                    int newCount;
                    ulong newTotal;
                    DateTime when = DateTime.Now;
                    lock (_sync)
                    {
                        PurgeCount++;
                        TotalPurgedMB += reclaimed;
                        LastPurgeTime = when;
                        newCount = PurgeCount;
                        newTotal = TotalPurgedMB;
                    }

                    if (PurgeCompleted != null)
                        PurgeCompleted(newCount, newTotal, when);

                    if (SnapshotUpdated != null)
                        SnapshotUpdated(after);
                }
                return ok;
            }
            finally
            {
                Interlocked.Exchange(ref _purgingFlag, 0);
            }
        }

        public bool EvaluateAndPurgeIfNeeded(MemorySnapshot snap)
        {
            if (snap == null) return false;
            if (!string.IsNullOrEmpty(snap.ExcludedAppRunning))
                return false;

            ulong listThreshold;
            ulong freeThreshold;
            lock (_sync)
            {
                if (!ulong.TryParse(_config.StandbyListValue, out listThreshold))
                    listThreshold = 1024;
                if (!ulong.TryParse(_config.FreeMemoryValue, out freeThreshold))
                    freeThreshold = 8192;
            }

            if (snap.StandbyListMB >= listThreshold && snap.FreeMemoryMB <= freeThreshold)
            {
                return PurgeNow();
            }
            return false;
        }

        private void MonitorLoop(CancellationToken token)
        {
            while (!token.IsCancellationRequested)
            {
                try
                {
                    MemorySnapshot snap = TakeSnapshot();
                    if (SnapshotUpdated != null)
                        SnapshotUpdated(snap);

                    EvaluateAndPurgeIfNeeded(snap);
                }
                catch { }

                int pollMs = 1000;
                lock (_sync)
                {
                    if (!int.TryParse(_config.PollingRateSTR, out pollMs))
                        pollMs = 1000;
                    if (pollMs < 100) pollMs = 100;
                    if (pollMs > 60000) pollMs = 60000;
                }

                if (token.WaitHandle.WaitOne(pollMs))
                    break;
            }
        }

        public void Dispose()
        {
            Stop();
        }
    }
}
