using System.Security.Cryptography;
using OneDriveFolderRestore.Core.Cloud;
using OneDriveFolderRestore.Core.IO;
using OneDriveFolderRestore.Core.Planning;

namespace OneDriveFolderRestore.Core.Execution;

/// <summary>
/// Carries out a <see cref="CopyPlan"/>. Safety rules enforced here:
/// <list type="bullet">
/// <item>Source files are only read, never modified, moved or deleted.</item>
/// <item>Existing files are never overwritten: data goes to a new temporary file that is renamed
/// into place only if the name is still free.</item>
/// <item>Every copy is verified: SHA-256 of what was read must equal SHA-256 of what is on disk.</item>
/// <item>A cloud-only file is downloaded first (if allowed); its content is never read half-way.</item>
/// </list>
/// </summary>
public sealed class CopyExecutor(IFileSystem fileSystem, ICloudFileDownloader downloader, IJournal journal)
{
    private const int BufferSize = 1 << 20;

    public ExecutionResult Execute(CopyPlan plan, IProgress<CopyProgress>? progress = null, CancellationToken cancellationToken = default)
    {
        if (!plan.CanExecute)
        {
            throw new InvalidOperationException("The plan has blockers and cannot be executed: "
                + string.Join(", ", plan.Blockers.Select(b => $"{b.Blocker} ({b.Detail})")));
        }

        journal.RunStarted(plan);
        var outcomes = new List<CopyOutcome>();
        var total = plan.Items.Count;
        var bytesTotal = plan.CopyBytes;
        long bytesDone = 0;
        var cancelled = false;

        foreach (var item in plan.Items)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                cancelled = true;
                break;
            }

            progress?.Report(new CopyProgress(outcomes.Count, total, bytesDone, bytesTotal, item.File.RelativePath));
            CopyOutcome outcome;
            try
            {
                outcome = Process(item, plan.Options, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                cancelled = true;
                break;
            }

            outcomes.Add(outcome);
            journal.Record(outcome);
            if (item.WillCopy)
            {
                bytesDone += item.File.Source.Length;
            }
        }

