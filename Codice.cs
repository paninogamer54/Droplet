// Un codice QR (versioni 1-5, correzione L: fino a 106 byte). Fatto in casa: niente servizi, il link resta sul PC.
using System;
using System.Collections.Generic;
using System.Text;

static class Qr
{
    static readonly int[] Data = { 19, 34, 55, 80, 108 }, Fix = { 7, 10, 15, 20, 26 };
    public static bool[,] Of(string text)
    {
        var raw = Encoding.UTF8.GetBytes(text); int v = 0; while (v < 5 && raw.Length > Data[v] - 2) v++; if (v == 5) return null;
        int n = 21 + 4 * v; var bits = new List<bool>(); Action<int, int> put = delegate(int x, int len) { for (int i = len - 1; i >= 0; i--) bits.Add((x >> i & 1) == 1); };
        put(4, 4); put(raw.Length, 8); foreach (var b in raw) put(b, 8); for (int i = 0; i < 4 && bits.Count < Data[v] * 8; i++) bits.Add(false); while (bits.Count % 8 != 0) bits.Add(false); for (int i = 0; bits.Count < Data[v] * 8; i++) put(i % 2 == 0 ? 0xEC : 0x11, 8);
        var d = new byte[Data[v]]; for (int i = 0; i < bits.Count; i++) if (bits[i]) d[i / 8] |= (byte)(128 >> i % 8); foreach (var b in Rest(d, Fix[v])) put(b, 8);
        var m = new bool[n, n]; var used = new bool[n, n]; Action<int, int, bool> set = delegate(int y, int x, bool on) { if (y < 0 || x < 0 || y >= n || x >= n) return; m[y, x] = on; used[y, x] = true; };
        foreach (var c in new[] { new[] { 3, 3 }, new[] { 3, n - 4 }, new[] { n - 4, 3 } }) for (int y = -4; y <= 4; y++) for (int x = -4; x <= 4; x++) { int k = Math.Max(Math.Abs(x), Math.Abs(y)); set(c[0] + y, c[1] + x, k != 2 && k != 4); }
        if (v > 0) for (int y = -2; y <= 2; y++) for (int x = -2; x <= 2; x++) set(n - 7 + y, n - 7 + x, Math.Max(Math.Abs(x), Math.Abs(y)) != 1);
        for (int i = 8; i < n - 8; i++) { set(6, i, i % 2 == 0); set(i, 6, i % 2 == 0); } Format(set, n, 0); int at = 0;
        for (int right = n - 1; right > 0; right -= 2) { if (right == 6) right = 5; for (int s = 0; s < n; s++) for (int j = 0; j < 2; j++) { int x = right - j, y = ((right + 1) & 2) == 0 ? n - 1 - s : s; if (!used[y, x]) m[y, x] = at < bits.Count && bits[at++]; } }
        bool[,] best = null; int low = int.MaxValue;
        for (int k = 0; k < 8; k++)
        {
            var t = (bool[,])m.Clone(); for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) if (!used[y, x] && Mask(k, y, x)) t[y, x] = !t[y, x];
            Format(delegate(int y, int x, bool on) { t[y, x] = on; }, n, k); int p = Ugly(t, n); if (p < low) { low = p; best = t; }
        }
        return best;
    }
    static bool Mask(int k, int y, int x) { switch (k) { case 0: return (x + y) % 2 == 0; case 1: return y % 2 == 0; case 2: return x % 3 == 0; case 3: return (x + y) % 3 == 0; case 4: return (x / 3 + y / 2) % 2 == 0; case 5: return x * y % 2 + x * y % 3 == 0; case 6: return (x * y % 2 + x * y % 3) % 2 == 0; } return ((x + y) % 2 + x * y % 3) % 2 == 0; }
    static void Format(Action<int, int, bool> set, int n, int mask)
    {
        int d = 1 << 3 | mask, r = d; for (int i = 0; i < 10; i++) r = r << 1 ^ (r >> 9) * 0x537; int f = (d << 10 | r) ^ 0x5412; Func<int, bool> b = delegate(int i) { return (f >> i & 1) == 1; };
        for (int i = 0; i <= 5; i++) set(i, 8, b(i)); set(7, 8, b(6)); set(8, 8, b(7)); set(8, 7, b(8)); for (int i = 9; i < 15; i++) set(8, 14 - i, b(i));
        for (int i = 0; i < 8; i++) set(8, n - 1 - i, b(i)); for (int i = 8; i < 15; i++) set(n - 15 + i, 8, b(i)); set(n - 8, 8, true);
    }
    static int Ugly(bool[,] t, int n)
    {
        int p = 0, dark = 0; for (int a = 0; a < n; a++) for (int way = 0; way < 2; way++) { int run = 0; bool last = false; for (int i = 0; i < n; i++) { bool c = way == 0 ? t[a, i] : t[i, a]; if (way == 0 && c) dark++; if (i > 0 && c == last) { run++; if (run == 5) p += 3; else if (run > 5) p++; } else run = 1; last = c; } }
        for (int y = 1; y < n; y++) for (int x = 1; x < n; x++) if (t[y, x] == t[y - 1, x] && t[y, x] == t[y, x - 1] && t[y, x] == t[y - 1, x - 1]) p += 3; return p + Math.Abs(dark * 20 - n * n * 10) / (n * n) * 10;
    }
    static int Times(int x, int y) { int z = 0; for (int i = 7; i >= 0; i--) { z = z << 1 ^ (z >> 7) * 0x11D; z ^= (y >> i & 1) * x; } return z; }
    static byte[] Rest(byte[] d, int deg)
    {
        var g = new byte[deg]; g[deg - 1] = 1; int root = 1; for (int i = 0; i < deg; i++) { for (int j = 0; j < deg; j++) { g[j] = (byte)Times(g[j], root); if (j + 1 < deg) g[j] ^= g[j + 1]; } root = Times(root, 2); }
        var r = new byte[deg]; foreach (var b in d) { int f = b ^ r[0]; Array.Copy(r, 1, r, 0, deg - 1); r[deg - 1] = 0; for (int i = 0; i < deg; i++) r[i] ^= (byte)Times(g[i], f); } return r;
    }
}
