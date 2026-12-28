using System.IO;
using KlarPrototype.Models;
using KlarPrototype.Services;

namespace KlarUpdater.Tests;

public sealed class LocalStoreTests : IDisposable
{
    private readonly string _root;

    public LocalStoreTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "klar-store-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
        LocalStore.RootDirectoryOverride = _root;
        LocalStore.Load();
    }

    public void Dispose()
    {
        LocalStore.RootDirectoryOverride = null;
        try
        {
            if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
        }
        catch
        {
            // Testaufräumen darf den Testlauf nicht beeinflussen.
        }
    }

    [Fact]
    public void FreshLoad_StartsEmptyAndRequiresOnboarding()
    {
        Assert.False(AppState.OnboardingCompleted);
        Assert.Empty(LocalData.Notes);
        Assert.Empty(LocalData.Tasks);
        Assert.Empty(LocalData.Events);
        Assert.Empty(LocalData.Projects);
        Assert.Empty(LocalData.Files);
        Assert.Equal("Mein Klar", AppState.WorkspaceName);
        Assert.True(AppState.IsDark);
        Assert.True(AppState.StartOnNotes);
        Assert.False(AppState.WindowPlacementSaved);
        Assert.True(AppState.WindowMaximized);
    }

    [Fact]
    public void SaveThenLoad_RestoresWindowPlacement()
    {
        AppState.WindowPlacementSaved = true;
        AppState.WindowMaximized = false;
        AppState.WindowLeft = -1180.5;
        AppState.WindowTop = 44;
        AppState.WindowWidth = 1280;
        AppState.WindowHeight = 820;

        Assert.True(LocalStore.Save());
        AppState.WindowPlacementSaved = false;
        AppState.WindowMaximized = true;
        AppState.WindowLeft = 0;
        AppState.WindowTop = 0;
        AppState.WindowWidth = 0;
        AppState.WindowHeight = 0;

        LocalStore.Load();

        Assert.True(AppState.WindowPlacementSaved);
        Assert.False(AppState.WindowMaximized);
        Assert.Equal(-1180.5, AppState.WindowLeft);
        Assert.Equal(44, AppState.WindowTop);
        Assert.Equal(1280, AppState.WindowWidth);
        Assert.Equal(820, AppState.WindowHeight);
    }

    [Fact]
    public void SaveThenLoad_RestoresEverythingFromDisk()
    {
        AppState.OnboardingCompleted = true;
        AppState.IsDark = false;
        AppState.AnimationsEnabled = false;
        AppState.HintsEnabled = false;
        AppState.WeekStart = DayOfWeek.Sunday;
        AppState.WorkspaceName = "Testraum";
        AppState.StartOnNotes = false;
        AppState.SettingsCategory = SettingsCategory.General;
        AppState.CalendarReminders = false;
        AppState.CalendarHolidays = false;

        var eventId = Guid.NewGuid();
        LocalData.Events.Add(new CalendarEvent(
            eventId,
            new DateTime(2027, 3, 4, 9, 30, 0),
            new DateTime(2027, 3, 4, 10, 15, 0),
            "Arzttermin",
            "Praxis",
            "Gesundheit",
            "Versicherungskarte mitnehmen"));

        var taskId = Guid.NewGuid();
        LocalData.Tasks.Add(new TaskItem
        {
            Id = taskId,
            Title = "Bericht schreiben",
            Detail = "Kapitel drei",
            Area = "Arbeit",
            Due = new DateTime(2027, 3, 5),
            IsDone = true
        });

        var noteId = Guid.NewGuid();
        LocalData.Notes.Add(new NoteItem(noteId, "Notiz", "Inhalt mit Umlauten: äöüß", "Ideen", new DateTime(2027, 3, 4, 12, 0, 0), true));

        var projectId = Guid.NewGuid();
        LocalData.Projects.Add(new ProjectItem(projectId, "Projekt", "Beschreibung", "Geplant", 42, "Nächster Schritt", "Im März"));

        var fileId = Guid.NewGuid();
        LocalData.Files.Add(new FileItem(fileId, "Brief", "PDF", 2048, new DateTime(2027, 3, 4, 8, 0, 0), "gespeichert.pdf"));

        Assert.True(LocalStore.Save());
        Assert.True(File.Exists(LocalStore.DataFilePath));
        var json = File.ReadAllText(LocalStore.DataFilePath);
        Assert.Contains("Testraum", json);
        Assert.Contains("Inhalt mit Umlauten: äöüß", json);

        // Einen Neustart simulieren: Zustand im Speicher zurücksetzen und neu laden.
        LocalData.ClearAll();
        AppState.OnboardingCompleted = false;
        AppState.IsDark = true;
        AppState.WorkspaceName = "Mein Klar";
        AppState.WeekStart = DayOfWeek.Monday;
        LocalStore.Load();

        Assert.True(AppState.OnboardingCompleted);
        Assert.False(AppState.IsDark);
        Assert.False(AppState.AnimationsEnabled);
        Assert.False(AppState.HintsEnabled);
        Assert.Equal(DayOfWeek.Sunday, AppState.WeekStart);
        Assert.Equal("Testraum", AppState.WorkspaceName);
        Assert.False(AppState.StartOnNotes);
        Assert.False(AppState.CalendarReminders);
        Assert.False(AppState.CalendarHolidays);
        Assert.Equal(SettingsCategory.General, AppState.SettingsCategory);

        var ev = Assert.Single(LocalData.Events);
        Assert.Equal(eventId, ev.Id);
        Assert.Equal("Arzttermin", ev.Title);
        Assert.Equal("Versicherungskarte mitnehmen", ev.Note);
        Assert.Equal(new DateTime(2027, 3, 4, 9, 30, 0), ev.Start);
        Assert.Equal(new DateTime(2027, 3, 4, 10, 15, 0), ev.End);

        var task = Assert.Single(LocalData.Tasks);
        Assert.Equal(taskId, task.Id);
        Assert.Equal("Bericht schreiben", task.Title);
        Assert.Equal("Kapitel drei", task.Detail);
        Assert.Equal("Arbeit", task.Area);
        Assert.Equal(new DateTime(2027, 3, 5), task.Due);
        Assert.True(task.IsDone);

        var note = Assert.Single(LocalData.Notes);
        Assert.Equal(noteId, note.Id);
        Assert.Equal("Inhalt mit Umlauten: äöüß", note.Excerpt);
        Assert.True(note.Pinned);

        var project = Assert.Single(LocalData.Projects);
        Assert.Equal(projectId, project.Id);
        Assert.Equal(42, project.Progress);
        Assert.Equal("Geplant", project.Status);

        var file = Assert.Single(LocalData.Files);
        Assert.Equal(fileId, file.Id);
        Assert.Equal("Brief", file.Title);
        Assert.Equal("2 KB", file.Size);
        Assert.Equal("gespeichert.pdf", file.StoredFileName);
    }

    [Fact]
    public void ResetAll_ClearsDataSettingsAndStoredFiles()
    {
        AppState.OnboardingCompleted = true;
        AppState.WorkspaceName = "Alter Raum";
        AppState.IsDark = false;
        AppState.WindowPlacementSaved = true;
        AppState.WindowMaximized = false;
        AppState.WindowLeft = 320;
        LocalData.Notes.Add(new NoteItem(Guid.NewGuid(), "Alt", "Weg damit", "Arbeit", DateTime.Now, true));

        var source = Path.Combine(_root, "quelle.txt");
        File.WriteAllText(source, "lokaler Inhalt");
        var imported = LocalStore.ImportFile(source);
        LocalData.Files.Add(imported);
        var storedPath = LocalStore.GetStoredFilePath(imported.StoredFileName);
        Assert.True(File.Exists(storedPath));
        Assert.True(LocalStore.Save());

        LocalStore.ResetAll();

        Assert.False(AppState.OnboardingCompleted);
        Assert.True(AppState.IsDark);
        Assert.False(AppState.WindowPlacementSaved);
        Assert.True(AppState.WindowMaximized);
        Assert.Equal("Mein Klar", AppState.WorkspaceName);
        Assert.Equal(DayOfWeek.Monday, AppState.WeekStart);
        Assert.Empty(LocalData.Notes);
        Assert.Empty(LocalData.Tasks);
        Assert.Empty(LocalData.Events);
        Assert.Empty(LocalData.Projects);
        Assert.Empty(LocalData.Files);
        Assert.False(File.Exists(storedPath));
        Assert.True(File.Exists(LocalStore.DataFilePath));

        LocalData.Notes.Add(new NoteItem(Guid.NewGuid(), "Nur im Speicher", "x", "Test", DateTime.Now, false));
        LocalStore.Load();
        Assert.Empty(LocalData.Notes);
        Assert.False(AppState.OnboardingCompleted);
    }

    [Fact]
    public void Load_UsesBackupWhenMainFileIsCorrupt()
    {
        AppState.WorkspaceName = "Gesicherter Raum";
        LocalData.Notes.Add(new NoteItem(Guid.NewGuid(), "Bleibt", "Inhalt", "Test", DateTime.Now, false));
        Assert.True(LocalStore.Save());
        Assert.True(LocalStore.Save());
        Assert.True(File.Exists(LocalStore.BackupFilePath));

        File.WriteAllText(LocalStore.DataFilePath, "{ kaputtes json");
        LocalStore.Load();

        Assert.Equal("Gesicherter Raum", AppState.WorkspaceName);
        Assert.Equal("Bleibt", Assert.Single(LocalData.Notes).Title);
        Assert.NotNull(LocalStore.LoadWarning);
        Assert.Contains("Sicherungskopie", LocalStore.LoadWarning);
        Assert.NotEmpty(Directory.GetFiles(LocalStore.DataDirectory, "klar.json.corrupt-*"));
    }

    [Fact]
    public void Load_IgnoresLegacyFolderMetadataAndKeepsFiles()
    {
        Directory.CreateDirectory(LocalStore.DataDirectory);
        File.WriteAllText(LocalStore.DataFilePath, """
            {
              "SchemaVersion": 1,
              "OnboardingCompleted": true,
              "Settings": { "IsDark": true, "CurrentFolder": "Arbeit", "StartOnToday": false },
              "Events": [],
              "Tasks": [],
              "Notes": [],
              "Projects": [],
              "Folders": ["Arbeit"],
              "Files": [
                {
                  "Id": "55555555-5555-5555-5555-555555555555",
                  "Folder": "Arbeit",
                  "Title": "Alte Datei",
                  "Kind": "PDF",
                  "SizeBytes": 2048,
                  "Modified": "2027-03-04T08:00:00",
                  "StoredFileName": "gespeichert.pdf"
                }
              ]
            }
            """);

        LocalStore.Load();

        var file = Assert.Single(LocalData.Files);
        Assert.Equal("Alte Datei", file.Title);
        Assert.Equal("PDF", file.Kind);
        Assert.Equal("gespeichert.pdf", file.StoredFileName);
        Assert.False(AppState.StartOnNotes);
        Assert.True(LocalStore.Save());

        var saved = File.ReadAllText(LocalStore.DataFilePath);
        Assert.DoesNotContain("\"Folders\":", saved);
        Assert.DoesNotContain("\"Folder\":", saved);
        Assert.DoesNotContain("\"CurrentFolder\":", saved);
        Assert.DoesNotContain("\"StartOnToday\":", saved);
        Assert.Contains("\"StartOnNotes\": false", saved);
    }

    [Fact]
    public void ImportFile_CopiesIntoLocalStorageAndDeleteRemovesIt()
    {
        Directory.CreateDirectory(LocalStore.DataDirectory);
        var sourceDirectory = Path.Combine(_root, "Quelle");
        Directory.CreateDirectory(sourceDirectory);
        var source = Path.Combine(sourceDirectory, "Mein Bericht.TXT");
        File.WriteAllText(source, "hallo");

        var item = LocalStore.ImportFile(source);
        var storedPath = LocalStore.GetStoredFilePath(item.StoredFileName);

        Assert.Equal("Mein Bericht", item.Title);
        Assert.Equal("TXT", item.Kind);
        Assert.Equal(5, item.SizeBytes);
        Assert.True(File.Exists(storedPath));
        Assert.Equal("hallo", File.ReadAllText(storedPath));
        Assert.NotEqual(source, storedPath);

        File.WriteAllText(source, "geändert");
        Assert.Equal("hallo", File.ReadAllText(storedPath));

        LocalStore.DeleteStoredFile(item.StoredFileName);
        Assert.False(File.Exists(storedPath));
        Assert.Throws<InvalidOperationException>(() => LocalStore.GetStoredFilePath("..\\fremd.txt"));
    }
}
