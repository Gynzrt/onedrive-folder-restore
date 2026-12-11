namespace OneDriveFolderRestore.Core.Planning;

public static class ConflictNaming
{
    public const int MaxVariants = 9_999;

    /// <summary>
    /// "C:\x\report.docx" -> "C:\x\report (OneDrive).docx", then "(OneDrive 2)", "(OneDrive 3)"...
    /// until <paramref name="isTaken"/> returns false.
    /// </summary>
    public static string NextFreeName(string path, string label, Func<string, bool> isTaken)
    {
        for (var n = 1; n <= MaxVariants; n++)
        {
            var candidate = Variant(path, label, n);
            if (!isTaken(candidate))
            {
                return candidate;
            }
        }

        throw new IOException($"Could not find a free name for {path}");
    }

    /// <summary>The n-th renamed variant: n = 1 gives "name (label).ext", n = 2 gives "name (label 2).ext".</summary>
    public static string Variant(string path, string label, int n)
    {
        var dir = Path.GetDirectoryName(path) ?? string.Empty;
        var name = Path.GetFileName(path);
        var ext = Path.GetExtension(name);
        if (ext.Length == name.Length)
        {
            ext = string.Empty; // dot-files such as ".gitconfig" have no stem to rename.
        }

        var stem = name[..^ext.Length];
        var suffix = n == 1 ? $" ({label})" : $" ({label} {n})";
        return Path.Combine(dir, stem + suffix + ext);
    }

    /// <summary>
    /// The original name followed by every renamed variant that already exists, in order. Used to
    /// recognise a file that an earlier run already copied under a "(OneDrive)" name.
    /// </summary>
    public static IEnumerable<string> ExistingCandidates(string path, string label, Func<string, bool> exists, int scanLimit = 50)
    {
        yield return path;
        for (var n = 1; n <= scanLimit; n++)
        {
            var variant = Variant(path, label, n);
            if (exists(variant))
            {
                yield return variant;
            }
        }
    }
}
