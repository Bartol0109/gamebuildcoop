using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;
using System.Xml.Linq;

/// Asks the router of the host to let friends from the internet through to the game (UPnP), only while the host wants that.
/// Works beside the game; the door is closed again at the end, and by itself after an hour if the game should crash.
public sealed class Router : IWay
{
    public enum Step { Looking, Open, Failed }

    const int Lease = 3600;
    /// Where routers are asked for. Only tests ask somewhere else.
    public static IPEndPoint Everybody = new IPEndPoint(IPAddress.Parse("239.255.255.250"), 1900);

    public Step Now { get; private set; }
    /// For the friends, once it is open.
    public string Code { get; private set; }
    /// Why not, in words for the player.
    public string Problem { get; private set; }

    class Service { public Uri control; public string type; public IPAddress mine; }
    class Refused : Exception { public int code; public Refused(int code) : base("Router says " + code) => this.code = code; }

    static Task last;
    readonly CancellationTokenSource stop = new CancellationTokenSource();
    readonly ushort inside, key;
    readonly HttpClient web;

    public Router(ushort inside, ushort key)
    {
        (this.inside, this.key) = (inside, key);
        web = new HttpClient(new HttpClientHandler { UseProxy = false, AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(5), MaxResponseContentBufferSize = 512 * 1024 };
        last = Task.Run(Work);
    }

    public void Dispose() => stop.Cancel();

    /// On the way out of the game: a moment to close the door.
    public static void Finish() { try { last?.Wait(1500); } catch (Exception) { } }

    void Fail(string why) { Problem = why; Now = Step.Failed; }

    async Task Work()
    {
        Service open = null;
        ushort door = 0;
        try
        {
            var found = await Find();
            if (stop.IsCancellationRequested) return;
            if (found.Count == 0) { Fail("Your router doesn't allow it (no UPnP)"); return; }
            bool shared = false;
            foreach (var s in found)
            {
                IPAddress outside;
                try { outside = await Outside(s); } catch (Exception e) when (!(e is OperationCanceledException) || !stop.IsCancellationRequested) { continue; }
                if (outside == null) continue;
                if (Invite.Private(outside)) { shared = true; continue; }
                for (int i = 0; i < Invite.Doors && open == null; i++)
                {
                    door = (ushort)(inside + i);
                    if (await Map(s, door)) open = s;
                }
                if (open == null) continue;
                Code = Invite.Write(outside, door, key);
                Now = Step.Open;
                break;
            }
            if (open == null) { Fail(shared ? "Your internet provider shares your address with others" : "Your router didn't open the way"); return; }
            while (true)
            {
                await Task.Delay(Lease * 500, stop.Token);
                await Map(open, door);
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception e) { UnityEngine.Debug.LogWarning("Router: " + e.Message); if (Now != Step.Open) Fail("Your router didn't answer properly"); }
        finally
        {
            if (open != null) try { await Call(open, "DeletePortMapping", ("NewRemoteHost", ""), ("NewExternalPort", door.ToString()), ("NewProtocol", "UDP")); } catch (Exception) { }
            web.Dispose();
        }
    }

    // ------------------------------------------------------------------ finding it
    /// Everything in the house that says it leads to the internet.
    async Task<List<Service>> Find()
    {
        var homes = NetworkInterface.GetAllNetworkInterfaces()
            .Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback)
            .Select(n => n.GetIPProperties()).Where(p => p.GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork && !g.Address.Equals(IPAddress.Any)))
            .SelectMany(p => p.UnicastAddresses).Select(a => a.Address).Where(a => a.AddressFamily == AddressFamily.InterNetwork).ToList();
        if (IPAddress.IsLoopback(Everybody.Address)) homes = new List<IPAddress> { IPAddress.Loopback };
        var answers = await Task.WhenAll(homes.Select(Ask));
        var all = new List<Service>();
        foreach (var (mine, place) in answers.SelectMany(a => a).Distinct())
            try { all.AddRange(await Describe(mine, place)); }
            catch (Exception e) when (!(e is OperationCanceledException) || !stop.IsCancellationRequested) { }
        return all;
    }

