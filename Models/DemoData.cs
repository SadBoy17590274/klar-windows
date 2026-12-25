using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;

namespace KlarPrototype.Models;

public sealed record CalendarEvent(
    DateTime Start,
    DateTime End,
    string Title,
    string Place,
    string Kind)
{
    public string TimeRange => $"{Start:HH:mm} – {End:HH:mm}";
    public string DayLabel => Start.Date == DateTime.Today
        ? "Heute"
        : Start.ToString("dd. MMM", GermanFormat.Culture);
}

public sealed class TaskItem : INotifyPropertyChanged
{
    private bool _isDone;

    public required string Title { get; init; }
    public required string Detail { get; init; }
    public required string Area { get; init; }
    public required DateTime Due { get; init; }

    public bool IsDone
    {
        get => _isDone;
        set
        {
            if (_isDone == value) return;
            _isDone = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(DueLabel));
            OnPropertyChanged(nameof(StateLabel));
        }
    }

    public string DueLabel
    {
        get
        {
            var delta = (Due.Date - DateTime.Today).Days;
            return delta switch
            {
                0 => "Heute",
                1 => "Morgen",
                -1 => "Gestern",
                < 0 => $"vor {-delta} Tagen",
                _ => Due.ToString("dd. MMM", GermanFormat.Culture)
            };
        }
    }

    public string StateLabel => IsDone ? "Erledigt" : "Offen";

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

public sealed record NoteItem(
    string Title,
    string Excerpt,
    string Tag,
    DateTime Updated,
    bool Pinned)
{
    public string UpdatedLabel
    {
        get
        {
            var days = (DateTime.Today - Updated.Date).Days;
            return days switch
            {
                <= 0 => $"Heute, {Updated:HH:mm}",
                1 => "Gestern",
                _ => $"vor {days} Tagen"
            };
        }
    }
}

public sealed record ProjectItem(
    string Title,
    string Description,
    string Status,
    int Progress,
    string NextStep,
    string Horizon);

public sealed record FileItem(
    string Folder,
    string Title,
    string Kind,
    string Size,
    string Modified)
{
    public string KindAndSize => $"{Kind} · {Size}";
}

public sealed record SearchItem(
    string Kind,
    string Title,
    string Subtitle,
    DemoView TargetView,
    string IconKey,
    string? Folder = null);

public sealed class TodayViewModel
{
    public required CalendarEvent NextEvent { get; init; }
    public required IReadOnlyList<CalendarEvent> TodayEvents { get; init; }
    public required IReadOnlyList<TaskItem> DueTasks { get; init; }
    public required IReadOnlyList<NoteItem> PinnedNotes { get; init; }
    public string DateHeadline => GermanFormat.LongDate(DateTime.Today);
    public string SummaryLine
    {
        get
        {
            var open = DueTasks.Count(t => !t.IsDone);
            return $"{TodayEvents.Count} Termine · {open} offene Aufgaben · {PinnedNotes.Count} angepinnte Notizen";
        }
    }
}

public static class GermanFormat
{
    public static readonly CultureInfo Culture = CultureInfo.GetCultureInfo("de-DE");

    public static string Capitalize(string value)
        => string.IsNullOrEmpty(value) ? value : char.ToUpper(value[0], Culture) + value[1..];

    public static string LongDate(DateTime date)
        => Capitalize(date.ToString("dddd, d. MMMM", Culture));

    public static string ShortDate(DateTime date)
        => date.ToString("dd. MMMM yyyy", Culture);
}

/// <summary>
/// Ausschließlich Beispieldaten für den UI-Prototyp. Es gibt noch keine Datenbank,
/// keine Dateiablage und keine Speicherung.
/// </summary>
public static class DemoData
{
    public static readonly DateTime Today = DateTime.Today;

    public static IReadOnlyList<string> Folders { get; } = new[]
    {
        "Persönlich", "Arbeit", "Ideen", "Steuer 2026"
    };

    public static IReadOnlyList<CalendarEvent> Events { get; } = BuildEvents();
    public static ObservableCollection<TaskItem> Tasks { get; } = new(BuildTasks());
    public static IReadOnlyList<NoteItem> Notes { get; } = BuildNotes();
    public static IReadOnlyList<ProjectItem> Projects { get; } = BuildProjects();
    public static IReadOnlyDictionary<string, IReadOnlyList<FileItem>> FilesByFolder { get; } = BuildFiles();

