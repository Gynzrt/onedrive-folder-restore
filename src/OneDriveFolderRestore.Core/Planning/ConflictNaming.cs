namespace OneDriveFolderRestore.Core.Planning;

public static class ConflictNaming
{
    /// <summary>
    /// "C:\x\report.docx" -> "C:\x\report (OneDrive).docx", then "(OneDrive 2)", "(OneDrive 3)"...
    /// until <paramref name="isTaken"/> returns false.
    /// </summary>
    public static string NextFreeName(string path, string label, Func<string, bool> isTaken)
    {
        var dir = Path.GetDirectoryName(path) ?? string.Empty;
        var name = Path.GetFileName(path);
        var ext = Path.GetExtension(name);
        var stem = ext.Length > 0 && ext.Length < name.Length ? name[..^ext.Length] : name;
        if (ext.Length == name.Length)
        {
            ext = string.Empty; // dot-files such as ".gitconfig" have no stem to rename.
        }

        for (var n = 1; n < 10_000; n++)
        {
            var suffix = n == 1 ? $" ({label})" : $" ({label} {n})";
            var candidate = Path.Combine(dir, stem + suffix + ext);
            if (!isTaken(candidate))
            {
                return candidate;
            }
        }

        throw new IOException($"Could not find a free name for {path}");
    }
}
