using OneDriveFolderRestore.Cli;
using OneDriveFolderRestore.Core;
using OneDriveFolderRestore.Core.Environment;
using OneDriveFolderRestore.Core.Execution;
using OneDriveFolderRestore.Core.Planning;
using OneDriveFolderRestore.Core.Text;
using OneDriveFolderRestore.Tests.Fakes;

namespace OneDriveFolderRestore.Tests.Unit;

public class CliTests
{
    private const string Src = @"C:\Users\an\OneDrive\Desktop";
    private const string Dst = @"C:\Users\an\Desktop";

    private readonly FakeFileSystem fs = new();
    private readonly FakeShell shell = new();
    private readonly FakeConfigReader config = new();

    public CliTests()
    {
        config.Accounts.Add(new OneDriveAccount("Personal", false, @"C:\Users\an\OneDrive", null));
        shell.KnownFolders[KnownFolderKind.Desktop] = Src;
    }

    private (int Code, string Output) Run(string stdin, params string[] args)
    {
        var service = new RestoreService(shell, config, fs, new FakeDownloader(fs));
        using var output = new StringWriter();
        var code = new CliApp(service, output, new StringReader(stdin), () => new NullJournal()).Run(args);
        return (code, output.ToString());
    }

    [Fact]
    public void Help_is_shown_without_arguments()
    {
        var (code, output) = Run(string.Empty);
        Assert.Equal(CliApp.ExitOk, code);
        Assert.Contains("ofr scan", output);
    }

    [Fact]
    public void Unknown_option_is_a_usage_error()
    {
        Assert.Equal(CliApp.ExitUsage, Run(string.Empty, "copy", "--force").Code);
        Assert.Equal(CliApp.ExitUsage, Run(string.Empty, "copy", "--source", "x").Code);
        Assert.Equal(CliApp.ExitUsage, Run(string.Empty, "scan", "--folder", "Downloads").Code);
    }

    [Fact]
    public void Scan_reports_folder_and_counts_in_vietnamese()
    {
        fs.AddFile(Src + @"\a.txt", "a");
        fs.AddFile(Src + @"\b.txt", "b", ScanAndPlanTests.CloudOnly);

        var (code, output) = Run(string.Empty, "scan", "--lang", "vi");

        Assert.Equal(CliApp.ExitOk, code);
        Assert.Contains("Desktop (Màn hình)", output);
        Assert.Contains("Số file: 2", output);
        Assert.Contains("Chỉ trên mây: 1", output);
        Assert.Empty(fs.Reads);
    }

    [Fact]
    public void Plan_is_a_dry_run()
    {
        fs.AddFile(Src + @"\a.txt", "a");
        var before = fs.Files.Count;

        var (code, output) = Run(string.Empty, "plan", "--list", "--lang", "en");

        Assert.Equal(CliApp.ExitOk, code);
        Assert.Contains("[Will copy]", output);
        Assert.DoesNotContain("compared by SHA-256", output);
        Assert.Equal(before, fs.Files.Count);
        Assert.False(fs.DirectoryExists(Dst));
    }

    [Fact]
    public void Plan_explains_that_same_size_files_are_compared_first()
    {
        fs.AddFile(Src + @"\a.txt", "a");
        fs.AddFile(Dst + @"\a.txt", "b");

        var (_, output) = Run(string.Empty, "plan", "--lang", "en");

        Assert.Contains("1 of these already exist on this PC with the same size", output);
        Assert.Contains("[Will copy with new name (unless identical)]", RunList());

        string RunList() => Run(string.Empty, "plan", "--list", "--lang", "en").Output;
    }

    [Fact]
    public void Copy_asks_for_confirmation_and_respects_no()
    {
        fs.AddFile(Src + @"\a.txt", "a");

        var (code, _) = Run("n\n", "copy", "--lang", "en");

        Assert.Equal(CliApp.ExitDeclined, code);
        Assert.False(fs.Files.ContainsKey(Dst + @"\a.txt"));
    }

    [Fact]
    public void Copy_with_yes_copies_and_prints_summary()
    {
        fs.AddFile(Src + @"\a.txt", "a");
        fs.AddFile(Dst + @"\a.txt", "different");

        var (code, output) = Run(string.Empty, "copy", "--yes", "--lang", "en");

        Assert.Equal(CliApp.ExitOk, code);
        Assert.Equal("a", fs.ReadText(Dst + @"\a (OneDrive).txt"));
        Assert.Equal("different", fs.ReadText(Dst + @"\a.txt"));
        Assert.Contains("Copied with new name (kept both): 1", output);
        Assert.Contains("Manage backup", output);
    }

    [Fact]
    public void Copy_is_blocked_when_space_is_short()
    {
        fs.AddFile(Src + @"\a.txt", "a");
        fs.FreeSpace = 10;

        var (code, output) = Run(string.Empty, "copy", "--yes", "--lang", "en");

        Assert.Equal(CliApp.ExitBlocked, code);
        Assert.Contains("Not enough free space", output);
        Assert.False(fs.DirectoryExists(Dst));
    }

    [Fact]
    public void Business_account_folders_are_reported_and_not_touched()
    {
        config.Accounts.Clear();
        config.Accounts.Add(new OneDriveAccount("Business1", true, @"C:\Users\an\OneDrive", null));
        fs.AddFile(Src + @"\a.txt", "a");

        var (code, output) = Run(string.Empty, "copy", "--yes", "--lang", "en");

        Assert.Contains("Work or school OneDrive account", output);
        Assert.Equal(CliApp.ExitOk, code);
        Assert.False(fs.DirectoryExists(Dst));
        Assert.Empty(fs.Reads);
    }

    [Fact]
    public void Options_are_parsed()
    {
        var o = CliOptions.Parse(["copy", "--folder", "desktop,Pictures", "--conflict", "skip", "--download-cloud-files", "--yes", "--lang", "vi"]);

        Assert.Equal(Command.Copy, o.Command);
        Assert.Equal([KnownFolderKind.Desktop, KnownFolderKind.Pictures], o.Folders!.Order());
        Assert.Equal(ConflictPolicy.Skip, o.Conflicts);
        Assert.True(o.DownloadCloudOnly);
        Assert.True(o.AssumeYes);
        Assert.Equal(Language.Vietnamese, o.Language);
    }
}
