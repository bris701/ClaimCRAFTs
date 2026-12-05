using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using ClaimCRAFTs.Models;
using ClaimCRAFTs.Services;

namespace ClaimCRAFTs;

public partial class PassiveWindow
{
    private bool _cardResizeActive;

    private void AttachCardViewport(StackPanel content, StackPanel lines,
        string station, string owner, int count, ClaimViewPreferences prefs)
    {
        var preferred = prefs.PreferredPassiveRows(station, owner);
        var visible = PassiveCardSizing.VisibleRows(count, preferred);
        var viewport = new ScrollViewer
        {
            Height = visible * PassiveCardSizing.RowHeight,
            Margin = new Thickness(6, 5, 6, 5),
            Content = lines,
            CanContentScroll = false,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Focusable = false,
            PanningMode = PanningMode.None
        };
        viewport.Resources.Add(typeof(ScrollBar), new Style(typeof(ScrollBar),
            (Style)FindResource("DarkScrollBar")));
        // Give the card's internal scrollbar priority; at either end the
        // wheel naturally continues moving the outer overview.
        viewport.PreviewMouseWheel += (_, e) =>
        {
            var step = e.Delta / 120d * PassiveCardSizing.RowHeight * 3;
            var target = Math.Clamp(viewport.VerticalOffset - step, 0, viewport.ScrollableHeight);
            if (Math.Abs(target - viewport.VerticalOffset) > .01)
                viewport.ScrollToVerticalOffset(target);
            else
                CategoryScroll.ScrollToVerticalOffset(CategoryScroll.VerticalOffset - step);
            e.Handled = true;
        };
        content.Children.Add(viewport);

        // A short card fits naturally by default. Long cards and any card
        // currently limited by a custom preference have the compact grip.
        if (count < PassiveCardSizing.DefaultRows && count <= visible) return;

        var grip = new Thumb
        {
            Height = 8, // same as the existing vertical scrollbar width
            Cursor = Cursors.SizeNS,
            Focusable = false,
            ToolTip = "Drag to resize by one craft line",
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        grip.SetResourceReference(FrameworkElement.StyleProperty, "PassiveCardResizeGrip");
        content.Children.Add(grip);

        var startY = 0d;
        var startRows = visible;
        var currentRows = visible;
        var active = false;
        grip.DragStarted += (_, _) =>
        {
            if (_dragSessionActive || _cardResizeActive)
            {
                grip.CancelDrag();
                return;
            }
            active = _cardResizeActive = true;
            startY = Mouse.GetPosition(this).Y;
            startRows = currentRows;
        };
        grip.DragDelta += (_, _) =>
        {
            if (!active) return;
            // Relative to the stable window, not the moving Thumb itself.
            // This avoids accumulating sub-row deltas or resizing twice.
            var target = PassiveCardSizing.SnapRows(startRows,
                Mouse.GetPosition(this).Y - startY, count);
            if (target == currentRows) return;
            currentRows = target;
            viewport.Height = currentRows * PassiveCardSizing.RowHeight;
        };
        grip.DragCompleted += (_, e) =>
        {
            if (!active) return;
            active = _cardResizeActive = false;
            if (e.Canceled)
            {
                currentRows = startRows;
                viewport.Height = currentRows * PassiveCardSizing.RowHeight;
            }
            else if (currentRows != startRows)
            {
                prefs.SetPreferredPassiveRows(station, owner, currentRows);
                _main.OnFilterPreferencesChanged(saveOnly: true);
            }
            // Live updates may have arrived while the mouse was captured.
            // Reconcile only after release, never remove the moving grip.
            QueueCardResize();
            if (_snapshotDirty || _needRebuild) Render();
        };
    }

    private static ScrollViewer? CardViewport(Border card) =>
        (card.Child as StackPanel)?.Children.OfType<ScrollViewer>().FirstOrDefault();

    private void RestoreCardScroll(Border oldCard, Border newCard)
    {
        var old = CardViewport(oldCard);
        var next = CardViewport(newCard);
        if (old is null || next is null || old.VerticalOffset <= 0) return;
        var offset = old.VerticalOffset;
        Dispatcher.BeginInvoke(new Action(() =>
        {
            if (next.IsLoaded) next.ScrollToVerticalOffset(Math.Min(offset, next.ScrollableHeight));
        }), DispatcherPriority.Loaded);
    }
}
