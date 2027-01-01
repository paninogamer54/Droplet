// Cattura dello schermo: immagini con GDI, video MP4 con i codificatori gia' inclusi in Windows (Media Foundation).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

// Le misure sono sempre in pixel reali dello schermo
static class Grab
{
    [StructLayout(LayoutKind.Sequential)] struct Info { public int Size, Flags; public IntPtr Cursor; public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] struct IconInfo { public bool Icon; public int HotX, HotY; public IntPtr Mask, Color; }
    [StructLayout(LayoutKind.Sequential)] struct Header { public int Size, W, H; public short Planes, Bits; public int Compression, Image, Xp, Yp, Used, Important; }
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
    [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
    [DllImport("user32.dll")] static extern bool GetCursorInfo(ref Info i);
    [DllImport("user32.dll")] static extern bool GetIconInfo(IntPtr h, out IconInfo i);
    [DllImport("user32.dll")] static extern bool DrawIconEx(IntPtr dc, int x, int y, IntPtr icon, int w, int h, int step, IntPtr brush, int flags);
    [DllImport("user32.dll")] static extern int GetSystemMetrics(int i);
    [DllImport("user32.dll")] public static extern bool SetWindowDisplayAffinity(IntPtr h, uint mode);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out Native.RECT r, int size);
    [DllImport("dwmapi.dll")] public static extern int DwmFlush();
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);
    [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr dc, ref Header h, int usage, out IntPtr bits, IntPtr section, int offset);
    [DllImport("gdi32.dll")] static extern bool BitBlt(IntPtr to, int x, int y, int w, int h, IntPtr from, int fx, int fy, int op);
    [DllImport("gdi32.dll")] static extern bool StretchBlt(IntPtr to, int x, int y, int w, int h, IntPtr from, int fx, int fy, int fw, int fh, int op);
    [DllImport("gdi32.dll")] static extern int SetStretchBltMode(IntPtr dc, int mode);

    public static Int32Rect Screen { get { return new Int32Rect(0, 0, GetSystemMetrics(0), GetSystemMetrics(1)); } }

    // Bordo visibile della finestra (senza l'ombra), tagliato allo schermo principale
    public static Int32Rect? Window(IntPtr h)
    {
        Native.RECT r;
        if (h == IntPtr.Zero || DwmGetWindowAttribute(h, 9, out r, 16) != 0 && !Native.GetWindowRect(h, out r)) return null;
        return Clip(r.Left, r.Top, r.Right, r.Bottom);
    }
    public static Int32Rect? Clip(int l, int t, int r, int b)
    {
        var s = Screen;
        l = Math.Max(l, 0); t = Math.Max(t, 0); r = Math.Min(r, s.Width); b = Math.Min(b, s.Height);
        return r - l < 16 || b - t < 16 ? (Int32Rect?)null : new Int32Rect(l, t, r - l, b - t);
    }

    // Una superficie riutilizzabile su cui copiare lo schermo
    public sealed class Surface : IDisposable
    {
        public readonly int W, H; public readonly IntPtr Bits;
        readonly IntPtr screen, dc, bmp, old;
        public Surface(int w, int h)
        {
            W = w; H = h;
            screen = GetDC(IntPtr.Zero); dc = CreateCompatibleDC(screen);
            var i = new Header { Size = 40, W = w, H = -h, Planes = 1, Bits = 32 };
            bmp = CreateDIBSection(dc, ref i, 0, out Bits, IntPtr.Zero, 0);
            if (bmp == IntPtr.Zero) { Dispose(); throw new OutOfMemoryException(); }
            old = SelectObject(dc, bmp);
        }
        public void Copy(Int32Rect a, bool cursor)
        {
            if (a.Width == W && a.Height == H) BitBlt(dc, 0, 0, W, H, screen, a.X, a.Y, 0x00CC0020);
            else { SetStretchBltMode(dc, 4); StretchBlt(dc, 0, 0, W, H, screen, a.X, a.Y, a.Width, a.Height, 0x00CC0020); }
            if (!cursor) return;
            var c = new Info { Size = Marshal.SizeOf(typeof(Info)) };
            IconInfo ii;
            if (!GetCursorInfo(ref c) || c.Flags != 1 || !GetIconInfo(c.Cursor, out ii)) return;
            DrawIconEx(dc, c.X - a.X - ii.HotX, c.Y - a.Y - ii.HotY, c.Cursor, 0, 0, 0, IntPtr.Zero, 3);
            if (ii.Mask != IntPtr.Zero) DeleteObject(ii.Mask);
            if (ii.Color != IntPtr.Zero) DeleteObject(ii.Color);
        }
        public BitmapSource ToImage()
        {
            var b = BitmapSource.Create(W, H, 96, 96, PixelFormats.Bgr32, null, Bits, W * H * 4, W * 4);
            b.Freeze();
            return b;
        }
        public void Dispose()
        {
            if (old != IntPtr.Zero) SelectObject(dc, old);
            if (bmp != IntPtr.Zero) DeleteObject(bmp);
            if (dc != IntPtr.Zero) DeleteDC(dc);
            ReleaseDC(IntPtr.Zero, screen);
        }
    }

    public static BitmapSource Image(Int32Rect a) { return Image(a, a.Width, a.Height); }
    public static BitmapSource Image(Int32Rect a, int w, int h)
    {
        using (var s = new Surface(w, h)) { s.Copy(a, false); return s.ToImage(); }
    }
}

