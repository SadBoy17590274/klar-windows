using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using KlarPrototype.Models;

namespace KlarPrototype.Services;

/// <summary>
/// Speichert den gesamten Arbeitsraum als JSON im Benutzerprofil. Es wird
/// ausschließlich lokal geschrieben; es gibt keine Netzwerkverbindung.
/// </summary>
public static class LocalStore
{
    private const int CurrentSchemaVersion = 1;
    private static readonly object Gate = new();
    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    internal static string? RootDirectoryOverride { get; set; }

    public static string AppDataDirectory =>
        RootDirectoryOverride ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Klar");

    public static string DataDirectory => Path.Combine(AppDataDirectory, "Daten");
    public static string DataFilePath => Path.Combine(DataDirectory, "klar.json");
    public static string BackupFilePath => DataFilePath + ".bak";
    public static string FilesDirectory => Path.Combine(DataDirectory, "Dateien");

    public static string? LoadWarning { get; private set; }
    public static string? LastSaveError { get; private set; }

    public static event Action<string>? SaveFailed;

    public static void Load()
    {
        lock (Gate)
        {
            LoadWarning = null;
            WorkspaceSnapshot? snapshot = null;
            var mainExists = File.Exists(DataFilePath);
            var backupExists = File.Exists(BackupFilePath);

            if (mainExists) snapshot = TryRead(DataFilePath);
            if (snapshot is null && backupExists) snapshot = TryRead(BackupFilePath);

            if (snapshot is null)
            {
                snapshot = WorkspaceSnapshot.CreateFresh();
                if (mainExists)
                {
                    QuarantineCorruptFile(DataFilePath);
                    LoadWarning = "Die lokale Datendatei war beschädigt. Klar hat mit einem leeren Arbeitsraum begonnen; die beschädigte Datei wurde zur Sicherheit aufbewahrt.";
                }
                else if (backupExists)
                {
                    QuarantineCorruptFile(BackupFilePath);
                    LoadWarning = "Die Sicherungskopie der lokalen Daten war nicht lesbar. Klar hat mit einem leeren Arbeitsraum begonnen.";
                }
            }
            else if (mainExists && TryRead(DataFilePath) is null)
            {
                QuarantineCorruptFile(DataFilePath);
                LoadWarning = "Die lokale Datendatei war beschädigt. Klar hat die Sicherungskopie geladen.";
            }

            ApplySnapshot(snapshot);
        }
    }

    public static bool Save()
    {
        lock (Gate)
        {
            try
            {
                Directory.CreateDirectory(DataDirectory);
                var snapshot = BuildSnapshot();
                var json = JsonSerializer.Serialize(snapshot, JsonOptions);
                var tempPath = DataFilePath + ".tmp";
                File.WriteAllText(tempPath, json, Utf8NoBom);
                if (File.Exists(DataFilePath))
                    File.Copy(DataFilePath, BackupFilePath, overwrite: true);
                File.Move(tempPath, DataFilePath, overwrite: true);
                LastSaveError = null;
                return true;
            }
            catch (Exception ex)
            {
                LastSaveError = ex.Message;
                SaveFailed?.Invoke(ex.Message);
                return false;
            }
        }
    }

    /// <summary>Löscht alle Arbeitsraumdaten, Einstellungen und importierten Dateien.</summary>
    public static void ResetAll()
    {
        lock (Gate)
        {
            LocalData.ClearAll();
            AppState.OnboardingCompleted = false;
            AppState.IsDark = true;
            AppState.AnimationsEnabled = true;
            AppState.HintsEnabled = true;
            AppState.WeekStart = DayOfWeek.Monday;
            AppState.CurrentView = DemoView.Today;
            AppState.CurrentFolder = string.Empty;
            AppState.SettingsCategory = SettingsCategory.Appearance;
            AppState.WorkspaceName = "Mein Klar";
            AppState.StartOnToday = true;
            AppState.CalendarReminders = true;
            AppState.CalendarHolidays = true;

            try
            {
                DeleteIfExists(DataFilePath);
                DeleteIfExists(DataFilePath + ".tmp");
                DeleteIfExists(BackupFilePath);
                if (Directory.Exists(DataDirectory))
                {
                    foreach (var corrupt in Directory.EnumerateFiles(DataDirectory, "klar.json.corrupt-*"))
                        TryDeleteFile(corrupt);
                }
                if (Directory.Exists(FilesDirectory))
                    Directory.Delete(FilesDirectory, recursive: true);
            }
            catch
            {
                // Save() schreibt anschließend einen frischen Zustand. Falls das
                // Löschen scheitert, bleibt die alte Datei ggf. als Sicherung liegen.
            }

            Save();
        }
    }

