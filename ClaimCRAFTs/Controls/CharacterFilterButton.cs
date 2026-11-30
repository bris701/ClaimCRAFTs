using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using ClaimCRAFTs.Services;

namespace ClaimCRAFTs.Controls;

/// <summary>
/// A compact, dark, searchable multi-character picker. The header and search field
/// stay fixed while matching players scroll below. The parent is only notified
/// once the popup closes, allowing multiple changes without destroying the menu.
/// </summary>
public sealed class CharacterFilterButton : Button
{
    private static readonly Brush PanelBrush = Solid("#171E28");
    private static readonly Brush RowBrush = Solid("#202A37");
    private static readonly Brush PopupBorderBrush = Solid("#384557");
    private static readonly Brush ForegroundBrush = Solid("#E4EAF2");
    private static readonly Brush MutedBrush = Solid("#9BA8B8");
    private static readonly Brush SelectedBrush = Solid("#56D49B");

    private IReadOnlyList<(string Id, string Name)> _owners = [];
    private ViewFilters? _filters;
    private Action? _changed;
    private Popup? _popup;
    private bool _dirty;

    public bool IsPickerOpen => _popup?.IsOpen == true;

    public CharacterFilterButton()
    {
        Style = (Style)Application.Current.FindResource("PrimaryButton");
        Height = 27;
        Padding = new Thickness(10, 3, 10, 3);
        Margin = new Thickness(0, 0, 5, 0);
        FontSize = 12.5;
        FontWeight = FontWeights.SemiBold;
        Background = RowBrush;
        Foreground = ForegroundBrush;
        BorderThickness = new Thickness(0);
        Cursor = Cursors.Hand;
        ToolTip = "Search and select characters. Show All is the default.";
    }

    public void Configure(IEnumerable<(string Id, string Name)> owners,
        ViewFilters filters, Action changed)
    {
        _owners = owners.GroupBy(o => o.Id, StringComparer.Ordinal)
            .Select(g => g.OrderBy(o => o.Name, StringComparer.OrdinalIgnoreCase).First())
            .OrderBy(o => o.Name, StringComparer.OrdinalIgnoreCase).ToArray();
        _filters = filters;
        _changed = changed;
        UpdateLabel();
    }

    private void UpdateLabel()
    {
        Content = _filters is null || _filters.AllPlayers
            ? "Characters: All ▾"
            : $"Characters: {_filters.PlayerIds?.Distinct().Count() ?? 0} ▾";
    }

    protected override void OnClick()
    {
        base.OnClick();
        if (_filters is null) return;
        if (_popup?.IsOpen == true)
        {
            _popup.IsOpen = false;
            return;
        }
        OpenPicker();
    }

