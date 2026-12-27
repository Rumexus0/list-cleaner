using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace ListCleaner
{
    internal static class NativeMethods
    {
        public const int SystemMemoryListInformation = 80;
        public const int MemoryPurgeStandbyList = 4;
        public const int MemoryPurgeLowPriorityStandbyList = 5;
        public const int MemoryEmptyWorkingSets = 2;
        public const int MemoryFlushModifiedList = 3;

        public const int SE_PRIVILEGE_ENABLED = 0x00000002;
        public const int TOKEN_ADJUST_PRIVILEGES = 0x0020;
        public const int TOKEN_QUERY = 0x0008;

        public const string SE_PROFILE_SINGLE_PROCESS_NAME = "SeProfileSingleProcessPrivilege";
        public const string SE_INCREASE_QUOTA_NAME = "SeIncreaseQuotaPrivilege";

        public const int WM_HOTKEY = 0x0312;
        public const int MOD_ALT = 0x0001;
        public const int MOD_CONTROL = 0x0002;
        public const int MOD_SHIFT = 0x0004;
        public const int MOD_WIN = 0x0008;
        public const int MOD_NOREPEAT = 0x4000;

        public const uint TH32CS_SNAPPROCESS = 0x00000002;
        public static readonly IntPtr INVALID_HANDLE_VALUE = new IntPtr(-1);

        public const int ProcessPowerThrottling = 4;
        public const uint PROCESS_POWER_THROTTLING_CURRENT_VERSION = 1;
        public const uint PROCESS_POWER_THROTTLING_EXECUTION_SPEED = 0x1;
        public const uint PROCESS_POWER_THROTTLING_IGNORE_TIMER_RESOLUTION = 0x4;

        public const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        public struct TokPriv1Luid
        {
            public int Count;
            public long Luid;
            public int Attr;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        public class MEMORYSTATUSEX
        {
            public uint dwLength;
            public uint dwMemoryLoad;
            public ulong ullTotalPhys;
            public ulong ullAvailPhys;
            public ulong ullTotalPageFile;
            public ulong ullAvailPageFile;
            public ulong ullTotalVirtual;
            public ulong ullAvailVirtual;
            public ulong ullAvailExtendedVirtual;

            public MEMORYSTATUSEX()
            {
                this.dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX));
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct SYSTEM_MEMORY_LIST_INFORMATION
        {
            public UIntPtr ZeroPageCount;
            public UIntPtr FreePageCount;
            public UIntPtr ModifiedPageCount;
            public UIntPtr ModifiedNoWritePageCount;
            public UIntPtr BadPageCount;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 8)]
            public UIntPtr[] PageCountByPriority;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 8)]
            public UIntPtr[] RepurposedPagesByPriority;
            public UIntPtr ModifiedPageCountPageFile;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct PROCESS_POWER_THROTTLING_STATE
        {
            public uint Version;
            public uint ControlMask;
            public uint StateMask;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct PROCESSENTRY32
        {
            public uint dwSize;
            public uint cntUsage;
            public uint th32ProcessID;
            public IntPtr th32DefaultHeapID;
            public uint th32ModuleID;
            public uint cntThreads;
            public uint th32ParentProcessID;
            public int pcPriClassBase;
            public uint dwFlags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
            public string szExeFile;
        }

        [DllImport("ntdll.dll", SetLastError = true)]
        public static extern uint NtSetSystemInformation(int infoClass, IntPtr info, int length);

        [DllImport("ntdll.dll", SetLastError = true)]
        public static extern int NtQuerySystemInformation(int infoClass, IntPtr info, int length, out int returnLength);

        [DllImport("ntdll.dll", SetLastError = true)]
        public static extern int NtSetTimerResolution(uint desiredResolution, bool setResolution, out uint currentResolution);

        [DllImport("ntdll.dll", SetLastError = true)]
        public static extern int NtQueryTimerResolution(out uint minimumResolution, out uint maximumResolution, out uint actualResolution);

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool GlobalMemoryStatusEx([In, Out] MEMORYSTATUSEX lpBuffer);

        [DllImport("kernel32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool QueryPerformanceFrequency(out long frequency);

        [DllImport("advapi32.dll", ExactSpelling = true, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool AdjustTokenPrivileges(IntPtr htok, bool disall, ref TokPriv1Luid newst, int len, IntPtr prev, IntPtr relen);

        [DllImport("advapi32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool LookupPrivilegeValue(string host, string name, out long pluid);

        [DllImport("advapi32.dll", ExactSpelling = true, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool OpenProcessToken(IntPtr h, int acc, out IntPtr phtok);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool CloseHandle(IntPtr handle);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool SetProcessInformation(IntPtr hProcess, int processInformationClass, IntPtr processInformation, int processInformationSize);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern IntPtr CreateToolhelp32Snapshot(uint dwFlags, uint th32ProcessID);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool Process32FirstW(IntPtr hSnapshot, ref PROCESSENTRY32 lppe);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool Process32NextW(IntPtr hSnapshot, ref PROCESSENTRY32 lppe);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        [DllImport("dwmapi.dll")]
        public static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool DestroyIcon(IntPtr hIcon);

        private static bool _privilegesEnabled;

        public static bool EnablePrivilege(string privilegeName)
        {
            IntPtr hToken = IntPtr.Zero;
            try
            {
                if (!OpenProcessToken(Process.GetCurrentProcess().Handle, TOKEN_ADJUST_PRIVILEGES | TOKEN_QUERY, out hToken))
                    return false;

                TokPriv1Luid tp = new TokPriv1Luid();
                tp.Count = 1;
                tp.Attr = SE_PRIVILEGE_ENABLED;
                if (!LookupPrivilegeValue(null, privilegeName, out tp.Luid))
                    return false;

                if (!AdjustTokenPrivileges(hToken, false, ref tp, 0, IntPtr.Zero, IntPtr.Zero))
                    return false;

                return Marshal.GetLastWin32Error() == 0;
            }
            catch
            {
                return false;
            }
            finally
            {
                if (hToken != IntPtr.Zero)
                    CloseHandle(hToken);
            }
        }

        public static bool EnableHighQoS()
        {
            try
            {
                Version os = Environment.OSVersion.Version;
                if (os.Major < 10 && (os.Major != 6 || os.Minor < 2))
                    return false;

                PROCESS_POWER_THROTTLING_STATE state = new PROCESS_POWER_THROTTLING_STATE();
                state.Version = PROCESS_POWER_THROTTLING_CURRENT_VERSION;
                state.ControlMask = PROCESS_POWER_THROTTLING_EXECUTION_SPEED | PROCESS_POWER_THROTTLING_IGNORE_TIMER_RESOLUTION;
                state.StateMask = 0;

                int size = Marshal.SizeOf(typeof(PROCESS_POWER_THROTTLING_STATE));
                IntPtr ptr = Marshal.AllocHGlobal(size);
                try
                {
                    Marshal.StructureToPtr(state, ptr, false);
                    return SetProcessInformation(Process.GetCurrentProcess().Handle, ProcessPowerThrottling, ptr, size);
                }
                finally
                {
                    Marshal.FreeHGlobal(ptr);
                }
            }
            catch
            {
                return false;
            }
        }

        public static bool PurgeStandbyList(out uint ntStatus)
        {
            ntStatus = 0xC0000001;
            if (!_privilegesEnabled)
            {
                bool p1 = EnablePrivilege(SE_PROFILE_SINGLE_PROCESS_NAME);
                bool p2 = EnablePrivilege(SE_INCREASE_QUOTA_NAME);
                _privilegesEnabled = p1 && p2;
            }

            int command = MemoryPurgeStandbyList;
            IntPtr ptr = Marshal.AllocHGlobal(sizeof(int));
            try
            {
                Marshal.WriteInt32(ptr, command);
                ntStatus = NtSetSystemInformation(SystemMemoryListInformation, ptr, sizeof(int));
                if (ntStatus == 0xC0000061) // STATUS_PRIVILEGE_NOT_HELD
                {
                    EnablePrivilege(SE_PROFILE_SINGLE_PROCESS_NAME);
                    EnablePrivilege(SE_INCREASE_QUOTA_NAME);
                    ntStatus = NtSetSystemInformation(SystemMemoryListInformation, ptr, sizeof(int));
                }
                return ntStatus == 0;
            }
            finally
            {
                Marshal.FreeHGlobal(ptr);
            }
        }

        public static bool QueryMemoryListInfo(out ulong standbyBytes, out ulong freeBytes, out ulong modifiedBytes)
        {
            standbyBytes = 0;
            freeBytes = 0;
            modifiedBytes = 0;

            int size = Marshal.SizeOf(typeof(SYSTEM_MEMORY_LIST_INFORMATION));
            IntPtr ptr = Marshal.AllocHGlobal(size);
            try
            {
                int returnLength;
                int status = NtQuerySystemInformation(SystemMemoryListInformation, ptr, size, out returnLength);
                if (status != 0)
                    return false;

                SYSTEM_MEMORY_LIST_INFORMATION info = (SYSTEM_MEMORY_LIST_INFORMATION)Marshal.PtrToStructure(ptr, typeof(SYSTEM_MEMORY_LIST_INFORMATION));
                ulong pageSize = (ulong)Environment.SystemPageSize;

                ulong standbyPages = 0;
                if (info.PageCountByPriority != null)
                {
                    for (int i = 0; i < info.PageCountByPriority.Length; i++)
                        standbyPages += info.PageCountByPriority[i].ToUInt64();
                }

                ulong freePages = info.ZeroPageCount.ToUInt64() + info.FreePageCount.ToUInt64();
                ulong modPages = info.ModifiedPageCount.ToUInt64() + info.ModifiedNoWritePageCount.ToUInt64();

                standbyBytes = standbyPages * pageSize;
                freeBytes = freePages * pageSize;
                modifiedBytes = modPages * pageSize;
                return true;
            }
            catch
            {
                return false;
            }
            finally
            {
                Marshal.FreeHGlobal(ptr);
            }
        }

        public static bool GetTimerResolution(out float minMs, out float maxMs, out float currentMs)
        {
            minMs = 15.625f;
            maxMs = 0.5f;
            currentMs = 15.625f;
            try
            {
                uint minRes, maxRes, curRes;
                int status = NtQueryTimerResolution(out minRes, out maxRes, out curRes);
                if (status == 0)
                {
                    minMs = minRes / 10000.0f;
                    maxMs = maxRes / 10000.0f;
                    currentMs = curRes / 10000.0f;
                    return true;
                }
            }
            catch { }
            return false;
        }

        public static bool SetTimerResolutionMs(float wantedMs, out float actualMs)
        {
            actualMs = wantedMs;
            try
            {
                uint desired = (uint)Math.Round(wantedMs * 10000.0);
                uint current;
                int status = NtSetTimerResolution(desired, true, out current);
                actualMs = current / 10000.0f;
                return status == 0;
            }
            catch
            {
                return false;
            }
        }

        public static void ReleaseTimerResolutionMs(float wantedMs)
        {
            try
            {
                uint desired = (uint)Math.Round(wantedMs * 10000.0);
                uint current;
                NtSetTimerResolution(desired, false, out current);
            }
            catch { }
        }

        public static string GetPerformanceTimerType()
        {
            try
            {
                long freq;
                if (!QueryPerformanceFrequency(out freq) || freq <= 0)
                    return "Unknown";

                double mhz = freq / 1000000.0;
                if (Math.Abs(mhz - 10.0) < 0.05)
                    return string.Format("TSC / Synthetic ({0:0.00} MHz)", mhz);
                if (Math.Abs(mhz - 14.318) < 0.1)
                    return string.Format("HPET ({0:0.00} MHz)", mhz);
                if (Math.Abs(mhz - 3.579) < 0.05)
                    return string.Format("PM Timer ({0:0.00} MHz)", mhz);
                return string.Format("QPC ({0:0.00} MHz)", mhz);
            }
            catch
            {
                return "Unknown";
            }
        }

        public static List<string> GetRunningProcessNames()
        {
            HashSet<string> unique = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            IntPtr snap = CreateToolhelp32Snapshot(TH32CS_SNAPPROCESS, 0);
            if (snap != INVALID_HANDLE_VALUE)
            {
                try
                {
                    PROCESSENTRY32 pe = new PROCESSENTRY32();
                    pe.dwSize = (uint)Marshal.SizeOf(typeof(PROCESSENTRY32));
                    if (Process32FirstW(snap, ref pe))
                    {
                        do
                        {
                            if (!string.IsNullOrEmpty(pe.szExeFile))
                                unique.Add(pe.szExeFile);
                        } while (Process32NextW(snap, ref pe));
                    }
                }
                finally
                {
                    CloseHandle(snap);
                }
            }
            List<string> list = new List<string>(unique);
            list.Sort(StringComparer.OrdinalIgnoreCase);
            return list;
        }

        public static string FindRunningExcludedApp(IList<string> exclusionList)
        {
            if (exclusionList == null || exclusionList.Count == 0)
                return null;

            HashSet<string> excluded = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < exclusionList.Count; i++)
            {
                string item = (exclusionList[i] ?? "").Trim();
                if (item.Length == 0) continue;
                excluded.Add(item);
                if (!item.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                    excluded.Add(item + ".exe");
            }

            if (excluded.Count == 0)
                return null;

            IntPtr snap = CreateToolhelp32Snapshot(TH32CS_SNAPPROCESS, 0);
            if (snap == INVALID_HANDLE_VALUE)
                return null;

            try
            {
                PROCESSENTRY32 pe = new PROCESSENTRY32();
                pe.dwSize = (uint)Marshal.SizeOf(typeof(PROCESSENTRY32));
                if (Process32FirstW(snap, ref pe))
                {
                    do
                    {
                        if (!string.IsNullOrEmpty(pe.szExeFile) && excluded.Contains(pe.szExeFile))
                            return pe.szExeFile;
                    } while (Process32NextW(snap, ref pe));
                }
            }
            finally
            {
                CloseHandle(snap);
            }
            return null;
        }

        public static void SetWindowDarkTitleBar(IntPtr hwnd, bool dark)
        {
            try
            {
                int val = dark ? 1 : 0;
                DwmSetWindowAttribute(hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref val, sizeof(int));
            }
            catch { }
        }
    }
}