// Registra una zona dello schermo e l'audio del PC in un MP4. Tutto avviene in un solo thread separato.
sealed class Recorder
{
    const int Fps = 30, Rate = 48000;
    readonly Int32Rect area; readonly string file; readonly bool mic;
    readonly Thread thread;
    readonly ManualResetEvent started = new ManualResetEvent(false);
    volatile bool stop, paused;
    long begin, hole, pausedAt; // in unita' da 100 ns
    public volatile string Error;
    public int Frames, AudioPackets;
    public event Action Done; // chiamato dal thread di registrazione

    public Recorder(Int32Rect a, string file, bool mic)
    {
        area = new Int32Rect(a.X, a.Y, a.Width & ~1, a.Height & ~1); // H.264 vuole misure pari
        this.file = file; this.mic = mic;
        thread = new Thread(Run) { IsBackground = true, Name = "Registrazione", Priority = ThreadPriority.AboveNormal };
        thread.SetApartmentState(ApartmentState.MTA);
    }
    static long Now { get { return (long)(Stopwatch.GetTimestamp() * (1e7 / Stopwatch.Frequency)); } }
    public bool Paused { get { return paused; } }
    public TimeSpan Elapsed { get { return begin == 0 ? TimeSpan.Zero : new TimeSpan((paused ? pausedAt : Now) - begin - hole); } }
    public void Start() { thread.Start(); }
    public void TogglePause()
    {
        if (paused) { hole += Now - pausedAt; paused = false; } else { pausedAt = Now; paused = true; }
    }
    public void Stop() { stop = true; }
    public bool Wait(int ms) { return thread.Join(ms); }

    void Run()
    {
        timeBeginPeriod(1);
        var sources = new List<Source>();
        try
        {
            Check(MFStartup(0x20070, 0));
            ISink sink; int video, audio;
            Open(out sink, out video, out audio);
            using (var s = new Grab.Surface(area.Width, area.Height))
            {
                var mix = new Mixer();
                sources.Add(new Source(true)); if (mic) sources.Add(new Source(false));
                begin = Now; long next = 0, sent = 0;
                while (!stop)
                {
                    long t = Now - begin - hole;
                    foreach (var a in sources) AudioPackets += a.Read(mix, begin + hole, paused);
                    if (paused) { Thread.Sleep(10); continue; }
                    if (t < next) { Thread.Sleep((int)Math.Min(8, Math.Max(1, (next - t) / 10000))); continue; }
                    s.Copy(area, true);
                    Write(sink, video, s.Bits, area.Width * area.Height * 4, t, 10000000 / Fps);
                    Frames++;
                    next = Math.Max(next + 10000000 / Fps, t - 10000000 / Fps); // se il PC e' lento si saltano fotogrammi, non si accumula ritardo
                    // L'audio si scrive con un po' di ritardo, cosi' i pacchetti in arrivo finiscono al posto giusto
                    sent = Flush(sink, audio, mix, sent, (t - 2000000) * Rate / 10000000);
                }
                long end = (paused ? pausedAt : Now) - begin - hole;
                foreach (var a in sources) a.Read(mix, begin + hole, paused);
                Flush(sink, audio, mix, sent, end * Rate / 10000000);
            }
            Check(sink.Finish());
            Marshal.ReleaseComObject(sink);
        }
        catch (Exception e) { Error = e.Message; }
        finally
        {
            foreach (var a in sources) a.Close();
            MFShutdown(); timeEndPeriod(1);
            if (Done != null) Done();
        }
    }

