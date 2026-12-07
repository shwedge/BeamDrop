using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace BeamDropWindows
{
    public class TransferLogEntry
    {
        public string FileName { get; set; }
        public string Direction { get; set; }
        public string PeerName { get; set; }
        public long SizeBytes { get; set; }
        public double SpeedMbps { get; set; }
        public string Status { get; set; }
        public string SavedPath { get; set; }
        public string Timestamp { get; set; }
    }

    public class ReceivedFileRecord
    {
        public string Id { get; set; }
        public string FileName { get; set; }
        public string FilePath { get; set; }
        public long FileSize { get; set; }
        public string DeviceName { get; set; }
        public string SenderIp { get; set; }
        public DateTime Timestamp { get; set; }
        public string FormattedDate { get { return Timestamp.ToString("MMM d, yyyy"); } }
        public string FormattedExactTime { get { return Timestamp.ToString("hh:mm:ss tt"); } }
        public string FormattedSize { get { return FormatSize(FileSize); } }

        public static string FormatSize(long bytes)
        {
            if (bytes >= 1024L * 1024L * 1024L) return string.Format("{0:F2} GB", bytes / (1024.0 * 1024.0 * 1024.0));
            if (bytes >= 1024L * 1024L) return string.Format("{0:F1} MB", bytes / (1024.0 * 1024.0));
            if (bytes >= 1024L) return string.Format("{0:F0} KB", bytes / 1024.0);
            return bytes + " B";
        }
    }

    public static class ReceivingHistoryManager
    {
        private static readonly object _syncLock = new object();
        private static List<ReceivedFileRecord> _cachedHistory = null;

        public static string GetHistoryFilePath()
        {
            try
            {
                string dir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "Programs", "Sajjad Hossain Mridul", "BeamDrop");
                if (Directory.Exists(dir)) return Path.Combine(dir, "receiving_history.json");

                string appData = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BeamDrop");
                if (!Directory.Exists(appData)) Directory.CreateDirectory(appData);
                return Path.Combine(appData, "receiving_history.json");
            }
            catch
            {
                return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "receiving_history.json");
            }
        }

        public static List<ReceivedFileRecord> LoadHistory(string downloadDir = null)
        {
            lock (_syncLock)
            {
                if (_cachedHistory != null) return _cachedHistory;

                string filePath = GetHistoryFilePath();
                _cachedHistory = new List<ReceivedFileRecord>();

                if (File.Exists(filePath))
                {
                    try
                    {
                        string json = File.ReadAllText(filePath, Encoding.UTF8);
                        _cachedHistory = DeserializeRecords(json);
                    }
                    catch { }
                }

                if (_cachedHistory.Count == 0 && !string.IsNullOrEmpty(downloadDir) && Directory.Exists(downloadDir))
                {
                    try
                    {
                        var di = new DirectoryInfo(downloadDir);
                        var recentFiles = di.GetFiles("*", SearchOption.TopDirectoryOnly)
                            .Where(f => !f.Name.StartsWith(".") && f.Extension != ".tmp")
                            .OrderByDescending(f => f.LastWriteTime)
                            .Take(25);

                        foreach (var f in recentFiles)
                        {
                            _cachedHistory.Add(new ReceivedFileRecord
                            {
                                Id = "rec_" + f.CreationTime.Ticks,
                                FileName = f.Name,
                                FilePath = f.FullName,
                                FileSize = f.Length,
                                DeviceName = "Connected Device",
                                SenderIp = "192.168.1.*",
                                Timestamp = f.LastWriteTime
                            });
                        }

                        if (_cachedHistory.Count > 0)
                        {
                            SaveHistory(_cachedHistory);
                        }
                    }
                    catch { }
                }

                return _cachedHistory;
            }
        }

        public static void AddRecord(string fileName, string filePath, long fileSize, string deviceName, string senderIp, DateTime? time = null)
        {
            lock (_syncLock)
            {
                if (_cachedHistory == null) _cachedHistory = LoadHistory();

                var existing = _cachedHistory.FirstOrDefault(r =>
                    !string.IsNullOrEmpty(filePath) &&
                    string.Equals(r.FilePath, filePath, StringComparison.OrdinalIgnoreCase) &&
                    r.FileSize == fileSize);
                if (existing != null)
                {
                    _cachedHistory.Remove(existing);
                }

                var rec = new ReceivedFileRecord
                {
                    Id = "rec_" + DateTime.UtcNow.Ticks,
                    FileName = fileName,
                    FilePath = filePath,
                    FileSize = fileSize,
                    DeviceName = !string.IsNullOrEmpty(deviceName) ? deviceName : "Remote Peer",
                    SenderIp = !string.IsNullOrEmpty(senderIp) ? senderIp : "127.0.0.1",
                    Timestamp = time ?? DateTime.Now
                };

                _cachedHistory.Insert(0, rec);
                if (_cachedHistory.Count > 150)
                {
                    _cachedHistory = _cachedHistory.Take(150).ToList();
                }

                SaveHistory(_cachedHistory);
            }
        }

        public static void ClearHistory()
        {
            lock (_syncLock)
            {
                _cachedHistory = new List<ReceivedFileRecord>();
                SaveHistory(_cachedHistory);
            }
        }

        public static void DeleteRecord(string id)
        {
            lock (_syncLock)
            {
                if (_cachedHistory == null) return;
                _cachedHistory.RemoveAll(r => r.Id == id);
                SaveHistory(_cachedHistory);
            }
        }

        private static void SaveHistory(List<ReceivedFileRecord> list)
        {
            try
            {
                string filePath = GetHistoryFilePath();
                var sb = new StringBuilder();
                sb.AppendLine("[");
                for (int i = 0; i < list.Count; i++)
                {
                    var r = list[i];
                    sb.AppendLine("  {");
                    sb.AppendLine(string.Format("    \"Id\": \"{0}\",", EscapeJson(r.Id)));
                    sb.AppendLine(string.Format("    \"FileName\": \"{0}\",", EscapeJson(r.FileName)));
                    sb.AppendLine(string.Format("    \"FilePath\": \"{0}\",", EscapeJson(r.FilePath)));
                    sb.AppendLine(string.Format("    \"FileSize\": {0},", r.FileSize));
                    sb.AppendLine(string.Format("    \"DeviceName\": \"{0}\",", EscapeJson(r.DeviceName)));
                    sb.AppendLine(string.Format("    \"SenderIp\": \"{0}\",", EscapeJson(r.SenderIp)));
                    sb.AppendLine(string.Format("    \"Timestamp\": \"{0}\"", r.Timestamp.ToString("O")));
                    sb.Append(i < list.Count - 1 ? "  }," : "  }");
                    sb.AppendLine();
                }
                sb.AppendLine("]");
                File.WriteAllText(filePath, sb.ToString(), Encoding.UTF8);
            }
            catch { }
        }

        private static List<ReceivedFileRecord> DeserializeRecords(string json)
        {
            var list = new List<ReceivedFileRecord>();
            try
            {
                var objects = Regex.Matches(json, "\\{[^\\{\\}]*\\}");
                foreach (Match obj in objects)
                {
                    string block = obj.Value;
                    string id = ExtractStr(block, "Id");
                    string fn = ExtractStr(block, "FileName");
                    string fp = ExtractStr(block, "FilePath");
                    string dn = ExtractStr(block, "DeviceName");
                    string ip = ExtractStr(block, "SenderIp");
                    string ts = ExtractStr(block, "Timestamp");
                    long sz = 0L;
                    var mSz = Regex.Match(block, "\"FileSize\"\\s*:\\s*(\\d+)");
                    if (mSz.Success) long.TryParse(mSz.Groups[1].Value, out sz);

                    DateTime parsedDt;
                    if (!DateTime.TryParse(ts, null, DateTimeStyles.RoundtripKind, out parsedDt))
                        parsedDt = DateTime.Now;

                    if (!string.IsNullOrEmpty(fn))
                    {
                        list.Add(new ReceivedFileRecord
                        {
                            Id = string.IsNullOrEmpty(id) ? Guid.NewGuid().ToString("N") : id,
                            FileName = fn,
                            FilePath = fp,
                            FileSize = sz,
                            DeviceName = dn,
                            SenderIp = ip,
                            Timestamp = parsedDt
                        });
                    }
                }
            }
            catch { }
            return list;
        }

        private static string ExtractStr(string block, string key)
        {
            var m = Regex.Match(block, "\"" + key + "\"\\s*:\\s*\"([^\"]*)\"");
            return m.Success ? m.Groups[1].Value.Replace("\\\\", "\\").Replace("\\\"", "\"") : "";
        }

        private static string EscapeJson(string s)
        {
            if (s == null) return "";
            return s.Replace("\\", "\\\\").Replace("\"", "\\\"");
        }
    }
}
