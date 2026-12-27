using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace ListCleaner
{
    public class AppConfig
    {
        public string StandbyListValue { get; set; }
        public string FreeMemoryValue { get; set; }
        public bool StartMinimized { get; set; }
        public bool AlwaysOnTop { get; set; }
        public bool CustomTimer { get; set; }
        public float WantedResolution { get; set; }
        public string PollingRateSTR { get; set; }
        public List<string> ExclusionList { get; set; }
        public bool DarkMode { get; set; }
        public bool HotkeyEnabled { get; set; }
        public int HotkeyModifiers { get; set; }
        public int HotkeyVKey { get; set; }
        public string Language { get; set; }

        public AppConfig()
        {
            StandbyListValue = "1024";
            FreeMemoryValue = "8192";
            StartMinimized = false;
            AlwaysOnTop = false;
            CustomTimer = false;
            WantedResolution = 0.5f;
            PollingRateSTR = "1000";
            ExclusionList = new List<string>();
            DarkMode = true;
            HotkeyEnabled = false;
            HotkeyModifiers = NativeMethods.MOD_CONTROL | NativeMethods.MOD_ALT;
            HotkeyVKey = 0x50; // P
            Language = "";
        }
    }

    public static class ConfigManager
    {
        private static readonly string ConfigPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "config.json");

        public static AppConfig Load()
        {
            try
            {
                if (!File.Exists(ConfigPath))
                {
                    AppConfig defaults = new AppConfig();
                    Save(defaults);
                    return defaults;
                }

                string json = File.ReadAllText(ConfigPath, Encoding.UTF8);
                JavaScriptSerializer serializer = new JavaScriptSerializer();
                AppConfig cfg = serializer.Deserialize<AppConfig>(json);
                if (cfg == null)
                    cfg = new AppConfig();
                if (cfg.ExclusionList == null)
                    cfg.ExclusionList = new List<string>();
                if (string.IsNullOrEmpty(cfg.StandbyListValue))
                    cfg.StandbyListValue = "1024";
                if (string.IsNullOrEmpty(cfg.FreeMemoryValue))
                    cfg.FreeMemoryValue = "8192";
                if (string.IsNullOrEmpty(cfg.PollingRateSTR))
                    cfg.PollingRateSTR = "1000";
                if (cfg.WantedResolution <= 0f)
                    cfg.WantedResolution = 0.5f;
                return cfg;
            }
            catch
            {
                return new AppConfig();
            }
        }

        public static void Save(AppConfig cfg)
        {
            try
            {
                JavaScriptSerializer serializer = new JavaScriptSerializer();
                string raw = serializer.Serialize(cfg);
                string pretty = PrettyPrintJson(raw);
                string tmpPath = ConfigPath + ".tmp";
                File.WriteAllText(tmpPath, pretty, Encoding.UTF8);
                if (File.Exists(ConfigPath))
                {
                    File.Replace(tmpPath, ConfigPath, null, true);
                }
                else
                {
                    File.Move(tmpPath, ConfigPath);
                }
            }
            catch
            {
                try
                {
                    string tmpPath = ConfigPath + ".tmp";
                    if (File.Exists(tmpPath)) File.Delete(tmpPath);
                }
                catch { }
            }
        }

        private static string PrettyPrintJson(string json)
        {
            StringBuilder sb = new StringBuilder();
            bool inQuotes = false;
            bool escaped = false;
            int indent = 0;

            for (int i = 0; i < json.Length; i++)
            {
                char ch = json[i];
                if (escaped)
                {
                    sb.Append(ch);
                    escaped = false;
                    continue;
                }
                if (ch == '\\' && inQuotes)
                {
                    sb.Append(ch);
                    escaped = true;
                    continue;
                }
                if (ch == '"')
                {
                    inQuotes = !inQuotes;
                    sb.Append(ch);
                }
                else if (!inQuotes)
                {
                    if (ch == '{' || ch == '[')
                    {
                        sb.Append(ch);
                        if (i + 1 < json.Length && json[i + 1] != '}' && json[i + 1] != ']')
                        {
                            sb.AppendLine();
                            indent++;
                            sb.Append(new string(' ', indent * 2));
                        }
                    }
                    else if (ch == '}' || ch == ']')
                    {
                        if (i > 0 && json[i - 1] != '{' && json[i - 1] != '[')
                        {
                            sb.AppendLine();
                            indent--;
                            sb.Append(new string(' ', Math.Max(0, indent) * 2));
                        }
                        sb.Append(ch);
                    }
                    else if (ch == ',')
                    {
                        sb.Append(ch);
                        sb.AppendLine();
                        sb.Append(new string(' ', indent * 2));
                    }
                    else if (ch == ':')
                    {
                        sb.Append(": ");
                    }
                    else
                    {
                        sb.Append(ch);
                    }
                }
                else
                {
                    sb.Append(ch);
                }
            }
            return sb.ToString();
        }
    }

    public static class TaskSchedulerHelper
    {
        private const string TaskName = "List Cleaner AutoStart";

        public static bool IsEnabled()
        {
            try
            {
                Type tsType = Type.GetTypeFromProgID("Schedule.Service");
                if (tsType == null) return false;
                dynamic service = Activator.CreateInstance(tsType);
                service.Connect();
                dynamic folder = service.GetFolder("\\");
                dynamic task = folder.GetTask(TaskName);
                return task != null;
            }
            catch
            {
                return false;
            }
        }

        public static bool SetEnabled(bool enable, string exePath)
        {
            try
            {
                Type tsType = Type.GetTypeFromProgID("Schedule.Service");
                if (tsType == null) return false;
                dynamic service = Activator.CreateInstance(tsType);
                service.Connect();
                dynamic folder = service.GetFolder("\\");

                if (!enable)
                {
                    try { folder.DeleteTask(TaskName, 0); } catch { }
                    return true;
                }

                dynamic taskDef = service.NewTask(0);
                taskDef.RegistrationInfo.Description = "Start List Cleaner automatically at user logon";
                taskDef.Principal.RunLevel = 1; // TASK_RUNLEVEL_HIGHEST
                taskDef.Principal.LogonType = 3; // TASK_LOGON_INTERACTIVE_TOKEN

                taskDef.Settings.DisallowStartIfOnBatteries = false;
                taskDef.Settings.StopIfGoingOnBatteries = false;
                taskDef.Settings.ExecutionTimeLimit = "PT0S";
                taskDef.Settings.MultipleInstances = 2; // TASK_INSTANCES_IGNORE_NEW

                dynamic trigger = taskDef.Triggers.Create(9); // TASK_TRIGGER_LOGON
                trigger.Enabled = true;

                dynamic action = taskDef.Actions.Create(0); // TASK_ACTION_EXEC
                action.Path = exePath;
                action.Arguments = "-minimized";
                action.WorkingDirectory = Path.GetDirectoryName(exePath);

                folder.RegisterTaskDefinition(TaskName, taskDef, 6, null, null, 3);
                return true;
            }
            catch
            {
                return false;
            }
        }
    }
}
