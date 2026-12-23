using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;

namespace PdfFusion.App.Helpers;

/// <summary>
/// ListBox uchun drag &amp; drop xatti-harakati:
/// 1) ichki tartiblash — maxsus ma'lumot formati orqali (Explorer'ga fayl sifatida chiqib ketmaydi);
/// 2) tashqi fayllarni (FileDrop) aniq o'ringa qo'shish.
/// Ikki oqim formati bo'yicha ajratilgani uchun bir-biri bilan to'qnashmaydi.
/// </summary>
public static class ListBoxReorderBehavior
{
    /// <summary>Ichki tartiblash uchun ma'lumot formati.</summary>
    public const string ReorderDataFormat = "PdfFusion.App.ReorderItem";

    private const double AutoScrollMargin = 36;
    private const double AutoScrollStep = 14;

    public static readonly DependencyProperty IsEnabledProperty = DependencyProperty.RegisterAttached(
        "IsEnabled", typeof(bool), typeof(ListBoxReorderBehavior), new PropertyMetadata(false, OnIsEnabledChanged));

    public static readonly DependencyProperty ReorderCommandProperty = DependencyProperty.RegisterAttached(
        "ReorderCommand", typeof(ICommand), typeof(ListBoxReorderBehavior), new PropertyMetadata(null));

    public static readonly DependencyProperty FileDropCommandProperty = DependencyProperty.RegisterAttached(
        "FileDropCommand", typeof(ICommand), typeof(ListBoxReorderBehavior), new PropertyMetadata(null));

    private static readonly DependencyProperty StateProperty = DependencyProperty.RegisterAttached(
        "State", typeof(DragState), typeof(ListBoxReorderBehavior), new PropertyMetadata(null));

    public static bool GetIsEnabled(DependencyObject element) => (bool)element.GetValue(IsEnabledProperty);

    public static void SetIsEnabled(DependencyObject element, bool value) => element.SetValue(IsEnabledProperty, value);

    public static ICommand? GetReorderCommand(DependencyObject element) => (ICommand?)element.GetValue(ReorderCommandProperty);

    public static void SetReorderCommand(DependencyObject element, ICommand? value) => element.SetValue(ReorderCommandProperty, value);

    public static ICommand? GetFileDropCommand(DependencyObject element) => (ICommand?)element.GetValue(FileDropCommandProperty);

    public static void SetFileDropCommand(DependencyObject element, ICommand? value) => element.SetValue(FileDropCommandProperty, value);

