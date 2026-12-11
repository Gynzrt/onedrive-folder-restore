using OneDriveFolderRestore.Core.IO;
using OneDriveFolderRestore.Core.Scanning;

namespace OneDriveFolderRestore.Core.Planning;

/// <summary>Turns scan results into a dry-run plan. Reads metadata only; writes nothing.</summary>
public sealed class CopyPlanner(IFileSystem fileSystem)
{
    public CopyPlan Plan(IReadOnlyList<FolderScan> scans, PlanOptions options)
    {
        var items = new List<PlanItem>();
        var blockers = new List<(PlanBlocker, string)>();
        var reserved = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var scan in scans)
        {
            if (!scan.Folder.IsSupported)
            {
                blockers.Add((PlanBlocker.UnsupportedFolder, scan.Folder.Label));
                continue;
            }

            foreach (var file in scan.Files)
            {
                items.Add(PlanFile(file, options, reserved));
            }
        }

        var needs = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in items.Where(i => i.WillCopy))
        {
            Add(needs, item.TargetPath!, item.File.Source.Length);
            if (item.NeedsDownload)
            {
                // Downloading a cloud-only file also fills the drive that holds the OneDrive folder.
                Add(needs, item.File.Source.FullPath, item.File.Source.Length);
            }
        }

        var drives = new List<DriveSpace>();
        foreach (var (root, required) in needs)
        {
            var space = new DriveSpace(root, required, fileSystem.GetAvailableFreeSpace(root));
            drives.Add(space);
            if (!space.IsEnough(options.ReserveBytes))
            {
                blockers.Add((PlanBlocker.NotEnoughFreeSpace, root));
            }
        }

        return new CopyPlan(options, scans, items, drives, blockers);
    }

    /// <summary>
    /// True when the original name, or a "(OneDrive n)" copy from an earlier run, has the same size.
    /// The executor then compares hashes and skips the copy if the content is identical.
    /// </summary>
    private bool MayAlreadyBeThere(ScannedFile file, PlanOptions options) =>
        ConflictNaming.ExistingCandidates(file.DestinationPath, options.RenameLabel, fileSystem.PathExists)
            .Select(fileSystem.TryGetFile)
            .Any(e => e is { IsCloudOnly: false } && e.Length == file.Source.Length);

    private static void Add(Dictionary<string, long> needs, string path, long bytes)
    {
        var root = Path.GetPathRoot(Path.GetFullPath(path)) ?? path;
        needs[root] = needs.GetValueOrDefault(root) + bytes;
    }

    private PlanItem PlanFile(ScannedFile file, PlanOptions options, HashSet<string> reserved)
    {
        if (file.Ignore != IgnoreReason.None)
        {
            return new PlanItem(file, PlannedAction.SkipIgnored, null, false);
        }

        if (file.Source.IsCloudOnly && !options.DownloadCloudOnlyFiles)
        {
            return new PlanItem(file, PlannedAction.SkipCloudOnly, null, false);
        }

        if (!file.HasConflict && reserved.Add(file.DestinationPath))
        {
            return new PlanItem(file, PlannedAction.Copy, file.DestinationPath, false);
        }

        var compare = MayAlreadyBeThere(file, options);
        if (options.Conflicts == ConflictPolicy.Skip)
        {
            // Still compare when sizes match, so the report can say "already there" instead of "skipped".
            return new PlanItem(file, PlannedAction.SkipConflict, compare ? file.DestinationPath : null, compare);
        }

        var renamed = ConflictNaming.NextFreeName(
            file.DestinationPath,
            options.RenameLabel,
            candidate => reserved.Contains(candidate) || fileSystem.PathExists(candidate));
        reserved.Add(renamed);
        return new PlanItem(file, PlannedAction.CopyRenamed, renamed, compare);
    }
}
