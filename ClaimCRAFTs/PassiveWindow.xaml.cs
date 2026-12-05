using System.ComponentModel;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using ClaimCRAFTs.Controls;
using ClaimCRAFTs.Models;
using ClaimCRAFTs.Services;

namespace ClaimCRAFTs;

/// <summary>
/// Read-only secondary overlay. The main window owns REST, WebSocket, settings,
/// selection and application lifetime. Only visible countdown TextBlocks tick.
/// </summary>
public partial class PassiveWindow : Window
{
    private const string PlayerDrag = "ClaimCRAFTs.PassivePlayer";
    private const string StationDrag = "ClaimCRAFTs.PassiveStation";
    private readonly MainWindow _main;
    private readonly UserSettings _settings;
    private readonly DispatcherTimer _clock = new() { Interval = TimeSpan.FromSeconds(1) };
    // SizeChanged can fire dozens of times during a window resize, before the
    // ScrollViewer has measured its final viewport. Batch card reflows until
    // the width settles instead of shifting every card on every mouse pixel.
    private readonly DispatcherTimer _cardResizeTimer = new()
    {
        Interval = TimeSpan.FromMilliseconds(85)
    };
    private int _cardColumns;
    private double _cardWidth = 184;
    private bool _summaryRosterDirty = true;
    private readonly List<(TextBlock Label, DateTimeOffset Finish)> _timers = [];
    private readonly List<Border> _cards = [];
    private readonly Dictionary<string, SolidColorBrush> _surfaces =
        new(StringComparer.OrdinalIgnoreCase);
    private CraftSnapshot? _snapshot;
    private bool _shutdown;
    private bool _needRebuild = true;
    private bool _snapshotDirty = true;
    private bool _dragSessionActive;
    private string? _passiveSummaryClaimId;
    private CharacterFilterButton? _passivePicker;
    private QuickSearchBox? _passiveSearch;
    private string _passiveQuery = "";

    public void ResetQuickSearch()
    {
        _passiveQuery = "";
        _passiveSearch?.Reset();
    }

    private bool MatchesPassiveSearch(PassiveCraft craft) =>
        _snapshot is not null && CraftSearch.Matches(_passiveQuery, craft.ProductName,
            ClaimAccess.OwnerName(_snapshot.Claim, craft.OwnerId, craft.OwnerName));
    private readonly Dictionary<OwnerKind, Button> _passiveLegend = new();

    public PassiveWindow(MainWindow main, UserSettings settings)
    {
        InitializeComponent();
        _main = main;
        _settings = settings;
        Topmost = main.Topmost;
        InitializeMagnet();
        InitializeWorkspaceControls();
        SourceInitialized += (_, _) => { RestorePlacement(); EnsureInitialPlacement(); };
        IsVisibleChanged += (_, _) =>
        {
            if (IsVisible && WindowState == WindowState.Normal)
            {
                _clock.Start();
                if (_needRebuild || _snapshotDirty) Render();
                else TickTimers();
            }
            else _clock.Stop();
        };
        StateChanged += (_, _) =>
        {
            if (WindowState != WindowState.Normal)
                _clock.Stop();
            else if (IsVisible)
            {
                _clock.Start();
                if (_needRebuild || _snapshotDirty) Render();
                else TickTimers();
            }
        };
        Closing += OnClosing;
        _clock.Tick += (_, _) => TickTimers();
        _cardResizeTimer.Tick += (_, _) =>
        {
            _cardResizeTimer.Stop();
            ResizeCards();
        };
        Loaded += (_, _) => QueueCardResize();
    }

    public void UpdateSnapshot(CraftSnapshot? snapshot)
    {
        var previous = _snapshot;
        var changed = !SamePassive(previous, snapshot);
        if (!changed) return;
        // Only a different claim needs a new station tree. An ordinary
        // completion/collection may remove an owner from the roster, but
        // that is a picker update, not a reason to clear all visible cards.
        if (previous is null || snapshot is null ||
            previous.Claim.Id != snapshot.Claim.Id)
            _needRebuild = true;
        if (_needRebuild || previous is null || snapshot is null ||
            previous.Claim.Name != snapshot.Claim.Name ||
            previous.Claim.OwnerId != snapshot.Claim.OwnerId ||
            previous.Claim.Members.Count != snapshot.Claim.Members.Count ||
            previous.Claim.Members.Any(pair =>
                !snapshot.Claim.Members.TryGetValue(pair.Key, out var member) ||
                member != pair.Value) ||
            !previous.Passives.Select(c => (c.OwnerId, c.OwnerName)).ToHashSet()
                .SetEquals(snapshot.Passives.Select(c => (c.OwnerId, c.OwnerName))))
            _summaryRosterDirty = true;
        _snapshot = snapshot;
        _snapshotDirty = true;
        if (IsVisible) Render();
    }

    public void FiltersChanged()
    {
        _needRebuild = true;
        if (IsVisible) Render(force: true);
    }

    public bool HasSnapshotFor(string? claimId) =>
        claimId is not null && _snapshot?.Claim.Id == claimId;

    public void Open()
    {
        if (!IsVisible) Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        if (_needRebuild || _snapshotDirty) Render();
        else TickTimers();
        Activate();
    }

