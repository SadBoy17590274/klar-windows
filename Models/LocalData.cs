using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;

namespace KlarPrototype.Models;

public sealed record CalendarEvent(
    Guid Id,
    DateTime Start,
    DateTime End,
    string Title,
    string Place,
    string Kind,
    string Note = "")
{
    [JsonIgnore]
    public string TimeRange => $"{Start:HH:mm} – {End:HH:mm}";

    [JsonIgnore]
    public string DayLabel => Start.Date == DateTime.Today
        ? "Heute"
        : Start.ToString("dd. MMM", GermanFormat.Culture);
}

public sealed class TaskItem : INotifyPropertyChanged
{
    private bool _isDone;

    public Guid Id { get; init; } = Guid.NewGuid();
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

    [JsonIgnore]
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

    [JsonIgnore]
    public string StateLabel => IsDone ? "Erledigt" : "Offen";

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

public sealed record NoteItem(
    Guid Id,
    string Title,
    string Excerpt,
    string Tag,
    DateTime Updated,
    bool Pinned)
{
    [JsonIgnore]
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
    Guid Id,
    string Title,
    string Description,
    string Status,
    int Progress,
    string NextStep,
    string Horizon);

public sealed record FileItem(
    Guid Id,
    string Folder,
    string Title,
    string Kind,
    long SizeBytes,
    DateTime Modified,
    string StoredFileName)
{
    [JsonIgnore]
    public string Size
    {
        get
        {
            if (SizeBytes >= 1024 * 1024)
                return string.Format(GermanFormat.Culture, "{0:0.0} MB", SizeBytes / (1024.0 * 1024.0));
            if (SizeBytes >= 1024)
                return string.Format(GermanFormat.Culture, "{0:0} KB", SizeBytes / 1024.0);
            return $"{SizeBytes} B";
        }
    }

    [JsonIgnore]
    public string KindAndSize => $"{Kind} · {Size}";

    [JsonIgnore]
    public string ModifiedLabel
    {
        get
        {
            var days = (DateTime.Today - Modified.Date).Days;
            return days switch
            {
                <= 0 => $"Heute, {Modified:HH:mm}",
                1 => "Gestern",
                _ => $"vor {days} Tagen"
            };
        }
    }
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
    public CalendarEvent? NextEvent { get; init; }
    public required IReadOnlyList<CalendarEvent> TodayEvents { get; init; }
    public required IReadOnlyList<TaskItem> DueTasks { get; init; }
    public required IReadOnlyList<NoteItem> PinnedNotes { get; init; }

    [JsonIgnore]
    public bool IsEmpty => NextEvent is null && DueTasks.Count == 0 && PinnedNotes.Count == 0;

    [JsonIgnore]
    public string DateHeadline => GermanFormat.LongDate(DateTime.Today);

    [JsonIgnore]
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
/// Der Arbeitsraum der Benutzerin oder des Benutzers. Die Sammlungen werden beim
/// Programmstart aus LocalStore geladen und bei jeder Änderung erneut dort abgelegt.
/// </summary>
public static class LocalData
{
    public static DateTime Today => DateTime.Today;

    public static ObservableCollection<string> Folders { get; } = new();
    public static ObservableCollection<CalendarEvent> Events { get; } = new();
    public static ObservableCollection<TaskItem> Tasks { get; } = new();
    public static ObservableCollection<NoteItem> Notes { get; } = new();
    public static ObservableCollection<ProjectItem> Projects { get; } = new();
    public static ObservableCollection<FileItem> Files { get; } = new();

    public static IReadOnlyList<CalendarEvent> EventsToday =>
        Events.Where(e => e.Start.Date == DateTime.Today).OrderBy(e => e.Start).ToList();

    public static IReadOnlyList<TaskItem> TasksDueToday =>
        Tasks.Where(t => t.Due.Date == DateTime.Today && !t.IsDone).ToList();

    public static IReadOnlyList<TaskItem> OpenTasks =>
        Tasks.Where(t => !t.IsDone).ToList();

    public static IReadOnlyList<FileItem> FilesForFolder(string folder) =>
        Files.Where(f => string.Equals(f.Folder, folder, StringComparison.OrdinalIgnoreCase)).ToList();

    public static TodayViewModel CreateTodayViewModel() => new()
    {
        NextEvent = EventsToday.FirstOrDefault(),
        TodayEvents = EventsToday,
        DueTasks = TasksDueToday,
        PinnedNotes = Notes.Where(n => n.Pinned).OrderByDescending(n => n.Updated).ToList()
    };

    public static IEnumerable<SearchItem> Search(string query)
    {
        var q = query.Trim();
        if (q.Length == 0) return Array.Empty<SearchItem>();

        bool Match(string? value) =>
            !string.IsNullOrEmpty(value) && value.Contains(q, StringComparison.CurrentCultureIgnoreCase);

        var results = new List<SearchItem>();

        foreach (var e in Events.OrderBy(e => e.Start))
        {
            if (Match(e.Title) || Match(e.Place) || Match(e.Kind))
                results.Add(new SearchItem("Termin", e.Title, $"{e.DayLabel} · {e.TimeRange}", DemoView.Calendar, "IcoCalendar"));
        }

        foreach (var n in Notes.OrderByDescending(n => n.Updated))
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

        foreach (var f in Files)
        {
            if (Match(f.Title) || Match(f.Kind) || Match(f.Folder))
                results.Add(new SearchItem("Datei", f.Title, $"{f.Folder} · {f.Kind} · {f.Size}", DemoView.Files, "IcoFile", f.Folder));
        }

        return results.Take(8);
    }

    public static void ClearAll()
    {
        Events.Clear();
        Tasks.Clear();
        Notes.Clear();
        Projects.Clear();
        Files.Clear();
        Folders.Clear();
    }
}
