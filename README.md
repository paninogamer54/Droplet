<img src="logo.png" width="96" alt="Logo di Droplet">

# Droplet

Una notch per Windows 11, nera e animata, in alto al centro dello schermo.

Versione attuale: **0.2.0**. Cosa cambia in ogni versione: [NOVITA.md](NOVITA.md).

## Funzioni

- **Musica:** copertina, avanzamento e controlli del brano o video in riproduzione. Sparisce se hai già davanti l'app che suona.
- **Cerca:** Alt+Spazio, scrivi e i file compaiono a ogni lettera. Usa un indice suo dei nomi dei file, tenuto solo in memoria: non passa dalla ricerca di Windows. Perdona gli errori di battitura e trova anche le app.
- **Cattura:** foto, video (MP4 con l'audio del PC) e testo di tutto lo schermo, di una finestra o di un'area. La notch non compare nelle catture. Il testo viene letto sul PC e nessuna immagine viene salvata.
- **Appunti:** le ultime 20 cose copiate, un clic e si incollano. Restano solo in memoria; ciò che i gestori di password segnano come riservato non viene ricordato.
- **Download:** avanzamento nella notch. A download finito il file va nel ripiano per un'ora; per i programmi e i file oltre 1 GB arriva solo l'avviso.
- **Ripiano file:** trascina i file sulla notch e riprendili da un'altra finestra. Vengono copiati, l'originale non si sposta.
- **Timer:** da 1 a 180 minuti con un righello da trascinare. Il riquadro si svuota man mano che il tempo passa.
- **Controlli:** volume, cambio dell'uscita audio con un clic, microfoni muti per tutti i programmi (anche con una scorciatoia) e schermo sempre acceso.
- **Avviso "Sei muto":** resta visibile per tutto il tempo in cui il microfono di Windows è muto, anche a schermo intero. Il muto interno di Discord o Teams non si vede: usa la scorciatoia di Droplet, che vale per tutti. Droplet sceglie la prima libera tra Ctrl+Alt+M, Ctrl+Alt+N e Ctrl+Shift+M; si cambia dalle impostazioni.
- **Impostazioni:** avvio con Windows, modo di apertura, comportamento sulle finestre grandi, scorciatoia, avvisi e sezioni visibili.
- **Goccia:** con tre attività insieme la meno importante si stacca a destra come una goccia, poi si riattacca. Una quarta va a sinistra.
- **Non disturba:** sparisce a schermo intero e, se è vuota, si assottiglia sulle finestre massimizzate.

## Uso

Passa il mouse sulla notch per aprirla, oppure fai clic. Clic destro sulla notch (o sull'icona vicino all'orologio) per aprire le impostazioni o uscire.

Si apre la sezione di ciò che la notch sta mostrando in quel punto.

| Tasti | Cosa fanno |
|---|---|
| Alt+Spazio | Cerca. Frecce e Invio per aprire, Ctrl+Invio per vedere la cartella, Ctrl+C per copiare il file, Esc per chiudere |
| Ctrl+Alt+S | Foto di un'area; se sta registrando, ferma il video |
| Ctrl+Alt+T | Copia il testo di un'area |
| Ctrl+Alt+M o Ctrl+Alt+N | Muto |

Se una combinazione è già di un altro programma, Droplet ne prende un'altra libera: quella in uso si legge nelle impostazioni.

Rotellina del mouse: da chiusa regola il volume, da aperta passa da una sezione all'altra.

Nel ripiano: doppio clic apre un file, clic centrale lo toglie.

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

In poco più di 30 secondi la cartella contiene `esito.txt` e un'immagine per ogni stato. Così si provano le sezioni di base. Con un numero in fondo si provano le altre: 5 e 6 la cattura, 7 appunti, testo e download, 8 musica e aperture, 9 la ricerca.

## File

| File | Contenuto |
|---|---|
| `Droplet.xaml` | Aspetto: layout, icone, pulsanti |
| `Droplet.cs` | Comportamento: animazioni, musica, ripiano, timer |
| `Sezione.cs`, `Cattura.cs` | Sezione Cattura; copia dello schermo e registrazione video |
| `Extra.cs`, `Avanzamento.cs` | Appunti, testo dallo schermo, download, app che sta suonando |
| `Cerca.cs`, `Indice.cs` | Barra di ricerca e indice dei file |
| `Prove.cs` | Controlli automatici |
| `build.ps1` | Compilazione |
| `icona.ps1` | Ricrea `Droplet.ico` e `logo.png` dal logo in `Droplet.xaml` |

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
- La ricerca guarda i nomi, non il testo dentro i documenti, e salta i file interni di Windows e dei programmi.
- I giochi a schermo intero esclusivo possono risultare neri nelle catture.
- L'avvio con Windows è spento: si attiva dalle impostazioni.
