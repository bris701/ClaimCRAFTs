using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using ClaimCRAFTs.Controls;
using ClaimCRAFTs.Models;
using ClaimCRAFTs.Services;

namespace ClaimCRAFTs;

public partial class MainWindow
{
    // Keep summary controls alive across individual craft updates. Replacing
    // the CharacterFilterButton while its Popup HWND is open previously left
    // the popup orphaned, sometimes on a different monitor.
    private StackPanel? _mainSummaryHeader;
    private TextBlock? _mainSummaryCount;
    private Button? _mainSummaryMembers;
    private Button? _mainSummaryNoPerms;
    private Button? _mainSummaryVisitors;
    private CharacterFilterButton? _mainCharacterPicker;
    private WindowSyncButton? _mainSyncButton;

    internal void OnFilterPreferencesChanged(bool saveOnly = false)
    {
        if (_closing) return;
        if (!saveOnly)
        {
            RenderOverview();
            _passiveWindow?.FiltersChanged();
        }
        _settingsSaveTimer.Stop();
        _settingsSaveTimer.Start();
    }

    private bool IsActiveVisible(CraftProject craft) =>
        _snapshot is not null &&
        _settings.ForClaim(_snapshot.Claim.Id).Main.Includes(
            craft.OwnerId, ClaimAccess.Classify(_snapshot.Claim, craft.OwnerId));

    internal bool GetMembershipVisibility(OwnerKind kind, bool passive)
    {
        if (_selectedClaimId is null) return true;
        var prefs = _settings.ForClaim(_selectedClaimId);
        var filters = passive ? prefs.Passive : prefs.Main;
        return kind switch
        {
            OwnerKind.Member => filters.Members,
            OwnerKind.NoPermissions => filters.NoPermissions,
            _ => filters.NonMembers
        };
    }

    private static void SetVisibility(ViewFilters filter, OwnerKind kind, bool on)
    {
        switch (kind)
        {
            case OwnerKind.Member: filter.Members = on; break;
            case OwnerKind.NoPermissions: filter.NoPermissions = on; break;
            case OwnerKind.NonMember: filter.NonMembers = on; break;
        }
    }

    internal void SetMembershipVisibility(OwnerKind kind, bool visible, bool passive)
    {
        if (_selectedClaimId is null) return;
        var views = _settings.ForClaim(_selectedClaimId);
        SetVisibility(passive ? views.Passive : views.Main, kind, visible);
        if (_settings.SyncMembershipFilters)
            SetVisibility(passive ? views.Main : views.Passive, kind, visible);
        OnFilterPreferencesChanged();
    }

    internal void SetMembershipSync(bool enabled)
    {
        _settings.SyncMembershipFilters = enabled;
        if (enabled && _selectedClaimId is not null)
        {
            var filters = _settings.ForClaim(_selectedClaimId);
            filters.Passive.Members = filters.Main.Members;
            filters.Passive.NoPermissions = filters.Main.NoPermissions;
            filters.Passive.NonMembers = filters.Main.NonMembers;
        }
        OnFilterPreferencesChanged();
    }

    private Button InteractiveBadge(string label, OwnerKind kind)
    {
        var enabled = GetMembershipVisibility(kind, passive: false);
        var button = new Button
        {
            Content = label, FontSize = 10, FontWeight = FontWeights.SemiBold,
            Style = (Style)FindResource("PrimaryButton"),
            Foreground = Brushes.White, Background = BadgeBrush(kind),
            BorderThickness = new Thickness(0), Padding = new Thickness(5, 2, 5, 2),
            Margin = new Thickness(0, 0, 4, 3), Opacity = enabled ? 1 : .40,
            Cursor = Cursors.Hand, ToolTip = "Click to show or hide this membership group"
        };
        button.Click += (_, _) => SetMembershipVisibility(
            kind, !GetMembershipVisibility(kind, passive: false), passive: false);
        return button;
    }

