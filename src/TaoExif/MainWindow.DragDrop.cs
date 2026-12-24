using Avalonia.Input;
using Avalonia.Platform.Storage;
using TaoExif.Core;

namespace TaoExif;

public sealed partial class MainWindow
{
    private void SetUpDragDrop()
    {
        DragDrop.SetAllowDrop(this, true);
        DragDrop.AddDragOverHandler(this, OnDragOver);
        DragDrop.AddDropHandler(this, OnDrop);
    }

    /// <summary>Files only, and not behind an open dialog.</summary>
    private bool CanDrop(DragEventArgs e) => OwnedWindows.Count == 0 && e.DataTransfer.Contains(DataFormat.File);

    private void OnDragOver(object? sender, DragEventArgs e)
    {
        e.DragEffects = CanDrop(e) ? e.DragEffects & (DragDropEffects.Copy | DragDropEffects.Link) : DragDropEffects.None;
        e.Handled = true;
    }

    private async void OnDrop(object? sender, DragEventArgs e)
    {
        e.Handled = true;
        if (!CanDrop(e))
            return;
        // read before the first await: the data is only valid during the event
        var paths = (e.DataTransfer.TryGetFiles() ?? []).Select(f => f.TryGetLocalPath()).OfType<string>().ToList();
        await OpenPathsAsync(paths);
    }

    /// <summary>Opens a folder, or the folder of the given files with those files selected.</summary>
    private async Task OpenPathsAsync(IReadOnlyList<string> paths)
    {
        var target = OpenTarget.From(paths);
        if (target == null)
        {
            SetStatus("Nothing to open: no local file or folder.");
            return;
        }
        // a name filter could hide the files asked for
        if (target.Files.Count > 0)
            FilterBox.Text = "";
        await OpenFolderAsync(target.Folder, select: target.Files);
        if (!ExifToolService.PathComparer.Equals(_currentFolder, target.Folder))
            return; // another folder was opened meanwhile

        var listed = _allFiles.Select(f => f.FullPath).ToHashSet(ExifToolService.PathComparer);
        int hidden = target.Files.Count(f => !listed.Contains(f));
        if (hidden > 0)
            SetStatus($"{hidden} file(s) not listed: hidden, or of a type that needs View → Show all file types.");
        else if (target.Skipped > 0)
            SetStatus($"Opened {target.Folder}; {target.Skipped} other item(s) skipped, one folder is shown at a time.");
    }
}
