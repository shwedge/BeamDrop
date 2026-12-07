using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using BeamDropWindows;

public static class CrossPlatformVerificationRunner
{
    private static int _passed = 0;

    private static void AssertTrue(bool cond, string msg)
    {
        if (!cond) throw new InvalidOperationException("ASSERT FAILED: " + msg);
        _passed++;
    }

    public static int Main()
    {
        // 1. Plain-text heuristic must NEVER hijack real .txt files
        AssertTrue(!NetworkDiscoveryEngine.IsPlainTextPayload("FILE", "notes.txt", "text/plain"), "Real .txt must not be treated as inline popup");
        AssertTrue(NetworkDiscoveryEngine.IsPlainTextPayload("FILE", "__BEAMDROP_PLAIN_TEXT__", "text/plain;beamdrop-raw"), "beamdrop-raw must trigger inline popup");
        AssertTrue(NetworkDiscoveryEngine.IsPlainTextPayload("TEXT", "any.txt", ""), "TEXT header must trigger inline popup");

        // 2. Safe unique file naming & relative folder sanitization (no traversal, no silent overwrite)
        string tmpDir = Path.Combine(Path.GetTempPath(), "BeamDropVerify_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tmpDir);
        try
        {
            string p1 = NetworkDiscoveryEngine.GetSafeUniqueFilePath(tmpDir, "config.txt");
            File.WriteAllText(p1, "0123456789");
            string p2 = NetworkDiscoveryEngine.GetSafeUniqueFilePath(tmpDir, "config.txt");
            AssertTrue(p1 != p2 && p2.EndsWith("config (1).txt"), "Duplicate filename must increment to config (1).txt instead of overwriting");

            string safeNested = NetworkDiscoveryEngine.GetSafeUniqueFilePathForRelative(tmpDir, "../../ProjectA\\Assets/logo.png");
            string fullRoot = Path.GetFullPath(tmpDir);
            AssertTrue(
                Path.GetFullPath(safeNested).StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase) &&
                safeNested.Contains(Path.Combine("ProjectA", "Assets")),
                "Relative path failed traversal guard or lost subfolder tree: " + safeNested);
        }
        finally
        {
            try { Directory.Delete(tmpDir, true); } catch { }
        }

        // 3. Telemetry JSON serialization & parsing parity
        var commit = new PortalTelemetryPacket
        {
            Type = "TRANSFER_COMMIT",
            SessionId = "s_parity_1",
            TimestampMs = 1796000000123L,
            EdgeSide = "PHONE_LEFT_PC_RIGHT",
            TransferId = "tx_1",
            TriggerAtMs = 1796000000148L,
            YNorm = 0.42,
            VelocityXNorm = 1.85,
            VelocityYNorm = -0.12
        };
        string json = CompactPortalJson.Serialize(commit);
        var parsed = CompactPortalJson.TryDeserialize(json, "192.168.1.50");
        AssertTrue(parsed != null && parsed.Type == "TRANSFER_COMMIT" && Math.Abs(parsed.YNorm - 0.42) < 0.005, "TRANSFER_COMMIT JSON round-trip mismatch");

        // 4. Euler Spring trajectory peel & landing progression
        var spring = new SpringTrajectoryState();
        spring.LaunchFromBezel(true, 1920, 1080, 0.5, 280, 200, 1.5, 0.0, DesktopLandingAnchor.TopRightIcons, 960, 540);
        for (int f = 0; f < 60; f++) spring.Step(0.016, 260.0, 22.0, false);
        AssertTrue(spring.HasReachedAnchor && Math.Abs(spring.RotateYDeg) < 0.01, "Spring trajectory failed to settle to 0deg anchor");

        // 5. Physical NIC IP resolution does not return link-local
        string ip = NetworkDiscoveryEngine.ResolveBestPhysicalLocalIp();
        AssertTrue(!string.IsNullOrEmpty(ip) && !ip.StartsWith("169.254."), "Resolved invalid link-local IP: " + ip);

        // 6. Real Liquid Glass token sync verification
        AssertTrue(CrossPlatformContract.DarkBackdrop.R == 10 && CrossPlatformContract.LightBackdrop.R == 242, "Palette tokens out of sync with Android Color.kt");

        // 7. Live Loopback TransferEngine TCP 18998 Integration Test:
        //    - BEAMDROP_V2 PIN challenge (wrong PIN -> decline -> correct PIN)
        //    - Nested folder tree preservation
        //    - beamdrop-raw multi-byte UTF-8 inline snippet
        //    - BEAMDROP_CTRL TCP fallback telemetry delivery
        RunLiveLoopbackIntegrationSuite();

        Console.WriteLine("PASS: All {0} Windows Cross-Platform Parity & Live Loopback Tests succeeded.", _passed);
        return 0;
    }

