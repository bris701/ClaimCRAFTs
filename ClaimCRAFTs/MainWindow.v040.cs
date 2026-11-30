using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using ClaimCRAFTs.Controls;
using ClaimCRAFTs.Models;
using ClaimCRAFTs.Services;

namespace ClaimCRAFTs;

public partial class MainWindow
{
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
        var container = new WrapPanel { Margin = new Thickness(0, 3, 0, 0) };
        if (_snapshot is null) return container;
        var picker = new CharacterFilterButton();
        picker.Configure(
            _snapshot.Projects.Select(c => (c.OwnerId, OwnerName(c)))
                .Concat(_snapshot.Claim.Members.Values.Select(member => (member.Id, member.Name))),
            _settings.ForClaim(_snapshot.Claim.Id).Main,
            () => OnFilterPreferencesChanged());
        container.Children.Add(picker);
        var sync = new CheckBox
        {
            Content = "Sync membership", Foreground = Brushes.White, FontSize = 10,
            Margin = new Thickness(2, 0, 0, 0), IsChecked = _settings.SyncMembershipFilters,
            VerticalAlignment = VerticalAlignment.Center,
            ToolTip = "Synchronize membership categories in both crafting windows"
        };
        sync.Click += (_, _) => SetMembershipSync(sync.IsChecked == true);
        container.Children.Add(sync);
        return container;
    }

    private void PassivesButton_Click(object sender, RoutedEventArgs e)
    {
        _passiveWindow ??= new PassiveWindow(this, _settings) { Owner = this };
        if (_passiveWindow.IsVisible)
        {
            if (_passiveWindow.WindowState == WindowState.Minimized)
                _passiveWindow.Open();
            else
                _passiveWindow.Close(); // Hiding never exits the app.
            return;
        }
        // When the companion is hidden, the main overlay avoids fetching passive
        // jobs entirely. Reopening explicitly requests a fresh combined snapshot.
        _passiveWindow.UpdateSnapshot(null);
        _passiveWindow.Open();
        RequestRefresh();
    }

    private void ClaimSelectorButton_Click(object sender, RoutedEventArgs e)
    {
        var menu = new ContextMenu { PlacementTarget = ClaimSelectorButton, MinWidth = 250 };
        menu.Items.Add(new MenuItem { Header = "Favorite claims", IsEnabled = false });
        foreach (var favorite in _settings.Favorites.ToArray())
        {
            var saved = favorite;
            var panel = new DockPanel { MinWidth = 210, LastChildFill = true };
            var remove = new Button
            {
                Content = "★", Foreground = Brushes.Gold, Background = Brushes.Transparent,
                BorderThickness = new Thickness(0), Cursor = Cursors.Hand, FontSize = 14,
                ToolTip = "Remove from favorites", Width = 25
            };
            DockPanel.SetDock(remove, Dock.Right);
            panel.Children.Add(remove);
            panel.Children.Add(new TextBlock
            {
                Text = saved.Name, VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(4, 0, 5, 0), FontSize = 11
            });
            var item = new MenuItem { Header = panel };
            item.Click += (_, _) =>
            {
                SelectClaim(new ClaimOption(saved.Id, saved.Name, saved.Region, null));
                menu.IsOpen = false;
            };
            remove.Click += (_, args) =>
            {
                args.Handled = true;
                ToggleFavorite(new ClaimOption(saved.Id, saved.Name, saved.Region, null));
                menu.IsOpen = false;
            };
            menu.Items.Add(item);
        }
        if (_settings.Favorites.Count == 0)
            menu.Items.Add(new MenuItem { Header = "No favorites yet", IsEnabled = false });
        menu.Items.Add(new Separator());
        var search = new MenuItem { Header = "Search / add claims…" };
        search.Click += (_, _) => OpenSettings();
        menu.Items.Add(search);
        ClaimSelectorButton.ContextMenu = menu;
        menu.IsOpen = true;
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
        RefreshFavoriteResults();
    }

    private Button FavoriteStar(ClaimOption claim)
    {
        var star = new Button
        {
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

    private void RefreshFavoriteResults()
    {
        FavoriteResults.Children.Clear();
        foreach (var saved in _settings.Favorites.ToArray())
        {
            var claim = new ClaimOption(saved.Id, saved.Name, saved.Region, null);
            var row = new DockPanel { LastChildFill = true, Margin = new Thickness(0, 0, 0, 4) };
            var star = FavoriteStar(claim);
            DockPanel.SetDock(star, Dock.Right);
            row.Children.Add(star);
            var button = new Button
            {
                Content = saved.Name, Style = (Style)FindResource("SecondaryButton"),
                HorizontalContentAlignment = HorizontalAlignment.Left,
                Padding = new Thickness(8, 6, 8, 6)
            };
            button.Click += (_, _) =>
            {
                SelectClaim(claim);
                SettingsView.Visibility = Visibility.Collapsed;
                OverviewView.Visibility = Visibility.Visible;
            };
            row.Children.Add(button);
            FavoriteResults.Children.Add(row);
        }
        if (FavoriteResults.Children.Count == 0)
            FavoriteResults.Children.Add(new TextBlock
            {
                Text = "Star a search result to save it here.",
                Foreground = Brushes.DarkGray, FontSize = 10,
                Margin = new Thickness(0, 0, 0, 5)
            });
    }
}
