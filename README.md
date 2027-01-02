<img src="logo.png" width="96" alt="Logo di Droplet">

# Droplet

Una notch per Windows 11, nera e animata, in alto al centro dello schermo.

Versione attuale: **0.5.2**. Cosa cambia in ogni versione: [CHANGELOG.md](CHANGELOG.md).

**In English:** Droplet is an animated black notch for Windows 11, with music, search, screen capture, clipboard, timers and AI chat. It speaks English too: download `Droplet.msi` from the [releases page](https://github.com/paninogamer54/Droplet/releases/latest). What changed: [CHANGELOG.en.md](CHANGELOG.en.md).

![La notch aperta sulla musica](docs/music.png)

## Installazione

1. Scarica **`Droplet.msi`** dalla [pagina delle versioni](https://github.com/paninogamer54/Droplet/releases/latest) e aprilo. Si installa solo per il tuo account, senza permessi di amministratore, e si apre da solo.
2. Al primo avvio un breve giro ti mostra come si usa.

Droplet non è firmato: Windows può mostrare un avviso. Premi **Ulteriori informazioni** e poi **Esegui comunque**. Quando esce una nuova versione Droplet te lo dice e si aggiorna con un clic (dalla 0.5.1); in alternativa apri il nuovo `Droplet.msi`. Impostazioni e chiavi restano. Per toglierlo usa **App installate** in Windows: vengono cancellate anche impostazioni e chiavi.

Preferisci non installare nulla? Scarica `Droplet.exe` e mettilo in una cartella tutta sua. Accanto si crea i suoi file: `impostazioni.txt`, `ripiano.txt`, `fissati.dat` se fissi degli appunti e, se usi l'AI con una chiave, `ai.dat`.

## Le gocce

Dalla notch si staccano gocce di vetro che vanno dove stai lavorando.

**Ritaglio a galla.** Ritagli un pezzo di schermo e lo trascini giù dalla pillola: resta sopra ogni finestra. Con la rotellina cambi misura, lanciandolo in alto sparisce.

![Un codice ritagliato resta sopra le finestre](docs/snippet.png)

**Risposta accanto al testo.** Selezioni una frase, premi Ctrl due volte e scegli cosa farne: il risultato scende lì vicino. Se scrivi, lo cambia ancora.

![La correzione compare sotto la frase selezionata](docs/inline-answer.png)

**La goccia che ti guida.** Chiedi in chat "dove clicco per…" e va fino al pulsante, un passo alla volta. Il clic lo fai sempre tu, ed Esc la ferma. Se non è sicura mostra due scelte. Può sbagliare pulsante: controlla prima di premere.

![La goccia indica il pulsante Impostazioni](docs/guide.png)

**File pronto.** Quando un programma apre la finestra "Apri" di Windows, la goccia ci porta accanto gli ultimi tre file adatti. Si spegne dalle impostazioni.

## Funzioni

- **Musica:** copertina, avanzamento e controlli del brano o video in riproduzione, con una luce che prende i colori della copertina. Sparisce se hai già davanti l'app che suona.
- **Cerca:** Alt+Spazio, scrivi e i file compaiono a ogni lettera. Usa un indice suo dei nomi dei file, tenuto solo in memoria: non passa dalla ricerca di Windows. Perdona gli errori di battitura e trova anche le app. Trova pure le cose che hai copiato, e avvia i timer: "timer 10 pasta", "alle 18:30 chiamare Luca".
- **Chat con l'AI:** con la tua chiave (Claude, OpenAI, Gemini, OpenRouter, Groq, Grok, Mistral, DeepSeek) o con un modello sul PC (LM Studio, Ollama). La pillola si allunga solo a risposta completa e la conversazione si svuota alla chiusura. Si può allegare un ritaglio dello schermo.
- **La chat agisce:** trova i file da una descrizione, li rinomina, li sposta o li copia, unisce foto e PDF, crea tabelle Excel, apre app, cartelle e siti, gestisce timer, volume e musica. Prima di rinominare chiede conferma; non cancella mai nulla e apre il browser solo se glielo chiedi.
- **Risposte disegnate:** meteo, conversioni, conti, timer, confronti, grafici, passi, codice, foto, QR, scelte, colori, date, orari, parole e spazio su disco compaiono come schede. I calcoli li fa Droplet.
- **AI sul testo:** selezioni un testo in qualsiasi app, premi Ctrl due volte e lo correggi, traduci o riassumi, oppure scrivi tu cosa farne. Con Invio il risultato prende il posto dell'originale e gli appunti tornano com'erano. Nei terminali si può solo copiare.
- **Agenti al lavoro:** cosa stanno facendo Claude Code e Codex e da quanto, con un avviso quando finiscono o aspettano una risposta. Droplet legge i loro diari sul PC, senza modificare nulla.
- **Cattura:** foto, video (MP4 con l'audio del PC) e testo di tutto lo schermo, di una finestra o di un'area. La notch non compare nelle catture. Il testo viene letto sul PC e nessuna immagine viene salvata. Un contagocce copia il codice di un colore.
- **Appunti:** le ultime 20 cose copiate, un clic e si incollano. Con il segnalibro un testo resta in testa anche dopo un riavvio, cifrato da Windows; gli altri restano solo in memoria. Link e colori si riconoscono; ciò che i gestori di password segnano come riservato non viene ricordato.
- **Download:** i più lunghi si vedono nella notch. A download finito il file si trascina da lì e resta nel ripiano per un'ora; per i programmi e i file oltre 1 GB arriva solo l'avviso.
- **Ripiano file:** trascina i file sulla notch e riprendili da un'altra finestra. Vengono copiati, l'originale non si sposta. Le foto HEIC e WebP diventano JPG con un clic.
- **Timer:** da 1 a 180 minuti con un righello da trascinare. Il riquadro si svuota man mano che il tempo passa.
- **Controlli:** volume, anche solo di ciò che suona (Ctrl+rotellina), cambio dell'uscita audio con un clic, microfoni muti per tutti i programmi (anche con una scorciatoia) e schermo sempre acceso.
- **Avviso "Sei muto":** resta visibile per tutto il tempo in cui il microfono di Windows è muto, anche a schermo intero. Il muto interno di Discord o Teams non si vede: usa la scorciatoia di Droplet, che vale per tutti. Droplet sceglie la prima libera tra Ctrl+Alt+M, Ctrl+Alt+N e Ctrl+Shift+M; si cambia dalle impostazioni.
- **Impostazioni:** escono dal fianco della notch e si aprono in una finestra di vetro, che si può spostare. Avvio con Windows, lingua, modo di apertura, scorciatoie, avvisi e sezioni visibili. Si trovano anche scrivendo in Cerca.
- **Italiano e inglese:** la prima volta segue la lingua di Windows, poi si sceglie dalle impostazioni.
- **Goccia:** con tre attività insieme la meno importante si stacca a destra come una goccia, poi si riattacca. Una quarta va a sinistra.
- **Non disturba:** sparisce a schermo intero e, se è vuota, si assottiglia sulle finestre massimizzate.

![Una risposta nella chat](docs/chat.png)

![La finestra delle impostazioni](docs/settings.png)

## Uso

Passa il mouse sulla notch per aprirla, oppure fai clic. Clic destro sulla notch (o sull'icona vicino all'orologio) per aprire le impostazioni o uscire.

Si apre la sezione di ciò che la notch sta mostrando in quel punto.

| Tasti | Cosa fanno |
|---|---|
| Alt+Spazio | Cerca. Frecce e Invio per aprire, Ctrl+Invio per vedere la cartella, Ctrl+C per copiare il file, Esc per chiudere |
| Ctrl due volte | AI sul testo selezionato. Frecce e Invio per scegliere, Esc per chiudere |
| Ctrl+Alt+A | Chat con l'AI. Invio per chiedere, Ctrl+N per ricominciare, Esc per chiudere |
| Ctrl+Alt+S | Foto di un'area; se sta registrando, ferma il video |
| Ctrl+Alt+T | Copia il testo di un'area |
| Ctrl+Alt+M o Ctrl+Alt+N | Muto |

Se una combinazione è già di un altro programma, Droplet ne prende un'altra libera: quella in uso si legge nelle impostazioni.

Rotellina del mouse: da chiusa regola il volume, da aperta passa da una sezione all'altra. Un clic sull'icona al centro le mostra tutte.

Nel ripiano: doppio clic apre un file, clic centrale lo toglie.

## AI e privacy

- Domande e testi vanno solo al servizio che hai scelto, e solo quando premi Invio o un'azione. Con un modello sul PC domande e testi non escono.
- Quando chiedi di lavorare su dei file, il loro nome e il contenuto che serve vanno allo stesso servizio. Con un modello sul PC restano sul PC.
- Mentre ti guida, a ogni passo Droplet manda al servizio scelto una foto dello schermo principale e l'elenco dei pulsanti che si vedono. Se riconosce un campo password si ferma e non manda nulla finché non sei entrato. Altri dati riservati non li riconosce: chiudili prima.
- Il meteo e gli orari chiedono i dati a Open-Meteo, che riceve il nome della città. I cambi arrivano da Frankfurter (Banca Centrale Europea), che riceve solo le due valute.
- Per creare la chiave di Google, Droplet riconosce i pulsanti della pagina dal loro nome, senza AI e senza foto. La pagina di accesso non la guarda.
- Una volta al giorno chiede a GitHub qual è l'ultima versione, senza mandare nulla su di te. Si spegne dalle impostazioni.
- Le chiavi sono cifrate da Windows in `ai.dat`, leggibili solo dal tuo account su questo PC. L'uso si paga al servizio, con i suoi prezzi.
- Se non si capisce di chi è una chiave, Droplet te lo chiede: non la prova mai su più servizi.
- Per riconoscere Ctrl premuto due volte Droplet guarda solo quale tasto è, e non registra nulla. Si spegne dalle impostazioni.

## Compilazione

Non serve installare nulla: si usa il compilatore C# incluso in Windows. Chiudi la notch se è aperta, poi:

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

Viene creato `Droplet.exe`.

## Controlli automatici

```powershell
mkdir prova
.\Droplet.exe --test "$PWD\prova"
```

In poco più di 30 secondi la cartella contiene `esito.txt` e un'immagine per ogni stato. Così si provano le sezioni di base. Con un numero in fondo si provano le altre: 5 e 6 la cattura, 7 appunti, testo e download, 8 musica e aperture, 9 la ricerca, 10 la chat, 11 gli agenti, 12 il selettore del modello, 13 e 15 l'AI sul testo, 14 la sostituzione in una finestra vera, 16 l'avviso, 17 ritagli, JPG e contagocce, 18 le azioni della chat, 20 il meteo, 21 le schede, 22 la luce della musica, 23 il vetro, 24 le domande sullo schermo, 25 e 26 le gocce, 27 i ritocchi della 0.5.1, 29 l'inglese (con `DROPLET_LINGUA=en`), 30 la finestra delle impostazioni. Le prove 23, 25, 27 e 30 vogliono un'immagine di sfondo, scritta in `DROPLET_SFONDO`. La 19 usa un modello vero in LM Studio, scritto in `DROPLET_VERO`. Le prove 10, 13, 14, 15, 17, 18, 24, 25, 26, 27 e 29 vogliono dei servizi AI finti, all'indirizzo scritto in `DROPLET_FINTI`: senza, la 10 è ridotta e le altre si saltano.

## File

| File | Contenuto |
|---|---|
| `Droplet.xaml` | Aspetto: layout, icone, pulsanti |
| `Droplet.cs` | Comportamento: animazioni, musica, ripiano, timer |
| `CapturePage.cs`, `ScreenCapture.cs` | Sezione Cattura; copia dello schermo e registrazione video |
| `ClipboardAndDownloads.cs`, `DownloadProgress.cs` | Appunti, testo dallo schermo, download, app che sta suonando |
| `Search.cs`, `FileIndex.cs` | Barra di ricerca e indice dei file |
| `AiClient.cs`, `ChatPanel.cs`, `ModelPicker.cs` | Servizi AI e chiavi, chat, scelta del modello |
| `ChatTools.cs`, `LaunchActions.cs`, `FolderActions.cs`, `ActionResults.cs` | Cosa può fare la chat: file, app, siti, cartelle, conferme e annulla |
| `DocumentReader.cs`, `DocumentWriter.cs`, `ImageConverter.cs` | Lettura dei documenti; PDF e tabelle Excel; foto in JPG |
| `CardTools.cs`, `AnswerCards.cs`, `QrCode.cs`, `Weather.cs` | Schede della chat, codici QR e meteo |
| `ScreenQuestions.cs`, `ColorPicker.cs` | Domande su un ritaglio dello schermo; contagocce |
| `MusicGlow.cs`, `MusicWave.cs`, `Transitions.cs`, `SelectionHint.cs` | Luce e onda della musica, transizioni, avviso |
| `TextEditing.cs`, `DoubleCtrlHotkey.cs` | AI sul testo selezionato; Ctrl premuto due volte |
| `AgentMonitor.cs` | Stato di Claude Code e Codex |
| `Settings.cs`, `SettingsWindow.cs` | Quali impostazioni ci sono e griglia delle sezioni; la finestra che le mostra |
| `Language.cs` | Italiano e inglese |
| `FloatingIsland.cs`, `Mascot.cs` | La notch che si stacca dal bordo; la mascotte |
| `TextGlow.cs`, `LetterGlow.hlsl` | La luce sulle lettere mentre l'AI lavora |
| `GlassEffect.cs`, `GlassEffect.hlsl` | Vetro: lettura dello sfondo ed effetto per la scheda video |
| `GlassDrop.cs` | La goccia che si stacca: movimento, trascinamento, tocco |
| `FloatingSnippet.cs`, `InlineAnswer.cs`, `FileSuggestions.cs`, `ScreenGuide.cs` | Ritaglio a galla, risposta accanto al testo, file pronto, guida |
| `ScreenReader.cs` | Cosa c'è sullo schermo e dove |
| `QuickCommands.cs`, `PinnedClips.cs`, `Habits.cs`, `AppVolume.cs` | Timer e appunti da Cerca; appunti fissati; abitudini; volume della sola app che suona |
| `KeyGuide.cs` | La guida fissa per creare la chiave di Google |
| `Onboarding.cs`, `InstallerCommands.cs` | Giro del primo avvio; ordini dell'installer |
| `UpdateCheck.cs`, `WhatsNew.cs` | Avviso di una nuova versione e novità dopo l'aggiornamento |
| `*Tests.cs`, `TestApp.ps1` | Controlli automatici |
| `build.ps1`, `compile-shader.py` | Compilazione del programma e del vetro |
| `installer.ps1` | Crea `Droplet.msi` da `Droplet.exe` |
| `make-icon.ps1` | Ricrea `Droplet.ico` e `logo.png` dal logo in `Droplet.xaml` |

## Colori

| Nome | Codice | Significato |
|---|---|---|
| Nero | `#000000` | La base |
| Laguna | `#4DE8C2` | Il marchio, ciò che è selezionato o acceso |
| Ambra | `#FFB340` | Il tempo che scorre |
| Corallo | `#FF6B5E` | Attenzione: microfono muto, registrazione in corso |

## Aggiungere una sezione

In `Droplet.xaml` crea il pulsante `TabNome` e la griglia `PageNome`, poi aggiungi `"Nome"` ad `AllPages` in `Droplet.cs`. Le sezioni scorrono, quindi la notch non cambia misura.

## Limiti attuali

- Funziona solo sul monitor principale.
- La percentuale dei download si conosce con Chrome e gli altri browser della stessa famiglia; con le altre app si vede quanto è arrivato.
- La barra Cerca guarda i nomi, non il testo dentro i documenti (quello lo cerca la chat), e salta i file interni di Windows e dei programmi.
- Non tutti i programmi dicono dove si trova il testo selezionato: in quel caso la risposta scende vicino al mouse.
- L'AI sul testo non funziona nelle app aperte come amministratore.
- I giochi a schermo intero esclusivo possono risultare neri nelle catture.
- L'avvio con Windows è spento: si attiva dalle impostazioni.
