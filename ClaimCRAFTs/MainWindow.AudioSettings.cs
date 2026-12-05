using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Microsoft.Win32;
using ClaimCRAFTs.Services;

namespace ClaimCRAFTs;

public partial class MainWindow
{
    private Popup? _audioPopup;
    private Button? _audioCharacterButton;
    private Button? _audioSoundButton;
    private Button? _audioStationButton;
    private Button? _audioPreviewButton;
    private TextBlock? _audioStatus;
    private Path? _bellShape;

    private static TextBlock AudioLabel(string text, double fontSize = 11, bool muted = false) => new()
    {
        Text = text, FontSize = fontSize,
        Foreground = Brush(muted ? "#9BA8B8" : "#E4EAF2"),
        VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap
    };

    private Button AudioButton(object content, double height = 25) => new()
    {
        Style = (Style)FindResource("PrimaryButton"),
        Content = content, Height = height, Padding = new Thickness(6, 2, 6, 2),
        FontSize = 11, Background = Brush("#202A37"), BorderThickness = new Thickness(0)
    };

    private TextBox AudioInput(string text, double height = 24) => new()
    {
        Style = (Style)FindResource("DarkTextBox"),
        Text = text, Height = height, FontSize = 11,
        Padding = new Thickness(5, 2, 5, 2), VerticalContentAlignment = VerticalAlignment.Center,
        BorderBrush = Brush("#384557"), BorderThickness = new Thickness(1)
    };