    private static void OnIsEnabledChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not ListBox listBox)
        {
            return;
        }

        if (e.NewValue is true)
        {
            listBox.AllowDrop = true;
            listBox.SetValue(StateProperty, new DragState());
            listBox.PreviewMouseLeftButtonDown += OnPreviewMouseLeftButtonDown;
            listBox.PreviewMouseMove += OnPreviewMouseMove;
            listBox.PreviewMouseLeftButtonUp += OnPreviewMouseLeftButtonUp;
            listBox.DragEnter += OnDragOver;
            listBox.DragOver += OnDragOver;
            listBox.DragLeave += OnDragLeave;
            listBox.Drop += OnDrop;
        }
        else
        {
            listBox.PreviewMouseLeftButtonDown -= OnPreviewMouseLeftButtonDown;
            listBox.PreviewMouseMove -= OnPreviewMouseMove;
            listBox.PreviewMouseLeftButtonUp -= OnPreviewMouseLeftButtonUp;
            listBox.DragEnter -= OnDragOver;
            listBox.DragOver -= OnDragOver;
            listBox.DragLeave -= OnDragLeave;
            listBox.Drop -= OnDrop;
            RemoveAdorner(listBox);
            listBox.ClearValue(StateProperty);
        }
    }

    private static DragState? GetState(ListBox listBox) => listBox.GetValue(StateProperty) as DragState;

    private static void OnPreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        var listBox = (ListBox)sender;
        var state = GetState(listBox);
        if (state is null)
        {
            return;
        }

        state.PendingItem = null;
        var source = e.OriginalSource as DependencyObject;

        // Tugmalar (o'chirish, yuqoriga/pastga) bosilganda sudrash boshlanmaydi.
        if (source.FindAncestorOrSelf<ButtonBase>() is not null)
        {
            return;
        }

        var container = source.FindAncestorOrSelf<ListBoxItem>();
        if (container is null)
        {
            return;
        }

        state.PendingItem = listBox.ItemContainerGenerator.ItemFromContainer(container);
        state.StartPoint = e.GetPosition(listBox);
    }

    private static void OnPreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        var state = GetState((ListBox)sender);
        if (state is not null)
        {
            state.PendingItem = null;
        }
    }

    private static void OnPreviewMouseMove(object sender, MouseEventArgs e)
    {
        var listBox = (ListBox)sender;
        var state = GetState(listBox);
        if (state is null || state.IsDragging || state.PendingItem is null || state.PendingItem == DependencyProperty.UnsetValue)
        {
            return;
        }

        if (e.LeftButton != MouseButtonState.Pressed)
        {
            state.PendingItem = null;
            return;
        }

        var position = e.GetPosition(listBox);
        if (Math.Abs(position.X - state.StartPoint.X) < SystemParameters.MinimumHorizontalDragDistance &&
            Math.Abs(position.Y - state.StartPoint.Y) < SystemParameters.MinimumVerticalDragDistance)
        {
            return;
        }

        var item = state.PendingItem;
        state.PendingItem = null;

        var command = GetReorderCommand(listBox);
        if (command is null || !command.CanExecute(new ReorderRequest(item, 0)))
        {
            return;
        }

        state.IsDragging = true;
        var dragAware = item as IDragAwareItem;
        if (dragAware is not null)
        {
            dragAware.IsDragging = true;
        }

        try
        {
            var data = new DataObject();
            data.SetData(ReorderDataFormat, item);
            DragDrop.DoDragDrop(listBox, data, DragDropEffects.Move);
        }
        finally
        {
            if (dragAware is not null)
            {
                dragAware.IsDragging = false;
            }

            state.IsDragging = false;
            RemoveAdorner(listBox);
        }
    }

    private static void OnDragOver(object sender, DragEventArgs e)
    {
        var listBox = (ListBox)sender;
        var position = e.GetPosition(listBox);
        var (insertIndex, lineY) = GetInsertPosition(listBox, position);
        e.Effects = DragDropEffects.None;

        if (TryGetReorderItem(listBox, e.Data, out var item))
        {
            var command = GetReorderCommand(listBox);
            if (command is not null && command.CanExecute(new ReorderRequest(item, insertIndex)))
            {
                e.Effects = DragDropEffects.Move;
            }
        }
        else if (TryGetFiles(e.Data, out var files))
        {
            var command = GetFileDropCommand(listBox);
            if (command is not null && command.CanExecute(new FileDropRequest(files, insertIndex)))
            {
                e.Effects = DragDropEffects.Copy;
            }
        }

        if (e.Effects == DragDropEffects.None)
        {
            RemoveAdorner(listBox);
        }
        else
        {
            ShowAdorner(listBox, lineY);
            AutoScroll(listBox, position);
        }

        e.Handled = true;
    }

    private static void OnDragLeave(object sender, DragEventArgs e)
    {
        var listBox = (ListBox)sender;
        var position = e.GetPosition(listBox);
        var inside = position.X >= 0 && position.Y >= 0 && position.X < listBox.ActualWidth && position.Y < listBox.ActualHeight;
        if (!inside)
        {
            RemoveAdorner(listBox);
        }
    }

    private static void OnDrop(object sender, DragEventArgs e)
    {
        var listBox = (ListBox)sender;
        var (insertIndex, _) = GetInsertPosition(listBox, e.GetPosition(listBox));
        RemoveAdorner(listBox);
        e.Handled = true;

        if (TryGetReorderItem(listBox, e.Data, out var item))
        {
            var request = new ReorderRequest(item, insertIndex);
            var command = GetReorderCommand(listBox);
            if (command?.CanExecute(request) == true)
            {
                command.Execute(request);
                e.Effects = DragDropEffects.Move;
            }

            return;
        }

        if (TryGetFiles(e.Data, out var files))
        {
            var request = new FileDropRequest(files, insertIndex);
            var command = GetFileDropCommand(listBox);
            if (command?.CanExecute(request) == true)
            {
                command.Execute(request);
                e.Effects = DragDropEffects.Copy;
            }
        }
    }

    private static bool TryGetReorderItem(ListBox listBox, IDataObject data, out object item)
    {
        item = null!;
        if (!data.GetDataPresent(ReorderDataFormat))
        {
            return false;
        }

        var value = data.GetData(ReorderDataFormat);
        if (value is null || !listBox.Items.Contains(value))
        {
            return false;
        }

        item = value;
        return true;
    }

    /// <summary>Explorer'dan tashlangan fayl yo'llarini oladi.</summary>
    public static bool TryGetFiles(IDataObject data, out IReadOnlyList<string> files)
    {
        files = [];
        if (!data.GetDataPresent(DataFormats.FileDrop))
        {
            return false;
        }

        try
        {
            if (data.GetData(DataFormats.FileDrop) is string[] { Length: > 0 } paths)
            {
                files = paths;
                return true;
            }
        }
        catch (System.Runtime.InteropServices.COMException)
        {
            // Ba'zi manbalar (masalan, virtual papkalar) FileDrop'ni to'g'ri bermaydi.
        }

        return false;
    }

    /// <summary>Kursor ostidagi qo'yish indeksi va chiziqning Y holati (ListBox koordinatalarida).</summary>
    private static (int Index, double LineY) GetInsertPosition(ListBox listBox, Point position)
    {
        var count = listBox.Items.Count;
        if (count == 0)
        {
            return (0, double.NaN);
        }

        var hit = listBox.InputHitTest(position) as DependencyObject;
        var container = hit.FindAncestorOrSelf<ListBoxItem>();
        if (container is not null)
        {
            var index = listBox.ItemContainerGenerator.IndexFromContainer(container);
            if (index >= 0)
            {
                var local = listBox.TranslatePoint(position, container);
                var top = container.TranslatePoint(new Point(0, 0), listBox).Y;
                return local.Y > container.ActualHeight / 2
                    ? (index + 1, top + container.ActualHeight)
                    : (index, top);
            }
        }

        // Elementlar ostidagi bo'sh joy — oxiriga qo'shiladi.
        if (listBox.ItemContainerGenerator.ContainerFromIndex(count - 1) is ListBoxItem last && last.IsVisible)
        {
            var bottom = last.TranslatePoint(new Point(0, last.ActualHeight), listBox).Y;
            if (position.Y >= bottom - 1)
            {
                return (count, bottom);
            }
        }

        if (listBox.ItemContainerGenerator.ContainerFromIndex(0) is ListBoxItem first && first.IsVisible)
        {
            var top = first.TranslatePoint(new Point(0, 0), listBox).Y;
            if (position.Y <= top + 1)
            {
                return (0, top);
            }
        }

        return (count, double.NaN);
    }

    private static void ShowAdorner(ListBox listBox, double lineY)
    {
        var state = GetState(listBox);
        if (state is null)
        {
            return;
        }

        if (state.Adorner is null)
        {
            var layer = AdornerLayer.GetAdornerLayer(listBox);
            if (layer is null)
            {
                return;
            }

            var brush = listBox.TryFindResource("AccentBrush") as Brush ?? SystemColors.HighlightBrush;
            state.Adorner = new InsertionAdorner(listBox, brush);
            layer.Add(state.Adorner);
        }

        state.Adorner.LineY = lineY;
    }

    private static void RemoveAdorner(ListBox listBox)
    {
        var state = GetState(listBox);
        if (state?.Adorner is null)
        {
            return;
        }

        AdornerLayer.GetAdornerLayer(listBox)?.Remove(state.Adorner);
        state.Adorner = null;
    }

    /// <summary>Kursor ro'yxat chetiga yaqinlashganda avtomatik aylantirish.</summary>
    private static void AutoScroll(ListBox listBox, Point position)
    {
        var scrollViewer = listBox.FindDescendant<ScrollViewer>();
        if (scrollViewer is null)
        {
            return;
        }

        if (position.Y < AutoScrollMargin)
        {
            scrollViewer.ScrollToVerticalOffset(scrollViewer.VerticalOffset - AutoScrollStep);
        }
        else if (position.Y > listBox.ActualHeight - AutoScrollMargin)
        {
            scrollViewer.ScrollToVerticalOffset(scrollViewer.VerticalOffset + AutoScrollStep);
        }
    }

    private sealed class DragState
    {
        public object? PendingItem { get; set; }

        public Point StartPoint { get; set; }

        public bool IsDragging { get; set; }

        public InsertionAdorner? Adorner { get; set; }
    }
}
