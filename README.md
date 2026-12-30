# Droplet

Una notch per Windows 11, nera e animata, in alto al centro dello schermo.

## Funzioni

- **Musica:** copertina, avanzamento e controlli del brano o video in riproduzione.
- **Ripiano file:** trascina i file sulla notch e riprendili da un'altra finestra. Vengono copiati, l'originale non si sposta.
- **Timer:** 1, 5, 10, 25 o 45 minuti, con pausa e +1 minuto.
- **Non disturba:** sparisce a schermo intero e, se è vuota, si assottiglia sulle finestre massimizzate.

## Uso

Passa il mouse sulla notch per aprirla, oppure fai clic. Clic destro sulla notch (o sull'icona vicino all'orologio) per le opzioni e per uscire.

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

Dopo circa 15 secondi la cartella contiene `esito.txt` e un'immagine per ogni stato.

## File

| File | Contenuto |
|---|---|
| `Droplet.xaml` | Aspetto: layout, icone, pulsanti |
| `Droplet.cs` | Comportamento: animazioni, musica, ripiano, timer |
| `build.ps1` | Compilazione |

## Limiti attuali

- Funziona solo sul monitor principale.
- Il ripiano si svuota alla chiusura.
- Non si avvia insieme a Windows.
