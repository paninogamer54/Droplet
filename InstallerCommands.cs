// Gli ordini dell'installer: --chiudi ferma Droplet prima di un aggiornamento, --disinstalla toglie anche cio' che ha creato.
// Riguardano solo la copia da cui partono: un Droplet in un'altra cartella non viene toccato.
using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

static class Installata
{
    delegate bool Each(IntPtr h, IntPtr p);
    [DllImport("user32.dll")] static extern bool EnumWindows(Each f, IntPtr p);
    [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr h, out int pid);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, System.Text.StringBuilder t, int n);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, int m, IntPtr w, IntPtr l);

    public static bool Order(string what)
    {
        if (what != "--chiudi" && what != "--disinstalla") return false;
        try { Stop(); } catch { }
        if (what == "--disinstalla") try { Forget(); } catch { }
        return true;
    }
    static void Stop()
    {
        var mine = typeof(Installata).Assembly.Location; int me = Process.GetCurrentProcess().Id;
        foreach (var p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(mine)))
        {
            try { if (p.Id == me || !string.Equals(p.MainModule.FileName, mine, StringComparison.OrdinalIgnoreCase)) continue; } catch { continue; }
            // Si chiude come da "Esci": un video in corso viene finito e il microfono torna attivo
            EnumWindows(delegate(IntPtr h, IntPtr x) { int id; GetWindowThreadProcessId(h, out id); var t = new System.Text.StringBuilder(16); if (id == p.Id) { GetWindowText(h, t, 16); if (t.ToString() == "Droplet") PostMessage(h, 0x10, IntPtr.Zero, IntPtr.Zero); } return true; }, IntPtr.Zero);
            if (!p.WaitForExit(9000)) { p.Kill(); p.WaitForExit(3000); }
        }
    }
    static void Forget()
    {
        var mine = typeof(Installata).Assembly.Location; var dir = Path.GetDirectoryName(mine);
        using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true))
            if (k != null && ((k.GetValue("Droplet") as string) ?? "").Trim('"').Equals(mine, StringComparison.OrdinalIgnoreCase)) k.DeleteValue("Droplet", false);
        // Solo i suoi file, chiavi dell'AI comprese. Foto e video restano in Immagini e Video
        foreach (var n in new[] { "impostazioni.txt", "ripiano.txt", "ai.dat", "fissati.dat" }) File.Delete(Path.Combine(dir, n));
    }
}
