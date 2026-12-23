namespace PdfFusion.App.Helpers;

/// <summary>Sudralayotgan element o'zini xira ko'rsatishi uchun.</summary>
public interface IDragAwareItem
{
    bool IsDragging { get; set; }
}

/// <summary>Ro'yxat ichida elementni yangi o'ringa ko'chirish so'rovi.</summary>
/// <param name="Item">Ko'chirilayotgan element.</param>
/// <param name="InsertIndex">Qo'yiladigan o'rin (element olib tashlanishidan oldingi indekslarda).</param>
public sealed record ReorderRequest(object Item, int InsertIndex);

/// <summary>Tashqaridan (Explorer) tashlangan fayllar va ularning qo'yiladigan o'rni.</summary>
public sealed record FileDropRequest(IReadOnlyList<string> Paths, int InsertIndex);