    private static void RunLiveLoopbackIntegrationSuite()
    {
        string txRoot = Path.Combine(Path.GetTempPath(), "BeamDropLoopTx_" + Guid.NewGuid().ToString("N"));
        string rxRoot = Path.Combine(Path.GetTempPath(), "BeamDropLoopRx_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(txRoot);
        Directory.CreateDirectory(rxRoot);

        int testPort = 18998;
        bool autoAccept = true;
        string pinToSend = "2026";
        string capturedPlainText = null;
        PortalTelemetryPacket capturedCtrl = null;
        var completedDone = new ManualResetEventSlim(false);
        var ctrlDone = new ManualResetEventSlim(false);

        string srcNestedFile = Path.Combine(txRoot, "hello.txt");
        File.WriteAllText(srcNestedFile, "Nested folder payload OK!", new UTF8Encoding(false));
        string srcSnippetFile = Path.Combine(txRoot, "__BEAMDROP_PLAIN_TEXT__snippet.txt");
        string expectedUtf8Text = "BeamDrop Cross-Platform Check \u2713";
        File.WriteAllText(srcSnippetFile, expectedUtf8Text, new UTF8Encoding(false));

        var serverEngine = new TransferEngine(testPort)
        {
            DeviceIdProvider = () => "win_loop_srv",
            DeviceNameProvider = () => "LoopbackServer",
            DownloadDirProvider = () => rxRoot,
            AutoAcceptProvider = () => autoAccept,
            RequirePinProvider = () => true,
            SecurityPinProvider = () => "2026",
            TurboModeProvider = () => false,
            FlowDirectionProvider = () => "RIGHT",
            OnConfirmIncomingTransferAsync = (sender, sIp, cnt, bytes) => System.Threading.Tasks.Task.FromResult(autoAccept),
            OnPlainTextReceived = (sender, sIp, txt) => { capturedPlainText = txt; },
            OnIncomingCompleted = summary => { completedDone.Set(); },
            OnTcpControlPacket = pkt => { capturedCtrl = pkt; ctrlDone.Set(); }
        };

        var clientEngine = new TransferEngine(0)
        {
            DeviceNameProvider = () => "LoopbackClient",
            FlowDirectionProvider = () => "RIGHT",
            OnPromptOutgoingPinAsync = peerName => System.Threading.Tasks.Task.FromResult(pinToSend)
        };

        try
        {
            serverEngine.Start();
            Thread.Sleep(180);

            var testItems = new List<OutgoingSendItem>
            {
                new OutgoingSendItem
                {
                    LocalFilePath = srcNestedFile,
                    RelativeWirePath = "NestedDir/Sub/hello.txt",
                    IsPlainTextSnippet = false
                },
                new OutgoingSendItem
                {
                    LocalFilePath = srcSnippetFile,
                    RelativeWirePath = "__BEAMDROP_PLAIN_TEXT__",
                    IsPlainTextSnippet = true
                }
            };

            // 7a. Wrong PIN must fail
            pinToSend = "9999";
            bool wrongPinRejected = false;
            try
            {
                clientEngine.SendBatchAsync("127.0.0.1", testPort, "LoopbackServer", testItems, true, null, CancellationToken.None).GetAwaiter().GetResult();
            }
            catch (InvalidOperationException)
            {
                wrongPinRejected = true;
            }
            AssertTrue(wrongPinRejected, "Wrong PIN must be rejected by BEAMDROP_V2 receiver");

            // 7b. Decline prompt (AutoAccept = false) must fail cleanly after valid PIN
            pinToSend = "2026";
            autoAccept = false;
            bool declinedRejected = false;
            try
            {
                clientEngine.SendBatchAsync("127.0.0.1", testPort, "LoopbackServer", testItems, true, null, CancellationToken.None).GetAwaiter().GetResult();
            }
            catch (OperationCanceledException)
            {
                declinedRejected = true;
            }
            AssertTrue(declinedRejected, "Receiver decline (AutoAccept=false) must abort BEAMDROP_V2 batch");

            // 7c. Accept + valid PIN delivers nested folder file + beamdrop-raw inline snippet
            autoAccept = true;
            bool ok = clientEngine.SendBatchAsync("127.0.0.1", testPort, "LoopbackServer", testItems, true, null, CancellationToken.None).GetAwaiter().GetResult();
            AssertTrue(ok && completedDone.Wait(3000), "BEAMDROP_V2 loopback transfer did not complete in time");

            string expectedNestedOut = Path.Combine(rxRoot, "NestedDir", "Sub", "hello.txt");
            AssertTrue(File.Exists(expectedNestedOut), "Nested folder file missing at " + expectedNestedOut);
            AssertTrue(File.ReadAllText(expectedNestedOut, Encoding.UTF8) == "Nested folder payload OK!", "Nested file content mismatch");
            AssertTrue(capturedPlainText == expectedUtf8Text, "UTF-8 inline plain text snippet mismatch: " + (capturedPlainText ?? "<null>"));

            // 7d. Live BEAMDROP_CTRL TCP fallback telemetry check
            var ctrlOk = TransferEngine.SendTcpControlPacketAsync("127.0.0.1", testPort, new PortalTelemetryPacket
            {
                Type = "TRANSFER_COMMIT",
                SessionId = "loop_ctrl_1",
                EdgeSide = "PHONE_LEFT_PC_RIGHT",
                YNorm = 0.61,
                TriggerAtMs = PortalTelemetrySideChannel.UnixNowMs() + 25L
            }).GetAwaiter().GetResult();
            AssertTrue(ctrlOk && ctrlDone.Wait(2000) && capturedCtrl != null && capturedCtrl.Type == "TRANSFER_COMMIT" && Math.Abs(capturedCtrl.YNorm - 0.61) < 0.01,
                "BEAMDROP_CTRL TCP fallback packet failed to round-trip on live server");
        }
        finally
        {
            serverEngine.Stop();
            clientEngine.Stop();
            try { Directory.Delete(txRoot, true); } catch { }
            try { Directory.Delete(rxRoot, true); } catch { }
        }
    }
}
