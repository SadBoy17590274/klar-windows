# Klar – UI-Prototyp 0.1

Ein persönlicher Windows-Arbeitsraum für Notizen, Kalender, Aufgaben, Projekte und Dateien.  
Dieser Stand ist **bewusst nur die Oberfläche**: ein klickbarer, animierter WPF-Prototyp mit Beispieldaten. Die echte Logik, lokale Speicherung und der Updater folgen erst nach deiner Freigabe dieses Entwurfs.

[App herunterladen](https://github.com/SadBoy17590274/klar-windows/releases/download/v0.1.0/KlarPrototyp-0.1-win-x64.zip) · [Download-Seite](https://sadboy17590274.github.io/klar-windows/) · [Quellcode auf GitHub](https://github.com/SadBoy17590274/klar-windows)

![Heute im Dunkelmodus](docs/screenshots/01-heute-dunkel.webp)

## Sofort starten

**Über GitHub:** Auf der [Download-Seite](https://sadboy17590274.github.io/klar-windows/) oder direkt über das [Release v0.1.0](https://github.com/SadBoy17590274/klar-windows/releases/tag/v0.1.0) das ZIP `KlarPrototyp-0.1-win-x64.zip` herunterladen, entpacken und darin `KlarPrototype.exe` doppelklicken. Der Ordner-Build ist selbstständig und braucht keine separate .NET-Installation.

**Lokale Download-Seite:** `docs\index.html` im Browser öffnen – dort gibt es Vorschau, Galerie und einen direkten Download-Button für das ZIP. Im lokalen Arbeitsordner liegt der Build zusätzlich unter `dist\KlarPrototyp-0.1-win-x64.zip` und ungepackt unter `publish\KlarPrototype.exe` (nicht Teil des Git-Repositorys).

**Aus dem Quellcode:**

```powershell
dotnet run -c Release
```

Voraussetzung: Windows 10/11 und das .NET 10 SDK. Es werden keine NuGet-Pakete von Drittanbietern benötigt.

## Was du im Prototyp ausprobieren kannst

| Bereich | Im Prototyp bereits anklickbar |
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
| **Daten** | Übersicht und „Daten zurücksetzen“ als Dialogvorschau – im Prototyp wird nichts gelöscht. |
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
- **Einziger Akzentverlauf:** `#2F7BFF` → `#FFD23E` → `#FF7A1A` → `#FF2E4D`. Alle Akzente – aktive Icons, gleitende Sidebar-Markierung, Zähler, Buttons, Terminpunkte, Heute-Kreis, Fortschrittsbalken, Schalter, ausgewählte Modus-Vorschau – beziehen sich auf dieselbe Ressource `AccentBrush` (für die senkrechte Sidebar-Markierung gibt es die identische senkrechte Variante `AccentBrushVertical`).
- **Bewegung:** weich und kurz. Gestaffelte Karten, gleitende Indikatoren, gerichtetes Kalenderblättern, aufklappende Suche, sanfte Dialoge, Federn beim Abhaken, leichte Drehung von Plus und Zahnrad, Hover-Skalierung. Die Einstellung „Animationen“ schaltet die großen Übergänge ab; einzelne Hover-Mikroanimationen sind noch fest im Prototyp-Styling.

## Projektstruktur

| Pfad | Inhalt |
|---|---|
| `MainWindow.xaml` / `.cs` | Fensterrahmen, Sidebar, Suche, Dialoge, Animationen, Navigation |
| `Views/` | Heute, Kalender, Notizen, Tasks, Projekte, Dateien, Einstellungen |
| `Controls/` | Wiederverwendbare Karten, PageHeader, IconView, ToggleSwitch, Motion-Helfer |
| `Styles/` | Theme-Farben, Icon-Pfade, Button-/Karten-/Eingabestile |
| `Models/DemoData.cs` | Alle Beispieldaten des Prototyps (dynamisch relativ zum heutigen Datum) |
| `Models/AppState.cs` | Flüchtiger Sitzungszustand – wird absichtlich noch nicht gespeichert |
| `docs/screenshots/` | Die Aufnahmen in diesem Dokument |

## Was ausdrücklich noch nicht gebaut ist

- **Keine Speicherung:** Alle Daten und Einstellungen leben nur im Arbeitsspeicher und sind nach dem Schließen zurückgesetzt. Es wird nichts in `%LOCALAPPDATA%` oder sonst wo geschrieben.
- **Kein echtes Anlegen, Bearbeiten oder Löschen:** Formulare und Bestätigungsdialoge sind vollständig gestaltet, zeigen beim Absenden aber einen ehrlichen Prototyp-Hinweis. Lediglich das Abhaken von Beispielaufgaben und die Themen-/Ansichtsumschaltung wirken in der laufenden Sitzung.
- **Suche, Dateien, Hinweise:** Die Suche filtert ausschließlich die Beispieldaten. Dateien werden nur als Karten dargestellt, nicht geöffnet. Erinnerungen und Feiertage sind noch reine Einstellungsvorschauen.
- **Kein Updater, keine Signatur, keine GitHub-Actions-Pipeline:** Das ist Absicht. Bevor die echte App gebaut wird, steht die Freigabe dieses Oberflächenentwurfs an.

## Nächster Schritt nach deiner Freigabe

1. **Echte App mit lokalem Speicher:** lokale Datenbank (z. B. SQLite) bzw. versionierte JSON-Dateien unter `%LOCALAPPDATA%\Klar`, automatische Sicherung, vollständiges CRUD, echte Suche, Import/Export und Wiederherstellung.
2. **Updater mit gleicher Signatur:** GitHub-Releases, signierte MSIX- oder Velopack-Pakete, Update-Prüfung beim Start, Download im Hintergrund, Installation ausschließlich nach Bestätigung. Daten liegen unabhängig vom Programmordner, damit ein Update sie nie ersetzt. Der Installer wird mit demselben Code-Signing-Zertifikat signiert und prüft die Signatur der neuen Version, bevor er sie installiert.
3. **GitHub Actions:** Build, Tests, Signierung und Release automatisch in der Cloud – dein Laptop baut nichts. Die Pipeline erzeugt ein selbstständiges Paket, veröffentlicht ein GitHub-Release mit `latest.yml`/Update-Metadaten und hängt die Signaturprüfung an.
4. **Härtung:** Autostart optional, Absturzprotokollierung ohne Cloud-Upload, Barrierefreiheit, Tastaturnavigation und Tests für Datenverlust-Fälle.
