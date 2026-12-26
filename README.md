# Klar 1.1.0 – Windows-App

Ein persönlicher Windows-Arbeitsraum für Notizen, Kalender, Aufgaben, Projekte und Dateien.  
Dieses Release enthält die installierbare Windows-App mit automatischer Update-Prüfung über GitHub. Die übrigen App-Funktionen bleiben unverändert.

[Installer herunterladen](https://github.com/SadBoy17590274/klar-windows/releases/download/v1.1.0/Klar-Setup-1.1.0-win-x64.exe) · [Portables ZIP](https://github.com/SadBoy17590274/klar-windows/releases/download/v1.1.0/Klar-Portable-1.1.0-win-x64.zip) · [Prüfsummen](https://github.com/SadBoy17590274/klar-windows/releases/download/v1.1.0/SHA256SUMS.txt) · [Download-Seite](https://sadboy17590274.github.io/klar-windows/) · [Quellcode auf GitHub](https://github.com/SadBoy17590274/klar-windows)

![Heute im Dunkelmodus](docs/screenshots/01-heute-dunkel.webp)

## Installation

1. Auf der [Download-Seite](https://sadboy17590274.github.io/klar-windows/) oder im [Release v1.1.0](https://github.com/SadBoy17590274/klar-windows/releases/tag/v1.1.0) den Installer **`Klar-Setup-1.1.0-win-x64.exe`** herunterladen.
2. Den Installer ausführen. Die Installation erfolgt **pro Benutzer ohne Administratorrechte**; eine Startmenü-Verknüpfung wird angelegt, die Desktop-Verknüpfung ist optional.
3. Klar anschließend über das Startmenü, die Desktop-Verknüpfung oder die Windows-Suche starten.

**Systemvoraussetzungen:** Windows 10 (Version 1809 oder neuer) bzw. Windows 11, 64 Bit. Die .NET-Laufzeit ist im Paket enthalten und muss nicht separat installiert werden.

**SmartScreen-Hinweis:** Der Installer ist nicht code-signiert. Windows SmartScreen kann deshalb beim ersten Start warnen: **„Weitere Informationen“ → „Trotzdem ausführen“**.

**Portable Nutzung:** Das [portable ZIP](https://github.com/SadBoy17590274/klar-windows/releases/download/v1.1.0/Klar-Portable-1.1.0-win-x64.zip) herunterladen, entpacken und darin `KlarPrototype.exe` doppelklicken. Es wird nichts installiert.

**Deinstallation:** Windows-Einstellungen → Apps → Installierte Apps → **Klar** → Deinstallieren, oder im Startmenü **„Klar deinstallieren“** wählen.

**Prüfsummen:** Die [SHA256SUMS.txt](https://github.com/SadBoy17590274/klar-windows/releases/download/v1.1.0/SHA256SUMS.txt) enthält die SHA-256-Werte für Installer und portables ZIP. Prüfung unter PowerShell:

```powershell
Get-FileHash .\Klar-Setup-1.1.0-win-x64.exe -Algorithm SHA256
Get-FileHash .\Klar-Portable-1.1.0-win-x64.zip -Algorithm SHA256
```

Die lokale Download-Seite liegt unter `docs\index.html`. Im Entwicklungsordner liegen die Build-Artefakte unter `artifacts\` (nicht Teil des Git-Repositorys).

## Automatische Updates

Klar prüft beim Start automatisch das neueste stabile GitHub-Release. Unter **Einstellungen → Allgemein → Nach Updates suchen** lässt sich die Prüfung jederzeit manuell starten.

Ist eine neuere Version verfügbar, erscheint ein Dialog mit Versionsnummer und Release-Hinweisen. **Erst nach Klick auf „Jetzt aktualisieren“** wird der Installer von GitHub geladen. Klar prüft dabei:

- Die Download-Adressen stammen ausschließlich von `https://github.com/SadBoy17590274/klar-windows/releases/download/…`.
- Der Installer wird gegen `SHA256SUMS.txt` und – falls von GitHub geliefert – gegen den Asset-Digest der Release-API geprüft.
- Nur bei gültiger Prüfsumme wird der Installer gestartet. Bei einem Fehler bleibt die installierte Version unverändert.

Die App schließt sich anschließend, der Per-User-Installer wird still ausgeführt und Klar startet danach mit der neuen Version neu. Der Installer ersetzt lediglich die Programmdateien; der Datenordner `%LOCALAPPDATA%\Klar` wird dabei nicht gelöscht. Bei portabler Nutzung wird beim Update der Per-User-Installer ausgeführt; danach läuft Klar aus dem Installationsordner.

Die Pakete sind weiterhin nicht code-signiert. Der Updater schützt die automatische Installation über HTTPS, feste GitHub-Release-URLs und die SHA-256-Prüfung. Beim erstmaligen manuellen Download kann Windows SmartScreen warnen.

**Aus dem Quellcode starten:**

```powershell
dotnet run -c Release
```

Voraussetzung: Windows 10/11 und das .NET 10 SDK. Es werden keine NuGet-Pakete von Drittanbietern benötigt.

## Was die App kann

| Bereich | Vorhandener Funktionsumfang |
|---|---|
| **Heute** | Sechs gleich große Karten: nächster Termin, Tagesablauf, fällige Aufgaben, drei angepinnte Notizen. Aufgaben lassen sich abhaken; Fortschritt und Sidebar-Zähler reagieren. |
| **Kalender** | Monatsansicht mit Beispielterminen, Tagesauswahl, Vor-/Zurückblättern mit gerichteter Animation, „Heute“, Wochenbeginn Montag/Sonntag. Klick auf einen Termin öffnet den Bearbeiten-Dialog. |
| **Notizen** | Sechs Karten, angepinnte Notizen erscheinen auch unter „Heute“. Karten öffnen den Editor; neue Notiz über „+ Neue Notiz“. |
| **Tasks** | Sechs Aufgaben mit Abhaken, fliegendem Häkchen, Fortschrittsanzeige und Lösch-Dialogvorschau. |
| **Projekte** | Sechs Projektkarten mit Status, Beschreibung, Fortschrittsbalken und nächstem Schritt. |
| **Dateien** | Vier Beispielordner in der Sidebar; jeder Ordner öffnet eine eigene Kartenansicht mit sechs Beispieldateien. |
| **Suche** | Lupe oben in der Sidebar öffnet die Suche animiert. In der breiten Sidebar klappt sie inline auf, in der schmalen Sidebar als schwebendes Feld. Sie findet Beispieldaten aus allen Bereichen; ein Klick außerhalb oder `Esc` schließt sie. |
| **Einstellungen** | Die normale Sidebar blendet aus und eine schmalere Kategorieleiste mit Darstellung, Allgemein, Kalender, Daten und Zurück-Pfeil kommt. |
| **Darstellung** | Hell/Dunkel wird sofort auf die ganze App angewandt. Animationen, Hinweise und Wochenbeginn sind interaktiv (nur für die laufende Sitzung). |
| **Daten** | Übersicht und „Daten zurücksetzen“ als Dialogvorschau – in diesem Stand wird nichts gelöscht. |
| **Updates** | Prüft beim Start und auf Wunsch auf GitHub nach einer neuen Version. Nach Bestätigung wird der Installer geladen, per SHA-256 geprüft und installiert; danach startet Klar neu. |
| **Fenster** | Eigene Minimieren-, Maximieren- und Schließen-Schaltflächen; Maximieren bleibt innerhalb der Taskleiste. Ziehen an der oberen freien Fläche verschiebt das Fenster. |

### Tastenkürzel

| Kürzel | Wirkung |
|---|---|
| `Strg + 1` … `Strg + 5` | Heute, Kalender, Notizen, Tasks, Projekte |
| `Strg + F` | Suche öffnen |
| `Strg + B` | Sidebar ein-/ausklappen |
| `Strg + Umschalt + L` | Hell/Dunkel umschalten |
| `Esc` | Suche oder Dialog schließen |

## Galerie

### Dunkelmodus

| Kalender | Notizen |
|---|---|
| ![Kalender dunkel](docs/screenshots/02-kalender-dunkel.webp) | ![Notizen dunkel](docs/screenshots/03-notizen-dunkel.webp) |

| Tasks | Projekte |
|---|---|
| ![Tasks dunkel](docs/screenshots/04-tasks-dunkel.webp) | ![Projekte dunkel](docs/screenshots/05-projekte-dunkel.webp) |

| Dateien | Einstellungen · Darstellung |
|---|---|
| ![Dateien dunkel](docs/screenshots/06-dateien-dunkel.webp) | ![Einstellungen dunkel](docs/screenshots/07-einstellungen-dunkel.webp) |

![Einstellungen Daten dunkel](docs/screenshots/08-daten-dunkel.webp)

### Hellmodus, Suche und Details

| Einstellungen hell | Heute hell |
|---|---|
| ![Einstellungen hell](docs/screenshots/09-einstellungen-hell.webp) | ![Heute hell](docs/screenshots/10-heute-hell.webp) |

| Kalender hell | Suche |
|---|---|
| ![Kalender hell](docs/screenshots/11-kalender-hell.webp) | ![Suche](docs/screenshots/12-suche.webp) |

| Notiz-Dialog | Komprimierte Sidebar |
|---|---|
| ![Notizdialog](docs/screenshots/13-notizdialog.webp) | ![Sidebar komprimiert](docs/screenshots/14-sidebar-komprimiert.webp) |

## Designsystem

- **Dunkelmodus:** tiefes Schwarz `#060606`, Sidebar `#0D0D0D`, Karten `#121212` – kein Blauschwarz.
- **Hellmodus:** warmes Papier `#F3F0EA` mit weißen Karten.
- **Karten:** überall gleicher Radius (24 px), gleicher Rahmen, gleicher Schatten, gleicher Innenabstand. Die zentralen Bereiche nutzen ein 3×2-Raster nahezu quadratischer Karten. Nur der Kalender ist ein klassisches Monatsraster.
- **Ein Akzentton, keine Verläufe:** Terrakotta-Orange `#D65A1E`. Alle Akzente – aktive Icons, gleitende Sidebar-Markierung, Zähler, Buttons, Terminpunkte, Heute-Kreis, Fortschrittsbalken, Schalter, ausgewählte Modus-Vorschau – beziehen sich auf dieselbe einfarbige Ressource `AccentBrush`. Dazu kommen ausschließlich neutrale Flächen: Schwarz, Anthrazit und warmes Papier.
- **Bewegung:** weich und kurz. Gestaffelte Karten, gleitende Indikatoren, gerichtetes Kalenderblättern, aufklappende Suche, sanfte Dialoge, Federn beim Abhaken, leichte Drehung von Plus und Zahnrad, Hover-Skalierung. Die Einstellung „Animationen“ schaltet die großen Übergänge ab; einzelne Hover-Mikroanimationen sind fest im App-Styling.

## Projektstruktur

| Pfad | Inhalt |
|---|---|
| `MainWindow.xaml` / `.cs` | Fensterrahmen, Sidebar, Suche, Dialoge, Animationen, Navigation |
| `Views/` | Heute, Kalender, Notizen, Tasks, Projekte, Dateien, Einstellungen |
| `Controls/` | Wiederverwendbare Karten, PageHeader, IconView, ToggleSwitch, Motion-Helfer |
| `Styles/` | Theme-Farben, Icon-Pfade, Button-/Karten-/Eingabestile |
| `Models/DemoData.cs` | Alle Beispieldaten der App (dynamisch relativ zum heutigen Datum) |
| `Models/AppState.cs` | Flüchtiger Sitzungszustand – wird absichtlich noch nicht gespeichert |
| `docs/screenshots/` | Die Aufnahmen in diesem Dokument |
| `installer/Klar.iss` | Inno-Setup-Skript für den Per-User-Installer |
| `.github/workflows/release.yml` | Automatisierter Build, Installer, ZIP, Prüfsummen und GitHub Release |

## Hinweis zum Funktionsumfang

- **Keine Speicherung:** Alle Daten und Einstellungen leben nur im Arbeitsspeicher und sind nach dem Schließen zurückgesetzt. Es wird nichts in `%LOCALAPPDATA%` oder sonst wo geschrieben.
- **Kein echtes Anlegen, Bearbeiten oder Löschen:** Formulare und Bestätigungsdialoge sind vollständig gestaltet, zeigen beim Absenden aber einen Hinweis. Lediglich das Abhaken von Beispielaufgaben und die Themen-/Ansichtsumschaltung wirken in der laufenden Sitzung.
- **Suche, Dateien, Hinweise:** Die Suche filtert ausschließlich die Beispieldaten. Dateien werden nur als Karten dargestellt, nicht geöffnet. Erinnerungen und Feiertage sind noch reine Einstellungsvorschauen.
- **Keine Code-Signatur:** Die Pakete sind nicht signiert; beim manuellen Erst-Download kann Windows SmartScreen warnen. Automatische Updates werden per SHA-256 geprüft.

## Release-Build & Automatisierung

Der Workflow `.github/workflows/release.yml` läuft auf `windows-latest` und wird durch einen Tag `v*` oder manuell per `workflow_dispatch` ausgelöst:

1. Abhängigkeiten wiederherstellen und die vorhandenen Updater-Tests unter `tests/KlarUpdater.Tests` ausführen.
2. Die App für `win-x64` bauen und selbstständig veröffentlichen (`--self-contained true`; die .NET-Laufzeit ist enthalten).
3. Mit Inno Setup `Klar-Setup-<Version>-win-x64.exe` für die Per-User-Installation bauen und `Klar-Portable-<Version>-win-x64.zip` erstellen.
4. `SHA256SUMS.txt` erzeugen und die Prüfsummen verifizieren.
5. Installer, ZIP und Prüfsummen als Workflow-Artefakte und öffentliches GitHub Release veröffentlichen.

Die Anwendung ist bewusst **nicht single-file** verpackt: Das selbstständige Ordner-Paket ist zuverlässiger für WPF und wird vom Inno-Setup-Installer sowie vom portablen ZIP verwendet.

Der CI-Workflow `.github/workflows/ci.yml` prüft Pushes und Pull Requests auf `main` mit denselben Updater-Tests und einem Release-Build.
