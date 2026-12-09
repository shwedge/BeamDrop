using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace BeamDropWindows
{
    public class OutgoingSendItem
    {
        public string LocalFilePath { get; set; }
        public string RelativeWirePath { get; set; }
        public bool IsPlainTextSnippet { get; set; }
    }

    public class IncomingTransferSummary
    {
        public string SenderName { get; set; }
        public string SenderIp { get; set; }
        public List<Tuple<string, string, long>> CompletedFiles { get; set; }
        public long TotalReceivedBytes { get; set; }
        public double SpeedMbps { get; set; }
    }

    /// <summary>
    /// Standalone modular TCP 8988 Transfer &amp; Control Fallback Engine for Windows.
    /// Supports BEAMDROP_V2 (Accept/Decline + PIN challenge), BEAMDROP_V1 (legacy),
    /// nested folder tree paths, plain-text snippets (beamdrop-raw), and BEAMDROP_CTRL TCP fallback.
    /// </summary>
    public sealed class TransferEngine : IDisposable
    {
        public int ListenPort { get; private set; }
        public Func<string> DeviceIdProvider { get; set; }
        public Func<string> DeviceNameProvider { get; set; }
        public Func<string> DownloadDirProvider { get; set; }
        public Func<bool> AutoAcceptProvider { get; set; }
        public Func<bool> RequirePinProvider { get; set; }
        public Func<string> SecurityPinProvider { get; set; }
        public Func<bool> TurboModeProvider { get; set; }
        public Func<string> FlowDirectionProvider { get; set; }

        public Action<string, string, string, int, string> OnPeerPingDiscovered { get; set; }
        public Action<string, string> OnPeerLeft { get; set; }
        public Action<string> OnRemoteCancelRequested { get; set; }
        public Action<PortalTelemetryPacket> OnTcpControlPacket { get; set; }
        public Func<string, string, int, long, Task<bool>> OnConfirmIncomingTransferAsync { get; set; }
        public Func<string, Task<string>> OnPromptOutgoingPinAsync { get; set; }
        public Action<string, string, double, double> OnIncomingStarted { get; set; }
        public Action<string> OnIncomingFlowDirection { get; set; }
        public Action<string, double, double> OnIncomingProgress { get; set; }
        public Action<string, string, string> OnPlainTextReceived { get; set; }
        public Action<IncomingTransferSummary> OnIncomingCompleted { get; set; }
        public Action OnIncomingAborted { get; set; }

        private readonly CancellationTokenSource _cts = new CancellationTokenSource();
        private readonly object _activeSessionLock = new object();
        private CancellationTokenSource _activeSessionCts;
        private TcpClient _activeClient;
        private TcpListener _listener;

        public TransferEngine(int listenPort)
        {
            ListenPort = listenPort;
        }

        public void Start()
        {
            Task.Run(() => RunServerLoopAsync(_cts.Token), _cts.Token);
        }

        public void Stop()
        {
            CancelActiveSession();
            try { _cts.Cancel(); } catch { }
            try { if (_listener != null) _listener.Stop(); } catch { }
        }

        public void CancelActiveSession()
        {
            lock (_activeSessionLock)
            {
                try { if (_activeSessionCts != null && !_activeSessionCts.IsCancellationRequested) _activeSessionCts.Cancel(); } catch { }
                try { if (_activeClient != null) _activeClient.Close(); } catch { }
            }
        }

        public void Dispose()
        {
            Stop();
        }

        public static string ReadUtf8Line(Stream stream)
        {
            var bytes = new List<byte>(128);
            while (bytes.Count < 8192)
            {
                int b = stream.ReadByte();
                if (b == -1) return bytes.Count > 0 ? Encoding.UTF8.GetString(bytes.ToArray()).TrimEnd('\r') : null;
                if (b == '\n') break;
                bytes.Add((byte)b);
            }
            return Encoding.UTF8.GetString(bytes.ToArray()).TrimEnd('\r');
        }

        public static async Task<bool> SendTcpControlPacketAsync(string targetIp, int port, PortalTelemetryPacket pkt)
        {
            if (string.IsNullOrEmpty(targetIp) || pkt == null) return false;
            try
            {
                using (var client = new TcpClient())
                {
                    client.NoDelay = true;
                    var connectTask = client.ConnectAsync(targetIp, port);
                    if (await Task.WhenAny(connectTask, Task.Delay(1200)) != connectTask) return false;
                    using (var stream = client.GetStream())
                    {
                        string line = "BEAMDROP_CTRL|" + CompactPortalJson.Serialize(pkt) + "\n";
                        byte[] bytes = Encoding.UTF8.GetBytes(line);
                        await stream.WriteAsync(bytes, 0, bytes.Length);
                        await stream.FlushAsync();
                        return true;
                    }
                }
            }
            catch
            {
                return false;
            }
        }

        public async Task<bool> SendBatchAsync(
            string targetIp,
            int targetPort,
            string peerName,
            List<OutgoingSendItem> items,
            bool useV2Protocol,
            Action<string, double, double> onProgress,
            CancellationToken cancelToken)
        {
            if (items == null || items.Count == 0) return false;
            long totalBytes = 0L;
            for (int i = 0; i < items.Count; i++)
            {
                if (File.Exists(items[i].LocalFilePath)) totalBytes += new FileInfo(items[i].LocalFilePath).Length;
            }

            string senderName = DeviceNameProvider != null ? DeviceNameProvider() : Environment.MachineName;
            string flowDir = FlowDirectionProvider != null ? FlowDirectionProvider() : "TOP";
            int chunkSize = (TurboModeProvider != null && TurboModeProvider()) ? (1024 * 1024) : 65536;
            byte[] buffer = new byte[chunkSize];
            var sw = Stopwatch.StartNew();
            long sentBytes = 0L;

            bool fallbackToV1 = false;
            using (var client = new TcpClient())
            {
                client.NoDelay = true;
                client.SendBufferSize = 4 * 1024 * 1024;
                client.ReceiveBufferSize = 4 * 1024 * 1024;
                using (cancelToken.Register(() => { try { client.Close(); } catch { } }))
                {
                    await client.ConnectAsync(targetIp, targetPort);

                    using (var stream = client.GetStream())
                    {
                        if (useV2Protocol)
                        {
                            string hdr = string.Format("BEAMDROP_V2|{0}|{1}|{2}|{3}|\n", senderName, items.Count, totalBytes, flowDir);
                            byte[] hb = Encoding.UTF8.GetBytes(hdr);
                            await stream.WriteAsync(hb, 0, hb.Length, cancelToken);
                            await stream.FlushAsync(cancelToken);

                            string reply = ReadUtf8Line(stream);
                            if (reply == "PIN_REQUIRED")
                            {
                                string pin = null;
                                if (OnPromptOutgoingPinAsync != null)
                                {
                                    pin = await OnPromptOutgoingPinAsync(peerName);
                                }
                                if (string.IsNullOrEmpty(pin))
                                {
                                    byte[] cancelLine = Encoding.UTF8.GetBytes("CANCEL\n");
                                    await stream.WriteAsync(cancelLine, 0, cancelLine.Length, cancelToken);
                                    throw new OperationCanceledException("PIN entry cancelled");
                                }
                                byte[] pinBytes = Encoding.UTF8.GetBytes("BEAMDROP_PIN|" + pin.Trim() + "\n");
                                await stream.WriteAsync(pinBytes, 0, pinBytes.Length, cancelToken);
                                await stream.FlushAsync(cancelToken);
                                reply = ReadUtf8Line(stream);
                            }

                            if (reply == null)
                            {
                                fallbackToV1 = true;
                            }
                            else if (reply == "WRONG_PIN")
                            {
                                throw new InvalidOperationException("Incorrect security PIN rejected by receiver.");
                            }
                            else if (reply != "READY")
                            {
                                throw new OperationCanceledException("Transfer declined or rejected by receiver.");
                            }
                        }
                        else
                        {
                            string hdr = string.Format("BEAMDROP_V1|{0}|{1}|{2}|{3}\n", senderName, items.Count, totalBytes, flowDir);
                            byte[] hb = Encoding.UTF8.GetBytes(hdr);
                            await stream.WriteAsync(hb, 0, hb.Length, cancelToken);
                        }

                        if (!fallbackToV1)
                        {
                            for (int i = 0; i < items.Count; i++)
                            {
                                cancelToken.ThrowIfCancellationRequested();
                                var item = items[i];
                                var fi = new FileInfo(item.LocalFilePath);
                                bool isPlainText = item.IsPlainTextSnippet || fi.Name.StartsWith("__BEAMDROP_PLAIN_TEXT__");
                                string wireName = !string.IsNullOrEmpty(item.RelativeWirePath) ? item.RelativeWirePath : fi.Name;
                                string fileHeader;
                                if (isPlainText && fi.Length <= 4096)
                                {
                                    fileHeader = string.Format("FILE|__BEAMDROP_PLAIN_TEXT__|{0}|text/plain;beamdrop-raw\n", fi.Length);
                                }
                                else
                                {
                                    string outName = isPlainText ? string.Format("Pasted_Text_{0}.txt", DateTime.Now.ToString("yyyyMMdd_HHmmss")) : wireName;
                                    fileHeader = string.Format("FILE|{0}|{1}|application/octet-stream\n", outName, fi.Length);
                                }

                                byte[] fhBytes = Encoding.UTF8.GetBytes(fileHeader);
                                await stream.WriteAsync(fhBytes, 0, fhBytes.Length, cancelToken);

                                using (var fs = new FileStream(fi.FullName, FileMode.Open, FileAccess.Read, FileShare.Read, chunkSize, FileOptions.SequentialScan | FileOptions.Asynchronous))
                                {
                                    int read;
                                    int chunkCount = 0;
                                    while ((read = await fs.ReadAsync(buffer, 0, buffer.Length, cancelToken)) > 0)
                                    {
                                        cancelToken.ThrowIfCancellationRequested();
                                        chunkCount++;
                                        if (chunkCount % 16 == 0 && stream.DataAvailable)
                                        {
                                            byte[] checkBuf = new byte[128];
                                            int cr = await stream.ReadAsync(checkBuf, 0, checkBuf.Length, cancelToken);
                                            if (cr > 0 && Encoding.UTF8.GetString(checkBuf, 0, cr).Contains("CANCEL"))
                                            {
                                                throw new OperationCanceledException("Cancelled by receiver");
                                            }
                                        }

                                        await stream.WriteAsync(buffer, 0, read, cancelToken);
                                        sentBytes += read;
                                        double prog = totalBytes > 0 ? (double)sentBytes / totalBytes : 1.0;
                                        double mbps = (sentBytes / (1024.0 * 1024.0)) / Math.Max(0.05, sw.Elapsed.TotalSeconds);
                                        if (onProgress != null) onProgress(fi.Name, prog, mbps);
                                    }
                                }
                            }

                            await stream.FlushAsync(cancelToken);
                            string finalAck = ReadUtf8Line(stream);
                            if (finalAck != null && finalAck.StartsWith("CANCEL"))
                            {
                                throw new OperationCanceledException("Cancelled by receiver");
                            }
                            return true;
                        }
                    }
                }
            }

            if (fallbackToV1)
            {
                return await SendBatchAsync(targetIp, targetPort, peerName, items, false, onProgress, cancelToken);
            }
            return false;
        }

        private async Task RunServerLoopAsync(CancellationToken token)
        {
            try
            {
                _listener = new TcpListener(IPAddress.Any, ListenPort);
                _listener.Start();
                while (!token.IsCancellationRequested)
                {
                    var client = await _listener.AcceptTcpClientAsync();
                    var _clientTask = Task.Run(() => HandleClientAsync(client, token), token);
                }
            }
            catch { }
            finally
            {
                try { if (_listener != null) _listener.Stop(); } catch { }
            }
        }

        private async Task HandleClientAsync(TcpClient client, CancellationToken serverToken)
        {
            using (client)
            {
                try
                {
                    var remoteEp = client.Client.RemoteEndPoint as IPEndPoint;
                    string senderIp = remoteEp != null ? remoteEp.Address.ToString() : "";
                    using (var stream = client.GetStream())
                    {
                        string firstLine = ReadUtf8Line(stream);
                        if (string.IsNullOrEmpty(firstLine)) return;

                        if (firstLine.StartsWith("BEAMDROP_CTRL|"))
                        {
                            string json = firstLine.Substring("BEAMDROP_CTRL|".Length);
                            var pkt = CompactPortalJson.TryDeserialize(json, senderIp);
                            if (pkt != null && OnTcpControlPacket != null)
                            {
                                OnTcpControlPacket(pkt);
                            }
                            return;
                        }

                        if (firstLine.StartsWith("BEAMDROP_CANCEL"))
                        {
                            var parts = firstLine.Split('|');
                            string peerName = parts.Length > 1 ? parts[1] : "Remote Device";
                            if (OnRemoteCancelRequested != null) OnRemoteCancelRequested(peerName);
                            return;
                        }

                        if (firstLine.StartsWith("BEAMDROP_BYE"))
                        {
                            var parts = firstLine.Split('|');
                            string byeId = parts.Length > 1 ? parts[1] : "";
                            string byeIp = (parts.Length > 2 && parts[2].Contains(".")) ? parts[2] : senderIp;
                            if (OnPeerLeft != null) OnPeerLeft(byeId, byeIp);
                            return;
                        }

                        if (firstLine.StartsWith("BEAMDROP_PING|"))
                        {
                            var parts = firstLine.Split('|');
                            if (parts.Length >= 4 && OnPeerPingDiscovered != null)
                            {
                                int parsedPort;
                                if (int.TryParse(parts[2], out parsedPort))
                                {
                                    OnPeerPingDiscovered("peer_" + senderIp, parts[1], senderIp, parsedPort, parts[3]);
                                }
                                else
                                {
                                    OnPeerPingDiscovered(parts[1], parts[2], senderIp, ListenPort, parts[3]);
                                }
                            }
                            string devId = DeviceIdProvider != null ? DeviceIdProvider() : "win_0";
                            string devName = DeviceNameProvider != null ? DeviceNameProvider() : Environment.MachineName;
                            string pong = string.Format("BEAMDROP_PONG|{0}|{1}|COMPUTER\n", devId, devName);
                            byte[] pb = Encoding.UTF8.GetBytes(pong);
                            await stream.WriteAsync(pb, 0, pb.Length, serverToken);
                            await stream.FlushAsync(serverToken);
                            return;
                        }

                        bool isV2 = firstLine.StartsWith("BEAMDROP_V2|");
                        if (!isV2 && !firstLine.StartsWith("BEAMDROP_V1|")) return;

                        var hParts = firstLine.Split('|');
                        string senderName = hParts.Length > 1 ? hParts[1] : "Android Device";
                        int fileCount = 1;
                        if (hParts.Length > 2) int.TryParse(hParts[2], out fileCount);
                        long totalBytes = 0L;
                        if (hParts.Length > 3) long.TryParse(hParts[3], out totalBytes);
                        if (hParts.Length > 4 && OnIncomingFlowDirection != null)
                        {
                            OnIncomingFlowDirection((hParts[4] ?? "TOP").Trim().ToUpperInvariant());
                        }
                        string providedPin = isV2 && hParts.Length > 5 ? hParts[5] : "";

                        CancellationTokenSource linkedCts = null;
                        CancellationToken sessionToken = serverToken;
                        lock (_activeSessionLock)
                        {
                            linkedCts = CancellationTokenSource.CreateLinkedTokenSource(serverToken);
                            _activeSessionCts = linkedCts;
                            _activeClient = client;
                            sessionToken = linkedCts.Token;
                        }

                        // Enforce PIN for BEAMDROP_V2 when enabled
                        bool reqPin = RequirePinProvider != null && RequirePinProvider();
                        string expectedPin = SecurityPinProvider != null ? SecurityPinProvider() : "2026";
                        if (isV2 && reqPin && providedPin != expectedPin)
                        {
                            byte[] askPin = Encoding.UTF8.GetBytes("PIN_REQUIRED\n");
                            await stream.WriteAsync(askPin, 0, askPin.Length, sessionToken);
                            await stream.FlushAsync(sessionToken);

                            string pinLine = ReadUtf8Line(stream);
                            if (string.IsNullOrEmpty(pinLine) || !pinLine.StartsWith("BEAMDROP_PIN|"))
                            {
                                byte[] cancelResp = Encoding.UTF8.GetBytes("CANCEL\n");
                                await stream.WriteAsync(cancelResp, 0, cancelResp.Length);
                                return;
                            }
                            string candidatePin = pinLine.Substring("BEAMDROP_PIN|".Length).Trim();
                            if (!string.Equals(candidatePin, expectedPin, StringComparison.Ordinal))
                            {
                                byte[] wrongResp = Encoding.UTF8.GetBytes("WRONG_PIN\n");
                                await stream.WriteAsync(wrongResp, 0, wrongResp.Length);
                                await stream.FlushAsync();
                                return;
                            }
                        }

                        // Enforce AutoAccept gate when enabled
                        bool autoAccept = AutoAcceptProvider == null || AutoAcceptProvider();
                        if (!autoAccept && OnConfirmIncomingTransferAsync != null)
                        {
                            bool ok = await OnConfirmIncomingTransferAsync(senderName, senderIp, fileCount, totalBytes);
                            if (!ok)
                            {
                                byte[] decline = Encoding.UTF8.GetBytes("CANCEL\n");
                                await stream.WriteAsync(decline, 0, decline.Length);
                                await stream.FlushAsync();
                                return;
                            }
                        }

                        if (isV2)
                        {
                            byte[] ready = Encoding.UTF8.GetBytes("READY\n");
                            await stream.WriteAsync(ready, 0, ready.Length, sessionToken);
                            await stream.FlushAsync(sessionToken);
                        }

                        if (OnIncomingStarted != null)
                        {
                            OnIncomingStarted(senderName, senderIp, fileCount, totalBytes);
                        }

                        string dlDir = DownloadDirProvider != null ? DownloadDirProvider() : Path.GetTempPath();
                        if (!Directory.Exists(dlDir)) Directory.CreateDirectory(dlDir);

                        client.NoDelay = true;
                        client.ReceiveBufferSize = 4 * 1024 * 1024;
                        int chunkSize = (TurboModeProvider != null && TurboModeProvider()) ? (1024 * 1024) : 65536;
                        byte[] buffer = new byte[chunkSize];
                        long totalReceived = 0L;
                        var sw = Stopwatch.StartNew();
                        var completed = new List<Tuple<string, string, long>>();
                        bool aborted = false;

                        for (int i = 0; i < fileCount; i++)
                        {
                            if (sessionToken.IsCancellationRequested) { aborted = true; break; }
                            string fileHdr = ReadUtf8Line(stream);
                            if (string.IsNullOrEmpty(fileHdr) || fileHdr.StartsWith("BEAMDROP_CANCEL")) { aborted = true; break; }

                            var fParts = fileHdr.Split('|');
                            string rawWirePath = "Received_" + i;
                            long fileSize = 0L;
                            string fileMime = "";
                            if (fParts[0] == "FILE" && fParts.Length >= 3)
                            {
                                rawWirePath = fParts[1];
                                long.TryParse(fParts[2], out fileSize);
                                fileMime = fParts.Length > 3 ? fParts[3] : "";
                            }
                            else if (fParts[0] == "TEXT" && fParts.Length >= 2)
                            {
                                rawWirePath = "__BEAMDROP_PLAIN_TEXT__";
                                long.TryParse(fParts[1], out fileSize);
                                fileMime = "text/plain;beamdrop-raw";
                            }
                            else if (fParts.Length >= 2)
                            {
                                rawWirePath = fParts[0];
                                long.TryParse(fParts[1], out fileSize);
                                fileMime = fParts.Length > 2 ? fParts[2] : "";
                            }
                            else { aborted = true; break; }

                            if (NetworkDiscoveryEngine.IsPlainTextPayload(fParts[0], rawWirePath, fileMime) && fileSize >= 0 && fileSize <= 65536)
                            {
                                byte[] textBytes = new byte[fileSize];
                                int textRead = 0;
                                while (textRead < fileSize)
                                {
                                    int r = await stream.ReadAsync(textBytes, textRead, (int)(fileSize - textRead), sessionToken);
                                    if (r <= 0) { aborted = true; break; }
                                    textRead += r;
                                    totalReceived += r;
                                }
                                if (aborted) break;

                                string decoded = Encoding.UTF8.GetString(textBytes).TrimStart('\uFEFF');
                                if (decoded.Length <= 500)
                                {
                                    if (OnPlainTextReceived != null) OnPlainTextReceived(senderName, senderIp, decoded);
                                }
                                else
                                {
                                    string txtPath = NetworkDiscoveryEngine.GetSafeUniqueFilePath(dlDir, "Pasted_Text_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".txt");
                                    File.WriteAllBytes(txtPath, textBytes);
                                    completed.Add(Tuple.Create(Path.GetFileName(txtPath), txtPath, (long)textBytes.Length));
                                }
                                continue;
                            }

                            string destPath = NetworkDiscoveryEngine.GetSafeUniqueFilePathForRelative(dlDir, rawWirePath);
                            long remaining = fileSize;
                            try
                            {
                                using (var fs = new FileStream(destPath, FileMode.Create, FileAccess.Write, FileShare.None, chunkSize, FileOptions.SequentialScan | FileOptions.Asynchronous))
                                {
                                    while (remaining > 0)
                                    {
                                        int toRead = (int)Math.Min(buffer.Length, remaining);
                                        int read = await stream.ReadAsync(buffer, 0, toRead, sessionToken);
                                        if (read <= 0) { aborted = true; break; }
                                        await fs.WriteAsync(buffer, 0, read, sessionToken);
                                        remaining -= read;
                                        totalReceived += read;
                                        if (OnIncomingProgress != null)
                                        {
                                            double prog = totalBytes > 0 ? (double)totalReceived / totalBytes : 1.0;
                                            double mbps = (totalReceived / (1024.0 * 1024.0)) / Math.Max(0.05, sw.Elapsed.TotalSeconds);
                                            OnIncomingProgress(Path.GetFileName(destPath), prog, mbps);
                                        }
                                    }
                                }
                            }
                            catch { aborted = true; }

                            if (aborted || remaining > 0)
                            {
                                try { if (File.Exists(destPath)) File.Delete(destPath); } catch { }
                                break;
                            }
                            completed.Add(Tuple.Create(Path.GetFileName(destPath), destPath, fileSize));
                        }

                        if (aborted)
                        {
                            try
                            {
                                byte[] cancelAck = Encoding.UTF8.GetBytes("CANCEL\n");
                                await stream.WriteAsync(cancelAck, 0, cancelAck.Length);
                            }
                            catch { }
                            if (OnIncomingAborted != null) OnIncomingAborted();
                            return;
                        }

                        byte[] ack = Encoding.UTF8.GetBytes("OK\n");
                        await stream.WriteAsync(ack, 0, ack.Length, sessionToken);
                        await stream.FlushAsync(sessionToken);

                        if (OnIncomingCompleted != null)
                        {
                            double speed = (totalReceived / (1024.0 * 1024.0)) / Math.Max(0.05, sw.Elapsed.TotalSeconds);
                            OnIncomingCompleted(new IncomingTransferSummary
                            {
                                SenderName = senderName,
                                SenderIp = senderIp,
                                CompletedFiles = completed,
                                TotalReceivedBytes = totalReceived,
                                SpeedMbps = speed
                            });
                        }
                    }
                }
                catch { }
                finally
                {
                    lock (_activeSessionLock)
                    {
                        if (_activeClient == client)
                        {
                            _activeClient = null;
                            if (_activeSessionCts != null)
                            {
                                try { _activeSessionCts.Dispose(); } catch { }
                                _activeSessionCts = null;
                            }
                        }
                    }
                }
            }
        }
    }
}
