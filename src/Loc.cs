using System;
using System.Collections.Generic;
using System.Globalization;

namespace ListCleaner
{
    internal static class Loc
    {
        private static string _lang = "en";

        public static string Current
        {
            get { return _lang; }
            set { _lang = (value == "tr") ? "tr" : "en"; }
        }

        public static void Init(string configLang)
        {
            if (string.IsNullOrEmpty(configLang))
            {
                string ui = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.ToLowerInvariant();
                _lang = (ui == "tr") ? "tr" : "en";
            }
            else
            {
                _lang = configLang.Trim().ToLowerInvariant() == "tr" ? "tr" : "en";
            }
        }

        public static string T(string key)
        {
            Dictionary<string, string> dict = (_lang == "tr") ? Tr : En;
            string val;
            if (dict.TryGetValue(key, out val))
                return val;
            if (En.TryGetValue(key, out val))
                return val;
            return key;
        }

        public static string F(string key, params object[] args)
        {
            return string.Format(T(key), args);
        }

        private static readonly Dictionary<string, string> En = new Dictionary<string, string>
        {
            { "subtitle", "Intelligent Standby Memory Monitor & Cleaner" },
            { "status_idle", "IDLE" },
            { "status_active", "ACTIVE" },
            { "status_paused", "PAUSED: {0}" },
            { "pin", "Pin" },
            { "pinned", "Pinned" },
            { "theme_light", "Light" },
            { "theme_dark", "Dark" },
            { "lang_btn", "TR" },

            { "kpi_total", "TOTAL MEMORY" },
            { "kpi_avail", "AVAILABLE" },
            { "kpi_standby", "STANDBY LIST" },
            { "kpi_free", "FREE MEMORY" },
            { "kpi_phys_ram", "Physical RAM" },
            { "kpi_free_pct", "{0:0}% free of total" },
            { "kpi_trig_gte", "Trigger ≥ {0:N0} MB" },
            { "kpi_trig_lte", "Trigger ≤ {0:N0} MB" },

            { "stat_purged", "PURGED" },
            { "stat_freed", "FREED TOTAL" },
            { "stat_last", "LAST PURGE" },
            { "stat_never", "Never" },
            { "stat_pagefile", "PAGE FILE" },
            { "stat_timer_type", "TIMER TYPE" },

            { "sec_rules", "AUTO-PURGE RULES" },
            { "lbl_list_size", "List size is at least (MB)" },
            { "lbl_free_mem", "Free memory is lower than (MB)" },
            { "lbl_polling", "Memory polling rate (ms)" },
            { "btn_exclusion", "Exclusion List ({0})" },

            { "sec_timer", "TIMER & SYSTEM" },
            { "chk_custom_timer", "Enable custom timer resolution" },
            { "lbl_wanted_res", "Wanted resolution (ms)" },
            { "chip_cur", "CUR" },
            { "chip_min", "MIN" },
            { "chip_max", "MAX" },
            { "chk_start_min", "Start minimized & auto-monitor" },
            { "chk_task_sched", "Start on logon (Task Scheduler)" },
            { "chk_hotkey", "Purge hotkey" },
            { "hotkey_press", "Press keys..." },

            { "btn_start", "START MONITORING" },
            { "btn_stop", "STOP" },
            { "btn_purge", "PURGE STANDBY LIST" },
            { "footer", "List Cleaner v1.4  •  Open-Source ISLC Alternative  •  Close hides to system tray" },

            { "tray_open", "Open List Cleaner" },
            { "tray_start", "Start Monitoring" },
            { "tray_stop", "Stop Monitoring" },
            { "tray_purge", "Purge Standby List Now" },
            { "tray_exit", "Exit" },
            { "tray_hidden_msg", "Running in the background. Click the tray icon to reopen." },

            { "task_err_title", "Task Scheduler" },
            { "task_err_msg", "Could not update Task Scheduler entry. Ensure List Cleaner is running as Administrator." },
            { "hotkey_err_title", "Global Hotkey" },
            { "hotkey_err_msg", "Could not register hotkey. It may already be in use by another application." },
            { "hotkey_mod_req", "Use Ctrl/Alt/Shift/Win + a key (or F1–F24)." },

            { "excl_title", "Exclusion List — List Cleaner" },
            { "excl_heading", "Exclusion List" },
            { "excl_desc", "Auto-purge pauses while any listed process is running." },
            { "excl_hint", "Add running process or type name (e.g. game.exe)" },
            { "excl_refresh", "Refresh" },
            { "excl_add", "Add" },
            { "excl_remove", "Remove Selected" },
            { "excl_done", "Done" }
        };