    public void CloseForShutdown()
    {
        _shutdown = true;
        SavePlacement();
        Close();
    }

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        SavePlacement();
        if (!_shutdown)
        {
            e.Cancel = true;
            Hide();
        }
    }

    private static bool SamePassive(CraftSnapshot? a, CraftSnapshot? b)
    {
        if (ReferenceEquals(a, b)) return true;
        if (a is null || b is null || a.Claim.Id != b.Claim.Id ||
            a.Passives.Count != b.Passives.Count ||
            a.Claim.Name != b.Claim.Name || a.Claim.OwnerId != b.Claim.OwnerId ||
            a.Claim.Members.Count != b.Claim.Members.Count) return false;
        foreach (var member in a.Claim.Members)
            if (!b.Claim.Members.TryGetValue(member.Key, out var other) || other != member.Value)
                return false;
        // The API returns stable ID ordering. Compare values, not record equality:
        // FunctionIds are freshly allocated arrays after every HTTP response.
        for (var i = 0; i < a.Passives.Count; i++)
        {
            var old = a.Passives[i];
            var cur = b.Passives[i];
            if (old.Id != cur.Id || old.OwnerId != cur.OwnerId ||
                old.OwnerName != cur.OwnerName || old.BuildingId != cur.BuildingId ||
                old.BuildingName != cur.BuildingName || old.RecipeId != cur.RecipeId ||
                old.RecipeName != cur.RecipeName || old.OutputName != cur.OutputName ||
                old.OutputTier != cur.OutputTier || !old.OutputNames.SequenceEqual(cur.OutputNames) ||
                old.Status != cur.Status ||
                old.Timestamp != cur.Timestamp || old.DurationSeconds != cur.DurationSeconds ||
                old.Slot != cur.Slot || !old.FunctionIds.SequenceEqual(cur.FunctionIds))
                return false;
        }
        return true;
    }

    private void Render(bool force = false)
    {
        if (!IsVisible || _dragSessionActive || _cardResizeActive ||
            (!force && !_needRebuild && !_snapshotDirty)) return;
        var completeRebuild = _needRebuild ||
            _renderedClaimId != _snapshot?.Claim.Id;
        _needRebuild = false;
        _snapshotDirty = false;
        var offset = CategoryScroll.VerticalOffset;
        if (completeRebuild)
        {
            _stationViews.Clear();
            _cards.Clear();
            _timers.Clear();
            CategoriesHost.Children.Clear();
            // The passive picker is also a popup anchor. Keep it attached when
            // rebuilding for changes within the SAME claim.
            if (_snapshot is null || _renderedClaimId != _snapshot.Claim.Id)
            {
                _passivePicker?.DismissPicker();
                _passivePicker = null;
                _passiveSearch = null;
                _passiveSummaryClaimId = null;
                _passiveLegend.Clear();
                SummaryHost.Content = null;
            }
        }
        if (_snapshot is null)
        {
            _renderedClaimId = null;
            HeaderLabel.Text = "Passives Overview";
            CategoriesHost.Children.Clear();
            SummaryHost.Content = Label("Waiting for claim data…", 12);
            return;
        }

        var claim = _snapshot.Claim;
        _renderedClaimId = claim.Id;
        HeaderLabel.Text = "Passives Overview";
        var preferences = _settings.ForClaim(claim.Id);
        var filters = preferences.Passive;
        var candidates = _snapshot.Passives.Where(MatchesPassiveSearch).ToArray();
        var visible = candidates
            .Where(c => filters.Includes(c.OwnerId, ClaimAccess.Classify(claim, c.OwnerId)))
            .ToArray();

        // The small pinned summary is stable during live updates. Updating its
        // TextBlocks avoids the empty-frame flash of recreating the whole header.
        if (completeRebuild || _summaryRosterDirty)
        {
            BuildSummary(claim, visible, preferences, candidates);
            _summaryRosterDirty = false;
        }
        else
        {
            RefreshSummaryCounts(visible);
            RefreshPassiveLegend(claim, preferences, candidates);
        }

        // A replacement/new card must have its final width BEFORE insertion,
        // never spend a rendered frame at its content's natural width.
        if (_cardColumns == 0) ResizeCards();
        var rows = PassivePresentation.Rows(visible);
        var ownerNames = _snapshot.Passives.GroupBy(c => c.OwnerId, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => ClaimAccess.OwnerName(
                claim, g.Key, g.First().OwnerName), StringComparer.Ordinal);
        var byStation = rows.GroupBy(r => r.Station, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.ToArray(), StringComparer.Ordinal);
        _timers.Clear();
        _cards.Clear();
        var activeStations = new HashSet<string>(StringComparer.Ordinal);
        var orderedElements = new List<UIElement>();

        if (rows.Count == 0)
        {
            // The empty state is the only full-element replacement in a normal
            // refresh; it occurs when every visible craft has disappeared.
            _stationViews.Clear();
            orderedElements.Add(new Border
            {
                Background = Solid("#1A202B"), CornerRadius = new CornerRadius(6),
                Padding = new Thickness(10),
                Child = Label("No passive crafts match the current filters.", 11)
            });
        }
        else
        {
            foreach (var station in PassivePresentation.StationOrder(preferences))
            {
                if (!byStation.TryGetValue(station, out var stationRows) ||
                    stationRows.Length == 0) continue;
                activeStations.Add(station);
                var stationOwners = stationRows
                    .Select(r => r.OwnerId)
                    .Distinct(StringComparer.Ordinal)
                    .Select(id => (Id: id, Name: ownerNames.GetValueOrDefault(id, id)));
                var stationOrder = PassivePresentation.PlayerOrder(
                    preferences, stationOwners, station);
                if (!_stationViews.TryGetValue(station, out var view))
                {
                    view = BuildCategory(station, stationRows, stationOrder, ownerNames, preferences);
                    _stationViews.Add(station, view);
                }
                else
                    ReconcileCategory(view, stationRows, stationOrder, ownerNames, preferences);
                orderedElements.Add(view.Root);
            }
        }
        foreach (var obsolete in _stationViews.Keys.Where(id => !activeStations.Contains(id)).ToArray())
            _stationViews.Remove(obsolete);

        // Update only changed children, not the entire visual tree. Most
        // PassiveCraftChanged events now replace one player card, at most.
        AlignChildren(CategoriesHost.Children, orderedElements);
        if (completeRebuild) QueueCardResize();
        if (completeRebuild)
        {
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (!IsVisible || _snapshot?.Claim.Id != claim.Id) return;
                CategoryScroll.ScrollToVerticalOffset(offset);
                QueueCardResize();
                TickTimers();
            }), DispatcherPriority.Loaded);
        }
        else TickTimers();
    }

    private void RefreshPassiveLegend(ClaimDetails claim, ClaimViewPreferences preferences,
        IReadOnlyList<PassiveCraft> candidates)
    {
        foreach (var kind in new[] { OwnerKind.Member, OwnerKind.NoPermissions, OwnerKind.NonMember })
        {
            if (!_passiveLegend.TryGetValue(kind, out var button)) continue;
            var count = ClaimAccess.PassiveOwnerCount(claim, candidates, preferences.Passive, kind);
            var label = kind switch { OwnerKind.Member => "Members", OwnerKind.NoPermissions => "No-Perms", _ => "Visitors" };
            button.Content = $"{label} {count}";
            button.Opacity = _main.GetMembershipVisibility(kind, passive: true) ? 1 : .40;
        }
    }

    private void BuildSummary(ClaimDetails claim, IReadOnlyList<PassiveCraft> visible,
        ClaimViewPreferences preferences, IReadOnlyList<PassiveCraft> candidates)
    {
        if (_passiveSummaryClaimId == claim.Id && SummaryHost.Content is Border)
        {
            RefreshSummaryCounts(visible);
            foreach (var kind in new[] { OwnerKind.Member, OwnerKind.NoPermissions, OwnerKind.NonMember })
            {
                if (!_passiveLegend.TryGetValue(kind, out var button)) continue;
                var count = ClaimAccess.PassiveOwnerCount(
                    claim, candidates, preferences.Passive, kind);
                var enabled = kind switch
                {
                    OwnerKind.Member => preferences.Passive.Members,
                    OwnerKind.NoPermissions => preferences.Passive.NoPermissions,
                    _ => preferences.Passive.NonMembers
                };
                var label = kind switch
                {
                    OwnerKind.Member => "Members",
                    OwnerKind.NoPermissions => "No-Perms",
                    _ => "Visitors"
                };
                button.Content = $"{label} {count}";
                button.Opacity = enabled ? 1 : .40;
            }
            _passivePicker?.Configure(_snapshot!.Passives.Select(c =>
                (c.OwnerId, ClaimAccess.OwnerName(claim, c.OwnerId, c.OwnerName)))
                .Concat(claim.Members.Values.Select(member => (member.Id, member.Name))),
                preferences.Passive, () => _main.OnFilterPreferencesChanged(),
                preferences.FavoriteCharacterIds);
            return;
        }

        _passivePicker?.DismissPicker();
        _passiveSummaryClaimId = claim.Id;
        _passiveLegend.Clear();
        var stack = new StackPanel();
        // The claim is already selected in Main; repeating its name wastes space.
        var counters = new WrapPanel { Margin = new Thickness(0, 3, 0, 2) };
        var ready = Count("Ready", visible.Count(c => c.Status == "Complete"), "#146D82");
        var processing = Count("Processing", visible.Count(c => c.Status == "Processing"), "#293D53");
        var queued = Count("Queued", visible.Count(c => c.Status == "Queued"), "#81701E");
        _readyCounter = (TextBlock)ready.Child;
        _processingCounter = (TextBlock)processing.Child;
        _queuedCounter = (TextBlock)queued.Child;
        counters.Children.Add(ready);
        counters.Children.Add(processing);
        counters.Children.Add(queued);
        // Counters appear below both filter controls, above the scrolling categories.

        var membership = new WrapPanel { Margin = new Thickness(0, 2, 0, 2) };
        foreach (var kind in new[] { OwnerKind.Member, OwnerKind.NoPermissions, OwnerKind.NonMember })
        {
            var enabled = kind switch
            {
                OwnerKind.Member => preferences.Passive.Members,
                OwnerKind.NoPermissions => preferences.Passive.NoPermissions,
                _ => preferences.Passive.NonMembers
            };
            // The legend counts unique characters, not their thousands of passive jobs.
            var count = ClaimAccess.PassiveOwnerCount(
                claim, candidates, preferences.Passive, kind);
            var (name, color) = kind switch
            {
                OwnerKind.Member => ("Members", "#1F7046"),
                OwnerKind.NoPermissions => ("No-Perms", "#99641F"),
                _ => ("Visitors", "#872B2D")
            };
            var button = new Button
            {
                Content = $"{name} {count}", FontSize = 10, FontWeight = FontWeights.SemiBold,
                Style = (Style)FindResource("PrimaryButton"),
                Foreground = Brushes.White, Background = Solid(color),
                BorderThickness = new Thickness(0), Padding = new Thickness(5, 2, 5, 2),
                Margin = new Thickness(0, 0, 4, 3),
                Opacity = enabled ? 1 : .40,
                ToolTip = "Unique characters with passive jobs. Click to show or hide.",
                Cursor = Cursors.Hand
            };
            button.Click += (_, _) => _main.SetMembershipVisibility(kind, !_main.GetMembershipVisibility(kind, passive: true), passive: true);
            membership.Children.Add(button);
            _passiveLegend[kind] = button;
        }
        stack.Children.Add(membership);

        var controls = new WrapPanel { Margin = new Thickness(0, 3, 0, 0) };
        var players = _snapshot!.Passives.Select(c =>
            (c.OwnerId, ClaimAccess.OwnerName(claim, c.OwnerId, c.OwnerName)));
        var picker = new CharacterFilterButton();
        picker.Configure(players.Concat(claim.Members.Values.Select(member =>
            (member.Id, member.Name))), preferences.Passive,
            () => _main.OnFilterPreferencesChanged(), preferences.FavoriteCharacterIds);
        _passivePicker = picker;
        controls.Children.Add(picker);
        stack.Children.Add(controls);
        _passiveSearch = new QuickSearchBox(_passiveQuery, query =>
        {
            _passiveQuery = query;
            _snapshotDirty = true;
            Render(force: true);
        }) { Width = picker.Width, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 3, 0, 0) };
        stack.Children.Add(_passiveSearch);
        stack.Children.Add(new Border
        {
            Height = 1, Background = Solid("#354152"), Margin = new Thickness(0, 5, 0, 5)
        });
        stack.Children.Add(counters);
        SummaryHost.Content = new Border
        {
            Background = Solid("#202A37"), CornerRadius = new CornerRadius(6),
            Padding = new Thickness(8, 5, 8, 6), Child = stack
        };
    }

    private StationView BuildCategory(string station, IReadOnlyList<PassiveRow> rows,
        IReadOnlyList<string> ownerOrder, IReadOnlyDictionary<string, string> ownerNames,
        ClaimViewPreferences prefs)
    {
        var outer = new StackPanel { Margin = new Thickness(0, 0, 0, 4) };
        var bar = new Grid { Background = Brushes.Transparent };
        bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        bar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var grip = DragHandle();
        Grid.SetColumn(grip, 2);
        bar.Children.Add(grip);
        var collapse = prefs.CollapsedPassiveCategories.Contains(station);
        var expand = new Button
        {
            Content = $"{(collapse ? "▸" : "▾")} {station} ({rows.Sum(r => r.Quantity)})",
            Style = (Style)FindResource("CraftCategoryToggleButton"),
            Foreground = Brushes.White, FontSize = 11, FontWeight = FontWeights.SemiBold
        };
        Grid.SetColumn(expand, 0);
        bar.Children.Add(expand);
        var separator = new Border
        {
            Background = Solid("#526173"), Height = 1,
            Margin = new Thickness(5, 0, 5, 0),
            VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false
        };
        Grid.SetColumn(separator, 1);
        bar.Children.Add(separator);
        var category = new Border
        {
            Background = Solid("#171E28"), CornerRadius = new CornerRadius(6),
            Padding = new Thickness(6, 4, 6, 5),
            BorderBrush = Solid("#354152"), BorderThickness = new Thickness(1)
        };
        outer.Children.Add(category);
        StartDrag(grip, StationDrag, station, outer);
        category.Child = new StackPanel();
        var stack = (StackPanel)category.Child;
        stack.Children.Add(bar);

        var currentClaim = _snapshot?.Claim ?? throw new InvalidOperationException("Passive snapshot is missing.");
        var panel = new WrapPanel { Orientation = Orientation.Horizontal };
        panel.Visibility = collapse ? Visibility.Collapsed : Visibility.Visible;
        var view = new StationView(outer, panel, expand, station);
        var byPlayer = rows.GroupBy(r => r.OwnerId, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.ToArray(), StringComparer.Ordinal);
        foreach (var id in ownerOrder)
        {
            if (!byPlayer.TryGetValue(id, out var items)) continue;
            var ownerName = ownerNames.GetValueOrDefault(id, id);
            var timerStart = _timers.Count;
            var card = BuildPlayerCard(id, ownerName, items, ownerOrder, prefs);
            var cardTimers = _timers.Skip(timerStart).ToArray();
            view.Players[id] = new PlayerView(card,
                PlayerSignature(ownerName, ClaimAccess.Classify(currentClaim, id), items),
                cardTimers);
            panel.Children.Add(card);
            _cards.Add(card);
        }
        stack.Children.Add(panel);
        expand.Click += (_, _) =>
        {
            var nowCollapsed = panel.Visibility == Visibility.Visible;
            panel.Visibility = nowCollapsed ? Visibility.Collapsed : Visibility.Visible;
            expand.Content = $"{(nowCollapsed ? "▸" : "▾")} {station} ({rows.Sum(r => r.Quantity)})";
            prefs.CollapsedPassiveCategories.Remove(station);
            if (nowCollapsed) prefs.CollapsedPassiveCategories.Add(station);
            _main.OnFilterPreferencesChanged(saveOnly: true);
        };
        return view;
    }

    private Border BuildPlayerCard(string id, string name, IReadOnlyList<PassiveRow> items,
        IReadOnlyList<string> ownerOrder, ClaimViewPreferences prefs)
    {
        var kind = ClaimAccess.Classify(_snapshot!.Claim, id);
        var color = kind switch
        {
            OwnerKind.Member => "#1F7046",
            OwnerKind.NoPermissions => "#99641F",
            _ => "#872B2D"
        };
        var card = new Border
        {
            BorderBrush = Solid("#354152"), BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(6), Background = Solid("#1A202B"),
            Margin = new Thickness(0, 0, 6, 6), Padding = new Thickness(0),
            VerticalAlignment = VerticalAlignment.Top,
            Width = _cardWidth,
            Tag = items[0].Station
        };
        var content = new StackPanel();
        card.Child = content;
        // A star-width Grid keeps the drag dots pinned at the right edge,
        // even while the parent card is being rapidly shrunk.
        var title = new Grid
        {
            Background = Solid(color), Height = 27, ClipToBounds = true
        };
        title.ColumnDefinitions.Add(new ColumnDefinition
        {
            Width = new GridLength(1, GridUnitType.Star), MinWidth = 0
        });
        title.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var handle = DragHandle();
        Grid.SetColumn(handle, 1);
        title.Children.Add(handle);
        StartDrag(handle, PlayerDrag, id, card);
        var ownerLabel = new TextBlock
        {
            Text = name, FontSize = 10.5, FontWeight = FontWeights.SemiBold,
            Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Stretch, MinWidth = 0,
            Margin = new Thickness(7, 0, 2, 0), TextTrimming = TextTrimming.CharacterEllipsis
        };
        Grid.SetColumn(ownerLabel, 0);
        title.Children.Add(ownerLabel);
        content.Children.Add(title);
        // Full-width separator below each player header, including the drag handle.
        content.Children.Add(new Border
        {
            Height = 1, Background = Solid("#526173"), SnapsToDevicePixels = true
        });
        var lines = new StackPanel();
        foreach (var row in items)
        {
            var line = new Grid
            {
                Height = PassiveCardSizing.RowHeight,
                ClipToBounds = true
            };
            // Text must yield space to the Auto-sized status at all widths;
            // otherwise long product names can push Complete/timers off-card.
            line.ColumnDefinitions.Add(new ColumnDefinition
            {
                Width = new GridLength(1, GridUnitType.Star), MinWidth = 0
            });
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var product = Label($"{row.Product} ×{row.Quantity:N0}", 10);
            product.TextTrimming = TextTrimming.CharacterEllipsis;
            product.TextWrapping = TextWrapping.NoWrap;
            product.MinWidth = 0;
            product.ToolTip = $"{row.Product} · {row.Quantity:N0} jobs";
            product.Margin = new Thickness(0, 0, 5, 0);
            line.Children.Add(product);
            // The status column is Auto-sized and sits at the far-right
            // edge. Never enforce a minimum width on this horizontal panel:
            // StackPanel lays its children out from the left, so spare width
            // pushed Complete/timers away from the card's right edge.
            var end = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center
            };
            if (row.Status != "Complete")
            {
                var status = row.Status switch
                {
                    "Processing" => "⚙ ",
                    "Queued" => "⌛ ",
                    _ => "? "
                };
                end.Children.Add(new TextBlock
                {
                    Text = status, Foreground = Brushes.LightGray,
                    FontSize = 10, VerticalAlignment = VerticalAlignment.Center
                });
            }
            var remaining = Label(StatusText(row), 10);
            if (row.Status == "Complete") remaining.Foreground = Solid("#54DDEB");
            else if (row.Status == "Queued") remaining.Foreground = Solid("#F2D65B");
            if (row.FinishesAt is DateTimeOffset finish && row.Status == "Processing")
                _timers.Add((remaining, finish));
            remaining.TextAlignment = TextAlignment.Right;
            end.Children.Add(remaining);
            Grid.SetColumn(end, 1);
            line.Children.Add(end);
            lines.Children.Add(line);
        }
        AttachCardViewport(content, lines, items[0].Station, id, items.Count, prefs);
        return card;
    }

    private static TextBlock DragHandle() => new()
    {
        Text = "⠿", Foreground = Brushes.LightGray, FontSize = 15,
        Margin = new Thickness(5, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center,
        Cursor = Cursors.SizeAll, ToolTip = "Drag to rearrange"
    };

    private void StartDrag(TextBlock handle, string type, string value,
        FrameworkElement previewElement)
    {
        // Capture the stable WINDOW instead of the grip. The source element is
        // temporarily moved into DragSurface, so capturing its handle would
        // lose mouse capture during reparenting and cancel the visual drag.
        Point start = default;
        Point grabAtPress = default;
        bool pressed = false;
        bool dragging = false;

        void End(bool commit)
        {
            if (!pressed && !dragging) return;
            var hadDrag = dragging;
            pressed = false;
            dragging = false;
            PreviewMouseMove -= Move;
            PreviewMouseLeftButtonUp -= Up;
            LostMouseCapture -= Lost;
            if (IsMouseCaptured) ReleaseMouseCapture();

            if (!hadDrag)
            {
                _dragPlayerStation = null;
                return;
            }
            // Put the actual control back in its original panel before
            // updating its order. Refresh then snaps it into the saved slot.
            EndDragGhost();
            if (commit) CommitPointerDrop(type, value);
            ClearPointerDrop();
            _dragPlayerStation = null;
            _dragSessionActive = false;
            FinishDragPreview();
        }

        void Move(object? sender, MouseEventArgs e)
        {
            if (!pressed) return;
            if (e.LeftButton != MouseButtonState.Pressed)
            {
                End(commit: false);
                return;
            }
            var cursor = e.GetPosition(this);
            if (!dragging)
            {
                if (Math.Abs(cursor.X - start.X) < SystemParameters.MinimumHorizontalDragDistance &&
                    Math.Abs(cursor.Y - start.Y) < SystemParameters.MinimumVerticalDragDistance)
                    return;
                _dragPlayerStation = type == PlayerDrag
                    ? previewElement.Tag as string : null;
                if (type == PlayerDrag &&
                    (_dragPlayerStation is null ||
                     !_stationViews.ContainsKey(_dragPlayerStation)))
                {
                    End(commit: false);
                    return;
                }
                _dragSessionActive = true;
                if (!BeginDragGhost(previewElement, grabAtPress))
                {
                    _dragSessionActive = false;
                    End(commit: false);
                    return;
                }
                dragging = true;
            }

            MoveDragGhostToCursor();
            var position = e.GetPosition(CategoryScroll);
            // Scroll long categories automatically near the viewport edges.
            if (position.Y >= 0 && position.Y < 24)
                CategoryScroll.ScrollToVerticalOffset(Math.Max(0, CategoryScroll.VerticalOffset - 13));
            else if (position.Y <= CategoryScroll.ActualHeight &&
                     position.Y > CategoryScroll.ActualHeight - 24)
                CategoryScroll.ScrollToVerticalOffset(CategoryScroll.VerticalOffset + 13);
            UpdatePointerDrop(type, value, position);
            e.Handled = true;
        }

        void Up(object? sender, MouseButtonEventArgs e)
        {
            if (!pressed || e.ChangedButton != MouseButton.Left) return;
            End(commit: true);
            e.Handled = true;
        }

        void Lost(object? sender, MouseEventArgs e)
        {
            if (pressed || dragging) End(commit: false);
        }

        handle.PreviewMouseLeftButtonDown += (_, e) =>
        {
            if (_dragSessionActive || _cardResizeActive || pressed ||
                e.ChangedButton != MouseButton.Left) return;
            if (!CaptureMouse()) return;
            pressed = true;
            start = e.GetPosition(this);
            grabAtPress = e.GetPosition(previewElement);
            PreviewMouseMove += Move;
            PreviewMouseLeftButtonUp += Up;
            LostMouseCapture += Lost;
            e.Handled = true;
        };
    }

    private static string StatusText(PassiveRow row) =>
        row.Status == "Complete" ? "Complete" :
        row.Status == "Queued" ? "Queued" :
        row.Status == "Processing" && row.FinishesAt is DateTimeOffset end
            ? Countdown(end) : row.Status == "Processing" ? "Time unknown" : row.Status;

    private static string Countdown(DateTimeOffset end)
    {
        var span = end - DateTimeOffset.UtcNow;
        if (span <= TimeSpan.Zero) return "Finishing";
        // Ceil to avoid showing zero while the server is still processing.
        var seconds = (long)Math.Ceiling(span.TotalSeconds);
        var hours = seconds / 3600;
        return $"{hours:00}:{(seconds / 60) % 60:00}:{seconds % 60:00}";
    }

    private void TickTimers()
    {
        if (!IsVisible) return;
        foreach (var (label, finish) in _timers)
            if (label.IsVisible) label.Text = Countdown(finish);
    }

    private void CategoryScroll_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (e.WidthChanged) QueueCardResize();
    }

    private void QueueCardResize()
    {
        if (!IsLoaded) return;
        _cardResizeTimer.Stop();
        _cardResizeTimer.Start();
    }

    // Keep a column arrangement stable around its width breakpoint. WPF
    // scrollbars and subpixel resize changes must not alternate one/two columns.
    internal static int CardColumns(double availableWidth, int current)
    {
        if (!double.IsFinite(availableWidth) || availableWidth <= 0) return 1;
        var ideal = Math.Max(1, (int)Math.Floor(availableWidth / 225d));
        if (current <= 0 || ideal == current) return ideal;
        if (ideal > current && availableWidth < (current + 1) * 225d + 24d)
            return current;
        if (ideal < current && availableWidth > current * 225d - 24d)
            return current;
        return ideal;
    }

    private void ResizeCards()
    {
        if (_dragSessionActive || _cardResizeActive ||
            CategoryScroll.ActualWidth <= 0) return;

        // Reserve scrollbar width even when it is hidden for a moment. Using
        // ViewportWidth during SizeChanged was sometimes one layout pass stale,
        // leaving labels and handles protruding after a fast horizontal shrink.
        var space = Math.Max(190, CategoryScroll.ActualWidth -
            SystemParameters.VerticalScrollBarWidth - 12);
        _cardColumns = CardColumns(space, _cardColumns);
        _cardWidth = Math.Max(184, Math.Floor(space / _cardColumns) - 6);
        foreach (var card in _cards)
            if (!double.IsFinite(card.Width) || Math.Abs(card.Width - _cardWidth) > .5)
                card.Width = _cardWidth;
    }

    private static TextBlock Label(string text, double size, FontWeight? weight = null)
    {
        var block = new TextBlock
        {
            Text = text, FontSize = size, FontWeight = weight ?? FontWeights.Normal,
            VerticalAlignment = VerticalAlignment.Center
        };
        block.SetResourceReference(TextBlock.ForegroundProperty, "DisplayTextBrush");
        return block;
    }

    private Border Count(string name, int count, string color) => new()
    {
        Background = Solid(color), CornerRadius = new CornerRadius(4),
        Margin = new Thickness(0, 0, 5, 0), Padding = new Thickness(5, 3, 5, 3),
        Child = new TextBlock
        {
            Text = $"{name}: {count:N0}", FontSize = 10, FontWeight = FontWeights.SemiBold,
            Foreground = Brushes.White
        }
    };

    private SolidColorBrush Solid(string code)
    {
        if (_surfaces.TryGetValue(code, out var existing)) return existing;
        var color = (Color)ColorConverter.ConvertFromString(code);
        var alpha = _settings.BackgroundOpacity / 100;
        if (code is "#1F7046" or "#99641F" or "#872B2D")
            alpha = Math.Max(.30, alpha);
        color.A = (byte)Math.Clamp(Math.Round(alpha * 255), 0, 255);
        var brush = new SolidColorBrush(color);
        _surfaces[code] = brush;
        return brush;
    }

    public void ApplyAppearance()
    {
        foreach (var (hex, brush) in _surfaces)
        {
            var color = (Color)ColorConverter.ConvertFromString(hex);
            var alpha = _settings.BackgroundOpacity / 100;
            if (hex is "#1F7046" or "#99641F" or "#872B2D")
                alpha = Math.Max(.30, alpha);
            color.A = (byte)Math.Clamp(Math.Round(alpha * 255), 0, 255);
            if (!brush.IsFrozen) brush.Color = color;
        }
    }


    private Rect _lastNormalBounds = Rect.Empty;

    private static bool ValidPassiveRect(Rect bounds) =>
        !bounds.IsEmpty && double.IsFinite(bounds.Left) && double.IsFinite(bounds.Top) &&
        double.IsFinite(bounds.Width) && double.IsFinite(bounds.Height) &&
        Math.Abs(bounds.Left) < 100_000 && Math.Abs(bounds.Top) < 100_000 &&
        bounds.Width >= 320 && bounds.Height >= 330 &&
        bounds.Width <= 16_384 && bounds.Height <= 16_384;

    // Windows may report transient off-screen or collapsed bounds while a
    // custom-chrome window is minimizing. Only ever record normal geometry.
    private void CaptureNormalPlacement()
    {
        if (!_initialPlacementDone || WindowState != WindowState.Normal || _shutdown ||
            _applyingWorkspace) return;
        // Explicit WPF Width/Height are already current during a resize;
        // ActualWidth/ActualHeight can still be from the previous layout pass.
        var width = Width;
        var height = Height;
        var bounds = new Rect(Left, Top, width, height);
        if (!ValidPassiveRect(bounds)) return;
        var desktop = new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop,
            SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight);
        if (!bounds.IntersectsWith(desktop)) return;
        _lastNormalBounds = bounds;
        PersistNormalBounds();
    }

    private void PersistNormalBounds()
    {
        if (_applyingWorkspace || !ValidPassiveRect(_lastNormalBounds)) return;
        var b = _lastNormalBounds;
        var side = _dockSide.ToString();
        if (_settings.PassiveWindowLeft == b.Left &&
            _settings.PassiveWindowTop == b.Top &&
            _settings.PassiveWindowWidth == b.Width &&
            _settings.PassiveWindowHeight == b.Height &&
            _settings.PassiveDockSide == side &&
            _settings.PassiveDockConfirmed == _dockConfirmed &&
            _settings.PassiveDockLocked == _dockLocked) return;

        _settings.PassiveWindowLeft = b.Left;
        _settings.PassiveWindowTop = b.Top;
        _settings.PassiveWindowWidth = b.Width;
        _settings.PassiveWindowHeight = b.Height;
        _settings.PassiveDockSide = side;
        _settings.PassiveDockConfirmed = _dockConfirmed;
        _settings.PassiveDockLocked = _dockLocked;
        _main.OnFilterPreferencesChanged(saveOnly: true);
    }

    private void SavePlacement()
    {
        if (WindowState == WindowState.Normal) CaptureNormalPlacement();
        // Keep the last known NORMAL rectangle when minimized or hidden.
        // Never overwrite it with minimized RestoreBounds coordinates.
        PersistNormalBounds();
    }

    private void RestorePlacement()
    {
        if (_settings.PassiveWindowLeft is not double left ||
            _settings.PassiveWindowTop is not double top ||
            _settings.PassiveWindowWidth is not double width ||
            _settings.PassiveWindowHeight is not double height) return;
        var stored = new Rect(left, top, width, height);
        if (!ValidPassiveRect(stored)) return;
        var desktop = SystemParameters.WorkArea;
        if (!HasVisibleTitleBar(stored))
        {
            width = Math.Clamp(width, MinWidth, Math.Max(MinWidth, desktop.Width));
            height = Math.Clamp(height, MinHeight, Math.Max(MinHeight, desktop.Height));
            left = desktop.Left + (desktop.Width - width) / 2;
            top = desktop.Top + (desktop.Height - height) / 2;
        }
        WindowStartupLocation = WindowStartupLocation.Manual;
        Left = left; Top = top; Width = width; Height = height;
        _lastNormalBounds = new Rect(left, top, width, height);
    }

    // Check an actual attached monitor, not just the virtual desktop rectangle
    // (which may contain inaccessible gaps on multi-monitor setups).
    private bool HasVisibleTitleBar(Rect bounds)
    {
        var device = PresentationSource.FromVisual(this)?.CompositionTarget?.TransformToDevice
            ?? Matrix.Identity;
        var start = device.Transform(bounds.TopLeft);
        var end = device.Transform(new Point(bounds.Right, bounds.Top + 34));
        var title = new NativeRect
        {
            Left = (int)Math.Floor(start.X),
            Top = (int)Math.Floor(start.Y),
            Right = (int)Math.Ceiling(end.X),
            Bottom = (int)Math.Ceiling(end.Y)
        };
        var monitor = MonitorFromRect(ref title, 0);
        if (monitor == IntPtr.Zero) return false;
        var info = new MonitorInfo { Size = (uint)Marshal.SizeOf<MonitorInfo>() };
        if (!GetMonitorInfo(monitor, ref info)) return false;
        var visibleWidth = Math.Min(title.Right, info.Work.Right)
            - Math.Max(title.Left, info.Work.Left);
        var visibleHeight = Math.Min(title.Bottom, info.Work.Bottom)
            - Math.Max(title.Top, info.Work.Top);
        return visibleWidth >= 100 * Math.Abs(device.M11) &&
               visibleHeight >= 20 * Math.Abs(device.M22);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        public int Left, Top, Right, Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo
    {
        public uint Size;
        public NativeRect Monitor;
        public NativeRect Work;
        public uint Flags;
    }

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern IntPtr MonitorFromRect(ref NativeRect rect, uint flags);

    [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);

    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Left && e.ClickCount == 1) DragWindowWithMagnet();
    }

    private void HideButton_Click(object sender, RoutedEventArgs e) => Close();

    private void ResetLayoutButton_Click(object sender, RoutedEventArgs e)
    {
        if (_snapshot is null) return;
        var preferences = _settings.ForClaim(_snapshot.Claim.Id);

        // Only reset box arrangements (and default expanded categories), not
        // window placement, magnetic docking, favorites, or character filters.
        preferences.ResetPassiveLayout();

        _needRebuild = true;
        _snapshotDirty = true;
        Render(force: true);
        _main.OnFilterPreferencesChanged(saveOnly: true);
    }
    private void ResizeThumb_DragDelta(object sender, DragDeltaEventArgs e)
    {
        if (_applyingWorkspace || sender is not Thumb grip || grip.Tag is not string edge) return;
        var left = edge is "Left" or "TL" or "BL";
        var right = edge is "Right" or "TR" or "BR";
        var top = edge is "Top" or "TL" or "TR";
        var bottom = edge is "Bottom" or "BL" or "BR";
        // When locked, resize from the free edges only: the edge adjoining
        // Main must not move away from its anchor.
        if (_dockLocked)
        {
            if (_dockSide == DockSide.Right) left = false;
            if (_dockSide == DockSide.Left) right = false;
            if (_dockSide == DockSide.Bottom) top = false;
            if (_dockSide == DockSide.Top) bottom = false;
        }
        if (left)
        {
            var delta = Math.Min(e.HorizontalChange, Width - MinWidth);
            Width -= delta; Left += delta;
        }
        if (right) Width = Math.Max(MinWidth, Width + e.HorizontalChange);
        if (top)
        {
            var delta = Math.Min(e.VerticalChange, Height - MinHeight);
            Height -= delta; Top += delta;
        }
        if (bottom) Height = Math.Max(MinHeight, Height + e.VerticalChange);
        if (_dockLocked) FollowMainIfDocked();
    }
}
