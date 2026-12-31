<img src="logo.png" width="96" alt="Logo di Droplet">

# Droplet

Una notch per Windows 11, nera e animata, in alto al centro dello schermo.

## Funzioni

- **Musica:** copertina, avanzamento e controlli del brano o video in riproduzione.
- **Ripiano file:** trascina i file sulla notch e riprendili da un'altra finestra. Vengono copiati, l'originale non si sposta.
- **Timer:** da 1 a 180 minuti con un righello da trascinare. Il riquadro si svuota man mano che il tempo passa.
- **Controlli:** volume, microfoni muti per tutti i programmi (anche con una scorciatoia) e schermo sempre acceso.
- **Avviso "Sei muto":** resta visibile per tutto il tempo in cui il microfono di Windows è muto, anche a schermo intero. Il muto interno di Discord o Teams non si vede: usa la scorciatoia di Droplet, che vale per tutti. Droplet sceglie la prima libera tra Ctrl+Alt+M, Ctrl+Alt+N e Ctrl+Shift+M; si cambia dalle impostazioni.
- **Impostazioni:** avvio con Windows, modo di apertura, comportamento sulle finestre grandi, scorciatoia, avvisi e sezioni visibili.
- **Goccia:** con tre attività insieme la meno importante si stacca a destra come una goccia, poi si riattacca. Una quarta va a sinistra.
- **Non disturba:** sparisce a schermo intero e, se è vuota, si assottiglia sulle finestre massimizzate.

## Uso

Passa il mouse sulla notch per aprirla, oppure fai clic. Clic destro sulla notch (o sull'icona vicino all'orologio) per aprire le impostazioni o uscire.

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

Dopo circa 25 secondi la cartella contiene `esito.txt` e un'immagine per ogni stato.

## File

| File | Contenuto |
|---|---|
| `Droplet.xaml` | Aspetto: layout, icone, pulsanti |
| `Droplet.cs` | Comportamento: animazioni, musica, ripiano, timer |
| `build.ps1` | Compilazione |
| `icona.ps1` | Ricrea `Droplet.ico` e `logo.png` dal logo in `Droplet.xaml` |

## Colori

| Nome | Codice | Significato |
|---|---|---|
| Nero | `#000000` | La base |
| Laguna | `#4DE8C2` | Il marchio, ciò che è selezionato o acceso |
| Ambra | `#FFB340` | Il tempo che scorre |
| Corallo | `#FF6B5E` | Attenzione: microfono muto |

## Aggiungere una sezione

In `Droplet.xaml` crea il pulsante `TabNome` e la griglia `PageNome`, poi aggiungi `"Nome"` ad `AllPages` in `Droplet.cs`. Le sezioni scorrono, quindi la notch non cambia misura.

## Limiti attuali

- Funziona solo sul monitor principale.
- L'avvio con Windows è spento: si attiva dalle impostazioni.
