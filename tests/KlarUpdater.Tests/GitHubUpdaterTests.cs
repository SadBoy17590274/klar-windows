using KlarPrototype.Services;

namespace KlarUpdater.Tests;

public class GitHubUpdaterTests
{
    [Theory]
    [InlineData("v1.0.0", 1, 0, 0)]
    [InlineData("1.2.3", 1, 2, 3)]
    [InlineData("  V2.5  ", 2, 5, 0)]
    [InlineData("1.2.3+9fb6d9d", 1, 2, 3)]
    [InlineData("1.2.3-rc.1", 1, 2, 3)]
    public void TryParseVersion_AcceptsReleaseTagsAndProductVersions(
        string text, int major, int minor, int patch)
    {
        Assert.True(GitHubUpdater.TryParseVersion(text, out var version));
        Assert.Equal(new Version(major, minor, patch), version);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("v1")]
    [InlineData("1.2.3.4")]
    [InlineData("1.x.0")]
    [InlineData("-1.0.0")]
    [InlineData("nicht-eine-version")]
    public void TryParseVersion_RejectsInvalidValues(string? text)
    {
        Assert.False(GitHubUpdater.TryParseVersion(text, out _));
    }

    [Fact]
    public void NewerVersion_IsDetectedAndSameVersionIsNotAnUpdate()
    {
        Assert.True(GitHubUpdater.TryParseVersion("v1.1.0", out var newer));
        Assert.True(newer > new Version(1, 0, 0));

        Assert.True(GitHubUpdater.TryParseVersion("v1.0.0", out var same));
        Assert.False(same > new Version(1, 0, 0));
    }

    [Theory]
    [InlineData("https://github.com/SadBoy17590274/klar-windows/releases/download/v1.1.0/Klar-Setup-1.1.0-win-x64.exe", true)]
    [InlineData("https://github.com/SadBoy17590274/klar-windows/releases/download/v1.1.0/SHA256SUMS.txt", true)]
    [InlineData("http://github.com/SadBoy17590274/klar-windows/releases/download/v1.1.0/file.exe", false)]
    [InlineData("https://github.com.evil.example/SadBoy17590274/klar-windows/releases/download/v1.1.0/file.exe", false)]
    [InlineData("https://github.com/Other/Repository/releases/download/v1.1.0/file.exe", false)]
    [InlineData("https://objects.githubusercontent.com/example/file.exe", false)]
    [InlineData("not a url", false)]
    public void IsTrustedReleaseUrl_OnlyAllowsOwnHttpsReleaseDownloads(string url, bool expected)
    {
        Assert.Equal(expected, GitHubUpdater.IsTrustedReleaseUrl(url, out _));
    }

    [Fact]
    public void ExtractInstallerChecksum_ReadsTheMatchingSha256Line()
    {
        const string sums = """
            4695E67507479AB4EE5ED2A43837FC1441ED1D29429A725553D7BD1355BD3E42  Klar-Setup-1.1.0-win-x64.exe
            a6ff941a9084f8e80ff3c9b15d6a6bbf702bac057e068be59bab39d65cfa67b9  Klar-Portable-1.1.0-win-x64.zip
            """;

        Assert.Equal(
            "4695e67507479ab4ee5ed2a43837fc1441ed1d29429a725553d7bd1355bd3e42",
            GitHubUpdater.ExtractInstallerChecksum(sums, "Klar-Setup-1.1.0-win-x64.exe"));
        Assert.Equal(
            "a6ff941a9084f8e80ff3c9b15d6a6bbf702bac057e068be59bab39d65cfa67b9",
            GitHubUpdater.ExtractInstallerChecksum(sums, "Klar-Portable-1.1.0-win-x64.zip"));
        Assert.Null(GitHubUpdater.ExtractInstallerChecksum(sums, "Klar-Setup-9.9.9-win-x64.exe"));
        Assert.Null(GitHubUpdater.ExtractInstallerChecksum(null, "Klar-Setup-1.1.0-win-x64.exe"));
    }

    [Fact]
    public void ExtractInstallerChecksum_RejectsMalformedLines()
    {
        const string sums = "not-a-hash  Klar-Setup-1.1.0-win-x64.exe\n1234  Klar-Setup-1.1.0-win-x64.exe";
        Assert.Null(GitHubUpdater.ExtractInstallerChecksum(sums, "Klar-Setup-1.1.0-win-x64.exe"));
    }

    [Fact]
    public void TryExtractLatestInstaller_ReadsHighestStableInstallerFromLatestChecksums()
    {
        const string sums = """
            cd97d17f8bc3cf5d2e501b2304a2de34643f364214ad03eeacd4b0e0376046c1  Klar-Setup-1.9.0-win-x64.exe
            41c442ab23b846d67d7e397f17f58364d603001a9c14a8eced04dfd0365cae43  Klar-Portable-1.9.0-win-x64.zip
            0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef *Klar-Setup-1.10.0-win-x64.exe
            """;

        Assert.True(GitHubUpdater.TryExtractLatestInstaller(sums, out var version, out var fileName, out var sha256));
        Assert.Equal(new Version(1, 10, 0), version);
        Assert.Equal("Klar-Setup-1.10.0-win-x64.exe", fileName);
        Assert.Equal("0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef", sha256);
    }

    [Fact]
    public void TryExtractLatestInstaller_RejectsMissingOrMalformedStableInstaller()
    {
        const string sums = """
            not-a-hash  Klar-Setup-1.9.0-win-x64.exe
            0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef  Klar-Setup-1.9.0-rc.1-win-x64.exe
            0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef  Klar-Portable-1.9.0-win-x64.zip
            """;
        Assert.False(GitHubUpdater.TryExtractLatestInstaller(sums, out _, out _, out _));
        Assert.False(GitHubUpdater.TryExtractLatestInstaller(null, out _, out _, out _));
    }
}