    public static FileItem ImportFile(string sourcePath, string folder)
    {
        if (!File.Exists(sourcePath))
            throw new FileNotFoundException("Die ausgewählte Datei wurde nicht gefunden.", sourcePath);
        if (string.IsNullOrWhiteSpace(folder))
            throw new InvalidOperationException("Lege zuerst einen Ordner an, bevor du eine Datei hinzufügst.");

        Directory.CreateDirectory(FilesDirectory);
        var id = Guid.NewGuid();
        var extension = Path.GetExtension(sourcePath);
        var storedName = id.ToString("N") + extension.ToLowerInvariant();
        var destination = Path.Combine(FilesDirectory, storedName);
        File.Copy(sourcePath, destination, overwrite: false);

        var info = new FileInfo(destination);
        var kind = string.IsNullOrWhiteSpace(extension) ? "DATEI" : extension.TrimStart('.').ToUpperInvariant();
        var title = Path.GetFileNameWithoutExtension(sourcePath);
        if (string.IsNullOrWhiteSpace(title)) title = Path.GetFileName(sourcePath);
        return new FileItem(id, folder, title, kind, info.Length, DateTime.Now, storedName);
    }

    public static string GetStoredFilePath(string storedFileName)
    {
        var safeName = Path.GetFileName(storedFileName);
        if (string.IsNullOrWhiteSpace(safeName) || !safeName.Equals(storedFileName, StringComparison.Ordinal))
            throw new InvalidOperationException("Ungültiger Dateiname.");
        return Path.Combine(FilesDirectory, safeName);
    }

    public static void DeleteStoredFile(string storedFileName)
    {
        try
        {
            DeleteIfExists(GetStoredFilePath(storedFileName));
        }
        catch
        {
            // Metadaten werden trotzdem entfernt; eine verwaiste Datei ist unkritisch.
        }
    }

    private static WorkspaceSnapshot BuildSnapshot() => new()
    {
        SchemaVersion = CurrentSchemaVersion,
        OnboardingCompleted = AppState.OnboardingCompleted,
        Settings = new SettingsSnapshot
        {
            IsDark = AppState.IsDark,
            AnimationsEnabled = AppState.AnimationsEnabled,
            HintsEnabled = AppState.HintsEnabled,
            WeekStart = AppState.WeekStart.ToString(),
            CurrentFolder = AppState.CurrentFolder,
            SettingsCategory = AppState.SettingsCategory.ToString(),
            WorkspaceName = AppState.WorkspaceName,
            StartOnToday = AppState.StartOnToday,
            CalendarReminders = AppState.CalendarReminders,
            CalendarHolidays = AppState.CalendarHolidays
        },
        Events = LocalData.Events.ToList(),
        Tasks = LocalData.Tasks.ToList(),
        Notes = LocalData.Notes.ToList(),
        Projects = LocalData.Projects.ToList(),
        Folders = LocalData.Folders.ToList(),
        Files = LocalData.Files.ToList()
    };