    private UIElement MainFilterControls()
    {
        // Fixed-width character picker and a separate, right-justified sync
        // row also fit at the main window's minimum supported width.
        var container = new Grid { Margin = new Thickness(0, 3, 0, 0) };
        container.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        container.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        container.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        container.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        if (_snapshot is null) return container;

        _mainCharacterPicker = new CharacterFilterButton();
        _mainCharacterPicker.Configure(
            _snapshot.Projects.Select(c => (c.OwnerId, OwnerName(c)))
                .Concat(_snapshot.Claim.Members.Values.Select(member => (member.Id, member.Name))),
            _settings.ForClaim(_snapshot.Claim.Id).Main,
            () => OnFilterPreferencesChanged(),
            _settings.ForClaim(_snapshot.Claim.Id).FavoriteCharacterIds);
        Grid.SetRow(_mainCharacterPicker, 0);
        Grid.SetColumn(_mainCharacterPicker, 0);
        container.Children.Add(_mainCharacterPicker);

        _mainSyncButton = new WindowSyncButton(
            _settings.SyncMembershipFilters, SetMembershipSync)
        {
            HorizontalAlignment = HorizontalAlignment.Right
        };
        Grid.SetRow(_mainSyncButton, 0);
        Grid.SetColumn(_mainSyncButton, 1);
        container.Children.Add(_mainSyncButton);

        void ArrangeSync()
        {
            // Keep both controls on one line when there is room, but retain
            // the full-width fixed picker and push sync to a right-aligned
            // second line at the main window's minimum width.
            var needed = _mainCharacterPicker.Width + _mainSyncButton.ActualWidth + 6;
            var narrow = container.ActualWidth < needed;
            Grid.SetRow(_mainSyncButton, narrow ? 1 : 0);
            Grid.SetColumnSpan(_mainCharacterPicker, narrow ? 2 : 1);
        }
        container.SizeChanged += (_, _) => ArrangeSync();
        _mainSyncButton.Loaded += (_, _) => ArrangeSync();
        return container;
    }

    private void PassivesButton_Click(object sender, RoutedEventArgs e)
    {
        if (_passiveWindow is null)
        {
            _passiveWindow = new PassiveWindow(this, _settings) { Owner = this };
            _passiveWindow.IsVisibleChanged += (_, _) => UpdatePassivesButton();
        }
        if (_passiveWindow.IsVisible && _passiveWindow.WindowState != WindowState.Minimized)
        {
            _passiveWindow.Close(); // Hide without destroying the snapshot.
            UpdatePassivesButton();
            return;
        }
        var needsInitialLoad = !_passiveWindow.HasSnapshotFor(_selectedClaimId);
        _passiveWindow.Open();
        UpdatePassivesButton();
        // Reopening never requests a redundant reload. The normal live/manual
        // refresh path will update data in place when new information arrives.
        if (needsInitialLoad) RequestRefresh();
    }

    private void UpdatePassivesButton()
    {
        var open = _passiveWindow?.IsVisible == true &&
                   _passiveWindow.WindowState != WindowState.Minimized;
        PassivesButton.Background = new SolidColorBrush(open
            ? Color.FromRgb(57, 76, 97) : Color.FromRgb(41, 51, 66));
        PassivesButton.ToolTip = open ? "Hide passive crafting monitor" : "Open passive crafting monitor";
    }

    private System.Windows.Controls.Primitives.Popup? _claimSearchPopup;

