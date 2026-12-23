using System.Runtime.InteropServices;

namespace PdfFusion.App.Helpers;

/// <summary>
/// Explorer kabi "tabiiy" tartiblash: "2.jpg" &lt; "10.jpg". Windows StrCmpLogicalW funksiyasidan foydalanadi.
/// </summary>
public sealed class NaturalStringComparer : IComparer<string?>
{
    public static NaturalStringComparer Instance { get; } = new();

    public int Compare(string? x, string? y)
    {
        if (ReferenceEquals(x, y))
        {
            return 0;
        }

        if (x is null)
        {
            return -1;
        }

        if (y is null)
        {
            return 1;
        }

        return NativeMethods.StrCmpLogicalW(x, y);
    }

    private static class NativeMethods
    {
        [DllImport("shlwapi.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        internal static extern int StrCmpLogicalW(string psz1, string psz2);
    }
}
