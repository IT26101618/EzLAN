using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;

namespace EzLAN;

public class PeerInfo
{
    public string Host { get; set; }
    public string Ip { get; set; }
    public List<string> Shares { get; set; } = new List<string>();
    public DateTime LastSeen { get; set; }
}

class DiscoveryMessage
{
    public string Magic { get; set; }
    public string Host { get; set; }
    public List<string> Shares { get; set; } = new List<string>();
    public bool Query { get; set; }
}

public class DiscoveryService : IDisposable
{
    const string MagicValue = "EZLAN1";

    readonly object _lock = new object();
    readonly Dictionary<string, PeerInfo> _peers = new Dictionary<string, PeerInfo>();
    List<string> _localShares = new List<string>();
    UdpClient _listener;
    CancellationTokenSource _cts;

    // Raised (on a background thread) when the list of remote shares changes.
    public event Action PeersChanged;

    public void SetLocalShares(IEnumerable<string> names)
    {
        lock (_lock) { _localShares = names.ToList(); }
    }

    public void Start()
    {
        _cts = new CancellationTokenSource();
        _listener = new UdpClient(AddressFamily.InterNetwork);
        _listener.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
        _listener.Client.Bind(new IPEndPoint(IPAddress.Any, Config.DiscoveryPort));

        var token = _cts.Token;
        _ = Task.Run(() => ListenLoopAsync(token));
        _ = Task.Run(() => AnnounceLoopAsync(token));
    }

    public List<PeerInfo> GetPeers()
    {
        lock (_lock)
        {
            return _peers.Values
                .Select(p => new PeerInfo
                {
                    Host = p.Host,
                    Ip = p.Ip,
                    Shares = new List<string>(p.Shares),
                    LastSeen = p.LastSeen
                })
                .ToList();
        }
    }

    // Broadcasts our shared folders. query=true also asks everyone else to answer right away.
    public void SendAnnounce(bool query = false)
    {
        DiscoveryMessage msg;
        lock (_lock)
        {
            msg = new DiscoveryMessage
            {
                Magic = MagicValue,
                Host = Environment.MachineName,
                Shares = new List<string>(_localShares),
                Query = query
            };
        }

        byte[] data = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(msg));

        foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (nic.OperationalStatus != OperationalStatus.Up) continue;
            if (nic.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;

            foreach (var ua in nic.GetIPProperties().UnicastAddresses)
            {
                if (ua.Address.AddressFamily != AddressFamily.InterNetwork || ua.IPv4Mask == null) continue;

                try
                {
                    byte[] ip = ua.Address.GetAddressBytes();
                    byte[] mask = ua.IPv4Mask.GetAddressBytes();
                    byte[] bc = new byte[4];
                    for (int i = 0; i < 4; i++)
                        bc[i] = (byte)(ip[i] | (byte)~mask[i]);

                    using var client = new UdpClient(new IPEndPoint(ua.Address, 0));
                    client.EnableBroadcast = true;
                    client.Send(data, data.Length, new IPEndPoint(new IPAddress(bc), Config.DiscoveryPort));
                    client.Send(data, data.Length, new IPEndPoint(IPAddress.Broadcast, Config.DiscoveryPort));
                }
                catch
                {
                    // ignore this adapter and try the next one
                }
            }
        }
    }

    async Task ListenLoopAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            try
            {
                var result = await _listener.ReceiveAsync(token);
                HandlePacket(result.Buffer, result.RemoteEndPoint.Address);
            }
            catch (OperationCanceledException) { break; }
            catch (ObjectDisposedException) { break; }
            catch { await Task.Delay(250); }
        }
    }

    async Task AnnounceLoopAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            try
            {
                SendAnnounce(false);
                RemoveStalePeers();
            }
            catch { }

            try { await Task.Delay(4000, token); }
            catch (OperationCanceledException) { break; }
        }
    }

    void HandlePacket(byte[] data, IPAddress from)
    {
        DiscoveryMessage msg;
        try { msg = JsonSerializer.Deserialize<DiscoveryMessage>(Encoding.UTF8.GetString(data)); }
        catch { return; }

        if (msg == null || msg.Magic != MagicValue) return;
        if (IsLocalAddress(from)) return;

        if (msg.Query) _ = Task.Run(() => SendAnnounce(false));

        bool changed = false;
        string ip = from.ToString();

        lock (_lock)
        {
            if (msg.Shares == null || msg.Shares.Count == 0)
            {
                changed = _peers.Remove(ip);
            }
            else if (_peers.TryGetValue(ip, out var existing))
            {
                changed = existing.Host != msg.Host || !existing.Shares.SequenceEqual(msg.Shares);
                existing.Host = msg.Host;
                existing.Shares = msg.Shares;
                existing.LastSeen = DateTime.UtcNow;
            }
            else
            {
                _peers[ip] = new PeerInfo
                {
                    Host = msg.Host,
                    Ip = ip,
                    Shares = msg.Shares,
                    LastSeen = DateTime.UtcNow
                };
                changed = true;
            }
        }

        if (changed) PeersChanged?.Invoke();
    }

    void RemoveStalePeers()
    {
        bool changed;
        lock (_lock)
        {
            var stale = _peers
                .Where(p => (DateTime.UtcNow - p.Value.LastSeen).TotalSeconds > 15)
                .Select(p => p.Key)
                .ToList();
            foreach (var key in stale) _peers.Remove(key);
            changed = stale.Count > 0;
        }
        if (changed) PeersChanged?.Invoke();
    }

    static bool IsLocalAddress(IPAddress address)
    {
        if (IPAddress.IsLoopback(address)) return true;
        foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
            foreach (var ua in nic.GetIPProperties().UnicastAddresses)
                if (ua.Address.Equals(address)) return true;
        return false;
    }

    public void Dispose()
    {
        try { _cts?.Cancel(); } catch { }
        try { _listener?.Close(); } catch { }
    }
}
