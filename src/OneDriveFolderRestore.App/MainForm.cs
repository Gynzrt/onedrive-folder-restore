using System.Diagnostics;
using System.Globalization;
using OneDriveFolderRestore.Core;
using OneDriveFolderRestore.Core.Discovery;
using OneDriveFolderRestore.Core.Execution;
using OneDriveFolderRestore.Core.Planning;
using OneDriveFolderRestore.Core.Scanning;
using OneDriveFolderRestore.Core.Text;

namespace OneDriveFolderRestore.App;

/// <summary>
/// Three-step window: 1. Scan (read-only) 2. Preview (dry run) 3. Copy.
/// All decisions are made by the Core library; this form only displays them.
/// </summary>
internal sealed class MainForm : Form
{
    private readonly RestoreService service = RestoreService.CreateDefault();

    private readonly Label title = new() { AutoSize = true, Font = new Font("Segoe UI", 14F, FontStyle.Bold) };
    private readonly Label tagline = new() { AutoSize = true, MaximumSize = new Size(1000, 0) };
    private readonly Button languageButton = new() { AutoSize = true };
    private readonly ListView folderList = NewList(checkBoxes: true);
    private readonly TextBox details = new() { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Height = 70, Dock = DockStyle.Fill };
    private readonly Label conflictLabel = new() { AutoSize = true };
    private readonly RadioButton keepBoth = new() { AutoSize = true, Checked = true };
    private readonly RadioButton skipConflicts = new() { AutoSize = true };
    private readonly CheckBox downloadCloud = new() { AutoSize = true };
    private readonly Button scanButton = new() { AutoSize = true };
    private readonly Button manualButton = new() { AutoSize = true };
    private readonly Button previewButton = new() { AutoSize = true, Enabled = false };
    private readonly Button copyButton = new() { AutoSize = true, Enabled = false };
    private readonly Button cancelButton = new() { AutoSize = true, Enabled = false };
    private readonly Button logButton = new() { AutoSize = true, Enabled = false };
    private readonly ListView fileList = NewList(checkBoxes: false);
    private readonly ProgressBar progress = new() { Dock = DockStyle.Fill };
    private readonly Label status = new() { AutoSize = true, MaximumSize = new Size(1100, 0) };

    private Strings text = new(LanguageDetection.FromCulture(CultureInfo.CurrentUICulture));
    private List<FolderPair> folders = [];
    private DiscoveryResult? discovery;
    private CopyPlan? plan;
    private string? lastLog;
    private CancellationTokenSource? cancellation;

    private readonly (string Source, string Destination)? initialPair;

    /// <param name="initialPair">Optional folders given on the command line (--source/--dest).</param>
    public MainForm((string Source, string Destination)? initialPair = null, Language? language = null)
    {
        this.initialPair = initialPair;
        if (language is { } l)
        {
            text = new Strings(l);
        }

        // Sizes are given in 96-DPI units and converted with LogicalToDeviceUnits, so the window
        // looks the same at 100 %, 150 % or 200 % display scaling. Fonts in points scale by themselves.
        AutoScaleMode = AutoScaleMode.None;
        Font = new Font("Segoe UI", 9.5F);
        var area = Screen.PrimaryScreen?.WorkingArea.Size ?? new Size(1280, 800);
        ClientSize = new Size(Math.Min(Px(1100), area.Width - 40), Math.Min(Px(780), area.Height - 60));
        MinimumSize = new Size(Math.Min(Px(800), area.Width), Math.Min(Px(600), area.Height));
        tagline.MaximumSize = new Size(Px(1000), 0);
        status.MaximumSize = new Size(Px(1050), 0);
        StartPosition = FormStartPosition.CenterScreen;
        BuildLayout();
        WireEvents();
        ApplyLanguage();
    }

    private static ListView NewList(bool checkBoxes) => new()
    {
        View = View.Details,
        FullRowSelect = true,
        CheckBoxes = checkBoxes,
        Dock = DockStyle.Fill,
        HideSelection = false,
    };

    private void BuildLayout()
    {
        var header = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, WrapContents = false };
        header.Controls.Add(title);
        header.Controls.Add(languageButton);