    private void ClaimSelectorButton_Click(object sender, RoutedEventArgs e)
    {
        if (_claimSearchPopup?.IsOpen == true)
        {
            _claimSearchPopup.IsOpen = false;
            return;
        }

        // Search is always at the top. Only the results scroll. This panel is
        // separate from the favorite-claims menu next to the claim selector.
        var root = new StackPanel();
        var search = new TextBox
        {
            Height = 30, FontSize = 12.5,
            Background = new SolidColorBrush(Color.FromRgb(13, 17, 24)),
            Foreground = Brushes.White, CaretBrush = Brushes.White,
            BorderBrush = new SolidColorBrush(Color.FromRgb(56, 69, 87)),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(8, 4, 8, 4),
            Margin = new Thickness(7, 7, 7, 4),
            ToolTip = "Search claim names"
        };
        root.Children.Add(search);
        var status = new TextBlock
        {
            Text = "Type at least two characters to search.",
            Foreground = Brushes.LightGray, FontSize = 10.5,
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(9, 2, 9, 5)
        };
        root.Children.Add(status);
        var results = new StackPanel();
        var scroll = new ScrollViewer
        {
            Content = results, MaxHeight = 310,
            Margin = new Thickness(5, 0, 3, 5),
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto
        };
        scroll.Resources[typeof(ScrollBar)] = FindResource("DarkScrollBar");
        root.Children.Add(scroll);
        var panel = new Border
        {
            Child = root,
            Background = new SolidColorBrush(Color.FromRgb(23, 30, 40)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(56, 69, 87)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(7),
            Width = Math.Max(310, ClaimSelectorButton.ActualWidth)
        };
        var popup = new System.Windows.Controls.Primitives.Popup
        {
            Child = panel,
            PlacementTarget = ClaimSelectorButton,
            Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom,
            VerticalOffset = 2,
            StaysOpen = false,
            AllowsTransparency = true
        };
        _claimSearchPopup = popup;
        CancellationTokenSource? request = null;

        async Task SearchAsync(string query, CancellationToken token)
        {
            try
            {
                await Task.Delay(400, token);
                if (query.Length < 2)
                {
                    if (popup.IsOpen)
                    {
                        results.Children.Clear();
                        status.Text = "Type at least two characters to search.";
                    }
                    return;
                }
                var found = await _api.SearchClaimsAsync(query, token);
                if (token.IsCancellationRequested || !popup.IsOpen || _claimSearchPopup != popup)
                    return;
                results.Children.Clear();
                status.Text = found.Count == 0 ? "No matching claims found."
                    : $"{found.Count} claim{(found.Count == 1 ? "" : "s")} found.";
                foreach (var claim in found)
                {
                    var item = claim;
                    var row = new DockPanel
                    {
                        LastChildFill = true, Margin = new Thickness(3, 0, 3, 3)
                    };
                    var star = FavoriteStar(item);
                    DockPanel.SetDock(star, Dock.Right);
                    row.Children.Add(star);
                    var button = new Button
                    {
                        Style = (Style)FindResource("PrimaryButton"),
                        Content = $"{item.Name} · Region {item.Region}",
                        Foreground = Brushes.White,
                        Background = new SolidColorBrush(Color.FromRgb(32, 42, 55)),
                        HorizontalContentAlignment = HorizontalAlignment.Left,
                        BorderThickness = new Thickness(0),
                        Padding = new Thickness(8, 6, 8, 6),
                        FontSize = 11, Cursor = Cursors.Hand,
                        ToolTip = $"Select {item.Name}"
                    };
                    button.Click += (_, _) =>
                    {
                        popup.IsOpen = false;
                        SelectClaim(item);
                    };
                    row.Children.Add(button);
                    results.Children.Add(row);
                }
                scroll.ScrollToTop();
            }
            catch (OperationCanceledException) { }
            catch (Exception error)
            {
                if (!popup.IsOpen || token.IsCancellationRequested) return;
                status.Text = $"Search failed: {error.Message}";
            }
        }

        search.TextChanged += (_, _) =>
        {
            request?.Cancel();
            request?.Dispose();
            request = new CancellationTokenSource();
            status.Text = "Searching…";
            _ = SearchAsync(search.Text.Trim(), request.Token);
        };
        popup.Closed += (_, _) =>
        {
            request?.Cancel();
            request?.Dispose();
            if (_claimSearchPopup == popup) _claimSearchPopup = null;
        };
        popup.IsOpen = true;
        Dispatcher.BeginInvoke(new Action(() => search.Focus()));
    }

    private void FavoritesButton_Click(object sender, RoutedEventArgs e)
    {
        var root = new StackPanel { MinWidth = 210 };
        root.Children.Add(new TextBlock
        {
            Text = "Favorite claims", FontSize = 11,
            Foreground = Brushes.LightGray, FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(9, 8, 6, 6)
        });
        var rows = new StackPanel();
        var popup = new System.Windows.Controls.Primitives.Popup
        {
            PlacementTarget = FavoritesButton,
            Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom,
            VerticalOffset = 2, StaysOpen = false, AllowsTransparency = true
        };
        void Rebuild()
        {
            rows.Children.Clear();
            if (_settings.Favorites.Count == 0)
                rows.Children.Add(new TextBlock
                {
                    Text = "No favorites yet. Star a search result.",
                    Foreground = Brushes.LightGray, FontSize = 10.5,
                    Margin = new Thickness(9, 6, 9, 10)
                });
            foreach (var saved in _settings.Favorites.ToArray())
            {
                var claim = new ClaimOption(saved.Id, saved.Name, saved.Region, null);
                var row = new DockPanel { LastChildFill = true, Margin = new Thickness(4, 1, 4, 1) };
                var star = new Button
                {
                    Style = (Style)FindResource("PrimaryButton"),
                    Content = "★", Foreground = Brushes.Gold,
                    Background = Brushes.Transparent, BorderThickness = new Thickness(0),
                    Width = 29, FontSize = 16, Cursor = Cursors.Hand,
                    ToolTip = "Remove from favorites"
                };
                DockPanel.SetDock(star, Dock.Right);
                row.Children.Add(star);
                var pick = new Button
                {
                    Style = (Style)FindResource("PrimaryButton"),
                    Content = claim.Name, Foreground = Brushes.White,
                    Background = new SolidColorBrush(Color.FromRgb(32, 42, 55)),
                    BorderThickness = new Thickness(0),
                    Padding = new Thickness(7, 6, 7, 6),
                    HorizontalContentAlignment = HorizontalAlignment.Left,
                    FontSize = 11, Cursor = Cursors.Hand
                };
                pick.Click += (_, _) =>
                {
                    popup.IsOpen = false;
                    SelectClaim(claim);
                };
                star.Click += (_, _) => { ToggleFavorite(claim); Rebuild(); };
                row.Children.Add(pick);
                rows.Children.Add(row);
            }
        }
        var scroll = new ScrollViewer
        {
            Content = rows, MaxHeight = 320,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Margin = new Thickness(4, 0, 4, 6)
        };
        scroll.Resources[typeof(ScrollBar)] = FindResource("DarkScrollBar");
        root.Children.Add(scroll);
        popup.Child = new Border
        {
            Child = root,
            Background = new SolidColorBrush(Color.FromRgb(23, 30, 40)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(56, 69, 87)),
            BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(7)
        };
        Rebuild();
        popup.IsOpen = true;
    }

    private bool IsFavorite(string claimId) =>
        _settings.Favorites.Any(f => f.Id == claimId);

    private void ToggleFavorite(ClaimOption claim)
    {
        var previous = _settings.Favorites.FirstOrDefault(f => f.Id == claim.Id);
        if (previous is not null) _settings.Favorites.Remove(previous);
        else _settings.Favorites.Add(new SavedClaim
        {
            Id = claim.Id, Name = claim.Name, Region = claim.Region
        });
        SaveSettings();
    }

    private Button FavoriteStar(ClaimOption claim)
    {
        var star = new Button
        {
            Style = (Style)FindResource("PrimaryButton"),
            Content = IsFavorite(claim.Id) ? "★" : "☆", FontSize = 17,
            Foreground = IsFavorite(claim.Id) ? Brushes.Gold : Brushes.LightGray,
            Background = Brushes.Transparent, BorderThickness = new Thickness(0),
            Width = 32, Cursor = Cursors.Hand,
            ToolTip = IsFavorite(claim.Id) ? "Remove from favorites" : "Add to favorites"
        };
        star.Click += (_, _) =>
        {
            ToggleFavorite(claim);
            star.Content = IsFavorite(claim.Id) ? "★" : "☆";
            star.Foreground = IsFavorite(claim.Id) ? Brushes.Gold : Brushes.LightGray;
        };
        return star;
    }


}
