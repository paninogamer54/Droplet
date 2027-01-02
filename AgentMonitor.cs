// Cosa stanno facendo gli agenti che lavorano sul PC (Claude Code e Codex).
// Tengono gia' un diario del lavoro: qui si legge solo cio' che si aggiunge, senza cambiare nulla nelle loro impostazioni.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

class Agent
{
    public string File, Kind, Doing = Lang.T("Sta pensando", "Thinking"); public bool Working, Waiting, Terminal, Tool; public DateTime Since, Seen;
    public long At = -1; public byte[] Rest = new byte[0];
    public string Name { get { return Kind == "claude" ? "Claude" : "Codex"; } }
    // Se il diario tace a lungo il lavoro e' stato interrotto; un comando in corso puo' durare di piu'
    public bool Alive { get { return Working && (DateTime.UtcNow - Seen).TotalSeconds < (Waiting ? 3600 : Tool ? 900 : 240); } }
    public Agent Copy() { return (Agent)MemberwiseClone(); }
}

sealed class Agents : IDisposable
{
    readonly List<FileSystemWatcher> watchers = new List<FileSystemWatcher>();
    readonly Dictionary<string, Agent> all = new Dictionary<string, Agent>(StringComparer.OrdinalIgnoreCase);
    readonly HashSet<string> fresh = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    readonly Timer timer; readonly Action<Agent[], Agent> tell; // agenti al lavoro, ed eventualmente quello che ha appena finito
    readonly JavaScriptSerializer json = new JavaScriptSerializer { MaxJsonLength = 64 << 20, RecursionLimit = 200 };
    bool busy, any;

    public Agents(string home, Action<Agent[], Agent> tell)
    {
        this.tell = tell;
        timer = new Timer(delegate { Tick(); }, null, -1, -1);
        Watch(Path.Combine(home, @".claude\projects"), "claude", "*.jsonl");
        Watch(Path.Combine(home, @".codex\sessions"), "codex", "*.jsonl");
    }

    void Watch(string dir, string kind, string what)
    {
        if (!Directory.Exists(dir)) return;
        try
        {
            var w = new FileSystemWatcher(dir, what) { IncludeSubdirectories = true, NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.FileName, InternalBufferSize = 65536 };
            FileSystemEventHandler h = delegate(object s, FileSystemEventArgs e) { Touch(e.FullPath, kind); };
            w.Changed += h; w.Created += h;
            w.EnableRaisingEvents = true;
            watchers.Add(w);
            // Un agente gia' al lavoro quando Droplet si apre
            foreach (var f in Directory.GetFiles(dir, what, SearchOption.AllDirectories)) if ((DateTime.UtcNow - File.GetLastWriteTimeUtc(f)).TotalSeconds < 120) Touch(f, kind);
        }
        catch { }
    }

    void Touch(string f, string kind)
    {
        if (f.IndexOf("\\subagents\\", StringComparison.OrdinalIgnoreCase) >= 0) return;
        lock (all)
        {
            if (!all.ContainsKey(f)) all[f] = new Agent { File = f, Kind = kind, Since = DateTime.UtcNow };
            fresh.Add(f);
            if (!busy) timer.Change(250, 1000);
        }
    }

    void Tick()
    {
        string[] now;
        lock (all) { if (busy) return; busy = true; now = new string[fresh.Count]; fresh.CopyTo(now); fresh.Clear(); }
        Agent ended = null; var live = new List<Agent>();
        try
        {
            foreach (var f in now)
            {
                Agent a; lock (all) a = all[f];
                bool was = a.Working;
                try { Read(a); } catch (IOException) { lock (all) fresh.Add(f); } catch { }
                a.Seen = DateTime.UtcNow;
                if (was && !a.Working && (a.Seen - a.Since).TotalSeconds > 15) ended = a.Copy();
            }
            lock (all) foreach (var a in all.Values) if (a.Alive) live.Add(a.Copy());
        }
        finally
        {
            lock (all) { busy = false; if (live.Count == 0 && fresh.Count == 0) timer.Change(-1, -1); else timer.Change(900, 1000); }
        }
        live.Sort(delegate(Agent x, Agent y) { return x.Waiting != y.Waiting ? (x.Waiting ? -1 : 1) : y.Seen.CompareTo(x.Seen); });
        if (live.Count > 0 || any || ended != null) tell(live.ToArray(), ended);
        any = live.Count > 0;
    }