        var options = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown };
        options.Controls.AddRange([conflictLabel, keepBoth, skipConflicts, downloadCloud]);

        var buttons = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill };
        buttons.Controls.AddRange([scanButton, manualButton, previewButton, copyButton, cancelButton, logButton]);

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Padding = new Padding(10) };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));       // header
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));       // tagline
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, LogicalToDeviceUnits(150)));  // folders
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, LogicalToDeviceUnits(76)));   // details
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));       // options
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));       // buttons
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));   // files
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, LogicalToDeviceUnits(26)));   // progress
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));       // status
        root.Controls.Add(header);
        root.Controls.Add(tagline);
        root.Controls.Add(folderList);
        root.Controls.Add(details);
        root.Controls.Add(options);
        root.Controls.Add(buttons);
        root.Controls.Add(fileList);
        root.Controls.Add(progress);
        root.Controls.Add(status);
        Controls.Add(root);
    }

    private void WireEvents()
    {
        languageButton.Click += (_, _) =>
        {
            text = new Strings(text.Language == Language.Vietnamese ? Language.English : Language.Vietnamese);
            ApplyLanguage();
            RefreshFolderList();
        };
        scanButton.Click += async (_, _) => await ScanAsync();
        manualButton.Click += async (_, _) => await ChooseManualAsync();
        previewButton.Click += async (_, _) => await PreviewAsync();
        copyButton.Click += async (_, _) => await CopyAsync();
        cancelButton.Click += (_, _) => cancellation?.Cancel();
        logButton.Click += (_, _) => OpenLog();
        folderList.SelectedIndexChanged += (_, _) => ShowDetails();
        folderList.ItemCheck += (_, e) =>
        {
            if (folderList.Items[e.Index].Tag is FolderPair { IsSupported: false })
            {
                e.NewValue = CheckState.Unchecked; // unsupported folders cannot be selected
            }
        };
        folderList.ItemChecked += (_, _) => InvalidatePlan();
        keepBoth.CheckedChanged += (_, _) => InvalidatePlan();
        downloadCloud.CheckedChanged += (_, _) => InvalidatePlan();
        Shown += async (_, _) =>
        {
            if (initialPair is { } pair)
            {
                await RunBusy(async () =>
                {
                    folders = [service.CreateManualPair(pair.Source, pair.Destination)];
                    await ScanFoldersAsync();
                });
            }
        };
        FormClosing += (_, e) =>
        {
            if (cancellation is not null)
            {
                e.Cancel = true; // finish or cancel the current copy first
                cancellation.Cancel();
            }
        };
    }

    private void ApplyLanguage()
    {
        Text = text["AppTitle"];
        title.Text = text["AppTitle"];
        tagline.Text = text["Tagline"];
        languageButton.Text = text["Language"];
        scanButton.Text = text["Scan"];
        manualButton.Text = text["ChooseManual"];
        previewButton.Text = text["Preview"];
        copyButton.Text = text["Copy"];
        cancelButton.Text = text["Cancel"];
        logButton.Text = text["OpenLog"];
        conflictLabel.Text = text["ConflictPolicy"];
        keepBoth.Text = text["KeepBoth"];
        skipConflicts.Text = text["SkipConflicts"];
        downloadCloud.Text = text["DownloadCloud"];

        folderList.Columns.Clear();
        folderList.Columns.Add(text["Folder"], Px(170));
        folderList.Columns.Add(text["From"], Px(260));
        folderList.Columns.Add(text["To"], Px(200));
        folderList.Columns.Add(text["Files"], Px(70), HorizontalAlignment.Right);
        folderList.Columns.Add(text["Size"], Px(80), HorizontalAlignment.Right);
        folderList.Columns.Add(text["CloudOnly"], Px(110), HorizontalAlignment.Right);
        folderList.Columns.Add(text["Conflicts"], Px(80), HorizontalAlignment.Right);
        folderList.Columns.Add(text["Status"], Px(120));

        fileList.Columns.Clear();
        fileList.Columns.Add(text["Status"], Px(230));
        fileList.Columns.Add(text["From"], Px(430));
        fileList.Columns.Add(text["To"], Px(400));
    }

    private int Px(int logical) => LogicalToDeviceUnits(logical);

    private async Task ScanAsync()
    {
        await RunBusy(async () =>
        {
            discovery = await Task.Run(service.Discover);
            folders = [.. discovery.Folders];
            await ScanFoldersAsync();
            var notes = discovery.GlobalFindings.Select(f => "! " + text.Of(f.Code) + (f.Detail is null ? string.Empty : $" ({f.Detail})"));
            status.Text = folders.Count == 0 ? text["NoFolders"] : string.Join(System.Environment.NewLine, notes);
        });
    }

    private async Task ChooseManualAsync()
    {
        using var source = new FolderBrowserDialog { Description = text["From"], UseDescriptionForTitle = true };
        if (source.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        using var destination = new FolderBrowserDialog { Description = text["To"], UseDescriptionForTitle = true };
        if (destination.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        await RunBusy(async () =>
        {
            folders = [service.CreateManualPair(source.SelectedPath, destination.SelectedPath)];
            await ScanFoldersAsync();
        });
    }

    private List<FolderScan> scans = [];

    private async Task ScanFoldersAsync()
    {
        var snapshot = folders.ToList();
        scans = [.. await Task.Run(() => service.Scan(snapshot))];
        InvalidatePlan();
        RefreshFolderList();
    }

    private void RefreshFolderList()
    {
        folderList.BeginUpdate();
        folderList.Items.Clear();
        foreach (var folder in folders)
        {
            var scan = scans.FirstOrDefault(s => s.Folder == folder);
            var item = new ListViewItem(text.FolderLabel(folder)) { Tag = folder, Checked = folder.IsSupported };
            item.SubItems.Add(folder.SourcePath);
            item.SubItems.Add(folder.DestinationPath);
            item.SubItems.Add(scan?.FileCount.ToString(CultureInfo.CurrentCulture) ?? "–");
            item.SubItems.Add(scan is null ? "–" : Strings.Bytes(scan.TotalBytes));
            item.SubItems.Add(scan is null ? "–" : $"{scan.CloudOnlyCount} ({Strings.Bytes(scan.CloudOnlyBytes)})");
            item.SubItems.Add(scan?.ConflictCount.ToString(CultureInfo.CurrentCulture) ?? "–");
            item.SubItems.Add(folder.IsSupported ? text["Supported"] : text["NotSupported"]);
            if (!folder.IsSupported)
            {
                item.ForeColor = SystemColors.GrayText;
            }

            folderList.Items.Add(item);
        }

        folderList.EndUpdate();
        if (folderList.Items.Count > 0)
        {
            folderList.Items[0].Selected = true;
        }

        ShowDetails();
        previewButton.Enabled = scans.Count > 0;
    }

    private void ShowDetails()
    {
        if (folderList.SelectedItems.Count == 0 || folderList.SelectedItems[0].Tag is not FolderPair folder)
        {
            details.Text = string.Empty;
            return;
        }

        var lines = folder.Findings.Select(f => (f.IsBlocking ? "✖ " : "• ") + text.Of(f.Code) + (f.Detail is null ? string.Empty : $" – {f.Detail}"));
        var skipped = scans.FirstOrDefault(s => s.Folder == folder)?.SkippedDirectories.Select(d => $"• {d.Path} ({d.Reason})") ?? [];
        details.Text = string.Join(System.Environment.NewLine, lines.Concat(skipped));
    }

    private PlanOptions CurrentOptions() => new()
    {
        Conflicts = keepBoth.Checked ? ConflictPolicy.KeepBoth : ConflictPolicy.Skip,
        DownloadCloudOnlyFiles = downloadCloud.Checked,
    };

    private void InvalidatePlan()
    {
        plan = null;
        copyButton.Enabled = false;
    }

    private async Task PreviewAsync()
    {
        var selected = folderList.CheckedItems.Cast<ListViewItem>().Select(i => (FolderPair)i.Tag!).ToHashSet();
        var chosen = scans.Where(s => selected.Contains(s.Folder)).ToList();
        if (chosen.Count == 0)
        {
            status.Text = text["ScanFirst"];
            return;
        }

        var options = CurrentOptions();
        await RunBusy(async () =>
        {
            plan = await Task.Run(() => service.Plan(chosen, options));
            ShowPlan(plan);
        });
        copyButton.Enabled = plan is { CanExecute: true, CopyCount: > 0 };
    }

    private void ShowPlan(CopyPlan current)
    {
        fileList.BeginUpdate();
        fileList.Items.Clear();
        foreach (var item in current.Items)
        {
            var row = new ListViewItem(text.Of(item.Action));
            row.SubItems.Add(item.File.Source.FullPath);
            row.SubItems.Add(item.WillCopy ? item.TargetPath : string.Empty);
            if (item.NeedsDownload)
            {
                row.Text += " ☁";
            }

            fileList.Items.Add(row);
        }

        fileList.EndUpdate();
        var skipped = current.Items.Count - current.CopyCount;
        var summary = text.Format("PlanSummary", current.CopyCount, Strings.Bytes(current.CopyBytes), current.DownloadCount, Strings.Bytes(current.DownloadBytes), skipped);
        var blockers = current.Blockers.Select(b => text["Blocked"] + " " + (b.Blocker == PlanBlocker.NotEnoughFreeSpace
            ? text.Format("NotEnoughSpace", b.Detail, Strings.Bytes(current.Drives.First(d => d.Root == b.Detail).RequiredBytes + current.Options.ReserveBytes), Strings.Bytes(current.Drives.First(d => d.Root == b.Detail).AvailableBytes))
            : text.Format("UnsupportedFolder", b.Detail)));
        if (current.CompareFirstCount > 0)
        {
            summary += " " + text.Format("PlanCompareNote", current.CompareFirstCount);
        }

        status.Text = string.Join(System.Environment.NewLine, blockers.Prepend(summary));
    }

    private async Task CopyAsync()
    {
        if (plan is not { CanExecute: true } current)
        {
            return;
        }

        var question = text.Format("ConfirmCopy", current.CopyCount, Strings.Bytes(current.CopyBytes));
        if (MessageBox.Show(this, question, text["AppTitle"], MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
        {
            return;
        }

        cancellation = new CancellationTokenSource();
        var token = cancellation.Token;
        cancelButton.Enabled = true;
        progress.Maximum = Math.Max(1, current.Items.Count);
        var reporter = new Progress<CopyProgress>(p =>
        {
            progress.Value = Math.Min(progress.Maximum, p.Done);
            status.Text = text.Format("Working", Math.Min(p.Done + 1, p.Total), p.Total, p.CurrentFile);
        });

        try
        {
            await RunBusy(async () =>
            {
                var result = await Task.Run(() =>
                {
                    using var journal = JsonLinesJournal.CreateInDefaultDirectory();
                    return service.Execute(current, journal, reporter, token);
                });
                ShowResult(current, result);
            }, keepCancel: true);
        }
        finally
        {
            cancellation.Dispose();
            cancellation = null;
            cancelButton.Enabled = false;
            InvalidatePlan();
        }
    }

    private void ShowResult(CopyPlan current, ExecutionResult result)
    {
        lastLog = result.JournalPath;
        logButton.Enabled = lastLog is not null;
        fileList.BeginUpdate();
        fileList.Items.Clear();
        foreach (var o in result.Outcomes.OrderBy(o => o.Kind == OutcomeKind.Failed ? 0 : 1))
        {
            var row = new ListViewItem(text.Of(o.Kind) + (o.Kind == OutcomeKind.Failed ? $": {text.Of(o.Failure)}" : string.Empty));
            row.SubItems.Add(o.Item.File.Source.FullPath);
            row.SubItems.Add(o.WrittenPath ?? string.Empty);
            if (o.Kind == OutcomeKind.Failed)
            {
                row.ForeColor = Color.Firebrick;
            }

            fileList.Items.Add(row);
        }

        fileList.EndUpdate();
        var counts = Enum.GetValues<OutcomeKind>().Where(k => result.Count(k) > 0).Select(k => $"{text.Of(k)}: {result.Count(k)}");
        var headline = result.Cancelled ? text["Cancelled"] : result.HasFailures ? text["HasFailures"] : text["Done"];
        var lines = new List<string> { headline + "  " + string.Join(" · ", counts) };
        if (lastLog is not null)
        {
            lines.Add(text.Format("Log", lastLog));
        }

        if (current.Scans.Any(s => s.Folder.State == FolderState.RedirectedToOneDrive))
        {
            lines.Add(text["NextStepRedirected"]);
        }

        status.Text = string.Join(System.Environment.NewLine, lines);
        progress.Value = progress.Maximum;
    }

    private void OpenLog()
    {
        if (lastLog is not null && File.Exists(lastLog))
        {
            // Full path to Windows' own explorer.exe, no shell lookup; the log path is our own file.
            var explorer = Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.Windows), "explorer.exe");
            // Windows paths cannot contain '"', so quoting the path is enough.
            Process.Start(new ProcessStartInfo(explorer, $"/select,\"{lastLog}\"") { UseShellExecute = false })?.Dispose();
        }
    }

    private async Task RunBusy(Func<Task> work, bool keepCancel = false)
    {
        UseWaitCursor = true;
        scanButton.Enabled = manualButton.Enabled = previewButton.Enabled = copyButton.Enabled = false;
        folderList.Enabled = keepBoth.Enabled = skipConflicts.Enabled = downloadCloud.Enabled = false;
        try
        {
            await work();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            status.Text = ex.Message;
        }
        finally
        {
            UseWaitCursor = false;
            scanButton.Enabled = manualButton.Enabled = true;
            folderList.Enabled = keepBoth.Enabled = skipConflicts.Enabled = downloadCloud.Enabled = true;
            previewButton.Enabled = scans.Count > 0;
            cancelButton.Enabled = keepCancel && cancellation is not null;
        }
    }
}
