using System;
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

        // 2. Safe unique file naming must NEVER silently overwrite existing files of same byte size
        string tmpDir = Path.Combine(Path.GetTempPath(), "BeamDropVerify_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tmpDir);
        try
        {
            string p1 = NetworkDiscoveryEngine.GetSafeUniqueFilePath(tmpDir, "config.txt");
            File.WriteAllText(p1, "0123456789");
            string p2 = NetworkDiscoveryEngine.GetSafeUniqueFilePath(tmpDir, "config.txt");
            AssertTrue(p1 != p2 && p2.EndsWith("config (1).txt"), "Duplicate filename must increment to config (1).txt instead of overwriting");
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

        Console.WriteLine("PASS: All {0} Windows Cross-Platform Parity Tests succeeded.", _passed);
        return 0;
    }
}
