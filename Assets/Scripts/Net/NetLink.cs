using System;
using System.Collections.Generic;
using System.IO;
using Unity.Collections;
using Unity.Networking.Transport;
using Unity.Networking.Transport.Relay;
using Unity.Networking.Transport.Utilities;
using UnityEngine;

/// The wire between the computers: packets of bytes, either surely and in order or as fast as possible.
/// Knows nothing about the game; the host is one end for everybody, a guest has only the host.
public sealed class NetLink : IDisposable
{
    /// One way for the packets: straight from computer to computer, or through the relay.
    class Road
    {
        public NetworkDriver driver;
        public NetworkPipeline sure, quick;
        public bool relayed;
        public bool Lost => relayed && driver.GetRelayConnectionStatus() == RelayConnectionStatus.AllocationInvalid;
    }

    class Peer { public int id; public Road road; public NetworkConnection line; public bool open; public readonly Queue<byte[]> waiting = new Queue<byte[]>(); }

    public event Action<int> Connected, Lost;
    public event Action<int, BinaryReader> Got;

#if DEVELOPMENT_BUILD || UNITY_EDITOR
    /// For tests: as if the others were on the other side of the country.
    public static bool Far;
#endif

    /// The other end of a guest.
    public const int HostEnd = 0;
    /// Too much waiting for somebody who no longer takes it in.
    const int Most = 4000;

    readonly List<Road> roads = new List<Road>();
    bool disposed;
    /// The relay doesn't let anybody through any more.
    public event Action RelayLost;
    readonly List<Peer> peers = new List<Peer>();
    bool listens;
    /// Bytes, for tests.
    public long Sent { get; private set; }

    Road Create(RelayServerData? relay = null)
    {
        var settings = new NetworkSettings();
        if (relay is { } place) settings.WithRelayParameters(ref place);
        var road = new Road { relayed = relay != null };
        roads.Add(road);
        settings.WithNetworkConfigParameters(connectTimeoutMS: 1000, maxConnectAttempts: 8, disconnectTimeoutMS: 20000, heartbeatTimeoutMS: 500);
        settings.WithFragmentationStageParameters(payloadCapacity: 256 * 1024);
        settings.WithReliableStageParameters(windowSize: 64);
#if DEVELOPMENT_BUILD || UNITY_EDITOR
        if (Far)
        {
            settings.WithSimulatorStageParameters(3000, mode: ApplyMode.SentPacketsOnly, packetDelayMs: 45, packetJitterMs: 15, packetDropPercentage: 2);
            road.driver = NetworkDriver.Create(settings);
            road.sure = road.driver.CreatePipeline(typeof(FragmentationPipelineStage), typeof(ReliableSequencedPipelineStage), typeof(SimulatorPipelineStage));
            road.quick = road.driver.CreatePipeline(typeof(FragmentationPipelineStage), typeof(UnreliableSequencedPipelineStage), typeof(SimulatorPipelineStage));
            return road;
        }
#endif
        road.driver = NetworkDriver.Create(settings);
        road.sure = road.driver.CreatePipeline(typeof(FragmentationPipelineStage), typeof(ReliableSequencedPipelineStage));
        road.quick = road.driver.CreatePipeline(typeof(FragmentationPipelineStage), typeof(UnreliableSequencedPipelineStage));
        return road;
    }

    public bool Listen(ushort port)
    {
        var road = Create();
        listens = true;
        return road.driver.Bind(NetworkEndpoint.AnyIpv4.WithPort(port)) == 0 && road.driver.Listen() == 0;
    }

    /// The host can be reached through the relay as well.
    public bool Listen(RelayServerData relay)
    {
        if (disposed) return false;
        foreach (var old in roads.FindAll(r => r.relayed)) if (!peers.Exists(p => p.road == old)) { old.driver.Dispose(); roads.Remove(old); }
        var road = Create(relay);
        return road.driver.Bind(NetworkEndpoint.AnyIpv4) == 0 && road.driver.Listen() == 0;
    }

    /// A guest goes through the relay.
    public bool Connect(RelayServerData relay)
    {
        if (disposed) return false;
        var road = Create(relay);
        if (road.driver.Bind(NetworkEndpoint.AnyIpv4) != 0) return false;
        var line = road.driver.Connect(relay.Endpoint);
        if (line == default) return false;
        peers.Add(new Peer { id = HostEnd, line = line, road = road });
        return true;
    }

