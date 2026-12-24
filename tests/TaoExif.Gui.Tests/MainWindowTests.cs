using System.ComponentModel;
using Avalonia;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Platform.Storage;
using TaoExif.Core;
using TaoExif.ViewModels;

namespace TaoExif.Gui.Tests;

public static class HeadlessApp
{
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>().UseHeadless(new AvaloniaHeadlessPlatformOptions()).WithInterFont();
}

/// <summary>The real main window on Avalonia's headless platform: nothing on screen, own settings file.</summary>
public sealed class MainWindowTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "taoexif-gui-" + Guid.NewGuid().ToString("N"));

    public MainWindowTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try
        {
            Directory.Delete(_dir, true);
        }
        catch (IOException)
        {
            // temp leftovers are harmless
        }
    }

    private string NewFolder(string name)
    {
        string folder = Path.Combine(_dir, name);
        Directory.CreateDirectory(folder);
        return folder;
    }

    /// <summary>Copies of the sample photo named by the keys, with the values as ISO.</summary>
    private async Task<string> NewPhotosAsync(string name, params (string File, int Iso)[] photos)
    {
        string folder = NewFolder(name);
        using var svc = new ExifToolService(ExifToolLocator.Locate(null) ?? throw new InvalidOperationException("exiftool not found"));
        foreach (var (file, iso) in photos)
        {
            string path = Path.Combine(folder, file);
            File.Copy(Path.Combine(AppContext.BaseDirectory, "assets", "sample.jpg"), path);
            await svc.WriteTagsAsync([path], [new TagWrite("ExifIFD:ISO", iso.ToString())], new WriteOptions());
        }
        return folder;
    }

    private async Task RunAsync(string startFolder, Func<MainWindow, Task> test)
    {
        string settingsPath = Path.Combine(_dir, "settings.json");
        new AppSettings { UpdateMode = "Off" }.Save(settingsPath);
        await using var session = HeadlessUnitTestSession.StartNew(typeof(HeadlessApp));
        await session.Dispatch(async () =>
        {
            var window = new MainWindow(startFolder, settingsPath);
            window.Show();
            try
            {
                await WaitAsync(() => window.StatusText.Text?.Contains(" in " + startFolder, StringComparison.Ordinal) == true && !window.Busy.IsVisible);
                await test(window);
            }
            finally
            {
                window.Close();
            }
            return true;
        }, CancellationToken.None);
    }

    private static async Task WaitAsync(Func<bool> condition)
    {
        var until = DateTime.UtcNow.AddSeconds(20);
        while (!condition())
        {
            Assert.True(DateTime.UtcNow < until, "Timed out");
            await Task.Delay(25);
        }
    }

    private static List<string> Rows(MainWindow w) => w.FileGrid.CollectionView.Cast<FileItem>().Select(f => f.Name).ToList();

    private static List<string> Selected(MainWindow w) => w.FileGrid.SelectedItems.Cast<FileItem>().Select(f => f.Name).ToList();

    private static async Task DropAsync(MainWindow w, params string[] paths)
    {
        var data = new DataTransfer();
        foreach (var p in paths)
        {
            IStorageItem? item = Directory.Exists(p)
                ? await w.StorageProvider.TryGetFolderFromPathAsync(p)
                : await w.StorageProvider.TryGetFileFromPathAsync(p);
            Assert.NotNull(item);
            data.Add(DataTransferItem.CreateFile(item));
        }
        var at = new Point(w.Width / 2, w.Height / 2);
        foreach (var type in new[] { RawDragEventType.DragEnter, RawDragEventType.DragOver, RawDragEventType.Drop })
            w.DragDrop(at, type, data, DragDropEffects.Copy);
    }

    [Fact]
    public async Task DroppedFilesAreSelectedInTheirFolder()
    {
        string start = NewFolder("start");
        string photos = await NewPhotosAsync("photos", ("a.jpg", 100), ("b.jpg", 200), ("c.jpg", 400));
        await RunAsync(start, async w =>
        {
            w.FilterBox.Text = "a";
            await DropAsync(w, Path.Combine(photos, "b.jpg"), Path.Combine(photos, "c.jpg"));
            await WaitAsync(() => w.PathBox.Text == photos && !w.Busy.IsVisible && Selected(w).Count > 0);
            await Task.Delay(400); // past the filter delay
            Assert.Equal(["a.jpg", "b.jpg", "c.jpg"], Rows(w));
            Assert.Equal(["b.jpg", "c.jpg"], Selected(w).Order());
        });
    }

    [Fact]
    public async Task DroppedFolderOpens()
    {
        string start = NewFolder("start");
        string photos = await NewPhotosAsync("photos", ("a.jpg", 100));
        await RunAsync(start, async w =>
        {
            await DropAsync(w, photos);
            await WaitAsync(() => w.PathBox.Text == photos && Rows(w).Count == 1);
        });
    }

    [Fact]
    public async Task TagColumnSortSurvivesOpeningAnotherFolder()
    {
        string one = await NewPhotosAsync("one", ("IMG_1.jpg", 1600), ("IMG_2.jpg", 200), ("IMG_10.jpg", 800));
        string two = await NewPhotosAsync("two", ("x.jpg", 3200), ("y.jpg", 100), ("z.jpg", 640));
        await RunAsync(one, async w =>
        {
            Assert.Equal(["IMG_1.jpg", "IMG_2.jpg", "IMG_10.jpg"], Rows(w));

            w.FileGrid.Columns.Single(c => Equals(c.Header, "ISO")).Sort(ListSortDirection.Ascending);
            await WaitAsync(() => Rows(w).SequenceEqual(["IMG_2.jpg", "IMG_10.jpg", "IMG_1.jpg"])); // the grid sorts in a posted call

            await DropAsync(w, Path.Combine(two, "x.jpg"));
            await WaitAsync(() => w.StatusText.Text?.Contains(" in " + two, StringComparison.Ordinal) == true && !w.Busy.IsVisible);
            Assert.Equal(["y.jpg", "z.jpg", "x.jpg"], Rows(w));
            Assert.Equal(["x.jpg"], Selected(w));
        });
    }
}