        private static readonly Dictionary<string, string> Tr = new Dictionary<string, string>
        {
            { "subtitle", "Akıllı Bekleme Belleği İzleyici ve Temizleyici" },
            { "status_idle", "BEKLEMEDE" },
            { "status_active", "AKTİF" },
            { "status_paused", "DURAKLATILDI: {0}" },
            { "pin", "Sabitle" },
            { "pinned", "Sabit" },
            { "theme_light", "Açık" },
            { "theme_dark", "Koyu" },
            { "lang_btn", "EN" },

            { "kpi_total", "TOPLAM BELLEK" },
            { "kpi_avail", "KULLANILABİLİR" },
            { "kpi_standby", "BEKLEME LİSTESİ" },
            { "kpi_free", "BOŞ BELLEK" },
            { "kpi_phys_ram", "Fiziksel RAM" },
            { "kpi_free_pct", "Toplamın %{0:0}'i boş" },
            { "kpi_trig_gte", "Eşik ≥ {0:N0} MB" },
            { "kpi_trig_lte", "Eşik ≤ {0:N0} MB" },

            { "stat_purged", "TEMİZLEME" },
            { "stat_freed", "TOPLAM AÇILAN" },
            { "stat_last", "SON TEMİZLİK" },
            { "stat_never", "Henüz yok" },
            { "stat_pagefile", "DİSK BELLEĞİ" },
            { "stat_timer_type", "ZAMANLAYICI" },

            { "sec_rules", "OTOMATİK TEMİZLİK KURALLARI" },
            { "lbl_list_size", "Liste boyutu en az (MB)" },
            { "lbl_free_mem", "Boş bellek şundan azsa (MB)" },
            { "lbl_polling", "Bellek kontrol sıklığı (ms)" },
            { "btn_exclusion", "Hariç Tutulanlar ({0})" },

            { "sec_timer", "ZAMANLAYICI VE SİSTEM" },
            { "chk_custom_timer", "Özel zamanlayıcı çözünürlüğünü aç" },
            { "lbl_wanted_res", "İstenen çözünürlük (ms)" },
            { "chip_cur", "MEVCUT" },
            { "chip_min", "MİN" },
            { "chip_max", "MAKS" },
            { "chk_start_min", "Küçültülmüş başlat ve otomatik izle" },
            { "chk_task_sched", "Açılışta başlat (Görev Zamanlayıcı)" },
            { "chk_hotkey", "Temizleme kısayolu" },
            { "hotkey_press", "Tuşlara basın..." },

            { "btn_start", "İZLEMEYİ BAŞLAT" },
            { "btn_stop", "DURDUR" },
            { "btn_purge", "BELLEĞİ TEMİZLE" },
            { "footer", "List Cleaner v1.4  •  Açık Kaynak ISLC Alternatifi  •  Kapatınca arka planda çalışır" },

            { "tray_open", "List Cleaner'ı Aç" },
            { "tray_start", "İzlemeyi Başlat" },
            { "tray_stop", "İzlemeyi Durdur" },
            { "tray_purge", "Bekleme Listesini Şimdi Temizle" },
            { "tray_exit", "Çıkış" },
            { "tray_hidden_msg", "Arka planda çalışmaya devam ediyor. Açmak için tepsi simgesine tıklayın." },

            { "task_err_title", "Görev Zamanlayıcı" },
            { "task_err_msg", "Görev Zamanlayıcı kaydı güncellenemedi. List Cleaner'ı Yönetici olarak çalıştırdığınızdan emin olun." },
            { "hotkey_err_title", "Genel Kısayol" },
            { "hotkey_err_msg", "Kısayol kaydedilemedi. Başka bir uygulama tarafından kullanılıyor olabilir." },
            { "hotkey_mod_req", "Ctrl/Alt/Shift/Win + bir tuş (veya F1–F24) kullanın." },

            { "excl_title", "Hariç Tutulanlar — List Cleaner" },
            { "excl_heading", "Hariç Tutulanlar" },
            { "excl_desc", "Listedeki bir uygulama çalışırken otomatik temizlik duraklatılır." },
            { "excl_hint", "Çalışan süreç seçin veya ad yazın (örn. oyun.exe)" },
            { "excl_refresh", "Yenile" },
            { "excl_add", "Ekle" },
            { "excl_remove", "Seçiliyi Sil" },
            { "excl_done", "Tamam" }
        };
    }
}
