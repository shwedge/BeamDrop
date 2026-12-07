using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace BeamDropWindows
{
    /// <summary>
    /// Physical LAN discovery &amp; safe file-naming engine aligned 1:1 with Android's
    /// NetworkDiscoveryManager and RealTransferEngine. Strictly filters virtual/VPN/WSL
    /// adapters and eliminates silent same-size overwrites or real .txt hijacking.
    /// </summary>
    public static class NetworkDiscoveryEngine
    {
        private static readonly string[] VirtualAdapterKeywords = new string[]
        {
            "vethernet", "wsl", "hyper-v", "virtualbox", "vmware",
            "vbox", "tap", "tun", "tailscale", "wireguard", "zerotier",
            "nordlynx", "bluetooth", "npcap", "pseudo", "docker", "loopback"
        };

        public static bool IsVirtualOrTunnelAdapter(NetworkInterface ni)
        {
            if (ni == null) return true;
            if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback ||
                ni.NetworkInterfaceType == NetworkInterfaceType.Tunnel)
            {
                return true;
            }

            string combined = ((ni.Name ?? "") + " " + (ni.Description ?? "")).ToLowerInvariant();
            for (int i = 0; i < VirtualAdapterKeywords.Length; i++)
            {
                if (combined.Contains(VirtualAdapterKeywords[i])) return true;
            }
            return false;
        }

        public static string ResolveBestPhysicalLocalIp()
        {
            string bestGatewayWifiOrEth = null;
            string bestPrivateLan = null;
            string anyUpIpv4 = null;

            try
            {
                NetworkInterface[] all = NetworkInterface.GetAllNetworkInterfaces();
                for (int i = 0; i < all.Length; i++)
                {
                    NetworkInterface ni = all[i];
                    if (ni.OperationalStatus != OperationalStatus.Up) continue;
                    if (IsVirtualOrTunnelAdapter(ni)) continue;

                    IPInterfaceProperties props = ni.GetIPProperties();
                    bool hasGateway = props != null && props.GatewayAddresses != null && props.GatewayAddresses.Count > 0;
                    bool isWifiOrEth = ni.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 ||
                                       ni.NetworkInterfaceType == NetworkInterfaceType.Ethernet ||
                                       ni.NetworkInterfaceType == NetworkInterfaceType.GigabitEthernet;

                    if (props == null) continue;
                    foreach (UnicastIPAddressInformation ua in props.UnicastAddresses)
                    {
                        if (ua.Address.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(ua.Address))
                            continue;
                        string ip = ua.Address.ToString();
                        if (ip.StartsWith("169.254.") || ip.StartsWith("127.")) continue;

                        if (ip.StartsWith("192.168.") || ip.StartsWith("10.") || ip.StartsWith("172."))
                        {
                            if (hasGateway && isWifiOrEth && bestGatewayWifiOrEth == null)
                            {
                                bestGatewayWifiOrEth = ip;
                            }
                            else if (bestPrivateLan == null)
                            {
                                bestPrivateLan = ip;
                            }
                        }
                        else if (anyUpIpv4 == null)
                        {
                            anyUpIpv4 = ip;
                        }
                    }
                }
            }
            catch { }

            return bestGatewayWifiOrEth ?? bestPrivateLan ?? anyUpIpv4 ?? "127.0.0.1";
        }

        public static List<IPAddress> GetAllPhysicalSubnetBroadcasts()
        {
            var list = new List<IPAddress>();
            try
            {
                NetworkInterface[] all = NetworkInterface.GetAllNetworkInterfaces();
                for (int i = 0; i < all.Length; i++)
                {
                    NetworkInterface ni = all[i];
                    if (ni.OperationalStatus != OperationalStatus.Up || IsVirtualOrTunnelAdapter(ni)) continue;
                    foreach (UnicastIPAddressInformation ua in ni.GetIPProperties().UnicastAddresses)
                    {
                        if (ua.Address.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(ua.Address))
                        {
                            string ipStr = ua.Address.ToString();
                            if (ipStr.StartsWith("169.254.") || ipStr.StartsWith("127.")) continue;
                            int dot = ipStr.LastIndexOf('.');
                            if (dot > 0)
                            {
                                string bcast = ipStr.Substring(0, dot + 1) + "255";
                                IPAddress parsed;
                                if (IPAddress.TryParse(bcast, out parsed) && !list.Contains(parsed))
                                {
                                    list.Add(parsed);
                                }
                            }
                        }
                    }
                }
            }
            catch { }
            if (list.Count == 0) list.Add(IPAddress.Broadcast);
            return list;
        }

        public static HashSet<string> GetAllLocalIpv4Set()
        {
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            set.Add("127.0.0.1");
            set.Add("0.0.0.0");
            try
            {
                NetworkInterface[] all = NetworkInterface.GetAllNetworkInterfaces();
                for (int i = 0; i < all.Length; i++)
                {
                    if (all[i].OperationalStatus != OperationalStatus.Up) continue;
                    foreach (UnicastIPAddressInformation ua in all[i].GetIPProperties().UnicastAddresses)
                    {
                        if (ua.Address.AddressFamily == AddressFamily.InterNetwork)
                        {
                            set.Add(ua.Address.ToString());
                        }
                    }
                }
            }
            catch { }
            return set;
        }

        public static string SanitizeFileName(string name)
        {
            if (string.IsNullOrEmpty(name)) return "Received_File.bin";
            char[] invalid = Path.GetInvalidFileNameChars();
            for (int i = 0; i < invalid.Length; i++)
            {
                name = name.Replace(invalid[i], '_');
            }
            name = name.Trim();
            return string.IsNullOrEmpty(name) ? "Received_File.bin" : name;
        }

        /// <summary>
        /// Always preserves existing files by appending " (N)" cleanly rather than guessing equality by file length.
        /// Matches Android RealTransferEngine.getUniqueFile 1:1.
        /// </summary>
        public static string GetSafeUniqueFilePath(string dir, string fileName)
        {
            string safe = SanitizeFileName(fileName);
            string candidate = Path.Combine(dir, safe);
            if (!File.Exists(candidate)) return candidate;

            string stem = Path.GetFileNameWithoutExtension(safe);
            string ext = Path.GetExtension(safe);
            int counter = 1;
            while (File.Exists(candidate))
            {
                candidate = Path.Combine(dir, string.Format("{0} ({1}){2}", stem, counter++, ext));
            }
            return candidate;
        }

        /// <summary>
        /// Sanitizes nested folder relative paths (e.g. "FolderA/Sub/doc.txt") safely against traversal
        /// (".."), creates parent folders, and resolves unique filenames on conflict.
        /// </summary>
        public static string GetSafeUniqueFilePathForRelative(string rootDir, string wireRelativePath)
        {
            if (string.IsNullOrEmpty(wireRelativePath))
            {
                return GetSafeUniqueFilePath(rootDir, "Received_File.bin");
            }

            string normalized = wireRelativePath.Replace('\\', '/');
            string[] rawParts = normalized.Split(new char[] { '/' }, StringSplitOptions.RemoveEmptyEntries);
            var safeSegments = new List<string>();
            for (int i = 0; i < rawParts.Length; i++)
            {
                string seg = rawParts[i].Trim();
                if (seg == "" || seg == "." || seg == "..") continue;
                safeSegments.Add(SanitizeFileName(seg));
            }

            if (safeSegments.Count == 0)
            {
                return GetSafeUniqueFilePath(rootDir, "Received_File.bin");
            }

            string targetDir = rootDir;
            for (int i = 0; i < safeSegments.Count - 1; i++)
            {
                targetDir = Path.Combine(targetDir, safeSegments[i]);
            }

            string fullRoot = Path.GetFullPath(rootDir);
            string fullTargetDir = Path.GetFullPath(targetDir);
            if (!fullTargetDir.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase))
            {
                targetDir = rootDir;
            }
            if (!Directory.Exists(targetDir)) Directory.CreateDirectory(targetDir);

            return GetSafeUniqueFilePath(targetDir, safeSegments[safeSegments.Count - 1]);
        }

        /// <summary>
        /// Strict plain-text pop-up detection matching Android: real .txt files always save to disk.
        /// </summary>
        public static bool IsPlainTextPayload(string headerToken, string fileName, string fileMime)
        {
            if (string.Equals(headerToken, "TEXT", StringComparison.OrdinalIgnoreCase)) return true;
            if (string.Equals(fileName, "__BEAMDROP_PLAIN_TEXT__", StringComparison.OrdinalIgnoreCase)) return true;
            if (!string.IsNullOrEmpty(fileMime) && fileMime.IndexOf("beamdrop-raw", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }
    }
}