    private static void ApplySnapshot(WorkspaceSnapshot snapshot)
    {
        var settings = snapshot.Settings ?? new SettingsSnapshot();
        AppState.OnboardingCompleted = snapshot.OnboardingCompleted;
        AppState.IsDark = settings.IsDark;
        AppState.AnimationsEnabled = settings.AnimationsEnabled;
        AppState.HintsEnabled = settings.HintsEnabled;
        AppState.WeekStart = Enum.TryParse<DayOfWeek>(settings.WeekStart, ignoreCase: true, out var weekStart)
            ? weekStart
            : DayOfWeek.Monday;
        AppState.SettingsCategory = Enum.TryParse<SettingsCategory>(
            settings.SettingsCategory, ignoreCase: true, out var category)
            ? category
            : SettingsCategory.Appearance;
        AppState.WorkspaceName = string.IsNullOrWhiteSpace(settings.WorkspaceName)
            ? "Mein Klar"
            : settings.WorkspaceName;
        AppState.StartOnToday = settings.StartOnToday;
        AppState.CalendarReminders = settings.CalendarReminders;
        AppState.CalendarHolidays = settings.CalendarHolidays;
        AppState.CurrentView = DemoView.Today;
        AppState.CurrentFolder = settings.CurrentFolder ?? string.Empty;

        LocalData.ClearAll();

        foreach (var folder in (snapshot.Folders ?? new List<string>())
                     .Where(f => !string.IsNullOrWhiteSpace(f))
                     .Select(f => f.Trim())
                     .Distinct(StringComparer.OrdinalIgnoreCase))
            LocalData.Folders.Add(folder);

        foreach (var ev in (snapshot.Events ?? new List<CalendarEvent>()).Where(e => e is not null).OrderBy(e => e.Start))
            LocalData.Events.Add(NormalizeEvent(ev));

        foreach (var task in (snapshot.Tasks ?? new List<TaskItem>()).Where(t => t is not null))
            LocalData.Tasks.Add(NormalizeTask(task));

        foreach (var note in (snapshot.Notes ?? new List<NoteItem>()).Where(n => n is not null))
            LocalData.Notes.Add(NormalizeNote(note));

        foreach (var project in (snapshot.Projects ?? new List<ProjectItem>()).Where(p => p is not null))
            LocalData.Projects.Add(NormalizeProject(project));

        foreach (var file in (snapshot.Files ?? new List<FileItem>()).Where(f => f is not null))
        {
            var folder = string.IsNullOrWhiteSpace(file.Folder) ? "Allgemein" : file.Folder.Trim();
            if (!LocalData.Folders.Contains(folder, StringComparer.OrdinalIgnoreCase))
                LocalData.Folders.Add(folder);
            LocalData.Files.Add(file with
            {
                Id = file.Id == Guid.Empty ? Guid.NewGuid() : file.Id,
                Folder = folder,
                Title = string.IsNullOrWhiteSpace(file.Title) ? "Ohne Titel" : file.Title,
                Kind = string.IsNullOrWhiteSpace(file.Kind) ? "DATEI" : file.Kind,
                StoredFileName = file.StoredFileName ?? string.Empty
            });
        }

        if (string.IsNullOrWhiteSpace(AppState.CurrentFolder) ||
            !LocalData.Folders.Contains(AppState.CurrentFolder, StringComparer.OrdinalIgnoreCase))
            AppState.CurrentFolder = LocalData.Folders.FirstOrDefault() ?? string.Empty;
        else
            AppState.CurrentFolder = LocalData.Folders.First(f =>
                f.Equals(AppState.CurrentFolder, StringComparison.OrdinalIgnoreCase));
    }

    private static CalendarEvent NormalizeEvent(CalendarEvent ev) => ev with
    {
        Id = ev.Id == Guid.Empty ? Guid.NewGuid() : ev.Id,
        Title = string.IsNullOrWhiteSpace(ev.Title) ? "Ohne Titel" : ev.Title,
        Place = ev.Place ?? string.Empty,
        Kind = string.IsNullOrWhiteSpace(ev.Kind) ? "Allgemein" : ev.Kind,
        Note = ev.Note ?? string.Empty
    };

