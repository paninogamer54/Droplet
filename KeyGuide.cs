// La guida per creare la chiave di Google. L'AI qui non c'e' ancora: sono passi fissi, riconosciuti dal nome dei pulsanti della pagina.
// Se non trova quello giusto non indica niente. Non fa foto, non legge la chiave e non manda nulla a nessuno.
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;

partial class NotchWindow
{
    static readonly Regex KeySite = new Regex(@"Google AI Studio", RegexOptions.IgnoreCase);
    // In ordine: la conferma nella finestrella, poi la copia di una chiave gia' pronta, poi la creazione
    static readonly string[][] KeySteps =
    {
        new[] { @"^(key )?(crea|create)( una| a)? (chiave|key)$", Lang.T("Conferma con Crea chiave", "Confirm with Create key") },
        new[] { @"^(content_copy )?(copia|copy)( la| the)? (chiave( api)?|(api )?key)( content_copy)?$", Lang.T("Copia la chiave: al resto penso io", "Copy the key: I'll do the rest") },
        new[] { @"^(key )?(crea|create)( una| an| a)? (chiave api|api key)$", Lang.T("Clicca su Crea chiave API", "Click Create API key") }
    };
    static Cosa KeyTarget(List<Cosa> list, out string say)
    {
        foreach (var s in KeySteps) foreach (var c in list) if (c.Kind == "pulsante" && !c.Away && Regex.IsMatch(c.Name.Trim(), s[0], RegexOptions.IgnoreCase)) { say = s[1]; return c; }
        say = null; return null;
    }

    // L'accesso e i termini li fa la persona: la goccia lo dice, senza indicare dove e senza guardare la pagina dell'account
    static readonly Regex KeyLogin = new Regex(@"Account Google|Google Accounts?\b|accounts\.google\.com", RegexOptions.IgnoreCase), KeyNo = new Regex(@"(available|supported) regions|(regioni|aree geografiche|paesi) (disponibili|supportat)", RegexOptions.IgnoreCase);
    static readonly Regex KeyEnter = new Regex(@"^(accedi|sign in|log ?in)( (con|with|to|a) (google|google ai studio))?$", RegexOptions.IgnoreCase), KeyTerms = new Regex(@"termini|terms|^(accett|i accept|accept$|i agree|agree$)", RegexOptions.IgnoreCase);
    static readonly string SayLogin = Lang.T("Accedi con Google: io non guardo", "Sign in with Google: I'm not looking"), SayTerms = Lang.T("Leggi i termini e decidi tu", "Read the terms, it's up to you"), SayNo = Lang.T("Google non la dà a questo account: conta l'età o il paese", "Google won't give one to this account: age or country matters");
    static Cosa KeyPlace(List<Cosa> list, out string say)
    {
        if (list.Exists(delegate(Cosa c) { return !c.Away && (c.Kind.StartsWith("casella") || c.Kind == "pulsante") && KeyTerms.IsMatch(c.Name); })) { say = SayTerms; return null; }
        var t = KeyTarget(list, out say); if (t != null) return t; t = list.Find(delegate(Cosa c) { return !c.Away && (c.Kind == "pulsante" || c.Kind == "link") && c.Page && KeyEnter.IsMatch(c.Name.Trim()); }); if (t != null) say = Lang.T("Clicca su ", "Click ") + t.Name.Trim(); return t;
    }

    Giro keyTour; Func<string> keyTitle; // keyTitle: nelle prove
    async void RunKeyGuide()
    {
        if (keyTour != null) return; var mark = keyTour = new Giro(); int step = 0, missed = 0; string told = null; Rect at = Rect.Empty; var s = Grab.Screen;
        Action hide = delegate { if (tour_ == keyTour && tour_ != null) StopGuide(); told = null; at = Rect.Empty; };
        try
        {
            while (KeyWaiting && keyTour != null && !mark.Next)
            {
                await Task.Delay(told == null ? 700 : 350); if (!KeyWaiting || keyTour == null) break; if (tour_ != null && tour_ != keyTour) return; // e' partita una guida vera
                if (told != null && tour_ == null) return; // l'hai chiusa: non insiste
                var front = Native.GetForegroundWindow(); var c_ = keyTitle != null ? "Chrome_WidgetWin_1" : ClassOf(front); var title_ = keyTitle != null ? keyTitle() : Front.Title(front); bool browser = !chatting && !open && !capturing && (c_.StartsWith("Chrome_WidgetWin") || c_.StartsWith("Mozilla")), no = browser && KeyNo.IsMatch(title_), here = browser && !no && KeySite.IsMatch(title_);
                Cosa what = null; string say = null; if (no) say = SayNo; else if (browser && !here && KeyLogin.IsMatch(title_)) say = SayLogin; else if (here) what = KeyPlace(guideThings != null ? await guideThings() : await Occhi.Things(front, new Rect(0, 0, s.Width, s.Height), 6000), out say);
                if (!KeyWaiting || keyTour == null) break; if (say == null) { if (++missed > (here ? 2 : 0) && told != null) hide(); continue; } missed = 0;
                var spot = what == null ? Rect.Empty : what.Box; if (say == told && spot == at) continue; bool next = say != told; if (tour_ == null) { if (told != null) return; keyTour = NewGiro("", front); tour_ = keyTour; }
                if (next) GuideSay(tour_, say, what == null ? -2 : ++step); told = say; at = spot; if (what == null) { Ring(Rect.Empty, false); tour_.Drop.Body.Go(Middle, NotchBottom + 52, 88, 15.5); Flow(); continue; } double k = PxPerDip; var box = new Rect(at.X / k, at.Y / k, at.Width / k, at.Height / k); AimGuide(tour_, box, Rect.Empty); Ring(Rect.Empty, false); Ring(box, true);
            }
        }
        catch { } // senza guida si fa lo stesso: la pillola aspetta la chiave
        finally { hide(); keyTour = null; }
    }
    void EndKeyGuide() { if (keyTour == null) return; var t = keyTour; keyTour = null; if (tour_ == t) StopGuide(); }

    // Google avvisa che una chiave appena creata puo' metterci fino a un minuto: rifiutarla subito sarebbe sbagliato
    int wakeWait = 8000; const int WakeTries = 8;
    static bool NewKey(Service s, string key) { return s.Id == "gemini" && key.StartsWith("AQ."); }
}