    private void OpenPicker()
    {
        var filters = _filters!;
        _dirty = false;
        var panel = new StackPanel();
        var search = new TextBox
        {
            Height = 29,
            FontSize = 12,
            Background = Solid("#0D1118"),
            Foreground = ForegroundBrush,
            CaretBrush = ForegroundBrush,
            BorderBrush = PopupBorderBrush,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(7, 4, 7, 4),
            Margin = new Thickness(7, 7, 7, 4),
            ToolTip = "Type to search available characters"
        };
        panel.Children.Add(search);

        var all = new Button
        {
            Style = (Style)Application.Current.FindResource("PrimaryButton"),
            HorizontalContentAlignment = HorizontalAlignment.Left,
            Background = RowBrush, Foreground = ForegroundBrush,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(8, 6, 8, 6),
            Margin = new Thickness(7, 1, 7, 4),
            FontSize = 11.5, Cursor = Cursors.Hand
        };
        panel.Children.Add(all);
        var line = new Border
        {
            Height = 1, Background = PopupBorderBrush,
            Margin = new Thickness(7, 1, 7, 3)
        };
        panel.Children.Add(line);
        var rows = new StackPanel();
        var scroll = new ScrollViewer
        {
            Content = rows, MaxHeight = 285,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Margin = new Thickness(4, 0, 2, 5)
        };
        scroll.Resources[typeof(ScrollBar)] =
            Application.Current.FindResource("DarkScrollBar");
        panel.Children.Add(scroll);
        var footer = new TextBlock
        {
            Foreground = MutedBrush, FontSize = 10,
            Margin = new Thickness(9, 0, 7, 7), TextWrapping = TextWrapping.Wrap
        };
        panel.Children.Add(footer);

        void RefreshResults()
        {
            all.Content = filters.AllPlayers ? "☑   Show All" : "☐   Show All";
            rows.Children.Clear();
            var term = search.Text.Trim();
            // The dropdown never creates hundreds of WPF controls at once.
            // Searching remains responsive even for very large claims.
            var matches = _owners.Where(o => term.Length == 0 ||
                o.Name.Contains(term, StringComparison.OrdinalIgnoreCase)).ToArray();
            const int limit = 100;
            foreach (var owner in matches.Take(limit))
            {
                var id = owner.Id;
                var selected = !filters.AllPlayers && filters.PlayerIds.Contains(id);
                var label = new TextBlock
                {
                    Text = selected ? "☑" : "☐",
                    FontFamily = new FontFamily("Segoe UI Symbol"),
                    Foreground = selected ? SelectedBrush : MutedBrush,
                    FontSize = 15, Width = 25,
                    VerticalAlignment = VerticalAlignment.Center
                };
                var name = new TextBlock
                {
                    Text = owner.Name, FontSize = 11.5,
                    Foreground = ForegroundBrush,
                    VerticalAlignment = VerticalAlignment.Center,
                    TextTrimming = TextTrimming.CharacterEllipsis
                };
                var inner = new StackPanel { Orientation = Orientation.Horizontal };
                inner.Children.Add(label);
                inner.Children.Add(name);
                var button = new Button
                {
                    Style = (Style)Application.Current.FindResource("PrimaryButton"),
                    Content = inner, HorizontalContentAlignment = HorizontalAlignment.Left,
                    Background = selected ? Solid("#223C36") : PanelBrush,
                    Foreground = ForegroundBrush, BorderThickness = new Thickness(0),
                    Padding = new Thickness(8, 4, 6, 4),
                    Cursor = Cursors.Hand, Tag = id, ToolTip = owner.Name
                };
                button.Click += (_, _) =>
                {
                    if (filters.AllPlayers)
                    {
                        filters.AllPlayers = false;
                        filters.PlayerIds.Clear();
                    }
                    if (!filters.PlayerIds.Remove(id)) filters.PlayerIds.Add(id);
                    _dirty = true;
                    UpdateLabel();
                    RefreshResults();
                };
                rows.Children.Add(button);
            }
            footer.Text = matches.Length > limit
                ? $"Showing {limit} of {matches.Length:N0} matches. Type to narrow the list."
                : $"{matches.Length:N0} matching character{(matches.Length == 1 ? "" : "s")}";
            scroll.ScrollToTop();
        }
        all.Click += (_, _) =>
        {
            filters.AllPlayers = true;
            filters.PlayerIds.Clear();
            _dirty = true;
            UpdateLabel();
            RefreshResults();
        };
        search.TextChanged += (_, _) => RefreshResults();
        RefreshResults();

        var content = new Border
        {
            Background = PanelBrush, BorderBrush = PopupBorderBrush,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(7),
            MinWidth = 275, MaxWidth = 340,
            Child = panel
        };
        var popup = new Popup
        {
            PlacementTarget = this, Placement = PlacementMode.Bottom,
            VerticalOffset = 2,
            StaysOpen = false, AllowsTransparency = true,
            Child = content
        };
        popup.Closed += (_, _) =>
        {
            _popup = null;
            if (!_dirty) return;
            _dirty = false;
            _changed?.Invoke();
        };
        _popup = popup;
        popup.IsOpen = true;
        Dispatcher.BeginInvoke(new Action(() => { search.Focus(); Keyboard.Focus(search); }));
    }

    private static SolidColorBrush Solid(string hex) =>
        new((Color)ColorConverter.ConvertFromString(hex));
}