        progress?.Report(new CopyProgress(outcomes.Count, total, bytesDone, bytesTotal, string.Empty));
        var result = new ExecutionResult(outcomes, journal.Path, cancelled);
        journal.RunFinished(result);
        return result;
    }

    private CopyOutcome Process(PlanItem item, PlanOptions options, CancellationToken ct)
    {
        switch (item.Action)
        {
            case PlannedAction.SkipIgnored:
                return new CopyOutcome(item, OutcomeKind.SkippedIgnored, null, null, null, false);
            case PlannedAction.SkipCloudOnly:
                return new CopyOutcome(item, OutcomeKind.SkippedCloudOnly, null, null, null, false);
            case PlannedAction.SkipConflict when !item.CompareBeforeCopy:
                return new CopyOutcome(item, OutcomeKind.SkippedConflict, null, null, null, false);
        }

        var downloaded = false;
        try
        {
            var source = fileSystem.TryGetFile(item.File.Source.FullPath);
            if (source is null)
            {
                return Fail(item, FailureReason.SourceMissing, "Source file no longer exists.", downloaded);
            }

            if (source.IsCloudOnly)
            {
                if (!options.DownloadCloudOnlyFiles)
                {
                    return new CopyOutcome(item, OutcomeKind.SkippedCloudOnly, null, null, null, false);
                }

                try
                {
                    downloader.Download(source.FullPath, ct);
                }
                catch (CloudDownloadException ex)
                {
                    return Fail(item, FailureReason.DownloadFailed, ex.Message, downloaded);
                }

                downloaded = true;
                source = fileSystem.TryGetFile(source.FullPath);
                if (source is null)
                {
                    return Fail(item, FailureReason.SourceMissing, "Source file disappeared after download.", downloaded);
                }

                if (source.IsCloudOnly)
                {
                    return Fail(item, FailureReason.StillCloudOnlyAfterDownload, "File is still not available locally.", downloaded);
                }
            }

            if (item.CompareBeforeCopy)
            {
                var identical = FindIdenticalCopy(item, source, options, ct);
                if (identical is not null)
                {
                    return new CopyOutcome(item, OutcomeKind.AlreadyPresentIdentical, identical.Value.Path, identical.Value.Hash, identical.Value.Hash, downloaded);
                }
            }

            if (item.Action == PlannedAction.SkipConflict)
            {
                return new CopyOutcome(item, OutcomeKind.SkippedConflict, null, null, null, downloaded);
            }

            return CopyVerified(item, source, options, downloaded, ct);
        }
        catch (UnauthorizedAccessException ex)
        {
            return Fail(item, FailureReason.AccessDenied, ex.Message, downloaded);
        }
        catch (IOException ex)
        {
            return Fail(item, FailureReason.IoError, ex.Message, downloaded);
        }
    }

    private CopyOutcome CopyVerified(PlanItem item, FileEntry source, PlanOptions options, bool downloaded, CancellationToken ct)
    {
        var target = item.TargetPath!;
        var directory = Path.GetDirectoryName(target)!;
        fileSystem.CreateDirectory(directory);

        var temp = TemporaryPathFor(target);
        string sourceHash;

        // Set only once CreateNew has succeeded: if the name was taken by someone else in the
        // meantime, that file is not ours and must never be deleted.
        var createdTemp = false;
        try
        {
            using (var input = fileSystem.OpenRead(source.FullPath))
            using (var output = fileSystem.CreateNew(temp))
            using (var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256))
            {
                createdTemp = true;
                var buffer = new byte[BufferSize];
                int read;
                while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
                {
                    ct.ThrowIfCancellationRequested();
                    sha.AppendData(buffer, 0, read);
                    output.Write(buffer, 0, read);
                }

                output.Flush();
                if (output is FileStream fs)
                {
                    fs.Flush(flushToDisk: true);
                }

                sourceHash = Convert.ToHexString(sha.GetHashAndReset());
            }

            var after = fileSystem.TryGetFile(source.FullPath);
            if (after is null || after.Length != source.Length || after.LastWriteTimeUtc != source.LastWriteTimeUtc)
            {
                fileSystem.DeleteOwnTemporaryFile(temp);
                return Fail(item, FailureReason.SourceChangedDuringCopy, "The source file changed while it was being copied.", downloaded);
            }

            var writtenHash = HashFile(temp, ct);
            if (writtenHash != sourceHash)
            {
                fileSystem.DeleteOwnTemporaryFile(temp);
                return new CopyOutcome(item, OutcomeKind.Failed, null, sourceHash, writtenHash, downloaded, FailureReason.HashMismatch, "Written data does not match the source.");
            }

            var finalPath = PlaceWithoutOverwrite(temp, target, item, options);
            if (finalPath is null)
            {
                fileSystem.DeleteOwnTemporaryFile(temp);
                return new CopyOutcome(item, OutcomeKind.SkippedConflict, null, sourceHash, null, downloaded);
            }

            fileSystem.SetTimes(finalPath, source.CreationTimeUtc, source.LastWriteTimeUtc);
            var attributes = CloudAttributes.CopyableAttributes(source.Attributes);
            if (attributes != 0)
            {
                fileSystem.SetAttributes(finalPath, attributes);
            }

            var kind = PathsEqual(finalPath, item.File.DestinationPath) ? OutcomeKind.Copied : OutcomeKind.CopiedRenamed;
            return new CopyOutcome(item, kind, finalPath, sourceHash, writtenHash, downloaded);
        }
        catch
        {
            if (createdTemp)
            {
                TryDeleteTemporary(temp);
            }

            throw;
        }
    }

    /// <summary>
    /// Looks for a file with identical content at the original name or, unless conflicts are skipped,
    /// at a "(OneDrive n)" name left by an earlier run. Only same-size local files are hashed.
    /// </summary>
    private (string Path, string Hash)? FindIdenticalCopy(PlanItem item, FileEntry source, PlanOptions options, CancellationToken ct)
    {
        var candidates = options.Conflicts == ConflictPolicy.Skip
            ? [item.File.DestinationPath]
            : ConflictNaming.ExistingCandidates(item.File.DestinationPath, options.RenameLabel, fileSystem.PathExists);
        string? sourceHash = null;
        foreach (var candidate in candidates)
        {
            var existing = fileSystem.TryGetFile(candidate);
            if (existing is not { IsCloudOnly: false } || existing.Length != source.Length)
            {
                continue;
            }

            sourceHash ??= HashFile(source.FullPath, ct);
            if (HashFile(existing.FullPath, ct) == sourceHash)
            {
                return (existing.FullPath, sourceHash);
            }
        }

        return null;
    }

    /// <summary>
    /// Moves the verified temporary file to its final name. If another file took that name since the
    /// plan was made, the next free "(OneDrive n)" name is used, or the copy is dropped when the user
    /// chose to skip conflicts. Never overwrites.
    /// </summary>
    private string? PlaceWithoutOverwrite(string temp, string target, PlanItem item, PlanOptions options)
    {
        var candidate = target;
        for (var attempt = 0; attempt < 100; attempt++)
        {
            if (!fileSystem.PathExists(candidate))
            {
                try
                {
                    fileSystem.MoveNoOverwrite(temp, candidate);
                    return candidate;
                }
                catch (IOException) when (fileSystem.PathExists(candidate))
                {
                    // Lost a race with another program creating the same name; try the next one.
                }
            }

            if (options.Conflicts == ConflictPolicy.Skip)
            {
                return null;
            }

            candidate = ConflictNaming.NextFreeName(item.File.DestinationPath, options.RenameLabel, fileSystem.PathExists);
        }

        throw new IOException($"Could not place copy of {item.File.Source.FullPath}");
    }

    private string TemporaryPathFor(string target)
    {
        var temp = target + PhysicalFileSystem.TemporarySuffix;
        while (fileSystem.PathExists(temp))
        {
            temp = $"{target}.{Guid.NewGuid().ToString("N")[..8]}{PhysicalFileSystem.TemporarySuffix}";
        }

        return temp;
    }

    private string HashFile(string path, CancellationToken ct)
    {
        using var stream = fileSystem.OpenRead(path);
        using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer = new byte[BufferSize];
        int read;
        while ((read = stream.Read(buffer, 0, buffer.Length)) > 0)
        {
            ct.ThrowIfCancellationRequested();
            sha.AppendData(buffer, 0, read);
        }

        return Convert.ToHexString(sha.GetHashAndReset());
    }

    private void TryDeleteTemporary(string temp)
    {
        try
        {
            if (fileSystem.PathExists(temp))
            {
                fileSystem.DeleteOwnTemporaryFile(temp);
            }
        }
        catch (IOException)
        {
            // Best effort: a leftover *.ofr-partial file is ignored by later scans.
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private static bool PathsEqual(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    private static CopyOutcome Fail(PlanItem item, FailureReason reason, string message, bool downloaded) =>
        new(item, OutcomeKind.Failed, null, null, null, downloaded, reason, message);
}
