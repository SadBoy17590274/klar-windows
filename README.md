# Klar 1.16.0 – Windows-App

Ein persönlicher Windows-Arbeitsraum für Notizen, Kalender, Aufgaben, Projekte und Dateien.  
Alle Einträge, Einstellungen und importierten Dateien werden automatisch lokal auf dem PC gespeichert. Die Navigation liegt in einer festen linken Seitenleiste, die sich einklappen lässt; oben im Hauptfenster stehen nur die zentrale Suche und die Hauptaktion. Beim ersten Start führt eine kurze Willkommensführung durch die wichtigsten Funktionen und die lokale Speicherung.

> **Bestehende Installation aktualisieren:** Wer Klar bereits installiert hat, muss nichts neu herunterladen oder neu installieren. Klar findet das neue Release automatisch beim Start oder über **Einstellungen → Allgemein → Nach Updates suchen** und installiert es nach Klick auf **„Jetzt aktualisieren“**.

[Installer herunterladen](https://github.com/SadBoy17590274/klar-windows/releases/download/v1.16.0/Klar-Setup-1.16.0-win-x64.exe) · [Portables ZIP](https://github.com/SadBoy17590274/klar-windows/releases/download/v1.16.0/Klar-Portable-1.16.0-win-x64.zip) · [Prüfsummen](https://github.com/SadBoy17590274/klar-windows/releases/download/v1.16.0/SHA256SUMS.txt) · [Download-Seite](https://sadboy17590274.github.io/klar-windows/) · [Quellcode auf GitHub](https://github.com/SadBoy17590274/klar-windows)

![Heute im Dunkelmodus](docs/screenshots/01-heute-dunkel.webp)

## Installation

1. Auf der [Download-Seite](https://sadboy17590274.github.io/klar-windows/) oder im [Release v1.16.0](https://github.com/SadBoy17590274/klar-windows/releases/tag/v1.16.0) den Installer **`Klar-Setup-1.16.0-win-x64.exe`** herunterladen.
2. Den Installer ausführen. Die Installation erfolgt **pro Benutzer ohne Administratorrechte**; eine Startmenü-Verknüpfung wird angelegt, die Desktop-Verknüpfung ist optional.
3. Klar anschließend über das Startmenü, die Desktop-Verknüpfung oder die Windows-Suche starten.

**Systemvoraussetzungen:** Windows 10 (Version 1809 oder neuer) bzw. Windows 11, 64 Bit. Die .NET-Laufzeit ist im Paket enthalten und muss nicht separat installiert werden.

**SmartScreen-Hinweis:** Der Installer ist nicht code-signiert. Windows SmartScreen kann deshalb beim ersten Start warnen: **„Weitere Informationen“ → „Trotzdem ausführen“**.

**Portable Nutzung:** Das [portable ZIP](https://github.com/SadBoy17590274/klar-windows/releases/download/v1.16.0/Klar-Portable-1.16.0-win-x64.zip) herunterladen, entpacken und darin `KlarPrototype.exe` doppelklicken. Es wird nichts installiert.

**Deinstallation:** Windows-Einstellungen → Apps → Installierte Apps → **Klar** → Deinstallieren, oder im Startmenü **„Klar deinstallieren“** wählen.

**Prüfsummen:** Die [SHA256SUMS.txt](https://github.com/SadBoy17590274/klar-windows/releases/download/v1.16.0/SHA256SUMS.txt) enthält die SHA-256-Werte für Installer und portables ZIP. Prüfung unter PowerShell:

```powershell
Get-FileHash .\Klar-Setup-1.16.0-win-x64.exe -Algorithm SHA256
Get-FileHash .\Klar-Portable-1.16.0-win-x64.zip -Algorithm SHA256
```

Die lokale Download-Seite liegt unter `docs\index.html`. Im Entwicklungsordner liegen die Build-Artefakte unter `artifacts\` (nicht Teil des Git-Repositorys).

## Automatische Updates

Klar prüft beim Start automatisch das neueste stabile GitHub-Release. Unter **Einstellungen → Allgemein → Nach Updates suchen** lässt sich die Prüfung jederzeit manuell starten.

Eine bestehende Installation – zum Beispiel v1.3.0 – wird direkt in Klar aktualisiert. Ein neuer manueller Download oder eine Neuinstallation ist nicht nötig; der bisherige Datenordner bleibt erhalten.

Die normale GitHub-API ist für nicht angemeldete Abfragen auf **60 Anfragen pro Stunde und IP-Adresse** begrenzt. Ist dieses Kontingent erschöpft, weicht Klar automatisch auf die direkt von GitHub bereitgestellten Release-Dateien (`releases/latest/download/SHA256SUMS.txt`) aus und ermittelt daraus Version, Installer und SHA-256-Prüfsumme. Die Update-Prüfung bleibt dadurch funktionsfähig, ohne ein persönliches GitHub-Token in der App zu speichern.

Ist eine neuere Version verfügbar, erscheint ein Dialog mit Versionsnummer und Release-Hinweisen. **Erst nach Klick auf „Jetzt aktualisieren“** wird der Installer von GitHub geladen. Klar prüft dabei:

- Die Download-Adressen stammen ausschließlich von `https://github.com/SadBoy17590274/klar-windows/releases/download/…`.
- Der Installer wird gegen `SHA256SUMS.txt` und – falls von GitHub geliefert – gegen den Asset-Digest der Release-API geprüft.
- Nur bei gültiger Prüfsumme wird der Installer gestartet. Bei einem Fehler bleibt die installierte Version unverändert.

Die App schließt sich anschließend, der Per-User-Installer wird still ausgeführt und Klar startet danach mit der neuen Version neu. Der Installer ersetzt lediglich die Programmdateien; der Datenordner `%LOCALAPPDATA%\Klar` wird dabei nicht gelöscht. Bei portabler Nutzung wird beim Update der Per-User-Installer ausgeführt; danach läuft Klar aus dem Installationsordner.

Die Pakete sind weiterhin nicht code-signiert. Der Updater schützt die automatische Installation über HTTPS, feste GitHub-Release-URLs und die SHA-256-Prüfung. Beim erstmaligen manuellen Download kann Windows SmartScreen warnen.

## Erster Start und lokale Speicherung

Beim ersten Start (und nach einem Reset) erscheint die **Willkommensführung**. Sie besteht aus vier Schritten:

1. **Willkommen** – was Klar ist.
2. **So geht's** – Einträge anlegen, Karten öffnen, Aufgaben abhaken, suchen und Einstellungen finden.
3. **Deine Daten** – wo und wie lokal gespeichert wird.
4. **Fertig** – mit „Los geht's“ öffnet sich der Arbeitsraum.

Die Führung wird mit **Weiter**, **Zurück** und am Ende **Los geht's** durchgeklickt. Erst nach dem letzten Klick ist der Arbeitsraum freigeschaltet. Wird das Fenster vorher geschlossen, erscheint die Führung beim nächsten Start erneut.

Der gesamte Arbeitsraum wird als JSON-Datei unter `%LOCALAPPDATA%\Klar\Daten\klar.json` gespeichert. Importierte Dateien liegen unter `%LOCALAPPDATA%\Klar\Daten\Dateien`. Klar schreibt bei jeder Änderung sofort lokal; es gibt keine Cloud und kein Konto.

- **Automatisch gespeichert:** Notizen, Termine, Aufgaben, Projekte, Dateien sowie Einstellungen bleiben nach dem Schließen und erneuten Öffnen erhalten.
- **Sicherung:** Vor jedem Speichern wird die vorherige Fassung als `klar.json.bak` abgelegt. Ist die Hauptdatei beschädigt, lädt Klar die Sicherung und bewahrt die beschädigte Datei zur Untersuchung auf.
- **Zurücksetzen:** Unter **Einstellungen → Daten → Daten zurücksetzen** werden alle Einträge, importierten Dateien und Einstellungen endgültig gelöscht. Danach startet die Willkommensführung erneut.

**Aus dem Quellcode starten:**

```powershell
dotnet run -c Release
```

Voraussetzung: Windows 10/11 und das .NET 10 SDK. Es werden keine NuGet-Pakete von Drittanbietern benötigt.

## Was die App kann

| Bereich | Vorhandener Funktionsumfang |
|---|---|
| **Willkommensführung** | Vier klickbare Schritte beim ersten Start und nach jedem Reset; der Abschluss wird gespeichert. |
| **Linke Seitenleiste** | Feste Navigation mit fünf Bereichen (Notizen, Kalender, Aufgaben, Projekte, Dateien) und weißen Zählern. Notizen ist die erste und bevorzugte Startansicht. Einstellungen liegen ebenfalls in der Seitenleiste. Beim Öffnen der Einstellungen wird die normale App-Navigation vollständig ausgeblendet und durch die vier Einstellungsbereiche ersetzt. Über den Pfeil oder automatisch bei schmalen Fenstern klappt sie auf eine kompakte Icon-Leiste ein; die Navigation beginnt direkt oben. |
| **Obere Aktionen** | Die breite obere Leiste ist entfernt. Im Hauptfenster bleiben oben nur die mittig zentrierte Suche und rechts die kontrastreiche Hauptaktion, die ihren Eintragstyp an den aktiven Bereich anpasst (Eintrag, Termin, Notiz, Aufgabe, Projekt oder Datei). Für die Fensterknöpfe bleibt oben rechts ausreichend Platz. |
| **Kalender** | Monatsansicht mit den gespeicherten Terminen, Tagesauswahl, Vor-/Zurückblättern, „Heute“ und Wochenbeginn Montag/Sonntag. Termine lassen sich anlegen, bearbeiten und löschen. |
| **Notizen** | Erste Ansicht in der Sidebar und standardmäßige Startansicht. Notizen anlegen, bearbeiten und löschen; angepinnte Notizen werden oben in der Liste einsortiert. In den Einstellungen kann alternativ der Kalender als Startansicht gewählt werden. |
| **Aufgaben** | Aufgaben anlegen, abhaken und löschen; Fortschrittsanzeige und Zähler in der Seitenleiste reagieren und der Status bleibt gespeichert. |
| **Projekte** | Projekte mit Status, Beschreibung, Fortschritt, Horizont und nächstem Schritt anlegen, bearbeiten und löschen. |
| **Dateien** | Eine flache Dateiliste ohne Ordnerverwaltung. Über „Datei“ oben rechts öffnet sich der Datei-Manager von Windows; die ausgewählte Datei wird in den lokalen Datenordner kopiert und kann anschließend mit dem Standardprogramm geöffnet werden. Dateien aus älteren Versionen bleiben erhalten und erscheinen ebenfalls in der gemeinsamen Liste. |
| **Suche** | Die Suchleiste sitzt mittig oben im Hauptfenster und durchsucht die lokal gespeicherten Termine, Notizen, Aufgaben, Projekte und Dateien. Ergebnisse erscheinen direkt darunter; `Strg + F` fokussiert die Suche, ein Klick außerhalb oder `Esc` schließt sie. |
| **Einstellungen** | Im Einstellungsmodus zeigt die linke Seitenleiste ausschließlich Darstellung, Allgemein, Kalender und Daten als Hauptnavigation. Die normale App-Navigation ist dann ausgeblendet. „Zurück zum Arbeitsraum“ steht unten in der Seitenleiste; auch `Esc` führt zurück. |
| **Darstellung** | Umschaltbar zwischen dunkelblauem Dark Mode und babyblauem Light Mode; Animationen, Hinweise und Wochenbeginn werden auf die ganze App angewandt und gespeichert. |
| **Daten** | Live-Übersicht über die gespeicherten Einträge und „Daten zurücksetzen“ mit Bestätigung; löscht Arbeitsraum, importierte Dateien und Einstellungen und startet die Willkommensführung neu. |
| **Updates** | Prüft beim Start und auf Wunsch auf GitHub nach einer neuen Version. Nach Bestätigung wird der Installer geladen, per SHA-256 geprüft und installiert; danach startet Klar neu. |
| **Fenster** | Beim ersten Start öffnet sich Klar maximiert. Danach stellt die App beim Start den zuletzt gespeicherten Zustand wieder her: maximiert oder mit der zuletzt verwendeten Größe und Position. Die Geometrie wird auf den sichtbaren Bildschirmbereich begrenzt; ein entferntes Zweitdisplay führt nicht zu einem unsichtbaren Fenster. Minimieren, Maximieren/Wiederherstellen und Schließen bleiben oben rechts; Ziehen an der freien oberen Fläche verschiebt das Fenster. |

### Tastenkürzel

| Kürzel | Wirkung |
|---|---|
| `Strg + 1` … `Strg + 5` | Notizen, Kalender, Aufgaben, Projekte, Dateien |
| `Strg + F` | Suche oben im Hauptfenster fokussieren |
| `Esc` | Suche oder Dialog schließen; in den Einstellungen zurückgehen |

## Galerie

> Die Screenshots zeigen die Oberfläche früherer Versionen. Seit v1.16.0 kombiniert Klar die linke Seitenleiste mit einer reduzierten Kopfzeile aus Suche und Hauptaktion, einem wählbaren dunkelblauen Dark Mode und babyblauen Light Mode, hellen Buttons und dem App-Icon mit weißem Hintergrund und schwarzem K.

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

### Suche und Details (Aufnahmen früherer Versionen)

> Die folgenden hellen Aufnahmen zeigen frühere Hellmodus-Versionen. Der heutige Light Mode nutzt die neue Babyblau-Palette, während der Dark Mode durchgehend dunkelblau bleibt.

| Einstellungen hell | Heute hell |
|---|---|
| ![Einstellungen hell](docs/screenshots/09-einstellungen-hell.webp) | ![Heute hell](docs/screenshots/10-heute-hell.webp) |

| Kalender hell | Suche |
|---|---|
| ![Kalender hell](docs/screenshots/11-kalender-hell.webp) | ![Suche](docs/screenshots/12-suche.webp) |

| Notiz-Dialog | Komprimierte Sidebar (frühere Version) |
|---|---|
| ![Notizdialog](docs/screenshots/13-notizdialog.webp) | ![Sidebar komprimiert](docs/screenshots/14-sidebar-komprimiert.webp) |

## Designsystem

- **Dark Mode:** Der App-Hintergrund verläuft vertikal von `#0B1220` nach `#111C33`; die Sidebar ist transparent und zeigt denselben Verlauf. Karten nutzen `#182235`, sekundäre Flächen, Hover und Eingaben `#22304A`, feine Rahmen `#17FFFFFF` (Weiß mit 9 % Deckkraft) sowie einen weichen schwarzen Schatten. Text ist `#F1F5F9` (primär) bzw. `#94A3B8` (sekundär).
- **Light Mode:** Der App-Hintergrund verläuft von `#DCEEFF` nach `#EAF4FF`; die Sidebar bleibt transparent. Karten nutzen `#F3F6FA`, sekundäre Flächen, Hover und Eingaben `#E6ECF2`, helle Lichtkanten `#D9FFFFFF` (Weiß mit 85 % Deckkraft) und einen weichen schieferblauen Schatten auf Basis von `#0F172A`. Text ist `#0F172A` (primär) bzw. `#475569` (sekundär). Der zweistufige CSS-Kartenschatten ist im WPF-Effekt zu einem weichen Schatten aus 12 px Blur, 4 px Tiefe und 10 % Deckkraft zusammengefasst.
- **Abrundung und Tiefe (4-px-Raster):** `OverlayCornerRadius` mit **16 px** gilt für große Flächen: App-Fenster, Karten, Dialoge, Flyouts, Overlays, Popups und Tooltips. `ControlCornerRadius` mit **12 px** gilt für kleine Elemente und alle Ebenen innerhalb einer Karte: Buttons, Eingabefelder, Dropdowns, Listen-Einträge, Badges, Tags, Kalenderzellen und Icon-Kacheln. Nur das maximierte Fenster-Chrome und der technische Vollbild-Scrim bleiben gerade.
- **Karten:** überall 16 px außen, 12 px für verschachtelte Elemente, gleicher Rahmen, gleicher weicher Schatten und gleicher Innenabstand. Die zentralen Bereiche nutzen ein 3×2-Raster nahezu quadratischer Karten. Nur der Kalender ist ein klassisches Monatsraster.
- **Overlays und innere Controls:** Karten, Dialoge, Suchergebnisse, Toasts, die Willkommenskarte und Tooltips liegen außen auf 16 px (`OverlayCornerRadius`), ihre Buttons, Eingaben, Badges und inneren Kacheln auf 12 px (`ControlCornerRadius`). Themenabhängige Lichtkanten und weiche Schatten heben jede Ebene ab; helle Buttons besitzen einen eigenen Schatten, Tooltips und Toast eine konturierte Kante.
- **Fluent-Spacing (4-px-Raster):** Sämtliche Layout-Abstände und expliziten Breiten und Höhen sind Vielfache von 4 px. Seiten nutzen **36 px** seitlich und unten sowie **40 px** oberhalb des Seitenkopfs. Zwischen Karten liegen **16 px** Gutter, Karten haben **16 px** Innenabstand, zwischen Kartenkopf und Inhalt liegen **12 px** und zwischen Icon und Text **8 px**.
- **Dialoge und Formulare:** **32 px** oben, **24 px** unten und vor den Aktionen, **24 px** zwischen nebeneinanderliegenden Eingaben, **20 px** zwischen Absätzen, **16 px** zwischen Formularzeilen, **12 px** vom Formularkopf zum ersten Eingabefeld und **8 px** zwischen Label und Eingabefeld. Der Abstand zwischen Titel und erstem Beschreibungstext beträgt **24 px**.
- **Windows-Fluent-Typografie:** Klar verwendet `Segoe UI Variable` in den optischen Größen Small, Text und Display. Verbindliche Type Ramp: `CaptionTextBlockStyle` (12/16 Regular), `BodyTextBlockStyle` (14/20 Regular), `BodyStrongTextBlockStyle` (14/20 SemiBold), `BodyLargeTextBlockStyle` (18/24 Regular), `BodyLargeStrongTextBlockStyle` (18/24 SemiBold), `SubtitleTextBlockStyle` (20/28 SemiBold), `TitleTextBlockStyle` (28/36 SemiBold), `TitleLargeTextBlockStyle` (40/52 SemiBold) und `DisplayTextBlockStyle` (68/92 SemiBold). Erlaubt sind nur Regular und SemiBold; Regular ist nie kleiner als 12 px, SemiBold nie kleiner als 14 px. Textblöcke beziehen ihre Typografie direkt aus diesen zentralen Styles, ohne lokale Schriftgrößen, Zeilenhöhen oder Schnitte.
- **Buttons und Akzente:** Im Dark Mode sind Standard- und Primär-Buttons leicht abgedunkeltes Weiß (`#E5EAF0`) mit dunkler Schrift (`#0B1220`); Hover nutzt `#FFFFFF`, Pressed `#CCCCCC`, `AccentBrush` ist `#F1F5F9` und `OnAccentBrush` `#0B1220`. Im Light Mode sind die Buttons reinweiß (`#FFFFFF`) mit `#0F172A`, Hover `#F8FAFC`, Pressed `#E6ECF2`; `AccentBrush` ist `#0F172A` und `OnAccentBrush` `#FFFFFF`. Karten, Hover- und Auswahlzustände verwenden ausschließlich die jeweils definierten Blau-, Grau-, Lichtkanten- und Schattenwerte.
- **App-Icon:** Weißer, abgerundeter Hintergrund mit schwarzem K. Dieselben Bilddaten werden für Fenster, Taskleiste, Installer und Download-Seite verwendet.
- **Taskleisten-Icon:** Klar setzt beim Start die feste AppUserModelID `SadBoy17590274.Klar.Desktop`; die Startmenü- und Desktop-Verknüpfungen des Installers verwenden dieselbe ID und das EXE-Icon. Falls Windows nach einem Update noch ein zwischengespeichertes früheres Icon zeigt: Klar schließen, das alte Taskleisten-Symbol lösen, die App neu starten und bei Bedarf neu anheften. Alternativ hilft ein Neustart des Windows-Explorers oder `ie4uinit.exe -show`.
- **Bewegung:** weich, kurz und unterbrechungsfrei. Gestaffelte Karten bleiben während ihrer Verzögerung unsichtbar und blitzen nicht auf; schnelle Dialog-, Suche- und Toast-Wechsel starten vom aktuellen Zwischenwert statt neu zu springen. Der Kalender beschleunigt beim Hinausblättern und gleitet mit EaseOut herein. Gedrückte Buttons und der Toggle-Schalter federn vollständig zurück. Die Einstellung „Animationen“ schaltet die großen Übergänge ab; einzelne Hover-Mikroanimationen sind fest im App-Styling.

## Projektstruktur

| Pfad | Inhalt |
|---|---|
| `MainWindow.xaml` / `.cs` | Fensterrahmen mit Windows-Schaltflächen oben rechts, einklappbare Seitenleiste mit eigenständigem Einstellungsmodus, zentrale Suche und kontextabhängige Hauptaktion, Dateidialog, Dialoge, Animationen, Navigation |
| `Views/` | Notizen, Kalender, Aufgaben, Projekte, Dateien, Einstellungen (die frühere Heute-Ansicht bleibt als interner Legacy-Code erhalten) |
| `Controls/` | Wiederverwendbare Karten, PageHeader, IconView, ToggleSwitch, Motion-Helfer |
| `Styles/` | Theme-Farben, Icon-Pfade, Button-/Karten-/Eingabestile |
| `Models/LocalData.cs` | Datenmodelle und der aktuell geladene Arbeitsraum |
| `Models/AppState.cs` | Einstellungen und Sitzungszustand |
| `Services/LocalStore.cs` | Lokales Speichern und Laden, Sicherung, Dateiimport und Reset |
| `tests/KlarUpdater.Tests/` | Tests für Auto-Updater und lokale Speicherung |
| `docs/screenshots/` | Die Aufnahmen in diesem Dokument |
| `installer/Klar.iss` | Inno-Setup-Skript für den Per-User-Installer |
| `.github/workflows/release.yml` | Automatisierter Build, Installer, ZIP, Prüfsummen und GitHub Release |

## Bewusste Grenzen

- **Lokal statt Cloud:** Es gibt keine Synchronisierung, kein Konto und keinen Export in andere Cloud-Dienste. Ein Backup des Arbeitsraums ist die Kopie des Ordners `%LOCALAPPDATA%\Klar\Daten`.
- **Erinnerungen und Feiertage:** Die Schalter werden gespeichert; aktive Windows-Benachrichtigungen und eine Feiertagsmarkierung im Kalender folgen in einer späteren Version.
- **Dateien:** Importierte Dateien sind lokale Kopien. Öffnen und Bearbeiten übernimmt das Standardprogramm von Windows; Klar selbst verändert den Dateiinhalt nicht. Es gibt keine Ordnerverwaltung; einzelne Dateien lassen sich derzeit nicht in Klar löschen – dafür dient der vollständige Reset.
- **Deinstallation:** Die Deinstallation entfernt die App. Der Datenordner unter `%LOCALAPPDATA%\Klar` bleibt standardmäßig erhalten und kann über „Daten zurücksetzen“ oder manuell gelöscht werden.
- **Keine Code-Signatur:** Die Pakete sind nicht signiert; beim manuellen Erst-Download kann Windows SmartScreen warnen. Automatische Updates werden per SHA-256 geprüft.

## Release-Build & Automatisierung

Der Workflow `.github/workflows/release.yml` läuft auf `windows-latest` und wird durch einen Tag `v*` oder manuell per `workflow_dispatch` ausgelöst:

1. Abhängigkeiten wiederherstellen und die vorhandenen Tests unter `tests/KlarUpdater.Tests` ausführen (Auto-Updater und lokale Speicherung).
2. Die App für `win-x64` bauen und selbstständig veröffentlichen (`--self-contained true`; die .NET-Laufzeit ist enthalten).
3. Mit Inno Setup `Klar-Setup-<Version>-win-x64.exe` für die Per-User-Installation bauen und `Klar-Portable-<Version>-win-x64.zip` erstellen.
4. `SHA256SUMS.txt` erzeugen und die Prüfsummen verifizieren.
5. Installer, ZIP und Prüfsummen als Workflow-Artefakte und öffentliches GitHub Release veröffentlichen.

Die Anwendung ist bewusst **nicht single-file** verpackt: Das selbstständige Ordner-Paket ist zuverlässiger für WPF und wird vom Inno-Setup-Installer sowie vom portablen ZIP verwendet.

Der CI-Workflow `.github/workflows/ci.yml` prüft Pushes und Pull Requests auf `main` mit denselben Tests und einem Release-Build.
