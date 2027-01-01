// Ctrl premuto due volte di fila, da qualsiasi app. A differenza di Ctrl+Alt+lettera non scrive mai simboli.
// Si guarda solo se il tasto e' Ctrl: gli altri servono unicamente a capire che era una scorciatoia normale.
using System;
using System.Runtime.InteropServices;

sealed class DoubleCtrl
{
    [StructLayout(LayoutKind.Sequential)] struct Device { public ushort Page, Usage; public int Flags; public IntPtr Window; }
    [DllImport("user32.dll", SetLastError = true)] static extern bool RegisterRawInputDevices(Device[] d, int n, int size);
    [DllImport("user32.dll")] static extern int GetRawInputData(IntPtr h, int what, byte[] data, ref int size, int header);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int k);
    readonly Action fire; readonly byte[] buf = new byte[256];
    bool down, clean; int taps; long at;
    public bool On { get; private set; }
    public DoubleCtrl(Action fire) { this.fire = fire; }

    public void Set(IntPtr window, bool on)
    {
        if (window == IntPtr.Zero || on == On) return;
        var d = new[] { new Device { Page = 1, Usage = 6, Flags = on ? 0x100 : 1, Window = on ? window : IntPtr.Zero } }; // 0x100: anche con un'altra app davanti
        On = RegisterRawInputDevices(d, 1, Marshal.SizeOf(typeof(Device))) && on; taps = 0;
    }

    public void Read(IntPtr raw)
    {
        int size = buf.Length, head = 8 + 2 * IntPtr.Size;
        if (GetRawInputData(raw, 0x10000003, buf, ref size, head) <= 0 || BitConverter.ToInt32(buf, 0) != 1) return;
        Key(BitConverter.ToUInt16(buf, head + 6), (BitConverter.ToUInt16(buf, head + 2) & 1) != 0, Environment.TickCount);
    }

    public void Key(int vk, bool up, long now)
    {
        if (vk == 0xFF) return; // tasto finto che accompagna alcuni tasti speciali
        if (vk != 0x11 && vk != 0xA2 && vk != 0xA3) { taps = 0; clean = false; return; }
        if (!up)
        {
            if (down) return; // ripetizione: e' tenuto premuto
            down = clean = true;
            if (now - at > 400) taps = 0;
            if (taps == 0) Clicked();
            at = now; return;
        }
        down = false;
        if (!clean || now - at > 300) { taps = 0; return; }
        at = now;
        if (++taps < 2) return;
        taps = 0;
        if (!Clicked()) fire(); // Ctrl+clic veloci per selezionare piu' cose non contano
    }
    static bool Clicked() { bool c = false; foreach (var b in new[] { 1, 2, 4 }) c |= GetAsyncKeyState(b) != 0; return c; }
}