    // ---------- Audio ----------

    // Linea del tempo comune: ogni pacchetto viene sommato nel punto in cui e' stato davvero suonato
    class Mixer
    {
        const int Size = Rate * 4;
        readonly int[] ring = new int[Size * 2];
        public long Read; // campioni gia' scritti nel file
        public void Add(long at, short[] d, int n)
        {
            for (int i = 0; i < n; i++)
            {
                long p = at + i;
                if (p < Read || p >= Read + Size) continue;
                int k = (int)(p % Size) * 2;
                ring[k] += d[i * 2]; ring[k + 1] += d[i * 2 + 1];
            }
        }
        public void Take(short[] to, int n)
        {
            for (int i = 0; i < n; i++, Read++)
            {
                int k = (int)(Read % Size) * 2;
                for (int c = 0; c < 2; c++) { to[i * 2 + c] = (short)Math.Max(-32768, Math.Min(32767, ring[k + c])); ring[k + c] = 0; }
            }
        }
    }

    long Flush(ISink sink, int stream, Mixer mix, long sent, long until)
    {
        var d = new short[960];
        while (sent + 480 <= until)
        {
            mix.Take(d, 480);
            var h = GCHandle.Alloc(d, GCHandleType.Pinned);
            try { Write(sink, stream, h.AddrOfPinnedObject(), 1920, sent * 10000000 / Rate, 100000); } finally { h.Free(); }
            sent += 480;
        }
        return sent;
    }

    // Cio' che esce dalle casse (loopback) oppure il microfono
    class Source
    {
        readonly bool speakers;
        IClient client; ICapture capture;
        long expected = -1, retry; string device; short[] data = new short[0];
        public Source(bool speakers) { this.speakers = speakers; Open(); }
        void Open()
        {
            retry = Now + 10000000;
            try
            {
                if (speakers) device = Audio.DefaultId();
                client = (IClient)Audio.Open(speakers ? Audio.Output : Audio.Input, typeof(IClient).GUID);
                if (client == null) return;
                var f = new Format { Tag = 1, Channels = 2, Rate = Recorder.Rate, Bytes = Recorder.Rate * 4, Align = 4, Bits = 16 };
                Check(client.Initialize(0, unchecked((int)0x88000000) | (speakers ? 0x20000 : 0), 10000000, 0, ref f, IntPtr.Zero));
                object o; Check(client.GetService(typeof(ICapture).GUID, out o));
                capture = (ICapture)o;
                Check(client.Start());
                expected = -1;
            }
            catch { Close(); }
        }
        public int Read(Mixer mix, long origin, bool drop)
        {
            if (capture == null) { if (Now > retry) Open(); return 0; } // cuffie scollegate: si riprova ogni secondo
            if (speakers && Now > retry)
            {
                retry = Now + 10000000;
                if (Audio.DefaultId() != device) { Close(); Open(); if (capture == null) return 0; } // hai cambiato uscita durante il video
            }
            int packets = 0, n;
            while (true)
            {
                int hr = capture.NextSize(out n);
                if (hr != 0) { Close(); retry = Now + 10000000; break; }
                if (n == 0) break;
                IntPtr p; int flags; long pos, when;
                if (capture.Get(out p, out n, out flags, out pos, out when) != 0) break;
                if (!drop && n > 0)
                {
                    if (data.Length < n * 2) data = new short[n * 2];
                    if ((flags & 2) != 0) Array.Clear(data, 0, n * 2); else Marshal.Copy(p, data, 0, n * 2);
                    long at = (when - origin) * Rate / 10000000;
                    if (expected >= 0 && Math.Abs(at - expected) < Rate / 25) at = expected; // stessi suoni continui: niente scatti
                    if (at + n > 0) mix.Add(at, data, n);
                    expected = at + n; packets++;
                }
                else expected = -1;
                capture.Release(n);
            }
            return packets;
        }
        public void Close()
        {
            try { if (client != null) client.Stop(); } catch { }
            if (capture != null) Marshal.ReleaseComObject(capture);
            if (client != null) Marshal.ReleaseComObject(client);
            capture = null; client = null;
        }
    }

