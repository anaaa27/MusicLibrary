using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Capstone.Core.Models;
using SharpQuest.Contracts;

namespace Capstone.Ui;

public partial class MainWindow : Window
{
    private readonly ObservableCollection<UserPlaylist> _playlists;
    private readonly MediaPlayer _player = new();
    private readonly DispatcherTimer _timer;
    private bool _isPlaying;
    private string? _loadedPreviewUrl;

    private string _sortField = "None";
    private bool _sortAscending = true;

    public MainWindow()
    {
        InitializeComponent();

        _playlists = PlaylistStorage.Load();
        PlaylistsList.ItemsSource = _playlists;
        PlaylistTargetCombo.ItemsSource = _playlists;
        if (_playlists.Count > 0)
            PlaylistTargetCombo.SelectedIndex = 0;

        var genreOptions = new List<string> { "All Genres" };
        genreOptions.AddRange(Enum.GetNames<Genre>());
        GenreFilterCombo.ItemsSource = genreOptions;
        GenreFilterCombo.SelectedIndex = 0;

        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        _timer.Tick += OnPlayerTimerTick;
        _player.MediaEnded += (_, _) => StopPreview();

        DataContextChanged += OnViewModelAttached;
        Loaded += async (_, _) => await LoadDiscoveryAsync();
        Closed += (_, _) =>
        {
            _timer.Stop();
            _player.Close();
        };
    }

    private void OnViewModelAttached(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (DataContext is ICatalogueViewModel vm && vm.Items is INotifyCollectionChanged observable)
            observable.CollectionChanged += (_, _) => RefreshDisplayedTracks();

        RefreshDisplayedTracks();
    }

    // --- DISCOVERY / RECOMMENDATIONS VIEW ---

    private async Task LoadDiscoveryAsync()
    {
        DiscoveryLoadingText.Visibility = Visibility.Visible;
        var sections = await OnlineMusicService.GetDiscoverySectionsAsync();
        DiscoverySectionsList.ItemsSource = sections;
        DiscoveryLoadingText.Visibility = Visibility.Collapsed;
    }

    private async void OnRefreshDiscoveryClick(object sender, RoutedEventArgs e)
    {
        await LoadDiscoveryAsync();
    }

    private void ShowDiscoverView()
    {
        DiscoverPanel.Visibility = Visibility.Visible;
        LibraryPanel.Visibility = Visibility.Collapsed;
        DiscoverNavBtn.Style = (Style)FindResource("PurpleAccentButton");
        AllTracksNavBtn.Style = (Style)FindResource("GhostButton");
    }

    private void ShowLibraryView()
    {
        DiscoverPanel.Visibility = Visibility.Collapsed;
        LibraryPanel.Visibility = Visibility.Visible;
        DiscoverNavBtn.Style = (Style)FindResource("GhostButton");
        AllTracksNavBtn.Style = (Style)FindResource("PurpleAccentButton");
    }

    private void OnShowDiscoverClick(object sender, RoutedEventArgs e)
    {
        PlaylistsList.SelectedItem = null;
        ShowDiscoverView();
    }

    private void OnPlayRecommendedTrackClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: StudioTrack track }) return;

        if (DataContext is ICatalogueViewModel vm)
            vm.Selected = track;

        PlayTrackPreview(track);
    }

    private void OnAddRecommendedToLibraryClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: StudioTrack track } btn) return;
        if (DataContext is not ICatalogueViewModel vm) return;

        if (!vm.Items.Any(t => t.Id == track.Id))
        {
            vm.AddCommand.Execute(track);
            vm.Selected = track;
        }

        btn.Content = "✓ Added";
        btn.IsEnabled = false;
    }

    private void OnSearchTextChanged(object sender, TextChangedEventArgs e)
    {
        if (!string.IsNullOrWhiteSpace(SearchBox.Text) && DiscoverPanel.Visibility == Visibility.Visible)
            ShowLibraryView();
    }

    // --- FILTERING, SORTING & PLAYLIST VIEW ---

    private void RefreshDisplayedTracks()
    {
        if (DataContext is not ICatalogueViewModel vm) return;

        IEnumerable<IItem> query = vm.Items;

        if (PlaylistsList.SelectedItem is UserPlaylist playlist)
        {
            query = query.Where(t => playlist.TrackIds.Contains(t.Id));
            RemoveFromPlaylistBtn.Visibility = Visibility.Visible;
        }
        else
        {
            RemoveFromPlaylistBtn.Visibility = Visibility.Collapsed;
        }

        if (GenreFilterCombo.SelectedItem is string selectedGenre && selectedGenre != "All Genres")
        {
            query = query.OfType<PlayableItem>()
                .Where(p => p.Genre.ToString().Equals(selectedGenre, StringComparison.OrdinalIgnoreCase));
        }

        query = _sortField switch
        {
            "Title" => _sortAscending
                ? query.OrderBy(t => t.DisplayName, StringComparer.OrdinalIgnoreCase)
                : query.OrderByDescending(t => t.DisplayName, StringComparer.OrdinalIgnoreCase),
            "Album" => _sortAscending
                ? query.OrderBy(t => t is StudioTrack s ? s.AlbumTitle : "", StringComparer.OrdinalIgnoreCase)
                : query.OrderByDescending(t => t is StudioTrack s ? s.AlbumTitle : "", StringComparer.OrdinalIgnoreCase),
            "Duration" => _sortAscending
                ? query.OrderBy(t => t is PlayableItem p ? p.Duration : TimeSpan.Zero)
                : query.OrderByDescending(t => t is PlayableItem p ? p.Duration : TimeSpan.Zero),
            _ => query
        };

        var list = query.ToList();
        TracksList.ItemsSource = list;

        var arrow = _sortField == "Title" ? (_sortAscending ? " ▲" : " ▼") : " ↕";
        if (PlaylistsList.SelectedItem is UserPlaylist activePlaylist)
        {
            var total = list.OfType<PlayableItem>().Aggregate(TimeSpan.Zero, (acc, p) => acc + p.Duration);
            TitleHeaderBtn.Content = $"{activePlaylist.Name.ToUpperInvariant()} ({total:mm\\:ss}){arrow}";
        }
        else
        {
            TitleHeaderBtn.Content = $"ALL TRACKS{arrow}";
        }

        AlbumHeaderBtn.Content = _sortField == "Album" ? (_sortAscending ? "ALBUM ▲" : "ALBUM ▼") : "ALBUM ↕";
        TimeHeaderBtn.Content = _sortField == "Duration" ? (_sortAscending ? "TIME ▲" : "TIME ▼") : "TIME ↕";
    }

    private void OnGenreFilterChanged(object sender, SelectionChangedEventArgs e)
    {
        if (GenreFilterCombo.SelectedIndex > 0)
            ShowLibraryView();

        RefreshDisplayedTracks();
    }

    private void OnSortByTitleClick(object sender, RoutedEventArgs e) => ToggleSort("Title");
    private void OnSortByAlbumClick(object sender, RoutedEventArgs e) => ToggleSort("Album");
    private void OnSortByDurationClick(object sender, RoutedEventArgs e) => ToggleSort("Duration");

    private void ToggleSort(string field)
    {
        if (_sortField == field)
            _sortAscending = !_sortAscending;
        else
        {
            _sortField = field;
            _sortAscending = true;
        }
        RefreshDisplayedTracks();
    }

    // --- PLAYLIST CRUD & FAVORITES ---

    private void OnCreatePlaylistClick(object sender, RoutedEventArgs e)
    {
        var name = NewPlaylistBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(name)) return;

        var playlist = new UserPlaylist { Name = name };
        _playlists.Add(playlist);
        PlaylistTargetCombo.SelectedItem = playlist;
        NewPlaylistBox.Text = string.Empty;
        PlaylistStorage.Save(_playlists);
    }

    private void OnDeletePlaylistClick(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: UserPlaylist playlist } || !playlist.CanDelete) return;

        if (PlaylistsList.SelectedItem == playlist)
            PlaylistsList.SelectedItem = null;

        _playlists.Remove(playlist);
        if (PlaylistTargetCombo.SelectedItem is null && _playlists.Count > 0)
            PlaylistTargetCombo.SelectedIndex = 0;

        PlaylistStorage.Save(_playlists);
        RefreshDisplayedTracks();
    }

    private void OnAddToPlaylistClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is not ICatalogueViewModel vm || vm.Selected is null) return;
        if (PlaylistTargetCombo.SelectedItem is not UserPlaylist target) return;

        if (!vm.Items.Any(t => t.Id == vm.Selected.Id))
            vm.AddCommand.Execute(vm.Selected);

        if (!target.TrackIds.Contains(vm.Selected.Id))
        {
            target.TrackIds.Add(vm.Selected.Id);
            target.RefreshCount();
            PlaylistStorage.Save(_playlists);
        }

        UpdateFavoriteButtonState();
        if (PlaylistsList.SelectedItem == target)
            RefreshDisplayedTracks();
    }

    private void OnRemoveFromPlaylistClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is not ICatalogueViewModel vm || vm.Selected is null) return;
        if (PlaylistsList.SelectedItem is not UserPlaylist activePlaylist) return;

        if (activePlaylist.TrackIds.Remove(vm.Selected.Id))
        {
            activePlaylist.RefreshCount();
            PlaylistStorage.Save(_playlists);
            UpdateFavoriteButtonState();
            RefreshDisplayedTracks();
        }
    }

    private void OnToggleFavoriteClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is not ICatalogueViewModel vm || vm.Selected is null) return;
        var fav = _playlists.FirstOrDefault(p => p.Name.Equals("Favorites", StringComparison.OrdinalIgnoreCase));
        if (fav is null) return;

        if (!vm.Items.Any(t => t.Id == vm.Selected.Id))
            vm.AddCommand.Execute(vm.Selected);

        if (!fav.TrackIds.Remove(vm.Selected.Id))
            fav.TrackIds.Add(vm.Selected.Id);

        fav.RefreshCount();
        PlaylistStorage.Save(_playlists);
        UpdateFavoriteButtonState();

        if (PlaylistsList.SelectedItem == fav)
            RefreshDisplayedTracks();
    }

    private void OnTrackSelectionChanged(object sender, SelectionChangedEventArgs e) => UpdateFavoriteButtonState();

    private void UpdateFavoriteButtonState()
    {
        if (DataContext is not ICatalogueViewModel vm || vm.Selected is null)
        {
            FavoriteToggleBtn.Content = "♡ Favorite";
            return;
        }

        var fav = _playlists.FirstOrDefault(p => p.Name.Equals("Favorites", StringComparison.OrdinalIgnoreCase));
        var isFav = fav is not null && fav.TrackIds.Contains(vm.Selected.Id);
        FavoriteToggleBtn.Content = isFav ? "♥ Favorited" : "♡ Favorite";
    }

    private void OnShowAllTracksClick(object sender, RoutedEventArgs e)
    {
        PlaylistsList.SelectedItem = null;
        ShowLibraryView();
        RefreshDisplayedTracks();
    }

    private void OnPlaylistSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (PlaylistsList.SelectedItem is not null)
            ShowLibraryView();

        RefreshDisplayedTracks();
    }

    // --- 30-SECOND AUDIO PREVIEW PLAYER ---

    private void OnTrackDoubleClick(object sender, MouseButtonEventArgs e) => StartSelectedPreview();

    private void OnPlayPauseClick(object sender, RoutedEventArgs e)
    {
        if (_isPlaying)
        {
            _player.Pause();
            _timer.Stop();
            _isPlaying = false;
            PlayPauseBtn.Content = "▶  Resume";
            return;
        }

        if (_loadedPreviewUrl is not null &&
            DataContext is ICatalogueViewModel vm &&
            vm.Selected is StudioTrack current &&
            current.PreviewUrl == _loadedPreviewUrl)
        {
            _player.Play();
            _timer.Start();
            _isPlaying = true;
            PlayPauseBtn.Content = "⏸  Pause";
            return;
        }

        StartSelectedPreview();
    }

    private void StartSelectedPreview()
    {
        if (DataContext is not ICatalogueViewModel vm || vm.Selected is not StudioTrack track) return;
        PlayTrackPreview(track);
    }

    private void PlayTrackPreview(StudioTrack track)
    {
        if (string.IsNullOrWhiteSpace(track.PreviewUrl))
        {
            PlayerTitleText.Text = track.Title;
            PlayerSubtitleText.Text = "No audio preview available for offline/custom track";
            return;
        }

        _loadedPreviewUrl = track.PreviewUrl;
        _player.Open(new Uri(track.PreviewUrl));
        _player.Play();
        _timer.Start();
        _isPlaying = true;

        PlayerTitleText.Text = track.Title;
        PlayerSubtitleText.Text = $"{track.Credit.Artist} • {track.AlbumTitle}";
        PlayPauseBtn.Content = "⏸  Pause";
    }

    private void StopPreview()
    {
        _timer.Stop();
        _player.Stop();
        _isPlaying = false;
        PreviewSlider.Value = 0;
        PlayerTimeText.Text = "0:00 / 0:30";
        PlayPauseBtn.Content = "▶  Preview";
    }

    private void OnPlayerTimerTick(object? sender, EventArgs e)
    {
        if (_player.NaturalDuration.HasTimeSpan)
        {
            var total = _player.NaturalDuration.TimeSpan;
            var pos = _player.Position;
            PreviewSlider.Maximum = total.TotalSeconds;
            PreviewSlider.Value = pos.TotalSeconds;
            PlayerTimeText.Text = $"{pos:m\\:ss} / {total:m\\:ss}";
        }
    }

    private void OnSliderSeek(object sender, MouseButtonEventArgs e)
    {
        if (_loadedPreviewUrl is not null)
            _player.Position = TimeSpan.FromSeconds(PreviewSlider.Value);
    }

    // --- SEARCH, CUSTOM TRACK & ONLINE IMPORT ---

    private void OnClearSearchClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is ICatalogueViewModel vm)
            vm.Filter = string.Empty;
    }

    private void OnAddCustomTrackClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is not ICatalogueViewModel vm) return;

        var dialog = new AddTrackDialog { Owner = this };
        if (dialog.ShowDialog() == true && dialog.CreatedTrack is not null)
        {
            vm.AddCommand.Execute(dialog.CreatedTrack);
            vm.Selected = dialog.CreatedTrack;
            ShowLibraryView();
        }
    }

    private async void OnImportOnlineClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is not ICatalogueViewModel vm) return;

        var query = string.IsNullOrWhiteSpace(SearchBox.Text) ? "Daft Punk" : SearchBox.Text.Trim();
        var btn = sender as Button;
        if (btn is not null) btn.IsEnabled = false;

        try
        {
            var onlineTracks = await OnlineMusicService.SearchTracksAsync(query, 5);
            vm.Filter = string.Empty;
            GenreFilterCombo.SelectedIndex = 0;
            PlaylistsList.SelectedItem = null;
            ShowLibraryView();
            RefreshDisplayedTracks();

            foreach (var track in onlineTracks)
                vm.AddCommand.Execute(track);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Could not download tracks: {ex.Message}", "Online Search");
        }
        finally
        {
            if (btn is not null) btn.IsEnabled = true;
        }
    }
}