using System;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;

/// The short code that a host gives to his friends: where his router is, which door is open there, and a secret of this evening.
/// Whoever has it finds the host, so it is only for friends.
public static class Invite
{
    /// Without letters that look like a number.
    const string Letters = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";
    const int Long = 12, KeyBits = 14, DoorBits = 4, SumBits = 10;
    /// How many doors in a row may be tried at the router, beginning with Coop.Port.
    public const int Doors = 1 << DoorBits;

    public static ushort NewKey()
    {
        var b = new byte[2];
        using (var dice = RandomNumberGenerator.Create()) dice.GetBytes(b);
        return (ushort)((b[0] << 8 | b[1]) & (1 << KeyBits) - 1);
    }

    static ulong Sum(ulong bits)
    {
        ulong h = 14695981039346656037;
        for (int i = 0; i < 8; i++) h = (h ^ (bits >> i * 8 & 255)) * 1099511628211;
        return (h ^ h >> 23 ^ h >> 41) & (1 << SumBits) - 1;
    }

    public static string Write(IPAddress address, ushort port, ushort key)
    {
        var a = address.GetAddressBytes();
        ulong bits = (ulong)a[0] << 24 | (ulong)a[1] << 16 | (ulong)a[2] << 8 | a[3];
        bits = (bits << DoorBits | (uint)(port - Coop.Port)) << KeyBits | key;
        bits = bits << SumBits | Sum(bits);
        var c = new char[Long];
        for (int i = Long - 1; i >= 0; i--, bits >>= 5) c[i] = Letters[(int)(bits & 31)];
        string s = new string(c);
        return $"{s.Substring(0, 4)}-{s.Substring(4, 4)}-{s.Substring(8, 4)}";
    }

    static string Plain(string text) => text.Replace("-", "").Replace(" ", "").ToUpperInvariant().Replace('O', '0').Replace('I', '1').Replace('L', '1');

    /// Written like a code, right or wrong, and not like an address.
    public static bool Looks(string text) => text.IndexOf('.') < 0 && text.IndexOf(':') < 0 && Plain(text).Length == Long;

    public static bool Read(string text, out string address, out ushort port, out ushort key)
    {
        (address, port, key) = (null, 0, 0);
        if (!Looks(text)) return false;
        ulong bits = 0;
        foreach (char c in Plain(text))
        {
            int n = Letters.IndexOf(c);
            if (n < 0) return false;
            bits = bits << 5 | (uint)n;
        }
        ulong sum = bits & (1 << SumBits) - 1;
        bits >>= SumBits;
        if (Sum(bits) != sum) return false;
        key = (ushort)(bits & (1 << KeyBits) - 1);
        bits >>= KeyBits;
        port = (ushort)(Coop.Port + (int)(bits & Doors - 1));
        bits >>= DoorBits;
        address = $"{bits >> 24 & 255}.{bits >> 16 & 255}.{bits >> 8 & 255}.{bits & 255}";
        return true;
    }

    /// Only means something inside a house, or inside the network of the internet provider.
    public static bool Private(IPAddress address)
    {
        if (address.AddressFamily != AddressFamily.InterNetwork) return false;
        var a = address.GetAddressBytes();
        return a[0] == 10 || a[0] == 127 || a[0] == 0 || a[0] == 172 && a[1] >= 16 && a[1] < 32 || a[0] == 192 && a[1] == 168 || a[0] == 169 && a[1] == 254 || a[0] == 100 && a[1] >= 64 && a[1] < 128;
    }
}