    // ---------- Media Foundation ----------

    void Open(out ISink sink, out int video, out int audio)
    {
        IAttributes opt; Check(MFCreateAttributes(out opt, 1));
        opt.SetInt(new Guid("a634a91c-822b-41b9-a494-4de4643612b0"), 1); // codifica con la scheda video se possibile
        Check(MFCreateSinkWriterFromURL(file, IntPtr.Zero, opt, out sink));
        int bits = (int)Math.Min(24e6, Math.Max(2.5e6, area.Width * (double)area.Height * Fps * .15));
        var vo = Video(0x34363248); Set(vo, "20332624-fb0d-4d9e-bd0d-cbf6786c102e", bits); Set(vo, "ad76a80b-2d5c-4e0b-b375-64e520137036", 77);
        var vi = Video(22); Set(vi, "644b4e48-1e02-4516-b0eb-c01ca9d49ac6", area.Width * 4);
        Check(sink.AddStream(vo, out video)); Check(sink.SetInput(video, vi, IntPtr.Zero));
        var ao = Sound(0x1610, 24000); var ai = Sound(1, Rate * 4); Set(ai, "322de230-9eeb-43bd-ab7a-ff412251541d", 4);
        Check(sink.AddStream(ao, out audio)); Check(sink.SetInput(audio, ai, IntPtr.Zero));
        Check(sink.Begin());
    }
    static Guid Code(int c) { return new Guid(c, 0, 0x10, 0x80, 0, 0, 0xAA, 0, 0x38, 0x9B, 0x71); }
    static void Set(IType t, string key, int v) { ((IAttributes)t).SetInt(new Guid(key), v); }
    static IType Type(int major, int sub)
    {
        IType t; Check(MFCreateMediaType(out t));
        ((IAttributes)t).SetGuid(new Guid("48eba18e-f8c9-4687-bf11-0a74c9f96a8f"), Code(major));
        ((IAttributes)t).SetGuid(new Guid("f7e34c9a-42e8-4714-b74b-cb29d72c35e5"), Code(sub));
        return t;
    }
    IType Video(int sub)
    {
        var t = Type(0x73646976, sub); var a = (IAttributes)t;
        Set(t, "e2724bb8-e676-4806-b4b2-a8d6efb44ccd", 2);
        a.SetLong(new Guid("1652c33d-d6b2-4012-b834-72030849a37d"), (long)area.Width << 32 | (uint)area.Height);
        a.SetLong(new Guid("c459a2e8-3d2c-4e44-b132-fee5156c7bb0"), (long)Fps << 32 | 1);
        a.SetLong(new Guid("c6376a1e-8d0a-4027-be45-6d9a0ad39bb6"), 1L << 32 | 1);
        return t;
    }
    static IType Sound(int sub, int bytes)
    {
        var t = Type(0x73647561, sub);
        Set(t, "37e48bf5-645e-4c5b-89de-ada9e29b696a", 2); Set(t, "5faeeae7-0290-4c31-9e8a-c534f68d9dba", Rate);
        Set(t, "f2deb57f-40fa-4764-aa33-ed4f2d1ff669", 16); Set(t, "1aab75c8-cfef-451c-ab95-ac034b8e1731", bytes);
        return t;
    }
    static void Write(ISink sink, int stream, IntPtr data, int size, long time, long length)
    {
        IBuffer b; ISample s; IntPtr p; int max, cur;
        Check(MFCreateMemoryBuffer(size, out b));
        b.Lock(out p, out max, out cur); CopyMemory(p, data, (IntPtr)size); b.Unlock(); b.SetLength(size);
        Check(MFCreateSample(out s));
        s.AddBuffer(b); s.SetTime(time); s.SetDuration(length);
        try { Check(sink.Write(stream, s)); }
        finally { Marshal.ReleaseComObject(s); Marshal.ReleaseComObject(b); }
    }
    static void Check(int hr) { Marshal.ThrowExceptionForHR(hr); }

