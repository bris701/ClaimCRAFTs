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
    private List<string>? _favorites;
    private Action? _changed;
    private Popup? _popup;
    private bool _dirty;

    public bool IsPickerOpen => _popup?.IsOpen == true;

    public CharacterFilterButton()
    {
        Style = (Style)Application.Current.FindResource("PrimaryButton");
        Height = 27;
        Width = 235;
        HorizontalAlignment = HorizontalAlignment.Left;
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
        ViewFilters filters, Action changed, List<string>? favorites = null)
    {
        _owners = owners.GroupBy(o => o.Id, StringComparer.Ordinal)
            .Select(g => g.OrderBy(o => o.Name, StringComparer.OrdinalIgnoreCase).First())
            .OrderBy(o => o.Name, StringComparer.OrdinalIgnoreCase).ToArray();
        _filters = filters;
        if (!filters.AllPlayers && (filters.PlayerIds?.Count ?? 0) == 0)
            filters.AllPlayers = true;
        _favorites = favorites;
        _changed = changed;
        UpdateLabel();
    }

    private void UpdateLabel()
    {
        Content = _filters is null || _filters.AllPlayers
            ? "Characters: Show All ▾"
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

    public void DismissPicker()
    {
        if (_popup is { IsOpen: true } popup) popup.IsOpen = false;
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
            Padding = new Thickness(5, 4, 4, 4),
            Margin = new Thickness(4, 1, 30, 4),
            Height = 27,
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

        Border CheckMark(bool selected)
        {
            var border = new Border
            {
                Width = 15, Height = 15,
                BorderThickness = new Thickness(.85),
                CornerRadius = new CornerRadius(3),
                BorderBrush = selected ? SelectedBrush : MutedBrush,
                Background = selected ? Solid("#235D49") : Solid("#111922"),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 8, 0)
            };
            if (selected)
                border.Child = new TextBlock
                {
                    Text = "✓", FontSize = 11, FontWeight = FontWeights.SemiBold,
                    Foreground = Brushes.White,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    Margin = new Thickness(0, -2, 0, 0)
                };
            return border;
        }

        void RefreshResults()
        {
            // Reuse the exact same slim rounded checkbox as character rows.
            // Unicode checkboxes here previously bypassed the dark theme.
            var allInner = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Left,
                Width = 250
            };
            allInner.Children.Add(CheckMark(filters.AllPlayers));
            allInner.Children.Add(new TextBlock
            {
                Text = "Show All", FontSize = 11.5,
                Foreground = ForegroundBrush,
                VerticalAlignment = VerticalAlignment.Center
            });
            all.Content = allInner;
            all.Background = filters.AllPlayers ? Solid("#223C36") : PanelBrush;
            rows.Children.Clear();
            var term = search.Text.Trim();
            // Favorite characters appear first, with alphabetical ordering
            // inside each group. Show All stays above both groups.
            var matches = _owners.Where(o => term.Length == 0 ||
                o.Name.Contains(term, StringComparison.OrdinalIgnoreCase))
                .OrderBy(o => _favorites?.Contains(o.Id, StringComparer.Ordinal) == true ? 0 : 1)
                .ThenBy(o => o.Name, StringComparer.OrdinalIgnoreCase).ToArray();
            const int limit = 100;
            foreach (var owner in matches.Take(limit))
            {
                var id = owner.Id;
                var selected = !filters.AllPlayers && filters.PlayerIds.Contains(id);
                var isFavorite = _favorites?.Contains(id, StringComparer.Ordinal) == true;
                var row = new Grid { Margin = new Thickness(4, 0, 4, 1) };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                var star = new Button
                {
                    Style = (Style)Application.Current.FindResource("PrimaryButton"),
                    Content = isFavorite ? "★" : "☆", FontSize = 15.5,
                    Foreground = isFavorite ? Brushes.Gold : MutedBrush,
                    Background = Brushes.Transparent, BorderThickness = new Thickness(0),
                    Width = 26, Height = 27, Padding = new Thickness(0),
                    Cursor = Cursors.Hand,
                    ToolTip = isFavorite ? "Remove character favorite" : "Favorite this character"
                };
                star.Click += (_, _) =>
                {
                    if (_favorites is null) return;
                    if (!_favorites.Remove(id)) _favorites.Add(id);
                    _dirty = true;
                    RefreshResults();
                };
                Grid.SetColumn(star, 1);
                row.Children.Add(star);
                var name = new TextBlock
                {
                    Text = owner.Name, FontSize = 11.5,
                    Foreground = ForegroundBrush,
                    VerticalAlignment = VerticalAlignment.Center,
                    HorizontalAlignment = HorizontalAlignment.Left,
                    TextTrimming = TextTrimming.CharacterEllipsis
                };
                var inner = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    HorizontalAlignment = HorizontalAlignment.Left,
                    Width = 250
                };
                inner.Children.Add(CheckMark(selected));
                inner.Children.Add(name);
                var button = new Button
                {
                    Style = (Style)Application.Current.FindResource("PrimaryButton"),
                    Content = inner, HorizontalContentAlignment = HorizontalAlignment.Left,
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    Background = selected ? Solid("#223C36") : PanelBrush,
                    Foreground = ForegroundBrush, BorderThickness = new Thickness(0),
                    Padding = new Thickness(5, 4, 4, 4), Height = 27,
                    Cursor = Cursors.Hand, Tag = id, ToolTip = owner.Name
                };
                button.Click += (_, _) =>
                {
                    filters.ToggleCharacter(id);
                    _dirty = true;
                    UpdateLabel();
                    RefreshResults();
                };
                Grid.SetColumn(button, 0);
                row.Children.Add(button);
                rows.Children.Add(row);
            }
            footer.Text = matches.Length > limit
                ? $"Showing {limit} of {matches.Length:N0} matches. Type to narrow the list."
                : $"{matches.Length:N0} matching character{(matches.Length == 1 ? "" : "s")}";
            scroll.ScrollToTop();
        }
        all.Click += (_, _) =>
        {
            filters.ShowAllCharacters();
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
            MinWidth = 325, MaxWidth = 360,
            Child = panel
        };
        var popup = new Popup
        {
            PlacementTarget = this, Placement = PlacementMode.Bottom,
            VerticalOffset = 2,
            StaysOpen = false, AllowsTransparency = true,
            Child = content
        };
        var host = Window.GetWindow(this);
        void KeepAnchored(object? _, EventArgs __)
        {
            if (!popup.IsOpen) return;
            // Force WPF's popup HWND to recompute its PlacementTarget position,
            // including when the window moves between differently scaled monitors.
            var offset = popup.HorizontalOffset;
            popup.HorizontalOffset = offset + 0.1;
            popup.HorizontalOffset = offset;
        }
        if (host is not null)
        {
            host.LocationChanged += KeepAnchored;
            host.SizeChanged += KeepAnchored;
        }
        popup.Closed += (_, _) =>
        {
            if (host is not null)
            {
                host.LocationChanged -= KeepAnchored;
                host.SizeChanged -= KeepAnchored;
            }
            _popup = null;
            if (!_dirty) return;
            _dirty = false;
            _changed?.Invoke();
        };
        _popup = popup;
        DropdownDismissal.Attach(popup, this);
        popup.IsOpen = true;
        Dispatcher.BeginInvoke(new Action(() => { search.Focus(); Keyboard.Focus(search); }));
    }

    private static SolidColorBrush Solid(string hex) =>
        new((Color)ColorConverter.ConvertFromString(hex));
}