    private static TaskItem NormalizeTask(TaskItem task) => new()
    {
        Id = task.Id == Guid.Empty ? Guid.NewGuid() : task.Id,
        Title = string.IsNullOrWhiteSpace(task.Title) ? "Ohne Titel" : task.Title,
        Detail = task.Detail ?? string.Empty,
        Area = string.IsNullOrWhiteSpace(task.Area) ? "Allgemein" : task.Area,
        Due = task.Due,
        IsDone = task.IsDone
    };

    private static NoteItem NormalizeNote(NoteItem note) => note with
    {
        Id = note.Id == Guid.Empty ? Guid.NewGuid() : note.Id,
        Title = string.IsNullOrWhiteSpace(note.Title) ? "Ohne Titel" : note.Title,
        Excerpt = note.Excerpt ?? string.Empty,
        Tag = string.IsNullOrWhiteSpace(note.Tag) ? "Persönlich" : note.Tag
    };

    private static ProjectItem NormalizeProject(ProjectItem project) => project with
    {
        Id = project.Id == Guid.Empty ? Guid.NewGuid() : project.Id,
        Title = string.IsNullOrWhiteSpace(project.Title) ? "Ohne Titel" : project.Title,
        Description = project.Description ?? string.Empty,
        Status = string.IsNullOrWhiteSpace(project.Status) ? "In Arbeit" : project.Status,
        Progress = Math.Clamp(project.Progress, 0, 100),
        NextStep = project.NextStep ?? string.Empty,
        Horizon = project.Horizon ?? string.Empty
    };

    private static WorkspaceSnapshot? TryRead(string path)
    {
        try
        {
            if (!File.Exists(path)) return null;
            var json = File.ReadAllText(path, Encoding.UTF8);
            var snapshot = JsonSerializer.Deserialize<WorkspaceSnapshot>(json, JsonOptions);
            if (snapshot is null || snapshot.SchemaVersion > CurrentSchemaVersion) return null;
            return snapshot;
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return null;
        }
    }

    private static void QuarantineCorruptFile(string path)
    {
        try
        {
            if (!File.Exists(path)) return;
            Directory.CreateDirectory(DataDirectory);
            var target = Path.Combine(DataDirectory,
                $"klar.json.corrupt-{DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture)}");
            File.Move(path, target, overwrite: true);
        }
        catch
        {
            // Der Start mit einem leeren Arbeitsraum bleibt trotzdem möglich.
        }
    }

    private static void DeleteIfExists(string path)
    {
        if (File.Exists(path)) File.Delete(path);
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            DeleteIfExists(path);
        }
        catch
        {
            // Aufräumen beschädigter Reste ist optional.
        }
    }

    private sealed class WorkspaceSnapshot
    {
        public int SchemaVersion { get; set; } = CurrentSchemaVersion;
        public bool OnboardingCompleted { get; set; }
        public SettingsSnapshot? Settings { get; set; } = new();
        public List<CalendarEvent>? Events { get; set; } = new();
        public List<TaskItem>? Tasks { get; set; } = new();
        public List<NoteItem>? Notes { get; set; } = new();
        public List<ProjectItem>? Projects { get; set; } = new();
        public List<string>? Folders { get; set; } = new();
        public List<FileItem>? Files { get; set; } = new();

        public static WorkspaceSnapshot CreateFresh() => new();
    }

    private sealed class SettingsSnapshot
    {
        public bool IsDark { get; set; } = true;
        public bool AnimationsEnabled { get; set; } = true;
        public bool HintsEnabled { get; set; } = true;
        public string? WeekStart { get; set; } = nameof(DayOfWeek.Monday);
        public string? CurrentFolder { get; set; }
        public string? SettingsCategory { get; set; } = "Appearance";
        public string? WorkspaceName { get; set; } = "Mein Klar";
        public bool StartOnToday { get; set; } = true;
        public bool CalendarReminders { get; set; } = true;
        public bool CalendarHolidays { get; set; } = true;
    }
}