    [DllImport("winmm.dll")] static extern int timeBeginPeriod(int ms);
    [DllImport("winmm.dll")] static extern int timeEndPeriod(int ms);
    [DllImport("kernel32.dll", EntryPoint = "RtlMoveMemory")] static extern void CopyMemory(IntPtr to, IntPtr from, IntPtr n);
    [DllImport("mfplat.dll")] static extern int MFStartup(int version, int flags);
    [DllImport("mfplat.dll")] static extern int MFShutdown();
    [DllImport("mfplat.dll")] static extern int MFCreateAttributes(out IAttributes a, int n);
    [DllImport("mfplat.dll")] static extern int MFCreateMediaType(out IType t);
    [DllImport("mfplat.dll")] static extern int MFCreateSample(out ISample s);
    [DllImport("mfplat.dll")] static extern int MFCreateMemoryBuffer(int n, out IBuffer b);
    [DllImport("mfreadwrite.dll", CharSet = CharSet.Unicode)] static extern int MFCreateSinkWriterFromURL(string url, IntPtr stream, IAttributes a, out ISink s);

    [StructLayout(LayoutKind.Sequential, Pack = 2)] struct Format { public short Tag, Channels; public int Rate, Bytes; public short Align, Bits, Extra; }

    // L'ordine dei metodi e' quello delle interfacce COM di Windows: i segnaposto non si usano
    [ComImport, Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IClient
    {
        [PreserveSig] int Initialize(int share, int flags, long buffer, long period, ref Format f, IntPtr session);
        void a1(); void a2(); void a3(); void a4(); void a5(); void a6();
        [PreserveSig] int Start(); [PreserveSig] int Stop();
        void a7(); void a8();
        [PreserveSig] int GetService([MarshalAs(UnmanagedType.LPStruct)] Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object o);
    }
    [ComImport, Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ICapture
    {
        [PreserveSig] int Get(out IntPtr data, out int frames, out int flags, out long position, out long when);
        [PreserveSig] int Release(int frames);
        [PreserveSig] int NextSize(out int frames);
    }
    [ComImport, Guid("2cd2d921-c447-44a7-a13c-4adabfc247e3"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAttributes
    {
        void a01(); void a02(); void a03(); void a04(); void a05(); void a06(); void a07(); void a08(); void a09();
        void a10(); void a11(); void a12(); void a13(); void a14(); void a15(); void a16(); void a17(); void a18();
        void SetInt([MarshalAs(UnmanagedType.LPStruct)] Guid k, int v);
        void SetLong([MarshalAs(UnmanagedType.LPStruct)] Guid k, long v);
        void a21();
        void SetGuid([MarshalAs(UnmanagedType.LPStruct)] Guid k, [MarshalAs(UnmanagedType.LPStruct)] Guid v);
    }
    [ComImport, Guid("44ae0fa8-ea31-4109-8d2e-4cae4997c555"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IType { }
    [ComImport, Guid("c40a00f2-b93a-4d80-ae8c-5a1c634f58e4"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ISample
    {
        void a01(); void a02(); void a03(); void a04(); void a05(); void a06(); void a07(); void a08(); void a09(); void a10();
        void a11(); void a12(); void a13(); void a14(); void a15(); void a16(); void a17(); void a18(); void a19(); void a20();
        void a21(); void a22(); void a23(); void a24(); void a25(); void a26(); void a27(); void a28(); void a29(); void a30();
        void b1(); void b2(); void b3(); void SetTime(long t); void b4(); void SetDuration(long t); void b5(); void b6(); void b7();
        void AddBuffer(IBuffer b);
    }
    [ComImport, Guid("045FA593-8799-42b8-BC8D-8968C6453507"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IBuffer { void Lock(out IntPtr p, out int max, out int cur); void Unlock(); void a1(); void SetLength(int n); }
    [ComImport, Guid("3137f1cd-fe5e-4805-a5d8-fb477448cb3d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ISink
    {
        [PreserveSig] int AddStream(IType t, out int index);
        [PreserveSig] int SetInput(int index, IType t, IntPtr options);
        [PreserveSig] int Begin();
        [PreserveSig] int Write(int index, ISample s);
        void a1(); void a2(); void a3(); void a4();
        [PreserveSig] int Finish();
    }
}
