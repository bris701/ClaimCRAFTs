using System.Windows;
using System.Windows.Controls;
using ClaimCRAFTs.Services;

namespace ClaimCRAFTs.Controls;

/// <summary>
/// Compact searchable multiselect. The selection is stored by player ID and never
/// generates REST requests; the parent redraws from its cached snapshot.
/// </summary>
public sealed class CharacterFilterButton : Button
{
    private IReadOnlyList<(string Id, string Name)> _owners = [];
    private ViewFilters? _filters;
    private Action? _changed;

    public CharacterFilterButton()
    {
        Padding = new Thickness(7, 3, 7, 3);
        Margin = new Thickness(0, 0, 5, 0);
        FontSize = 10;
        Background = new System.Windows.Media.SolidColorBrush(
            System.Windows.Media.Color.FromRgb(41, 51, 66));
        Foreground = System.Windows.Media.Brushes.White;
        BorderThickness = new Thickness(0);
        Cursor = System.Windows.Input.Cursors.Hand;
        ToolTip = "Select one or more characters. New claims show everyone.";
    }

    public void Configure(IEnumerable<(string Id, string Name)> owners,
        ViewFilters filters, Action changed)
    {
        _owners = owners.GroupBy(o => o.Id, StringComparer.Ordinal)
            .Select(g => g.First())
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
        var filter = _filters;
        var menu = new ContextMenu { PlacementTarget = this, MaxHeight = 370 };
        menu.SetResourceReference(ForegroundProperty, "DisplayTextBrush");

        var search = new TextBox
        {
            Margin = new Thickness(5), MinWidth = 210, Height = 27,
            ToolTip = "Filter character names", FontSize = 11
        };
        menu.Items.Add(search);
        var all = new MenuItem
        {
            Header = "Show All", IsCheckable = true, IsChecked = filter.AllPlayers,
            StaysOpenOnClick = true
        };
        all.Click += (_, _) =>
        {
            filter.AllPlayers = true;
            filter.PlayerIds.Clear();
            _changed?.Invoke();
            UpdateLabel();
            all.IsChecked = true;
            foreach (var item in menu.Items.OfType<MenuItem>().Skip(1))
                item.IsChecked = false;
        };
        menu.Items.Add(all);
        menu.Items.Add(new Separator());
        var options = new List<MenuItem>();
        foreach (var owner in _owners)
        {
            var id = owner.Id;
            var option = new MenuItem
            {
                Header = owner.Name, ToolTip = id, IsCheckable = true,
                IsChecked = !filter.AllPlayers && filter.PlayerIds.Contains(id),
                StaysOpenOnClick = true
            };
            option.Click += (_, _) =>
            {
                if (filter.AllPlayers)
                {
                    filter.AllPlayers = false;
                    filter.PlayerIds.Clear();
                }
                if (option.IsChecked)
                {
                    if (!filter.PlayerIds.Contains(id)) filter.PlayerIds.Add(id);
                }
                else filter.PlayerIds.Remove(id);
                all.IsChecked = false;
                UpdateLabel();
                _changed?.Invoke();
            };
            options.Add(option);
            menu.Items.Add(option);
        }
        search.TextChanged += (_, _) =>
        {
            var query = search.Text.Trim();
            foreach (var option in options)
                option.Visibility = query.Length == 0 ||
                    (option.Header?.ToString()?.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false)
                    ? Visibility.Visible : Visibility.Collapsed;
        };
        ContextMenu = menu;
        menu.IsOpen = true;
        search.Focus();
    }
}