    /// A number like 192.168.1.20, or a name.
    public bool Connect(string address, ushort port)
    {
        var road = Create();
        var driver = road.driver;
        var line = NetworkEndpoint.TryParse(address, port, out var end) ? driver.Connect(end) : driver.Connect(new FixedString512Bytes(address), port);
        if (line == default) return false;
        peers.Add(new Peer { id = HostEnd, line = line, road = road });
        return true;
    }

    public void Poll()
    {
        foreach (var road in roads.ToArray())
        {
            if (disposed) return;
            road.driver.ScheduleUpdate().Complete();
            Poll(road);
        }
    }

    void Poll(Road road)
    {
        var driver = road.driver;
        if (road.Lost)
        {
            driver.Dispose();
            roads.Remove(road);
            foreach (var p in peers.FindAll(x => x.road == road)) { peers.Remove(p); Lost?.Invoke(p.id); if (disposed) return; }
            RelayLost?.Invoke();
            return;
        }
        if (listens)
            for (var line = driver.Accept(); line != default; line = driver.Accept())
            {
                int free = 1;
                while (peers.Exists(x => x.id == free)) free++;
                var p = new Peer { id = free, line = line, open = true, road = road };
                peers.Add(p);
                Connected?.Invoke(p.id);
                if (disposed) return;
            }
        for (int i = peers.Count - 1; i >= 0; i--)
        {
            if (i >= peers.Count) continue;
            var p = peers[i];
            if (p.road != road) continue;
            NetworkEvent.Type what;
            while ((what = driver.PopEventForConnection(p.line, out var data)) != NetworkEvent.Type.Empty)
            {
                if (what == NetworkEvent.Type.Connect) { p.open = true; Connected?.Invoke(p.id); }
                else if (what == NetworkEvent.Type.Disconnect) { peers.Remove(p); Lost?.Invoke(p.id); }
                else if (what == NetworkEvent.Type.Data)
                {
                    var bytes = new byte[data.Length];
                    data.ReadBytes(bytes);
                    try { using var r = new BinaryReader(new MemoryStream(bytes)); Got?.Invoke(p.id, r); }
                    catch (EndOfStreamException) { Debug.LogWarning("Coop: a broken message was left out"); }
                    catch (Exception e) { Debug.LogException(e); }      // one bad message doesn't stop the others
                }
                if (disposed) return;       // the answer was to hang up
                if (what == NetworkEvent.Type.Disconnect) break;
            }
            Flush(p);
        }
    }

    void Flush(Peer p)
    {
        if (!p.open) return;
        while (p.waiting.Count > 0 && Push(p, p.waiting.Peek(), true)) p.waiting.Dequeue();
    }

    bool Push(Peer p, byte[] bytes, bool surely)
    {
        var driver = p.road.driver;
        if (driver.BeginSend(surely ? p.road.sure : p.road.quick, p.line, out var w, bytes.Length) != 0) return false;
        w.WriteBytes(bytes);
        Sent += bytes.Length;
        return driver.EndSend(w) >= 0;
    }

    /// 'surely': it arrives, and in order. Otherwise a late or lost one is simply left out.
    public void Send(int to, byte[] bytes, bool surely)
    {
        var p = peers.Find(x => x.id == to);
        if (p == null || !p.open) return;
        if (!surely) { Push(p, bytes, false); return; }
        p.waiting.Enqueue(bytes);
        if (p.waiting.Count > Most) { Drop(to); return; }
        Flush(p);
    }

    /// Comes from somewhere in the internet and not from the same house.
    public bool FromOutside(int id)
    {
        var p = peers.Find(x => x.id == id);
        if (p == null || p.road.relayed) return false;       // the relay asks for the code itself
        string at = p.road.driver.GetRemoteEndpoint(p.line).ToString();       // 203.0.113.5:7777
        int end = at.LastIndexOf(':');
        return System.Net.IPAddress.TryParse(end > 0 ? at.Substring(0, end) : at, out var address) && !Invite.Private(address);
    }

    /// Hangs up. What was sent just before still gets out.
    public void Drop(int id)
    {
        var p = peers.Find(x => x.id == id);
        if (p == null) return;
        var driver = p.road.driver;
        driver.ScheduleFlushSend(default).Complete();
        driver.Disconnect(p.line);
        driver.ScheduleFlushSend(default).Complete();
        peers.Remove(p);
        Lost?.Invoke(id);
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        foreach (var p in peers) p.road.driver.Disconnect(p.line);
        foreach (var road in roads) { road.driver.ScheduleUpdate().Complete(); road.driver.Dispose(); }
        roads.Clear();
        peers.Clear();
    }
}