    async Task<List<(IPAddress, Uri)>> Ask(IPAddress mine)
    {
        var places = new List<(IPAddress, Uri)>();
        try
        {
            using var line = new UdpClient(new IPEndPoint(mine, 0));
            foreach (string what in new[] { "urn:schemas-upnp-org:device:InternetGatewayDevice:1", "urn:schemas-upnp-org:device:InternetGatewayDevice:2", "urn:schemas-upnp-org:service:WANIPConnection:1" })
            {
                var words = Encoding.ASCII.GetBytes($"M-SEARCH * HTTP/1.1\r\nHOST: 239.255.255.250:1900\r\nMAN: \"ssdp:discover\"\r\nMX: 2\r\nST: {what}\r\n\r\n");
                await line.SendAsync(words, words.Length, Everybody);
            }
            var end = DateTime.UtcNow.AddSeconds(3);
            while (!stop.IsCancellationRequested && places.Count < 8)
            {
                var left = end - DateTime.UtcNow;
                if (left <= TimeSpan.Zero) break;
                var got = line.ReceiveAsync();
                if (await Task.WhenAny(got, Task.Delay(left, stop.Token)) != got) { _ = got.ContinueWith(t => t.Exception); break; }
                string text = Encoding.ASCII.GetString(got.Result.Buffer);
                foreach (string row in text.Split('\n'))
                {
                    if (!row.StartsWith("LOCATION:", StringComparison.OrdinalIgnoreCase)) continue;
                    // only the one who answered, and only somebody in the house
                    if (Uri.TryCreate(row.Substring(9).Trim(), UriKind.Absolute, out var place) && place.Scheme == "http" && place.Host == got.Result.RemoteEndPoint.Address.ToString()
                        && Invite.Private(got.Result.RemoteEndPoint.Address) && !places.Contains((mine, place))) { places.Add((mine, place)); end = Earlier(end, DateTime.UtcNow.AddSeconds(.7)); }
                }
            }
        }
        catch (Exception e) when (e is SocketException || e is AggregateException) { }       // nobody there
        return places;
    }

    static DateTime Earlier(DateTime a, DateTime b) => a < b ? a : b;

    static XDocument Parse(string xml)
    {
        using var r = XmlReader.Create(new StringReader(xml), new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
        return XDocument.Load(r);
    }

    static string Value(XContainer of, string name) => of.Descendants().FirstOrDefault(e => e.Name.LocalName == name)?.Value.Trim();

    async Task<List<Service>> Describe(IPAddress mine, Uri place)
    {
        using var answer = await web.GetAsync(place, stop.Token);
        answer.EnsureSuccessStatusCode();
        var d = Parse(await answer.Content.ReadAsStringAsync());
        var all = new List<Service>();
        foreach (var s in d.Descendants().Where(e => e.Name.LocalName == "service"))
        {
            string type = Value(s, "serviceType") ?? "", control = Value(s, "controlURL") ?? "";
            if (!type.Contains(":WANIPConnection:") && !type.Contains(":WANPPPConnection:")) continue;
            if (Uri.TryCreate(place, control, out var to) && to.Scheme == "http" && to.Host == place.Host) all.Add(new Service { control = to, type = type, mine = mine });
        }
        return all;
    }

    // ------------------------------------------------------------------ talking to it
    async Task<XDocument> Call(Service s, string what, params (string name, string value)[] with)
    {
        XNamespace soap = "http://schemas.xmlsoap.org/soap/envelope/", its = s.type;
        var body = new XElement(soap + "Envelope", new XAttribute(XNamespace.Xmlns + "s", soap), new XAttribute(soap + "encodingStyle", "http://schemas.xmlsoap.org/soap/encoding/"),
            new XElement(soap + "Body", new XElement(its + what, new XAttribute(XNamespace.Xmlns + "u", its), with.Select(p => new XElement(p.name, p.value)))));
        using var ask = new HttpRequestMessage(HttpMethod.Post, s.control)
        {
            Content = new StringContent("<?xml version=\"1.0\"?>\r\n" + body.ToString(SaveOptions.DisableFormatting), Encoding.UTF8, "text/xml"),
        };
        ask.Headers.ExpectContinue = false;
        ask.Headers.TryAddWithoutValidation("SOAPAction", $"\"{s.type}#{what}\"");
        using var answer = await web.SendAsync(ask);
        string text = await answer.Content.ReadAsStringAsync();
        if (answer.IsSuccessStatusCode) return Parse(text);
        int code = 0;
        try { int.TryParse(Value(Parse(text), "errorCode"), out code); } catch (XmlException) { }
        throw new Refused(code);
    }

    async Task<IPAddress> Outside(Service s) =>
        IPAddress.TryParse(Value(await Call(s, "GetExternalIPAddress"), "NewExternalIPAddress") ?? "", out var a) && a.AddressFamily == AddressFamily.InterNetwork && !a.Equals(IPAddress.Any) ? a : null;

    async Task<bool> Map(Service s, ushort door)
    {
        Task<XDocument> Add(int seconds) => Call(s, "AddPortMapping", ("NewRemoteHost", ""), ("NewExternalPort", door.ToString()), ("NewProtocol", "UDP"), ("NewInternalPort", inside.ToString()),
            ("NewInternalClient", s.mine.ToString()), ("NewEnabled", "1"), ("NewPortMappingDescription", "We Got an Order"), ("NewLeaseDuration", seconds.ToString()));
        try { await Add(Lease); return true; }
        catch (Refused no) when (no.code == 725) { try { await Add(0); return true; } catch (Refused) { return false; } }       // it only knows "for good"
        catch (Refused) { return false; }
    }
}
