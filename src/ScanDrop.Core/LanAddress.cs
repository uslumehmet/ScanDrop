using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace ScanDrop.Core;

public enum NetworkKind { Wifi, Cable, OwnHotspot, ThisComputer }

/// <summary>Telefonun ulaşabileceği yerel ağ adresi.</summary>
public sealed record LanAddress(IPAddress Address, NetworkKind Kind)
{
    private static readonly string[] VirtualAdapters =
        ["vmware", "virtualbox", "hyper-v", "vethernet", "tailscale", "wsl", "docker", "zerotier", "tap-", "wireguard", "vpn"];

    public override string ToString() => $"{Name} ({Address})";

    private string Name => Kind switch
    {
        NetworkKind.Wifi => "Wi-Fi",
        NetworkKind.Cable => Lang.T("Kablolu ağ", "Wired network"),
        NetworkKind.OwnHotspot => Lang.T("Bu bilgisayarın paylaştığı ağ", "This computer's hotspot"),
        _ => Lang.T("Yalnızca bu bilgisayar", "This computer only"),
    };

    /// <summary>En uygun adres başta olacak biçimde sıralı liste.</summary>
    public static IReadOnlyList<LanAddress> Find()
    {
        var found = new List<(int Rank, LanAddress Item)>();
        foreach (var adapter in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (adapter.OperationalStatus != OperationalStatus.Up) continue;
            if (adapter.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel) continue;

            IPInterfaceProperties properties;
            try { properties = adapter.GetIPProperties(); }
            catch (NetworkInformationException) { continue; }

            var hasGateway = properties.GatewayAddresses.Any(g =>
                g.Address.AddressFamily == AddressFamily.InterNetwork && !g.Address.Equals(IPAddress.Any));
            var wifi = adapter.NetworkInterfaceType == NetworkInterfaceType.Wireless80211;
            var isVirtual = IsVirtual(adapter.Name) || IsVirtual(adapter.Description);

            foreach (var unicast in properties.UnicastAddresses)
            {
                if (!IsUsable(unicast.Address)) continue;
                // Bilgisayar kendi internetini paylaştırıyorsa o bağdaştırıcının ağ geçidi olmaz, adresi hep budur.
                var ownHotspot = unicast.Address.ToString() == "192.168.137.1";
                if (!hasGateway && !ownHotspot) continue;
                if (isVirtual && !ownHotspot) continue;
                found.Add((ownHotspot ? 2 : wifi ? 0 : 1,
                    new LanAddress(unicast.Address, ownHotspot ? NetworkKind.OwnHotspot : wifi ? NetworkKind.Wifi : NetworkKind.Cable)));
            }
        }
        return found.OrderBy(f => f.Rank).Select(f => f.Item).ToList();
    }

    internal static bool IsUsable(IPAddress address)
    {
        if (address.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(address)) return false;
        var b = address.GetAddressBytes();
        return !(b[0] == 169 && b[1] == 254) && b[0] != 0;
    }

    private static bool IsVirtual(string text) =>
        VirtualAdapters.Any(v => text.Contains(v, StringComparison.OrdinalIgnoreCase));
}
