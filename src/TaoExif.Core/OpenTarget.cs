namespace TaoExif.Core;

/// <summary>What to show for files and folders dropped on the window or given on the command line.</summary>
/// <param name="Folder">The folder to open.</param>
/// <param name="Files">Files in it to select (empty when a folder was given).</param>
/// <param name="Skipped">How many of the paths are not covered, because only one folder is shown at a time.</param>
public sealed record OpenTarget(string Folder, IReadOnlyList<string> Files, int Skipped)
{
    /// <summary>The first existing path decides the folder; null when none of them exists.</summary>
    public static OpenTarget? From(IEnumerable<string> paths)
    {
        var full = paths.Select(Path.GetFullPath).Where(Path.Exists).ToList();
        if (full.Count == 0)
            return null;
        if (Directory.Exists(full[0]))
            return new OpenTarget(full[0], [], full.Count - 1);

        string folder = Path.GetDirectoryName(full[0])!;
        var files = full
            .Where(p => File.Exists(p) && ExifToolService.PathComparer.Equals(Path.GetDirectoryName(p), folder))
            .ToList();
        return new OpenTarget(folder, files, full.Count - files.Count);
    }
}