    void Read(Agent a)
    {
        byte[] add;
        using (var f = Open(a.File))
        {
            bool first = a.At < 0;
            if (first || f.Length < a.At) { a.At = Math.Max(0, f.Length - (768 << 10)); a.Rest = new byte[0]; }
            f.Position = a.At;
            add = new byte[Math.Min(f.Length - a.At, 32 << 20)];
            int n = 0, k; while (n < add.Length && (k = f.Read(add, n, add.Length - n)) > 0) n += k;
            a.At += n;
        }
        var b = new byte[a.Rest.Length + add.Length]; a.Rest.CopyTo(b, 0); add.CopyTo(b, a.Rest.Length);
        int start = 0;
        for (int i = 0; i < b.Length; i++)
        {
            if (b[i] != 10) continue;
            if (i - start > 2) try { Line(a, json.DeserializeObject(Encoding.UTF8.GetString(b, start, i - start))); } catch { } // riga spezzata o sconosciuta
            start = i + 1;
        }
        a.Rest = new byte[b.Length - start]; Array.Copy(b, start, a.Rest, 0, a.Rest.Length);
    }
    static FileStream Open(string f) { return new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete); }

    void Line(Agent a, object o)
    {
        if (a.Kind == "claude") Claude(a, o); else Codex(a, o);
    }
    static DateTime When(object o)
    {
        DateTime t; var s = Ai.Str(Ai.At(o, "timestamp"));
        return s != null && DateTime.TryParse(s, null, System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal, out t) ? t : DateTime.UtcNow;
    }
    // Un messaggio che arriva a lavoro gia' iniziato non fa ripartire il tempo
    static void Begin(Agent a, object o) { bool already = a.Alive; a.Working = true; if (!already) a.Since = When(o); a.Waiting = a.Tool = false; a.Doing = Lang.T("Sta pensando", "Thinking"); }
    static void End(Agent a) { a.Working = a.Waiting = a.Tool = false; }

    static void Claude(Agent a, object o)
    {
        var type = Ai.Str(Ai.At(o, "type"));
        if (type != "user" && type != "assistant" || true.Equals(Ai.At(o, "isSidechain"))) return;
        // Il riassunto che Claude Code scrive quando compatta la conversazione sembra una domanda, ma non lo e'
        if (true.Equals(Ai.At(o, "isCompactSummary")) || true.Equals(Ai.At(o, "isVisibleInTranscriptOnly"))) return;
        var from = Ai.Str(Ai.At(o, "entrypoint")); if (from != null) a.Terminal = from == "cli";
        var content = Ai.At(o, "message", "content"); var parts = content as object[];
        if (type == "user")
        {
            bool result = parts != null && Array.Exists(parts, delegate(object p) { return Ai.Str(Ai.At(p, "type")) == "tool_result"; });
            if (result) { a.Waiting = a.Tool = false; if (!a.Working) { a.Working = true; a.Since = When(o); } return; }
            if (true.Equals(Ai.At(o, "isMeta"))) return;
            var text = content as string ?? (parts != null && parts.Length > 0 ? Ai.Str(Ai.At(parts[0], "text")) : null) ?? "";
            if (text.StartsWith("[Request interrupted")) End(a);
            else if (!text.StartsWith("<local-command") && !text.StartsWith("<command-name") && !text.StartsWith("<bash-")) Begin(a, o);
            return;
        }
        foreach (var p in parts ?? new object[0])
        {
            if (Ai.Str(Ai.At(p, "type")) != "tool_use") continue;
            if (!a.Working) { a.Working = true; a.Since = When(o); }
            var n = Ai.Str(Ai.At(p, "name")) ?? ""; a.Tool = true;
            a.Waiting = n == "AskUserQuestion" || n == "ExitPlanMode";
            var d = a.Waiting ? Lang.T("Ti sta aspettando", "Waiting for you") : Describe(n, Ai.At(p, "input")); if (d != null) a.Doing = d;
        }
        var stop = Ai.Str(Ai.At(o, "message", "stop_reason"));
        if (stop == "end_turn" || stop == "stop_sequence" || stop == "refusal") End(a);
    }

    static string Describe(string n, object input)
    {
        var f = Ai.Str(Ai.At(input, "file_path")) ?? Ai.Str(Ai.At(input, "notebook_path"));
        if (f != null) f = f.Substring(f.LastIndexOfAny(new[] { '\\', '/' }) + 1);
        switch (n)
        {
            case "Edit": case "MultiEdit": case "NotebookEdit": return Lang.T("Modifica ", "Editing ") + f;
            case "Write": return Lang.T("Scrive ", "Writing ") + f;
            case "Read": return Lang.T("Legge ", "Reading ") + f;
            case "Bash": case "PowerShell": return Ai.Str(Ai.At(input, "description")) ?? Lang.T("Esegue un comando", "Running a command");
            case "Grep": case "Glob": return Lang.T("Cerca nei file", "Searching files");
            case "WebSearch": case "WebFetch": return Lang.T("Cerca sul web", "Searching the web");
            case "Task": case "Agent": return Ai.Str(Ai.At(input, "description")) ?? Lang.T("Ha affidato un compito", "Handed off a task");
        }
        if (n.IndexOf("Browser", StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("chrome", StringComparison.OrdinalIgnoreCase) >= 0) return Lang.T("Usa il browser", "Using the browser");
        return null; // strumenti di servizio: resta scritto cio' che stava facendo
    }

    static void Codex(Agent a, object o)
    {
        var p = Ai.At(o, "payload"); var t = Ai.Str(Ai.At(p, "type")); a.Terminal = false;
        if (t == "task_started") Begin(a, o);
        else if (t == "task_complete" || t == "turn_aborted") End(a);
        else if (t == "custom_tool_call" || t == "function_call" || t == "local_shell_call") { a.Tool = true; a.Doing = Lang.T("Esegue un comando", "Running a command"); }
        else if (t == "web_search_call") a.Doing = Lang.T("Cerca sul web", "Searching the web");
        else if (t != null && t.EndsWith("_output")) a.Tool = false;
        else if (t == "item_completed" && Ai.Str(Ai.At(p, "item", "type")) == "FileChange") a.Doing = Lang.T("Modifica i file", "Editing files");
    }

    public void Dispose() { foreach (var w in watchers) w.Dispose(); timer.Dispose(); }
}
