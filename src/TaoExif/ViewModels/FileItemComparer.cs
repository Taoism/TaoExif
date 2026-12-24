using System.Collections;
using TaoExif.Core;

namespace TaoExif.ViewModels;

/// <summary>Sorts the file list by name or by a tag column's value; equal values are ordered by name.</summary>
public sealed class FileItemComparer(int column) : IComparer
{
    public const int NameColumn = -1;

    public bool IsTagColumn => column >= 0;

    public int Compare(object? x, object? y)
    {
        if (x is not FileItem a || y is not FileItem b)
            return 0;
        int c = IsTagColumn ? TagValueComparer.Instance.Compare(Value(a), Value(b)) : 0;
        if (c == 0)
            c = TagValueComparer.CompareNatural(a.Name, b.Name);
        return c != 0 ? c : string.CompareOrdinal(a.FullPath, b.FullPath);
    }

    private string? Value(FileItem item) => column < item.Values.Length ? item.Values[column] : null;
}