    private void InitializeAudioSettings()
    {
        _settings.Audio ??= new AudioPreferences();
        Audio.Normalize();
        var root = new StackPanel { HorizontalAlignment = HorizontalAlignment.Stretch };
        PreviewMouseDown += (_, _) =>
        {
            if (InfoOverlay.Visibility == Visibility.Visible &&
                !InfoButton.IsMouseOver && !InfoOverlay.IsMouseOver)
                CloseInfoOverlay();
        };
        Deactivated += (_, _) => CloseInfoOverlay();
        var title = new DockPanel { LastChildFill = true, Margin = new Thickness(0, 0, 0, 2) };
        _bellShape = new Path
        {
            Data = Geometry.Parse("M 12,1 C 10.8,1 10,2 10,3 L 10,3.8 C 6,4.7 4.5,8 4.5,12 L 4.5,15 L 2.5,18 L 2.5,19 L 21.5,19 L 21.5,18 L 19.5,15 L 19.5,12 C 19.5,8 18,4.7 14,3.8 L 14,3 C 14,2 13.2,1 12,1 Z M 9,20 C 9,23 15,23 15,20 Z"),
            Width = 17, Height = 17, Stretch = Stretch.Uniform,
            IsHitTestVisible = false
        };
        var bell = AudioButton(_bellShape, 23);
        bell.Width = 26;
        bell.Padding = new Thickness(0);
        bell.Background = Brushes.Transparent;
        bell.ToolTip = "Enable or disable automatic audio notifications";
        bell.Click += (_, _) =>
        {
            Audio.Enabled = !Audio.Enabled;
            UpdateAudioLabels();
            ResetNotificationTracking();
            if (!Audio.Enabled) _audioPlayback.Stop();
            OnFilterPreferencesChanged(saveOnly: true);
        };
        DockPanel.SetDock(bell, Dock.Right);
        title.Children.Add(bell);
        var heading = AudioLabel("Audio Notifications Settings", 12);
        heading.FontWeight = FontWeights.SemiBold;
        title.Children.Add(heading);
        root.Children.Add(title);
        var disclaimer = AudioLabel("For the alerts to work, at least one character has to be selected", 10, true);
        disclaimer.Margin = new Thickness(0, 0, 0, 4);
        root.Children.Add(disclaimer);

        _audioCharacterButton = AudioButton("");
        _audioCharacterButton.Margin = new Thickness(0, 0, 0, 4);
        _audioCharacterButton.Click += (_, _) => OpenNotificationCharacters();
        root.Children.Add(_audioCharacterButton);

        var soundRow = new DockPanel { LastChildFill = true, Margin = new Thickness(0, 0, 0, 4) };
        _audioPreviewButton = AudioButton("▶");
        _audioPreviewButton.Width = 28;
        _audioPreviewButton.FontFamily = new FontFamily("Segoe UI Symbol");
        _audioPreviewButton.ToolTip = "Play preview using the current sound, repeats, repeat delay and volume";
        _audioPreviewButton.Margin = new Thickness(4, 0, 0, 0);
        _audioPreviewButton.Click += (_, _) =>
        {
            if (_audioPlayback.Busy)
            {
                if (_audioPlayback.IsPreview) _audioPlayback.Stop();
                else SetAudioStatus("A notification is already playing.");
                return;
            }
            SetAudioStatus("");
            _ = PlayAudioAsync(preview: true);
        };
        DockPanel.SetDock(_audioPreviewButton, Dock.Right);
        soundRow.Children.Add(_audioPreviewButton);
        _audioSoundButton = AudioButton("");
        _audioSoundButton.Click += (_, _) => OpenAudioSounds();
        soundRow.Children.Add(_audioSoundButton);
        root.Children.Add(soundRow);

        var numbers = new Grid { Margin = new Thickness(0, 0, 0, 3) };
        // Keep each caption flush beside its spinner. Put all extra width
        // between the two groups, not between the label and its input.
        numbers.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        numbers.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 6 });
        numbers.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var repeats = NumberSetting("Number of repeats:", Audio.Repeats, 1, 10, 1, 26, "",
            value => Audio.Repeats = value);
        numbers.Children.Add(repeats);
        var delay = NumberSetting("Repeat Delay:", Audio.RepeatDelayMs, 0, 5000, 50, 37, "ms",
            value => Audio.RepeatDelayMs = value);
        Grid.SetColumn(delay, 2);
        numbers.Children.Add(delay);
        root.Children.Add(numbers);

        var volLabel = AudioLabel("VOLUME", 10, true);
        volLabel.FontWeight = FontWeights.Bold;
        root.Children.Add(volLabel);
        var volumeRow = new DockPanel { LastChildFill = true, Margin = new Thickness(0, 0, 0, 4) };
        var valueLabel = AudioLabel(Audio.Volume + "%", 10);
        valueLabel.Width = 34; valueLabel.TextAlignment = TextAlignment.Right;
        DockPanel.SetDock(valueLabel, Dock.Right);
        volumeRow.Children.Add(valueLabel);
        var volume = new Slider
        {
            Style = (Style)FindResource("DarkSlider"), Minimum = 0, Maximum = 100,
            Value = Audio.Volume, TickFrequency = 1, IsSnapToTickEnabled = true,
            LayoutTransform = new ScaleTransform(1, .78)
        };
        volume.ValueChanged += (_, _) =>
        {
            Audio.Volume = (int)Math.Round(volume.Value);
            valueLabel.Text = Audio.Volume + "%";
            _audioPlayback.SetVolume(Audio.Volume);
            OnFilterPreferencesChanged(saveOnly: true);
        };
        volumeRow.Children.Add(volume);
        root.Children.Add(volumeRow);

        _audioStationButton = AudioButton("");
        _audioStationButton.Margin = new Thickness(0, 0, 0, 3);
        _audioStationButton.Click += (_, _) => OpenAudioStations();
        root.Children.Add(_audioStationButton);

        var keep = AudioButton("", 24);
        void RefreshKeep() => keep.Content = CheckLabel("Keep notifications when passives are hidden", Audio.KeepWhenHidden);
        keep.Background = Brushes.Transparent;
        RefreshKeep();
        keep.Click += (_, _) =>
        {
            Audio.KeepWhenHidden = !Audio.KeepWhenHidden;
            RefreshKeep();
            ReconcileNotificationGate();
            OnFilterPreferencesChanged(saveOnly: true);
        };
        root.Children.Add(keep);
        var scope = AudioLabel("Audio settings apply to all claims. Notifications are only played for crafts within the currently selected claim.", 10, true);
        scope.Margin = new Thickness(0, 1, 0, 4);
        root.Children.Add(scope);
        _audioStatus = AudioLabel("", 10, true);
        _audioStatus.Visibility = Visibility.Collapsed;
        root.Children.Add(_audioStatus);
        AudioSettingsHost.Content = root;
        UpdateAudioLabels();
    }

    private FrameworkElement NumberSetting(string label, int initial, int min, int max,
        int step, double width, string units, Action<int> assign)
    {
        var row = new Grid { VerticalAlignment = VerticalAlignment.Center };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var caption = AudioLabel(label, 10);
        caption.Margin = new Thickness(0, 0, 3, 0);
        caption.TextWrapping = TextWrapping.NoWrap;
        row.Children.Add(caption);
        var controls = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(controls, 1);
        row.Children.Add(controls);
        var input = AudioInput(initial.ToString(CultureInfo.InvariantCulture), 23);
        input.Width = width;
        input.TextAlignment = TextAlignment.Center;
        input.Padding = new Thickness(1, 1, 1, 1);
        controls.Children.Add(input);
        var arrows = new StackPanel { Orientation = Orientation.Vertical, Margin = new Thickness(1, 0, 0, 0) };
        var current = initial;
        void Apply(int value, bool format)
        {
            current = Math.Clamp(value, min, max);
            assign(current);
            if (format && input.Text != current.ToString(CultureInfo.InvariantCulture))
                input.Text = current.ToString(CultureInfo.InvariantCulture);
            OnFilterPreferencesChanged(saveOnly: true);
        }
        void Commit()
        {
            Apply(int.TryParse(input.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
                ? value : current, true);
        }
        input.PreviewTextInput += (_, e) => e.Handled = e.Text.Any(c => !char.IsAsciiDigit(c));
        input.TextChanged += (_, _) =>
        {
            if (int.TryParse(input.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) &&
                n >= min && n <= max) Apply(n, false);
        };
        input.LostKeyboardFocus += (_, _) => Commit();
        input.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter) { Commit(); e.Handled = true; }
            else if (e.Key == Key.Up || e.Key == Key.Down)
            {
                Commit();
                Apply(current + (e.Key == Key.Up ? step : -step), true);
                e.Handled = true;
            }
        };
        foreach (var direction in new[] { 1, -1 })
        {
            var arrow = AudioButton(direction > 0 ? "▴" : "▾", 11.5);
            arrow.Width = 13;
            arrow.Padding = new Thickness(0);
            arrow.FontSize = 9;
            arrow.Focusable = false;
            arrow.Click += (_, _) => { Commit(); Apply(current + direction * step, true); };
            arrows.Children.Add(arrow);
        }
        controls.Children.Add(arrows);
        if (units.Length > 0)
        {
            var unitLabel = AudioLabel(units, 9, true);
            unitLabel.Margin = new Thickness(3, 0, 0, 0);
            unitLabel.TextWrapping = TextWrapping.NoWrap;
            unitLabel.Width = 17;
            controls.Children.Add(unitLabel);
        }
        return row;
    }

    private void UpdateAudioLabels()
    {
        if (_bellShape is not null) _bellShape.Fill = Brush(Audio.Enabled ? "#E8C968" : "#8996A4");
        if (_audioCharacterButton is not null)
        {
            var count = Audio.Characters.Count(c => c.Selected);
            _audioCharacterButton.Content = count == 0 ? "Characters: None selected ▾" : $"Characters: {count} selected ▾";
        }
        if (_audioSoundButton is not null)
        {
            var name = AudioSounds.BuiltIns.FirstOrDefault(s => s.Id == Audio.SoundId)?.Name ??
                Audio.CustomSounds.FirstOrDefault(s => s.Id == Audio.SoundId)?.Name ?? "Ding";
            var soundLabel = new TextBlock
            {
                Text = "Select Sound: " + name + " ▾", TextTrimming = TextTrimming.CharacterEllipsis
            };
            // Track the actual button width, including after a window resize.
            // Avoid measuring the hidden settings panel at startup.
            soundLabel.SetBinding(FrameworkElement.MaxWidthProperty, new System.Windows.Data.Binding("ActualWidth")
            {
                Source = _audioSoundButton, Converter = new AudioRowWidthConverter()
            });
            _audioSoundButton.Content = soundLabel;
        }
        if (_audioStationButton is not null)
            _audioStationButton.Content = Audio.Stations.Count == AudioPreferences.AllStations.Length
                ? "Passives: All selected ▾" : $"Passives: {Audio.Stations.Count} selected ▾";
    }

    private void UpdatePreviewButton(bool playing)
    {
        if (_audioPreviewButton is not null)
            _audioPreviewButton.Content = playing ? "■" : "▶";
    }

    private void SetAudioStatus(string status)
    {
        if (_audioStatus is null) return;
        _audioStatus.Text = status;
        _audioStatus.Visibility = status.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
    }

    private void CloseAudioPopups()
    {
        if (_audioPopup is not null) _audioPopup.IsOpen = false;
        CloseInfoOverlay();
    }

    private Popup OpenAudioPopup(Button anchor, UIElement content)
    {
        CloseAudioPopups();
        var popup = new Popup
        {
            PlacementTarget = anchor, Placement = PlacementMode.Bottom,
            VerticalOffset = 2, StaysOpen = false, AllowsTransparency = true,
            Child = new Border
            {
                Child = content, Background = Brush("#171E28"), BorderBrush = Brush("#384557"),
                BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6),
                Padding = new Thickness(5), Width = Math.Max(225, anchor.ActualWidth)
            }
        };
        void Reposition(object? sender, EventArgs e)
        {
            if (!popup.IsOpen) return;
            var offset = popup.HorizontalOffset;
            popup.HorizontalOffset = offset + .1;
            popup.HorizontalOffset = offset;
        }
        LocationChanged += Reposition;
        SizeChanged += Reposition;
        popup.Closed += (_, _) =>
        {
            LocationChanged -= Reposition;
            SizeChanged -= Reposition;
            if (ReferenceEquals(_audioPopup, popup)) _audioPopup = null;
        };
        _audioPopup = popup;
        ClaimCRAFTs.Controls.DropdownDismissal.Attach(popup, anchor);
        popup.IsOpen = true;
        return popup;
    }

    private ScrollViewer AudioScroll(UIElement content, double maxHeight = 250)
    {
        var scroll = new ScrollViewer
        {
            Content = content, MaxHeight = maxHeight, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
        };
        scroll.Resources[typeof(ScrollBar)] = FindResource("DarkScrollBar");
        return scroll;
    }

    private static FrameworkElement CheckLabel(string name, bool selected)
    {
        var inner = new DockPanel { LastChildFill = true };
        var mark = new Border
        {
            Width = 14, Height = 14, CornerRadius = new CornerRadius(3),
            BorderThickness = new Thickness(.85), BorderBrush = Brush(selected ? "#56D49B" : "#9BA8B8"),
            Background = Brush(selected ? "#235D49" : "#111922"),
            VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0)
        };
        if (selected) mark.Child = new TextBlock
        {
            Text = "✓", FontSize = 10.5, FontWeight = FontWeights.SemiBold,
            Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        DockPanel.SetDock(mark, Dock.Left);
        inner.Children.Add(mark);
        inner.Children.Add(new TextBlock
        {
            Text = name, Foreground = Brush("#E4EAF2"), FontSize = 11,
            VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis
        });
        return inner;
    }

    private Button CheckRow(string name, bool selected, Action clicked)
    {
        var button = AudioButton(CheckLabel(name, selected), 25);
        button.Background = Brush(selected ? "#223C36" : "#202A37");
        button.Margin = new Thickness(0, 0, 0, 1);
        button.ToolTip = name;
        // The themed template centers ordinary buttons. Stretch the actual
        // content here so the checkbox and name remain flush-left.
        if (button.Content is FrameworkElement element)
            element.SetBinding(FrameworkElement.WidthProperty, new System.Windows.Data.Binding("ActualWidth")
            {
                Source = button, Converter = new AudioRowWidthConverter()
            });
        button.Click += (_, _) => clicked();
        return button;
    }

    private sealed class AudioRowWidthConverter : System.Windows.Data.IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
            value is double d ? Math.Max(0, d - 14) : 0d;
        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
            System.Windows.Data.Binding.DoNothing;
    }

    private void OpenNotificationCharacters()
    {
        if (_audioCharacterButton is null) return;
        if (_audioPopup?.IsOpen == true && ReferenceEquals(_audioPopup.PlacementTarget, _audioCharacterButton))
        {
            _audioPopup.IsOpen = false;
            return;
        }
        var root = new StackPanel();
        var search = AudioInput("", 27);
        search.ToolTip = "Search all Bitcraft characters";
        root.Children.Add(search);
        var status = AudioLabel("Type at least two characters to search.", 10, true);
        status.Margin = new Thickness(2, 3, 2, 4);
        root.Children.Add(status);
        var rows = new StackPanel();
        root.Children.Add(AudioScroll(rows));
        var popup = OpenAudioPopup(_audioCharacterButton, root);
        CancellationTokenSource? request = null;
        IReadOnlyList<NotificationCharacter> results = [];
        var suppressed = new HashSet<string>(StringComparer.Ordinal);

        void Refresh()
        {
            rows.Children.Clear();
            var saved = Audio.Characters;
            var term = search.Text.Trim();
            // The empty-search list is strictly saved favorites and selections.
            // Search results are temporary until the user ticks or stars them.
            var people = saved.Concat(results.Where(p => !suppressed.Contains(p.Id)))
                .DistinctBy(p => p.Id)
                .Where(p => term.Length == 0 ? p.Selected || p.Favorite :
                    p.Name.Contains(term, StringComparison.OrdinalIgnoreCase) || results.Any(r => r.Id == p.Id))
                .OrderBy(p => p.Favorite ? 0 : p.Selected ? 1 : 2)
                .ThenBy(p => p.Name, StringComparer.OrdinalIgnoreCase).ToArray();
            foreach (var person in people)
            {
                var id = person.Id;
                var entry = Audio.Characters.FirstOrDefault(c => c.Id == id);
                var isSelected = entry?.Selected == true;
                var isFavorite = entry?.Favorite == true;
                var row = new DockPanel { LastChildFill = true };
                var star = AudioButton(isFavorite ? "★" : "☆");
                star.Width = 26; star.Padding = new Thickness(0); star.FontSize = 15;
                star.Foreground = isFavorite ? Brush("#E8C968") : Brush("#9BA8B8");
                star.Background = Brushes.Transparent;
                star.ToolTip = isFavorite ? "Remove favorite" : "Favorite this character";
                void Change(bool select)
                {
                    var current = Audio.Characters.FirstOrDefault(c => c.Id == id);
                    if (current is null)
                    {
                        current = new NotificationCharacter { Id = id, Name = person.Name };
                        Audio.Characters.Add(current);
                    }
                    if (select) current.Selected = !current.Selected;
                    else current.Favorite = !current.Favorite;
                    if (!current.Selected && !current.Favorite)
                    {
                        Audio.Characters.Remove(current);
                        suppressed.Add(id);
                    }
                    if (select) ResetNotificationTracking();
                    UpdateAudioLabels();
                    OnFilterPreferencesChanged(saveOnly: true);
                    Refresh();
                }
                star.Click += (_, _) => Change(false);
                DockPanel.SetDock(star, Dock.Right);
                row.Children.Add(star);
                row.Children.Add(CheckRow(person.Name, isSelected, () => Change(true)));
                rows.Children.Add(row);
            }
            if (people.Length == 0 && term.Length == 0)
                rows.Children.Add(AudioLabel("No saved characters yet. Search for a character above.", 10, true));
        }

        async Task SearchAsync(string query, CancellationToken token)
        {
            try
            {
                await Task.Delay(400, token);
                var found = await SearchNotificationPlayersAsync(query, token);
                if (token.IsCancellationRequested || !popup.IsOpen) return;
                results = found;
                // Keep persisted names current, while exact string IDs remain stable.
                foreach (var entry in Audio.Characters)
                    if (found.FirstOrDefault(p => p.Id == entry.Id) is { } updated)
                        entry.Name = updated.Name;
                status.Text = found.Count == 0 ? "No matching characters." : $"{found.Count} matches (refine search for more).";
                Refresh();
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                if (popup.IsOpen && !token.IsCancellationRequested)
                    status.Text = "Search failed: " + ex.Message;
            }
        }
        search.TextChanged += (_, _) =>
        {
            request?.Cancel(); request?.Dispose(); request = null;
            suppressed.Clear(); results = [];
            var query = search.Text.Trim();
            status.Text = query.Length < 2 ? "Type at least two characters to search." : "Searching…";
            Refresh();
            if (query.Length < 2) return;
            request = new CancellationTokenSource();
            _ = SearchAsync(query, request.Token);
        };
        popup.Closed += (_, _) => { request?.Cancel(); request?.Dispose(); };
        Refresh();
        Dispatcher.BeginInvoke(new Action(() => search.Focus()));
    }

    private void OpenAudioStations()
    {
        if (_audioStationButton is null) return;
        if (_audioPopup?.IsOpen == true && ReferenceEquals(_audioPopup.PlacementTarget, _audioStationButton))
        {
            _audioPopup.IsOpen = false;
            return;
        }
        var rows = new StackPanel();
        var popup = OpenAudioPopup(_audioStationButton, AudioScroll(rows, 310));
        void Refresh()
        {
            rows.Children.Clear();
            var all = Audio.Stations.Count == AudioPreferences.AllStations.Length;
            void Changed()
            {
                UpdateAudioLabels(); ResetNotificationTracking();
                OnFilterPreferencesChanged(saveOnly: true); Refresh();
            }
            rows.Children.Add(CheckRow("Select/Deselect all", all, () =>
            {
                Audio.Stations = all ? [] : [..AudioPreferences.AllStations];
                Changed();
            }));
            rows.Children.Add(new Border { Background = Brush("#384557"), Height = 1, Margin = new Thickness(1, 2, 1, 3) });
            foreach (var station in AudioPreferences.AllStations)
            {
                var selected = Audio.Stations.Contains(station, StringComparer.Ordinal);
                rows.Children.Add(CheckRow(station, selected, () =>
                {
                    if (selected) Audio.Stations.Remove(station);
                    else Audio.Stations.Add(station);
                    Changed();
                }));
            }
        }
        Refresh();
    }

    private void OpenAudioSounds()
    {
        if (_audioSoundButton is null) return;
        if (_audioPopup?.IsOpen == true && ReferenceEquals(_audioPopup.PlacementTarget, _audioSoundButton))
        {
            _audioPopup.IsOpen = false;
            return;
        }
        var rows = new StackPanel();
        var popup = OpenAudioPopup(_audioSoundButton, AudioScroll(rows, 320));
        void Refresh()
        {
            rows.Children.Clear();
            var choices = AudioSounds.BuiltIns.Concat(Audio.CustomSounds.Select(s => new AudioChoice(s.Id, s.Name, true)));
            foreach (var choice in choices.ToArray())
            {
                var row = new DockPanel { LastChildFill = true };
                if (choice.Custom)
                {
                    var remove = AudioButton("×"); remove.Width = 25;
                    remove.ToolTip = "Remove custom sound";
                    remove.Foreground = Brush("#F2A1A1");
                    DockPanel.SetDock(remove, Dock.Right);
                    row.Children.Add(remove);
                    remove.Click += (_, _) =>
                    {
                        if (_audioPlayback.Busy)
                        {
                            SetAudioStatus("Stop playback before removing a sound."); return;
                        }
                        try
                        {
                            AudioSounds.Remove(choice.Id);
                            Audio.CustomSounds.RemoveAll(c => c.Id == choice.Id);
                            if (Audio.SoundId == choice.Id) Audio.SoundId = "01-ding";
                            UpdateAudioLabels(); OnFilterPreferencesChanged(saveOnly: true); Refresh();
                        }
                        catch (Exception ex) { SetAudioStatus("Unable to remove sound: " + ex.Message); }
                    };
                }
                row.Children.Add(CheckRow(choice.Name, Audio.SoundId == choice.Id, () =>
                {
                    Audio.SoundId = choice.Id; UpdateAudioLabels();
                    OnFilterPreferencesChanged(saveOnly: true);
                    SetAudioStatus(""); popup.IsOpen = false;
                }));
                rows.Children.Add(row);
            }
            var add = AudioButton("+ Add custom sound");
            add.Margin = new Thickness(0, 3, 0, 0);
            add.Click += (_, _) =>
            {
                popup.IsOpen = false;
                var dialog = new OpenFileDialog
                {
                    Title = "Add custom notification sound", Filter = "WAV audio (*.wav)|*.wav",
                    CheckFileExists = true, Multiselect = false
                };
                if (dialog.ShowDialog(this) != true) return;
                try
                {
                    var custom = AudioSounds.Import(dialog.FileName);
                    Audio.CustomSounds.Add(custom); Audio.SoundId = custom.Id;
                    UpdateAudioLabels(); OnFilterPreferencesChanged(saveOnly: true); SetAudioStatus("");
                }
                catch (Exception ex) { SetAudioStatus("Unable to import sound: " + ex.Message); }
            };
            rows.Children.Add(add);
        }
        Refresh();
    }

    private void CloseInfoOverlay()
    {
        InfoOverlay.Visibility = Visibility.Collapsed;
        InfoOverlay.Child = null;
    }

    private void InfoButton_Click(object sender, RoutedEventArgs e)
    {
        if (InfoOverlay.Visibility == Visibility.Visible) { CloseInfoOverlay(); return; }
        CloseAudioPopups();
        var root = new StackPanel { Margin = new Thickness(3) };
        var label = AudioLabel("DATA SOURCE", 10, true); label.FontWeight = FontWeights.Bold;
        root.Children.Add(label);
        root.Children.Add(AudioLabel("ResuBaka public API + MessagePack WebSocket. Requires an internet connection.", 10.5, true));
        void AddLink(string prefix, string url)
        {
            var line = AudioLabel("", 10.5);
            line.Margin = new Thickness(0, 4, 0, 0);
            line.Inlines.Add(new Run(prefix));
            var link = new Hyperlink(new Run(url))
            {
                NavigateUri = new Uri(url), Foreground = Brush("#9CD5D0")
            };
            link.RequestNavigate += ExternalLink_RequestNavigate;
            line.Inlines.Add(link);
            root.Children.Add(line);
        }
        AddLink("ClaimCRAFTs Github: ", "https://github.com/bris701/ClaimCRAFTs");
        var thanks = AudioLabel("", 10.5);
        thanks.Margin = new Thickness(0, 8, 0, 2);
        thanks.Inlines.Add(new Run("A BIG THANK YOU! ") { FontWeight = FontWeights.Bold });
        thanks.Inlines.Add(new Run("to ResuBaka for providing the API support and valuable feedback during the development of this Tool!"));
        root.Children.Add(thanks);
        AddLink("Bitcraft Hub: ", "https://craft.resubaka.dev");
        AddLink("Github Repo: ", "https://github.com/ResuBaka/bitcraft-hub");
        // Render inside the settings visual tree, rather than a separate
        // native Popup HWND. This keeps it on the owning monitor at any DPI
        // and lets the info button receive its second click normally.
        InfoOverlay.Child = root;
        InfoOverlay.Visibility = Visibility.Visible;
    }
}
