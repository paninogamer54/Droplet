// Il volume della sola app che sta suonando: la musica scende, la chiamata o il gioco restano com'erano. Ctrl+rotellina sulla notch.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;

static class AppVolume
{
    [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IManager { void GetControl(); void GetSimple(); void GetSessionEnumerator(out ISessions list); }
    [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ISessions { void GetCount(out int n); void GetSession(int i, [MarshalAs(UnmanagedType.IUnknown)] out object s); }
    [ComImport, Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ISession
    {
        void GetState(out int state); void GetName(); void SetName(); void GetIcon(); void SetIcon(); void GetGroup(); void SetGroup(); void Register(); void Unregister();
        void GetId(); void GetInstance(); void GetProcessId(out int pid); [PreserveSig] int IsSystem();
    }
    [ComImport, Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ISimple { void Set(float v, [MarshalAs(UnmanagedType.LPStruct)] Guid ctx); void Get(out float v); void SetMute([MarshalAs(UnmanagedType.Bool)] bool m, [MarshalAs(UnmanagedType.LPStruct)] Guid ctx); void GetMute([MarshalAs(UnmanagedType.Bool)] out bool m); }

    // Cambia il volume di chi suona e dice a quanto e' arrivato. -1 = non si sa chi sia: non si tocca nulla
    public static float Nudge(Predicate<string> mine, double step)
    {
        try
        {
            var m = Audio.Open(Audio.Output, typeof(IManager).GUID) as IManager; if (m == null) return -1; ISessions list; m.GetSessionEnumerator(out list); int n; list.GetCount(out n); var found = new List<ISimple>();
            for (int i = 0; i < n; i++)
                try
                {
                    object o; list.GetSession(i, out o); var s = o as ISession; if (s == null || s.IsSystem() == 0) continue; int state, pid; s.GetState(out state); s.GetProcessId(out pid); if (state == 2 || pid == 0) continue;
                    string name; using (var p = Process.GetProcessById(pid)) name = p.ProcessName; if (mine(name)) found.Add((ISimple)o);
                }
                catch { } // programma appena chiuso
            if (found.Count == 0) return -1; float v; found[0].Get(out v); v = (float)Math.Max(0, Math.Min(1, Math.Round((v + step) * 50) / 50)); foreach (var f in found) { f.Set(v, Guid.Empty); if (step > 0) f.SetMute(false, Guid.Empty); } return v;
        }
        catch { return -1; }
    }
}

partial class NotchWindow
{
    bool hudApp; // la barra mostra il volume dell'app, non quello del PC
    Func<double, float> appNudge; // nelle prove
    bool NudgeApp(int delta)
    {
        if (session == null && appNudge == null || string.IsNullOrEmpty(title)) return false; double step = delta / 120.0 / 25; float v;
        if (appNudge != null) v = appNudge(step); else { string source; try { source = session.SourceAppUserModelId; } catch { return false; } v = AppVolume.Nudge(delegate(string p) { return InFront(source, p, null, title, title); }, step); }
        if (v < 0) return false; ShowHud(v, true); return true;
    }
}