    public static IReadOnlyList<CalendarEvent> EventsToday => Events.Where(e => e.Start.Date == Today).OrderBy(e => e.Start).ToList();
    public static IReadOnlyList<TaskItem> TasksDueToday => Tasks.Where(t => t.Due.Date == Today && !t.IsDone).ToList();
    public static IReadOnlyList<TaskItem> OpenTasks => Tasks.Where(t => !t.IsDone).ToList();

    public static TodayViewModel CreateTodayViewModel() => new()
    {
        NextEvent = EventsToday.First(),
        TodayEvents = EventsToday,
        DueTasks = TasksDueToday,
        PinnedNotes = Notes.Where(n => n.Pinned).ToList()
    };

    public static IEnumerable<SearchItem> Search(string query)
    {
        var q = query.Trim();
        if (q.Length == 0) return Array.Empty<SearchItem>();

        bool Match(string value) => value.Contains(q, StringComparison.CurrentCultureIgnoreCase);
        var results = new List<SearchItem>();

        foreach (var e in Events)
        {
            if (Match(e.Title) || Match(e.Place) || Match(e.Kind))
                results.Add(new SearchItem("Termin", e.Title, $"{e.DayLabel} · {e.TimeRange}", DemoView.Calendar, "IcoCalendar"));
        }

        foreach (var n in Notes)
        {
            if (Match(n.Title) || Match(n.Excerpt) || Match(n.Tag))
                results.Add(new SearchItem("Notiz", n.Title, $"{n.Tag} · {n.UpdatedLabel}", DemoView.Notes, "IcoNote"));
        }

        foreach (var t in Tasks)
        {
            if (Match(t.Title) || Match(t.Detail) || Match(t.Area))
                results.Add(new SearchItem("Task", t.Title, $"{t.DueLabel} · {t.Area}", DemoView.Tasks, "IcoTasks"));
        }

        foreach (var p in Projects)
        {
            if (Match(p.Title) || Match(p.Description) || Match(p.Status))
                results.Add(new SearchItem("Projekt", p.Title, $"{p.Status} · {p.Progress} %", DemoView.Projects, "IcoProjects"));
        }

        foreach (var folder in FilesByFolder.Keys)
        {
            foreach (var f in FilesByFolder[folder])
            {
                if (Match(f.Title) || Match(f.Kind) || Match(folder))
                    results.Add(new SearchItem("Datei", f.Title, $"{folder} · {f.Kind} · {f.Size}", DemoView.Files, "IcoFile", folder));
            }
        }

        return results.Take(8);
    }

    private static List<CalendarEvent> BuildEvents()
    {
        var t = Today;
        return new List<CalendarEvent>
        {
            new(t.AddDays(-3).AddHours(11), t.AddDays(-3).AddHours(11).AddMinutes(45), "Zahnarzt", "Praxis Dr. Neumann", "Gesundheit"),
            new(t.AddHours(10), t.AddHours(11).AddMinutes(30), "Frühstück mit Familie", "Zuhause", "Persönlich"),
            new(t.AddHours(15).AddMinutes(30), t.AddHours(16).AddMinutes(30), "Spaziergang am See", "Uferpromenade", "Zeit für mich"),
            new(t.AddHours(18), t.AddHours(19), "Jahresrückblick", "Arbeitszimmer", "Projekt"),
            new(t.AddDays(2).AddHours(9).AddMinutes(30), t.AddDays(2).AddHours(10).AddMinutes(15), "Team-Sync", "Videocall", "Arbeit"),
            new(t.AddDays(4).AddHours(18).AddMinutes(30), t.AddDays(4).AddHours(19).AddMinutes(45), "Yoga-Kurs", "Studio am Park", "Gesundheit"),
            new(t.AddDays(7).AddHours(14), t.AddDays(7).AddHours(15).AddMinutes(30), "Projekt-Review", "Videocall", "Arbeit"),
            new(t.AddDays(11).AddHours(9), t.AddDays(11).AddHours(10), "Wochenmarkt", "Marktplatz", "Persönlich"),
            new(t.AddDays(16).AddHours(15), t.AddDays(16).AddHours(16).AddMinutes(30), "Geburtstagskaffee", "Café Linde", "Persönlich"),
            new(t.AddDays(23).AddHours(10), t.AddDays(23).AddHours(11), "Steuerberater", "Kanzlei Weber", "Arbeit")
        }.OrderBy(e => e.Start).ToList();
    }

