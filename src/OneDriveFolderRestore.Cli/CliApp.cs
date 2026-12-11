using OneDriveFolderRestore.Core;
using OneDriveFolderRestore.Core.Discovery;
using OneDriveFolderRestore.Core.Execution;
using OneDriveFolderRestore.Core.Planning;
using OneDriveFolderRestore.Core.Scanning;
using OneDriveFolderRestore.Core.Text;

namespace OneDriveFolderRestore.Cli;

internal sealed class CliApp(RestoreService service, TextWriter output, TextReader input, Func<IJournal> journalFactory)
{
    public const int ExitOk = 0;
    public const int ExitFailures = 1;
    public const int ExitUsage = 2;
    public const int ExitBlocked = 3;
    public const int ExitDeclined = 4;

    public int Run(string[] args)
    {
        CliOptions options;
        try
        {
            options = CliOptions.Parse(args);
        }
        catch (CliUsageException ex)
        {
            output.WriteLine(ex.Message);
            output.WriteLine();
            WriteHelp();
            return ExitUsage;
        }

        var text = new Strings(options.Language);
        if (options.Command == Command.Help)
        {
            WriteHelp();
            return ExitOk;
        }

        var folders = SelectFolders(options, text);
        if (folders.Count == 0)
        {
            output.WriteLine(text["NoFolders"]);
            return ExitOk;
        }

        var scans = service.Scan(folders);
        WriteScan(folders, scans, text);
        if (options.Command == Command.Scan)
        {
            return ExitOk;
        }

        var plan = service.Plan(scans, new PlanOptions { Conflicts = options.Conflicts, DownloadCloudOnlyFiles = options.DownloadCloudOnly });
        WritePlan(plan, text, options.ListFiles);
        if (!plan.CanExecute)
        {
            return ExitBlocked;
        }

        if (options.Command == Command.Plan || plan.CopyCount == 0)
        {
            return ExitOk;
        }

        if (!options.AssumeYes)
        {
            output.WriteLine();
            output.WriteLine(text.Format("ConfirmCopy", plan.CopyCount, Strings.Bytes(plan.CopyBytes)));
            output.Write("[y/N] ");
            var answer = input.ReadLine()?.Trim().ToLowerInvariant();
            if (answer is not ("y" or "yes" or "c" or "có" or "co"))
            {
                return ExitDeclined;
            }
        }

        using var journal = journalFactory();
        using var cancel = new CancellationTokenSource();
        ConsoleCancelEventHandler onCancel = (_, e) =>
        {
            e.Cancel = true;
            cancel.Cancel();
        };
        Console.CancelKeyPress += onCancel;
        try
        {
            var progress = new ActionProgress<CopyProgress>(p =>
            {
                if (p.CurrentFile.Length > 0)
                {
                    output.WriteLine(text.Format("Working", p.Done + 1, p.Total, p.CurrentFile));
                }
            });
            var result = service.Execute(plan, journal, progress, cancel.Token);
            WriteResult(plan, result, text);
            return result.HasFailures ? ExitFailures : ExitOk;
        }
        finally
        {
            Console.CancelKeyPress -= onCancel;
        }
    }

    private List<FolderPair> SelectFolders(CliOptions options, Strings text)
    {
        if (options.Source is not null)
        {
            return [service.CreateManualPair(options.Source, options.Destination!)];
        }

        var discovery = service.Discover();
        foreach (var finding in discovery.GlobalFindings)
        {
            output.WriteLine($"! {text.Of(finding.Code)}{(finding.Detail is null ? string.Empty : $": {finding.Detail}")}");
        }

        return discovery.Folders
            .Where(f => options.Folders is null || (f.Kind is { } k && options.Folders.Contains(k)))
            .ToList();
    }

    private void WriteScan(IReadOnlyList<FolderPair> folders, IReadOnlyList<FolderScan> scans, Strings text)
    {
        foreach (var folder in folders)
        {
            output.WriteLine();
            output.WriteLine($"== {text.FolderLabel(folder)}: {(folder.IsSupported ? text["Supported"] : text["NotSupported"])}");
            output.WriteLine($"   {text["From"]}: {folder.SourcePath}");
            output.WriteLine($"   {text["To"]}: {folder.DestinationPath}");
            foreach (var finding in folder.Findings)
            {
                output.WriteLine($"   {(finding.IsBlocking ? "x" : "-")} {text.Of(finding.Code)}");
            }

            var scan = scans.FirstOrDefault(s => s.Folder == folder);
            if (scan is null)
            {
                continue;
            }

            output.WriteLine($"   {text["Files"]}: {scan.FileCount}  {text["Size"]}: {Strings.Bytes(scan.TotalBytes)}  "
                + $"{text["CloudOnly"]}: {scan.CloudOnlyCount} ({Strings.Bytes(scan.CloudOnlyBytes)})  {text["Conflicts"]}: {scan.ConflictCount}");
            foreach (var skipped in scan.SkippedDirectories)
            {
                output.WriteLine($"   - skipped: {skipped.Path} ({skipped.Reason})");
            }
        }
    }

