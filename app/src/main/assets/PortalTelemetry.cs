using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace BeamDropWindows
{
    public class PortalTelemetryPacket
    {
        public string Type { get; set; }
        public string SessionId { get; set; }
        public long TimestampMs { get; set; }
        public string EdgeSide { get; set; }
        public string SenderIp { get; set; }

        // NTP clock calibration
        public int SampleIndex { get; set; }
        public long T1 { get; set; }
        public long T2 { get; set; }
        public long T3 { get; set; }

        // Pair / Commit trigger sync
        public long TriggerAtMs { get; set; }
        public double OriginYNorm { get; set; }

        // Drag / Transfer lifecycle
        public string TransferId { get; set; }
        public double YNorm { get; set; }
        public string FileName { get; set; }
        public string FileType { get; set; }
        public int ItemCount { get; set; }
        public double AspectRatio { get; set; }
        public int ThumbWidth { get; set; }
        public int ThumbHeight { get; set; }
        public string ThumbBase64Webp { get; set; }

        public double EdgeProgress { get; set; }
        public double CrossProgress { get; set; }
        public double VelocityXNorm { get; set; }
        public double VelocityYNorm { get; set; }

        public double Progress { get; set; }
        public string SavedFilePath { get; set; }

        public PortalTelemetryPacket()
        {
            EdgeSide = "PHONE_LEFT_PC_RIGHT";
            OriginYNorm = 0.5;
            YNorm = 0.5;
            ItemCount = 1;
            AspectRatio = 1.0;
        }
    }

    public static class CompactPortalJson
    {
        private static string Escape(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new StringBuilder(s.Length + 8);
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c == '\\') sb.Append("\\\\");
                else if (c == '"') sb.Append("\\\"");
                else if (c == '\r') sb.Append("\\r");
                else if (c == '\n') sb.Append("\\n");
                else if (c == '\t') sb.Append("\\t");
                else sb.Append(c);
            }
            return sb.ToString();
        }

        public static string Serialize(PortalTelemetryPacket p)
        {
            var sb = new StringBuilder(256);
            sb.Append("{");
            sb.AppendFormat("\"type\":\"{0}\"", Escape(p.Type ?? ""));
            sb.AppendFormat(",\"sessionId\":\"{0}\"", Escape(p.SessionId ?? ""));
            sb.AppendFormat(CultureInfo.InvariantCulture, ",\"timestampMs\":{0}", p.TimestampMs);
            sb.AppendFormat(",\"edgeSide\":\"{0}\"", Escape(p.EdgeSide ?? "PHONE_LEFT_PC_RIGHT"));

            if (p.Type == "SYNC_PING" || p.Type == "SYNC_PONG")
            {
                sb.AppendFormat(CultureInfo.InvariantCulture, ",\"sampleIndex\":{0},\"t1\":{1},\"t2\":{2},\"t3\":{3}", p.SampleIndex, p.T1, p.T2, p.T3);
            }
            else if (p.Type == "PAIR_WAVE")
            {
                sb.AppendFormat(CultureInfo.InvariantCulture, ",\"triggerAtMs\":{0},\"originYNorm\":{1:F4}", p.TriggerAtMs, p.OriginYNorm);
            }
            else if (p.Type == "DRAG_START")
            {
                sb.AppendFormat(",\"transferId\":\"{0}\"", Escape(p.TransferId ?? ""));
                sb.AppendFormat(CultureInfo.InvariantCulture, ",\"yNorm\":{0:F4}", p.YNorm);
                sb.AppendFormat(",\"fileName\":\"{0}\"", Escape(p.FileName ?? ""));
                sb.AppendFormat(",\"fileType\":\"{0}\"", Escape(p.FileType ?? "FILE"));
                sb.AppendFormat(CultureInfo.InvariantCulture, ",\"itemCount\":{0}", p.ItemCount);
                sb.AppendFormat(CultureInfo.InvariantCulture, ",\"aspectRatio\":{0:F4}", p.AspectRatio);
                sb.AppendFormat(CultureInfo.InvariantCulture, ",\"thumbWidth\":{0},\"thumbHeight\":{1}", p.ThumbWidth, p.ThumbHeight);
                sb.AppendFormat(",\"thumbBase64Webp\":\"{0}\"", Escape(p.ThumbBase64Webp ?? ""));
            }
            else if (p.Type == "DRAG_UPDATE")
            {
                sb.AppendFormat(",\"transferId\":\"{0}\"", Escape(p.TransferId ?? ""));
                sb.AppendFormat(CultureInfo.InvariantCulture, ",\"yNorm\":{0:F4},\"edgeProgress\":{1:F4},\"crossProgress\":{2:F4},\"velocityXNorm\":{3:F4},\"velocityYNorm\":{4:F4}",
                    p.YNorm, p.EdgeProgress, p.CrossProgress, p.VelocityXNorm, p.VelocityYNorm);
            }
            else if (p.Type == "DRAG_CANCEL")
            {
                sb.AppendFormat(",\"transferId\":\"{0}\"", Escape(p.TransferId ?? ""));
            }
            else if (p.Type == "TRANSFER_COMMIT")
            {
                sb.AppendFormat(",\"transferId\":\"{0}\"", Escape(p.TransferId ?? ""));
                sb.AppendFormat(CultureInfo.InvariantCulture, ",\"triggerAtMs\":{0},\"yNorm\":{1:F4},\"velocityXNorm\":{2:F4},\"velocityYNorm\":{3:F4}",
                    p.TriggerAtMs, p.YNorm, p.VelocityXNorm, p.VelocityYNorm);
            }
            else if (p.Type == "TRANSFER_PROGRESS" || p.Type == "TRANSFER_COMPLETE")
            {
                sb.AppendFormat(",\"transferId\":\"{0}\"", Escape(p.TransferId ?? ""));
                sb.AppendFormat(CultureInfo.InvariantCulture, ",\"progress\":{0:F4}", p.Progress);
                if (!string.IsNullOrEmpty(p.SavedFilePath))
                {
                    sb.AppendFormat(",\"savedFilePath\":\"{0}\"", Escape(p.SavedFilePath));
                }
            }

            sb.Append("}");
            return sb.ToString();
        }

        public static PortalTelemetryPacket TryDeserialize(string json, string senderIp)
        {
            if (string.IsNullOrEmpty(json) || json[0] != '{') return null;
            var map = ParseFlatJsonObject(json);
            string type;
            if (!map.TryGetValue("type", out type) || string.IsNullOrEmpty(type)) return null;

            var p = new PortalTelemetryPacket();
            p.Type = type.Trim().ToUpperInvariant();
            p.SenderIp = senderIp;
            p.SessionId = GetStr(map, "sessionId", "");
            p.TimestampMs = GetLong(map, "timestampMs", 0);
            p.EdgeSide = GetStr(map, "edgeSide", "PHONE_LEFT_PC_RIGHT");

            p.SampleIndex = (int)GetLong(map, "sampleIndex", 0);
            p.T1 = GetLong(map, "t1", 0);
            p.T2 = GetLong(map, "t2", 0);
            p.T3 = GetLong(map, "t3", 0);

            p.TriggerAtMs = GetLong(map, "triggerAtMs", 0);
            p.OriginYNorm = GetDouble(map, "originYNorm", 0.5);

            p.TransferId = GetStr(map, "transferId", "");
            p.YNorm = Clamp(GetDouble(map, "yNorm", 0.5), 0.02, 0.98);
            p.FileName = GetStr(map, "fileName", "Payload");
            p.FileType = GetStr(map, "fileType", "FILE");
            p.ItemCount = Math.Max(1, (int)GetLong(map, "itemCount", 1));
            p.AspectRatio = Clamp(GetDouble(map, "aspectRatio", 1.0), 0.35, 2.8);
            p.ThumbWidth = (int)GetLong(map, "thumbWidth", 0);
            p.ThumbHeight = (int)GetLong(map, "thumbHeight", 0);
            p.ThumbBase64Webp = GetStr(map, "thumbBase64Webp", "");

            p.EdgeProgress = Clamp(GetDouble(map, "edgeProgress", 0.0), 0.0, 1.0);
            p.CrossProgress = Clamp(GetDouble(map, "crossProgress", 0.0), 0.0, 1.0);
            p.VelocityXNorm = Clamp(GetDouble(map, "velocityXNorm", 0.0), -8.0, 8.0);
            p.VelocityYNorm = Clamp(GetDouble(map, "velocityYNorm", 0.0), -8.0, 8.0);

            p.Progress = Clamp(GetDouble(map, "progress", 0.0), 0.0, 1.0);
            p.SavedFilePath = GetStr(map, "savedFilePath", "");
            return p;
        }

        private static Dictionary<string, string> ParseFlatJsonObject(string json)
        {
            var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            int i = 0;
            int n = json.Length;
            while (i < n)
            {
                while (i < n && (json[i] == ' ' || json[i] == '{' || json[i] == ',' || json[i] == '\r' || json[i] == '\n' || json[i] == '\t')) i++;
                if (i >= n || json[i] == '}') break;
                if (json[i] != '"') { i++; continue; }

                string key = ReadJsonString(json, ref i);
                while (i < n && json[i] != ':') i++;
                if (i >= n) break;
                i++; // skip ':'
                while (i < n && (json[i] == ' ' || json[i] == '\t')) i++;
                if (i >= n) break;

                string val;
                if (json[i] == '"')
                {
                    val = ReadJsonString(json, ref i);
                }
                else
                {
                    int start = i;
                    while (i < n && json[i] != ',' && json[i] != '}' && json[i] != ' ' && json[i] != '\r' && json[i] != '\n') i++;
                    val = json.Substring(start, i - start);
                }
                dict[key] = val;
            }
            return dict;
        }

        private static string ReadJsonString(string json, ref int index)
        {
            index++; // skip opening '"'
            var sb = new StringBuilder(32);
            int n = json.Length;
            while (index < n)
            {
                char c = json[index++];
                if (c == '\\' && index < n)
                {
                    char esc = json[index++];
                    if (esc == 'n') sb.Append('\n');
                    else if (esc == 'r') sb.Append('\r');
                    else if (esc == 't') sb.Append('\t');
                    else sb.Append(esc);
                }
                else if (c == '"')
                {
                    break;
                }
                else
                {
                    sb.Append(c);
                }
            }
            return sb.ToString();
        }

        private static string GetStr(Dictionary<string, string> m, string k, string def)
        {
            string v;
            return m.TryGetValue(k, out v) && v != "null" ? v : def;
        }

        private static long GetLong(Dictionary<string, string> m, string k, long def)
        {
            string s;
            long v;
            if (m.TryGetValue(k, out s) && long.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out v))
                return v;
            return def;
        }

        private static double GetDouble(Dictionary<string, string> m, string k, double def)
        {
            string s;
            double v;
            if (m.TryGetValue(k, out s) && double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v))
                return v;
            return def;
        }

        private static double Clamp(double v, double lo, double hi)
        {
            if (v < lo) return lo;
            if (v > hi) return hi;
            return v;
        }
    }

    /// <summary>
    /// Dedicated UDP 8991 Control &amp; Telemetry Side-Channel independent of TCP 8988 bulk bytes.
    /// Runs 5-sample NTP calibration (clockOffsetMs = ((t2 - t1) + (t3 - t4)) / 2) on pairing.
    /// </summary>
    public sealed class PortalTelemetrySideChannel : IDisposable
    {
        public const int TELEMETRY_PORT = 8991;
        private static readonly DateTime UnixEpoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        private readonly Func<string> _localIpProvider;
        private readonly Action<PortalTelemetryPacket> _onPacketReceived;
        private readonly CancellationTokenSource _cts = new CancellationTokenSource();
        private readonly ConcurrentDictionary<string, List<long>> _clockSamples = new ConcurrentDictionary<string, List<long>>();
        private readonly ConcurrentDictionary<string, long> _peerClockOffsetsMs = new ConcurrentDictionary<string, long>();

        private UdpClient _rxSocket;
        private UdpClient _txSocket;
        private readonly object _txLock = new object();

        public PortalTelemetrySideChannel(Func<string> localIpProvider, Action<PortalTelemetryPacket> onPacketReceived)
        {
            _localIpProvider = localIpProvider;
            _onPacketReceived = onPacketReceived;
        }

        public static long UnixNowMs()
        {
            return (long)(DateTime.UtcNow - UnixEpoch).TotalMilliseconds;
        }

        public long GetClockOffsetMs(string peerIp)
        {
            long offset;
            if (!string.IsNullOrEmpty(peerIp) && _peerClockOffsetsMs.TryGetValue(peerIp, out offset))
            {
                return offset;
            }
            return 0L;
        }

        public bool HasConfirmedSync(string peerIp)
        {
            return !string.IsNullOrEmpty(peerIp) && _peerClockOffsetsMs.ContainsKey(peerIp);
        }

        public void InjectTcpFallbackPacket(PortalTelemetryPacket pkt)
        {
            if (pkt != null && _onPacketReceived != null)
            {
                _onPacketReceived(pkt);
            }
        }

        public long ToLocalScheduledTimeMs(long remoteScheduledSyncedMs, string peerIp)
        {
            // Peer scheduledTriggerTimeMs is expressed in peer's NTP-synced clock relative to receiver,
            // or receiver-local + offset depending on calibrator direction:
            // offset = ((t2 - t1) + (t3 - t4)) / 2 measures (peerClock - localClock) when peer responds SYNC_PONG
            // and measures (localClock - peerClock) when peer initiated SYNC_PING.
            // If triggerAtMs is > 0 and within +/- 2000ms of our UnixNowMs + offset, wait cleanly until triggerAtMs!
            if (remoteScheduledSyncedMs <= 0) return UnixNowMs();
            long offset = GetClockOffsetMs(peerIp);
            long mappedLocal = remoteScheduledSyncedMs - offset;
            long delta = mappedLocal - UnixNowMs();
            if (Math.Abs(delta) <= 2500L) return mappedLocal;
            // Fallback when peer clock calibration hasn't settled yet
            long rawDelta = remoteScheduledSyncedMs - UnixNowMs();
            return Math.Abs(rawDelta) <= 250L ? remoteScheduledSyncedMs : (UnixNowMs() + 12L);
        }

        public void Start()
        {
            try
            {
                _txSocket = new UdpClient();
                _txSocket.EnableBroadcast = true;
                _txSocket.Client.SendBufferSize = 262144;
            }
            catch { }

            Task.Run(() => ListenLoopAsync(_cts.Token));
        }

        public void RunClockCalibration(string peerIp, string sessionId, string edgeSide)
        {
            if (string.IsNullOrEmpty(peerIp) || peerIp == "127.0.0.1") return;
            _clockSamples[peerIp] = new List<long>(5);

            Task.Run(async () =>
            {
                for (int sample = 0; sample < 5; sample++)
                {
                    if (_cts.IsCancellationRequested) break;
                    var ping = new PortalTelemetryPacket
                    {
                        Type = "SYNC_PING",
                        SessionId = sessionId,
                        TimestampMs = UnixNowMs(),
                        EdgeSide = edgeSide,
                        SampleIndex = sample,
                        T1 = UnixNowMs()
                    };
                    SendUnicast(ping, peerIp);
                    await Task.Delay(35);
                }
            });
        }

        public void SendUnicast(PortalTelemetryPacket packet, string targetIp)
        {
            if (string.IsNullOrEmpty(targetIp) || targetIp == "127.0.0.1") return;
            try
            {
                string json = CompactPortalJson.Serialize(packet);
                byte[] bytes = Encoding.UTF8.GetBytes(json);
                lock (_txLock)
                {
                    if (_txSocket == null)
                    {
                        _txSocket = new UdpClient();
                        _txSocket.EnableBroadcast = true;
                        _txSocket.Client.SendBufferSize = 262144;
                    }
                    _txSocket.Send(bytes, bytes.Length, new IPEndPoint(IPAddress.Parse(targetIp), TELEMETRY_PORT));
                }
            }
            catch { }
        }

        private async Task ListenLoopAsync(CancellationToken token)
        {
            while (!token.IsCancellationRequested)
            {
                try
                {
                    _rxSocket = new UdpClient();
                    _rxSocket.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                    _rxSocket.Client.ReceiveBufferSize = 262144;
                    _rxSocket.Client.Bind(new IPEndPoint(IPAddress.Any, TELEMETRY_PORT));

                    while (!token.IsCancellationRequested)
                    {
                        var result = await _rxSocket.ReceiveAsync();
                        long t4 = UnixNowMs();
                        string senderIp = result.RemoteEndPoint.Address.ToString();
                        string localIp = _localIpProvider != null ? _localIpProvider() : "";
                        if (!string.IsNullOrEmpty(localIp) && senderIp == localIp) continue;

                        string raw = Encoding.UTF8.GetString(result.Buffer);
                        var pkt = CompactPortalJson.TryDeserialize(raw, senderIp);
                        if (pkt == null) continue;

                        if (pkt.Type == "SYNC_PING")
                        {
                            long t2 = t4;
                            var pong = new PortalTelemetryPacket
                            {
                                Type = "SYNC_PONG",
                                SessionId = pkt.SessionId,
                                TimestampMs = UnixNowMs(),
                                EdgeSide = pkt.EdgeSide,
                                SampleIndex = pkt.SampleIndex,
                                T1 = pkt.T1,
                                T2 = t2,
                                T3 = UnixNowMs()
                            };
                            SendUnicast(pong, senderIp);
                            continue;
                        }
                        if (pkt.Type == "SYNC_PONG")
                        {
                            long offsetSample = ((pkt.T2 - pkt.T1) + (pkt.T3 - t4)) / 2;
                            var list = _clockSamples.GetOrAdd(senderIp, _ => new List<long>(5));
                            lock (list)
                            {
                                if (list.Count >= 5) list.RemoveAt(0);
                                list.Add(offsetSample);
                                var sorted = new List<long>(list);
                                sorted.Sort();
                                _peerClockOffsetsMs[senderIp] = sorted[sorted.Count / 2];
                            }
                            continue;
                        }

                        if (_onPacketReceived != null)
                        {
                            _onPacketReceived(pkt);
                        }
                    }
                }
                catch
                {
                    if (token.IsCancellationRequested) break;
                    Thread.Sleep(250);
                }
                finally
                {
                    try { if (_rxSocket != null) _rxSocket.Close(); } catch { }
                    _rxSocket = null;
                }
            }
        }

        public void Dispose()
        {
            try { _cts.Cancel(); } catch { }
            try { if (_rxSocket != null) _rxSocket.Close(); } catch { }
            try { if (_txSocket != null) _txSocket.Close(); } catch { }
        }
    }
}