    private static List<TaskItem> BuildTasks()
    {
        var t = Today;
        return new List<TaskItem>
        {
            new() { Title = "Geschenke final einpacken", Detail = "Alles, was noch nicht im Karton liegt, schön zusammenstellen.", Area = "Persönlich", Due = t, IsDone = false },
            new() { Title = "Tisch für Samstag reservieren", Detail = "Für den Abendbesuch – lieber früh anrufen.", Area = "Persönlich", Due = t, IsDone = false },
            new() { Title = "Jahresrückblick gliedern", Detail = "Drei Abschnitte: Was war gut? Was war schwer? Was nehme ich mit?", Area = "Arbeit", Due = t.AddDays(1), IsDone = false },
            new() { Title = "Rechnung an Finn senden", Detail = "Kurze Mail mit PDF – dann ist die Rechnung raus.", Area = "Arbeit", Due = t.AddDays(2), IsDone = false },
            new() { Title = "Rezept für das Abendessen raussuchen", Detail = "Mit Zutatenliste und Einkauf planen.", Area = "Persönlich", Due = t.AddDays(-1), IsDone = true },
            new() { Title = "Weihnachtskarten verschicken", Detail = "Und diesmal wirklich alle Karten in den Briefkasten.", Area = "Persönlich", Due = t.AddDays(-4), IsDone = true }
        };
    }

    private static List<NoteItem> BuildNotes()
    {
        var t = Today;
        return new List<NoteItem>
        {
            new("Drei Dinge, für die ich dankbar bin",
                "Zeit mit den Menschen, die mir wichtig sind. Ein ruhiger Morgen ohne Eile. Und die Aussicht auf ein neues Jahr.",
                "Persönlich", t.AddHours(8).AddMinutes(40), true),
            new("Ideen für den Jahresausklang",
                "Ein langer Spaziergang, Lieblingsessen kochen, Briefe an zwei alte Freund:innen schreiben und das Jahr ohne To-do-Liste ausklingen lassen.",
                "Ideen", t.AddDays(-1).AddHours(20), true),
            new("Was ich 2026 gelernt habe",
                "Weniger gleichzeitig. Mehr fertig. Pausen sind Teil der Arbeit – keine Belohnung dafür. Und gute Fragen öffnen mehr Türen als schnelle Antworten.",
                "Reflexion", t.AddDays(-2).AddHours(14).AddMinutes(15), true),
            new("Wochenplanung, die bleiben darf",
                "Montag: drei wirklich wichtige Dinge. Freitag: eine Stunde fürs Aufräumen. Alles andere darf warten – oder bekommt einen festen Platz im Kalender.",
                "Arbeit", t.AddDays(-3).AddHours(9).AddMinutes(30), false),
            new("Bücherliste für den Winter",
                "Die kleine Schwester, Klara und die Sonne, Vom Ende der Einsamkeit – und vielleicht ein Kochbuch für lange Sonntage.",
                "Ideen", t.AddDays(-5).AddHours(19), false),
            new("Einkaufszettel für Samstag",
                "Olivenöl, Parmesan, Walnüsse, Rotwein, Brot. Und Kerzen – nicht wieder vergessen. Vielleicht noch Johannisbeergelee.",
                "Persönlich", t.AddDays(-1).AddHours(17).AddMinutes(20), false)
        };
    }

