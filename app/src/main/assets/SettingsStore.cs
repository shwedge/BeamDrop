using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace BeamDropWindows
{
    public class BeamDropSettings
    {
        public string DownloadDir { get; set; }
        public string DeviceName { get; set; }
        public bool IsDarkMode { get; set; }
        public bool RunOnStartup { get; set; }
        public bool MinimizeToTray { get; set; }
        public bool SoundChimeOnComplete { get; set; }
        public bool AutoAcceptFiles { get; set; }
        public bool RequirePin { get; set; }
        public string SecurityPin { get; set; }
        public bool TurboSpeedMode { get; set; }
        public bool AnimationsEnabled { get; set; }
        public bool AutoFinishEnabled { get; set; }
        public string ThemeMode { get; set; }
        public string ColorTheme { get; set; }

        public BeamDropSettings()
        {
            DownloadDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads", "BeamDrop");
            DeviceName = Environment.MachineName;
            IsDarkMode = true;
            RunOnStartup = false;
            MinimizeToTray = true;
            SoundChimeOnComplete = true;
            AutoAcceptFiles = true;
            RequirePin = false;
            SecurityPin = "2026";
            TurboSpeedMode = true;
            AnimationsEnabled = true;
            AutoFinishEnabled = true;
            ThemeMode = "Dark";
            ColorTheme = "LocalSend";
        }

        private static string GetConfigPath()
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string dir = Path.Combine(appData, "BeamDrop");
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            return Path.Combine(dir, "settings.json");
        }

        public static BeamDropSettings Load()
        {
            var s = new BeamDropSettings();
            try
            {
                string path = GetConfigPath();
                if (File.Exists(path))
                {
                    string json = File.ReadAllText(path, Encoding.UTF8);
                    s.DownloadDir = ExtractJsonString(json, "DownloadDir", s.DownloadDir);
                    s.DeviceName = ExtractJsonString(json, "DeviceName", s.DeviceName);
                    s.IsDarkMode = ExtractJsonBool(json, "IsDarkMode", s.IsDarkMode);
                    s.RunOnStartup = ExtractJsonBool(json, "RunOnStartup", s.RunOnStartup);
                    s.MinimizeToTray = ExtractJsonBool(json, "MinimizeToTray", s.MinimizeToTray);
                    s.SoundChimeOnComplete = ExtractJsonBool(json, "SoundChimeOnComplete", s.SoundChimeOnComplete);
                    s.AutoAcceptFiles = ExtractJsonBool(json, "AutoAcceptFiles", s.AutoAcceptFiles);
                    s.RequirePin = ExtractJsonBool(json, "RequirePin", s.RequirePin);
                    s.SecurityPin = ExtractJsonString(json, "SecurityPin", s.SecurityPin);
                    if (string.IsNullOrWhiteSpace(s.SecurityPin)) s.SecurityPin = "2026";
                    s.TurboSpeedMode = ExtractJsonBool(json, "TurboSpeedMode", s.TurboSpeedMode);
                    s.AnimationsEnabled = ExtractJsonBool(json, "AnimationsEnabled", s.AnimationsEnabled);
                    s.AutoFinishEnabled = ExtractJsonBool(json, "AutoFinishEnabled", s.AutoFinishEnabled);
                    s.ThemeMode = ExtractJsonString(json, "ThemeMode", s.ThemeMode);
                    s.ColorTheme = ExtractJsonString(json, "ColorTheme", s.ColorTheme);
                }
            }
            catch { }
            return s;
        }

        public void Save()
        {
            try
            {
                string path = GetConfigPath();
                var sb = new StringBuilder();
                sb.AppendLine("{");
                sb.AppendLine(string.Format("  \"DownloadDir\": \"{0}\",", EscapeJson(DownloadDir)));
                sb.AppendLine(string.Format("  \"DeviceName\": \"{0}\",", EscapeJson(DeviceName)));
                sb.AppendLine(string.Format("  \"IsDarkMode\": {0},", IsDarkMode.ToString().ToLowerInvariant()));
                sb.AppendLine(string.Format("  \"RunOnStartup\": {0},", RunOnStartup.ToString().ToLowerInvariant()));
                sb.AppendLine(string.Format("  \"MinimizeToTray\": {0},", MinimizeToTray.ToString().ToLowerInvariant()));
                sb.AppendLine(string.Format("  \"SoundChimeOnComplete\": {0},", SoundChimeOnComplete.ToString().ToLowerInvariant()));
                sb.AppendLine(string.Format("  \"AutoAcceptFiles\": {0},", AutoAcceptFiles.ToString().ToLowerInvariant()));
                sb.AppendLine(string.Format("  \"RequirePin\": {0},", RequirePin.ToString().ToLowerInvariant()));
                sb.AppendLine(string.Format("  \"SecurityPin\": \"{0}\",", EscapeJson(SecurityPin ?? "2026")));
                sb.AppendLine(string.Format("  \"TurboSpeedMode\": {0},", TurboSpeedMode.ToString().ToLowerInvariant()));
                sb.AppendLine(string.Format("  \"AnimationsEnabled\": {0},", AnimationsEnabled.ToString().ToLowerInvariant()));
                sb.AppendLine(string.Format("  \"AutoFinishEnabled\": {0},", AutoFinishEnabled.ToString().ToLowerInvariant()));
                sb.AppendLine(string.Format("  \"ThemeMode\": \"{0}\",", EscapeJson(ThemeMode)));
                sb.AppendLine(string.Format("  \"ColorTheme\": \"{0}\"", EscapeJson(ColorTheme)));
                sb.AppendLine("}");
                File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
            }
            catch { }
        }

        private static string EscapeJson(string val)
        {
            if (val == null) return "";
            return val.Replace("\\", "\\\\").Replace("\"", "\\\"");
        }

        private static string ExtractJsonString(string json, string key, string fallback)
        {
            string pattern = "\"" + key + "\"\\s*:\\s*\"([^\"]*)\"";
            var m = Regex.Match(json, pattern);
            if (m.Success)
            {
                return m.Groups[1].Value.Replace("\\\\", "\\").Replace("\\\"", "\"");
            }
            return fallback;
        }

        private static bool ExtractJsonBool(string json, string key, bool fallback)
        {
            string pattern = "\"" + key + "\"\\s*:\\s*(true|false)";
            var m = Regex.Match(json, pattern, RegexOptions.IgnoreCase);
            if (m.Success)
            {
                return m.Groups[1].Value.Equals("true", StringComparison.OrdinalIgnoreCase);
            }
            return fallback;
        }
    }
}