    private void WritePlan(CopyPlan plan, Strings text, bool list)
    {
        output.WriteLine();
        if (list)
        {
            foreach (var item in plan.Items)
            {
                var target = item.TargetPath is null || item.Action == PlannedAction.SkipConflict ? string.Empty : $" -> {item.TargetPath}";
                output.WriteLine($"  [{text.Of(item.Action)}] {item.File.Source.FullPath}{target}");
            }

            output.WriteLine();
        }

        var skipped = plan.Items.Count - plan.CopyCount;
        output.WriteLine(text.Format("PlanSummary", plan.CopyCount, Strings.Bytes(plan.CopyBytes), plan.DownloadCount, Strings.Bytes(plan.DownloadBytes), skipped));
        if (plan.CompareFirstCount > 0)
        {
            output.WriteLine(text.Format("PlanCompareNote", plan.CompareFirstCount));
        }
        foreach (var (blocker, detail) in plan.Blockers)
        {
            output.WriteLine($"x {text["Blocked"]} " + (blocker == PlanBlocker.NotEnoughFreeSpace
                ? FormatSpace(plan, detail, text)
                : text.Format("UnsupportedFolder", detail)));
        }
    }

    private static string FormatSpace(CopyPlan plan, string root, Strings text)
    {
        var drive = plan.Drives.First(d => d.Root == root);
        return text.Format("NotEnoughSpace", root, Strings.Bytes(drive.RequiredBytes + plan.Options.ReserveBytes), Strings.Bytes(drive.AvailableBytes));
    }

    private void WriteResult(CopyPlan plan, ExecutionResult result, Strings text)
    {
        output.WriteLine();
        foreach (var failed in result.Outcomes.Where(o => o.Kind == OutcomeKind.Failed))
        {
            output.WriteLine($"x {text.Of(OutcomeKind.Failed)}: {failed.Item.File.Source.FullPath} – {text.Of(failed.Failure)}");
        }

        foreach (var kind in Enum.GetValues<OutcomeKind>())
        {
            var count = result.Count(kind);
            if (count > 0)
            {
                output.WriteLine($"  {text.Of(kind)}: {count}");
            }
        }

        output.WriteLine(result.Cancelled ? text["Cancelled"] : result.HasFailures ? text["HasFailures"] : text["Done"]);
        if (result.JournalPath is not null)
        {
            output.WriteLine(text.Format("Log", result.JournalPath));
        }

        if (plan.Scans.Any(s => s.Folder.State == FolderState.RedirectedToOneDrive))
        {
            output.WriteLine(text["NextStepRedirected"]);
        }
    }

    private void WriteHelp() => output.WriteLine("""
        OneDrive Folder Restore (ofr) – copy Desktop/Documents/Pictures out of OneDrive back to this PC.
        Nothing is ever deleted or overwritten. OneDrive settings and the registry are not changed.

        Usage:
          ofr scan  [options]          Read-only: show which folders are in OneDrive and what they contain
          ofr plan  [options]          Dry run: show exactly what would be copied (writes nothing)
          ofr copy  [options] [--yes]  Copy, verifying every file with SHA-256, with a log

        Options:
          --folder Desktop,Documents   Only these folders (Desktop, Documents, Pictures, Music, Videos)
          --source PATH --dest PATH    Copy from a folder you choose instead of auto-detection
          --conflict keep-both|skip    Same name on the PC: keep both (default) or skip
          --download-cloud-files       Download cloud-only files first (default: skip them)
          --list                       List every file in the plan
          --lang vi|en                 Language (default: Windows display language)
          --yes                        Do not ask for confirmation

        Exit codes: 0 ok, 1 some files failed, 2 usage error, 3 blocked (space/unsupported), 4 declined.
        """);

    /// <summary>Reports immediately on the calling thread, so console lines stay in order.</summary>
    private sealed class ActionProgress<T>(Action<T> onReport) : IProgress<T>
    {
        public void Report(T value) => onReport(value);
    }
}