    private static List<ProjectItem> BuildProjects() => new()
    {
        new("Jahresrückblick 2026", "Fotos, Zahlen und Lieblingsmomente in einer kleinen Rückschau sammeln.", "In Arbeit", 62, "Fotos auswählen", "Diese Woche"),
        new("Homeoffice neu denken", "Ein ruhigerer Arbeitsplatz mit besserem Licht und weniger Ablenkung.", "Geplant", 20, "Lichtkonzept skizzieren", "Im Januar"),
        new("Steuerunterlagen 2026", "Belege sortieren, Fragen notieren und den Termin vorbereiten.", "Pausiert", 35, "Belege Januar–Juni scannen", "Wartet auf Ordner"),
        new("Winterleseliste", "Sechs Bücher, ein Notizbuch und jeden Abend zwanzig Minuten ohne Bildschirm.", "In Arbeit", 50, "Drittes Buch beginnen", "Bis März"),
        new("Kleine Wochenendtrips", "Drei Orte in der Nähe, die sich auch ohne lange Planung lohnen.", "Geplant", 10, "Ziele sammeln", "Ideenphase"),
        new("Persönliches Archiv", "Alte Briefe, Zeitschriften und Erinnerungsstücke digital ablegen.", "Pausiert", 25, "Ordnungssystem festlegen", "Später")
    };

    private static IReadOnlyDictionary<string, IReadOnlyList<FileItem>> BuildFiles()
    {
        var map = new Dictionary<string, IReadOnlyList<FileItem>>
        {
            ["Persönlich"] = new[]
            {
                new FileItem("Persönlich", "Jahresziele 2026", "PDF", "1,2 MB", "Heute, 09:14"),
                new FileItem("Persönlich", "Lieblingsrezepte", "DOCX", "842 KB", "Gestern"),
                new FileItem("Persönlich", "Wohnung & Ideen", "PDF", "4,6 MB", "vor 3 Tagen"),
                new FileItem("Persönlich", "Versicherungen Übersicht", "XLSX", "96 KB", "vor 5 Tagen"),
                new FileItem("Persönlich", "Winter am See", "JPG", "6,3 MB", "vor 1 Woche"),
                new FileItem("Persönlich", "Packliste Wochenende", "MD", "14 KB", "vor 2 Wochen")
            },
            ["Arbeit"] = new[]
            {
                new FileItem("Arbeit", "Projektplan Q1 2027", "DOCX", "312 KB", "Heute, 08:05"),
                new FileItem("Arbeit", "Budget Januar", "XLSX", "88 KB", "Gestern"),
                new FileItem("Arbeit", "Team-Notizen Dezember", "MD", "22 KB", "vor 2 Tagen"),
                new FileItem("Arbeit", "Präsentation Review", "PDF", "3,8 MB", "vor 4 Tagen"),
                new FileItem("Arbeit", "Kundenfeedback", "PDF", "1,1 MB", "vor 6 Tagen"),
                new FileItem("Arbeit", "Reisekosten 2026", "XLSX", "134 KB", "vor 2 Wochen")
            },
            ["Ideen"] = new[]
            {
                new FileItem("Ideen", "App-Ideen", "MD", "18 KB", "Heute, 11:32"),
                new FileItem("Ideen", "Buchkonzept", "PDF", "780 KB", "Gestern"),
                new FileItem("Ideen", "Workspace-Skizzen", "PNG", "2,4 MB", "vor 2 Tagen"),
                new FileItem("Ideen", "Namen & Begriffe", "TXT", "6 KB", "vor 4 Tagen"),
                new FileItem("Ideen", "Zukünftige Routinen", "MD", "12 KB", "vor 1 Woche"),
                new FileItem("Ideen", "Moodboard Herbst", "PNG", "5,1 MB", "vor 2 Wochen")
            },
            ["Steuer 2026"] = new[]
            {
                new FileItem("Steuer 2026", "Belege Januar–Juni", "PDF", "8,2 MB", "vor 3 Tagen"),
                new FileItem("Steuer 2026", "Quittungen Ordner", "XLSX", "148 KB", "vor 4 Tagen"),
                new FileItem("Steuer 2026", "Steuerbescheid 2025", "PDF", "624 KB", "vor 1 Woche"),
                new FileItem("Steuer 2026", "Fragen Steuerberater", "MD", "9 KB", "vor 1 Woche"),
                new FileItem("Steuer 2026", "Haushaltsnahe Dienstleistungen", "PDF", "1,7 MB", "vor 2 Wochen"),
                new FileItem("Steuer 2026", "Arbeitsmittel Liste", "XLSX", "72 KB", "vor 3 Wochen")
            }
        };
        return map;
    }
}
