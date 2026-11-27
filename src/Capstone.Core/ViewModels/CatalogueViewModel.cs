using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using Capstone.Core.Models;
using Capstone.Core.Services;
using SharpQuest.Contracts;

namespace Capstone.Core.ViewModels;

public sealed class CatalogueViewModel : ICatalogueViewModel
{
    private readonly MusicLibraryStore _store;
    private readonly ObservableCollection<IItem> _shown = [];
    private readonly RelayCommand _addCommand;
    private readonly RelayCommand _removeCommand;
    private readonly RelayCommand? _saveCommand;
    private readonly RelayCommand _importOnlineCommand;
    private readonly RelayCommand _refreshDiscoveryCommand;
    private readonly RelayCommand _createCustomTrackCommand;
    private readonly RelayCommand _openPreviewCommand;

    private string _filter = string.Empty;
    private string _selectedGenre = "All Genres";
    private string _sortField = "None";
    private bool _sortAscending = true;
    private IItem? _selected;
    private string _status = "Ready";
    private bool _isSaving;
    private bool _isImporting;
    private bool _isDiscoverView = true;
    private bool _isDiscoveryLoading;

    private UserPlaylist? _activePlaylist;
    private UserPlaylist? _targetPlaylist;
    private string _newPlaylistName = string.Empty;

    private string _newTitle = string.Empty;
    private string _newArtist = string.Empty;
    private string _newAlbum = string.Empty;
    private Genre _newGenre = Genre.Pop;

    public CatalogueViewModel(IItemStore store, Func<IItemStore, Task>? saveAsync = null)
    {
        ArgumentNullException.ThrowIfNull(store);
        _store = (MusicLibraryStore)store;
        _store.ItemAdded += OnItemAdded;

        Playlists = PlaylistStorage.Load();
        _targetPlaylist = Playlists.FirstOrDefault();

        _addCommand = new RelayCommand(
            p =>
            {
                if (p is IItem item)
                {
                    if (_store.All().All(x => x.Id != item.Id))
                        _store.Add(item);
                    Status = $"Added \"{item.DisplayName}\" to library.";
                }
            },
            p => p is IItem);

        _removeCommand = new RelayCommand(
            _ =>
            {
                if (_selected is null) return;
                var toRemove = _selected;
                _store.Remove(toRemove.Id);

                var playlistsChanged = false;
                foreach (var playlist in Playlists)
                {
                    if (playlist.TrackIds.Remove(toRemove.Id))
                    {
                        playlist.RefreshCount();
                        playlistsChanged = true;
                    }
                }

                if (playlistsChanged)
                    PlaylistStorage.Save(Playlists);

                if (_shown.Remove(toRemove))
                    AnnounceCollectionStats();

                Selected = null;
                Status = $"Removed \"{toRemove.DisplayName}\".";
            },
            _ => _selected is not null);

        if (saveAsync is not null)
        {
            _saveCommand = new RelayCommand(
                _ => _ = SaveInternalAsync(saveAsync),
                _ => !_isSaving);
        }

        _importOnlineCommand = new RelayCommand(
            _ => _ = ImportOnlineInternalAsync(),
            _ => !_isImporting);

        _refreshDiscoveryCommand = new RelayCommand(
            _ => _ = LoadDiscoveryAsync(),
            _ => !_isDiscoveryLoading);

        _createCustomTrackCommand = new RelayCommand(_ => CreateCustomTrack());

        _openPreviewCommand = new RelayCommand(
            p =>
            {
                var track = p as StudioTrack ?? _selected as StudioTrack;
                if (track is null || string.IsNullOrWhiteSpace(track.PreviewUrl))
                {
                    Status = "No audio preview URL available for this track.";
                    return;
                }

                try
                {
                    Process.Start(new ProcessStartInfo(track.PreviewUrl) { UseShellExecute = true });
                    Status = $"Opened 30s preview for \"{track.Title}\" in browser.";
                }
                catch (Exception ex)
                {
                    Status = $"Could not open preview: {ex.Message}";
                }
            });

        ShowDiscoverCommand = new RelayCommand(_ =>
        {
            ActivePlaylist = null;
            IsDiscoverView = true;
        });

        ShowAllTracksCommand = new RelayCommand(_ =>
        {
            ActivePlaylist = null;
            IsDiscoverView = false;
            Refill();
        });

        ClearSearchCommand = new RelayCommand(_ => Filter = string.Empty);
        SelectTrackCommand = new RelayCommand(p =>
        {
            if (p is IItem item)
                Selected = item;
        });

        SortByTitleCommand = new RelayCommand(_ => ToggleSort("Title"));
        SortByAlbumCommand = new RelayCommand(_ => ToggleSort("Album"));
        SortByDurationCommand = new RelayCommand(_ => ToggleSort("Duration"));

        CreatePlaylistCommand = new RelayCommand(_ => CreatePlaylist());
        DeletePlaylistCommand = new RelayCommand(p =>
        {
            if (p is UserPlaylist pl) DeletePlaylist(pl);
        });
        AddToPlaylistCommand = new RelayCommand(_ => AddSelectedToTargetPlaylist());
        RemoveFromPlaylistCommand = new RelayCommand(_ => RemoveSelectedFromActivePlaylist());
        ToggleFavoriteCommand = new RelayCommand(_ => ToggleFavorite());

        Refill();
        _ = LoadDiscoveryAsync();
        _ = BackfillArtworkAsync(saveAsync);
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public IEnumerable<IItem> Items => _shown;

    public ObservableCollection<UserPlaylist> Playlists { get; }

    public ObservableCollection<DiscoverySection> DiscoverySections { get; } = [];

    public IReadOnlyList<string> GenreOptions { get; } =
        ["All Genres", .. Enum.GetNames<Genre>()];

    public IReadOnlyList<Genre> AvailableGenres { get; } = Enum.GetValues<Genre>();

    public bool IsDiscoverView
    {
        get => _isDiscoverView;
        set
        {
            if (_isDiscoverView == value) return;
            _isDiscoverView = value;
            Announce();
            Announce(nameof(IsLibraryView));
        }
    }

    public bool IsLibraryView => !_isDiscoverView;

    public bool IsDiscoveryLoading
    {
        get => _isDiscoveryLoading;
        private set
        {
            if (_isDiscoveryLoading == value) return;
            _isDiscoveryLoading = value;
            Announce();
            _refreshDiscoveryCommand.RaiseCanExecuteChanged();
        }
    }

    public UserPlaylist? ActivePlaylist
    {
        get => _activePlaylist;
        set
        {
            if (ReferenceEquals(_activePlaylist, value)) return;
            _activePlaylist = value;
            Announce();
            Announce(nameof(CanRemoveFromActivePlaylist));
            if (value is not null)
                IsDiscoverView = false;
            Refill();
        }
    }

    public UserPlaylist? TargetPlaylist
    {
        get => _targetPlaylist;
        set
        {
            if (ReferenceEquals(_targetPlaylist, value)) return;
            _targetPlaylist = value;
            Announce();
        }
    }

    public string NewPlaylistName
    {
        get => _newPlaylistName;
        set
        {
            if (_newPlaylistName == value) return;
            _newPlaylistName = value ?? string.Empty;
            Announce();
        }
    }

    public bool CanRemoveFromActivePlaylist => _activePlaylist is not null;

    public string Filter
    {
        get => _filter;
        set
        {
            var wanted = value ?? string.Empty;
            if (wanted == _filter) return;
            _filter = wanted;
            Announce();
            if (!string.IsNullOrWhiteSpace(_filter) && IsDiscoverView)
                IsDiscoverView = false;
            Refill();
        }
    }

    public string SelectedGenre
    {
        get => _selectedGenre;
        set
        {
            var next = string.IsNullOrWhiteSpace(value) ? "All Genres" : value;
            if (_selectedGenre == next) return;
            _selectedGenre = next;
            Announce();
            if (_selectedGenre != "All Genres" && IsDiscoverView)
                IsDiscoverView = false;
            Refill();
        }
    }

    public IItem? Selected
    {
        get => _selected;
        set
        {
            if (Equals(value, _selected)) return;
            _selected = value;
            Announce();
            Announce(nameof(Details));
            Announce(nameof(SelectedTitle));
            Announce(nameof(SelectedArtist));
            Announce(nameof(SelectedArtworkUrl));
            Announce(nameof(FavoriteButtonText));
            _removeCommand.RaiseCanExecuteChanged();
        }
    }

    public string SelectedTitle => (_selected as PlayableItem)?.Title ?? _selected?.DisplayName ?? "Select a song";

    public string SelectedArtist => (_selected as PlayableItem)?.Credit.Artist ?? "Choose a track from Discover or Library";

    public string? SelectedArtworkUrl => (_selected as StudioTrack)?.ArtworkUrl;

    public string FavoriteButtonText
    {
        get
        {
            if (_selected is null) return "♡ Favorite";
            var fav = Playlists.FirstOrDefault(p => p.Name.Equals("Favorites", StringComparison.OrdinalIgnoreCase));
            var isFav = fav is not null && fav.TrackIds.Contains(_selected.Id);
            return isFav ? "♥ Favorited" : "♡ Favorite";
        }
    }

    public string Details
    {
        get
        {
            if (_selected is not PlayableItem p)
                return _selected is null ? "Select a track from your library or Discover to inspect its details." : $"ID: {_selected.Id}";

            var artistText = string.IsNullOrWhiteSpace(p.Credit.FeaturedArtist)
                ? p.Credit.Artist
                : $"{p.Credit.Artist} feat. {p.Credit.FeaturedArtist}";

            var albumText = p is StudioTrack s ? $"Album: {s.AlbumTitle}\n" : string.Empty;
            var stars = p is Track { Rating: > 0 } t ? $"  •  {new string('★', Math.Clamp(t.Rating, 1, 5))}" : string.Empty;
            return $"{albumText}Artist: {artistText}\nGenre: {p.Genre}  •  Year: {p.Year}  •  Length: {p.Duration:mm\\:ss}{stars}\nID: {p.Id}";
        }
    }

    public string TitleHeaderText
    {
        get
        {
            var arrow = _sortField == "Title" ? (_sortAscending ? " ▲" : " ▼") : " ↕";
            if (_activePlaylist is not null)
            {
                var total = _shown.OfType<PlayableItem>().Aggregate(TimeSpan.Zero, (acc, p) => acc + p.Duration);
                return $"{_activePlaylist.Name.ToUpperInvariant()} ({total:mm\\:ss}){arrow}";
            }
            return $"ALL TRACKS{arrow}";
        }
    }

    public string AlbumHeaderText => _sortField == "Album" ? (_sortAscending ? "ALBUM ▲" : "ALBUM ▼") : "ALBUM ↕";

    public string TimeHeaderText => _sortField == "Duration" ? (_sortAscending ? "TIME ▲" : "TIME ▼") : "TIME ↕";

    public int Count => _shown.Count;

    public TimeSpan TotalLength => _shown
        .OfType<PlayableItem>()
        .Aggregate(TimeSpan.Zero, (sum, track) => sum + track.Duration);

    public string TotalLengthText => $"{_shown.Count} track(s) • Total length: {TotalLength:hh\\:mm\\:ss}";

    public string Status
    {
        get => _status;
        private set
        {
            if (value == _status) return;
            _status = value;
            Announce();
        }
    }

    public string NewTitle
    {
        get => _newTitle;
        set { _newTitle = value ?? string.Empty; Announce(); }
    }

    public string NewArtist
    {
        get => _newArtist;
        set { _newArtist = value ?? string.Empty; Announce(); }
    }

    public string NewAlbum
    {
        get => _newAlbum;
        set { _newAlbum = value ?? string.Empty; Announce(); }
    }

    public Genre NewGenre
    {
        get => _newGenre;
        set { _newGenre = value; Announce(); }
    }

    public ICommand AddCommand => _addCommand;
    public ICommand RemoveCommand => _removeCommand;
    public ICommand? SaveCommand => _saveCommand;
    public ICommand ImportOnlineCommand => _importOnlineCommand;
    public ICommand RefreshDiscoveryCommand => _refreshDiscoveryCommand;
    public ICommand CreateCustomTrackCommand => _createCustomTrackCommand;
    public ICommand OpenPreviewCommand => _openPreviewCommand;
    public ICommand ShowDiscoverCommand { get; }
    public ICommand ShowAllTracksCommand { get; }
    public ICommand ClearSearchCommand { get; }
    public ICommand SortByTitleCommand { get; }
    public ICommand SortByAlbumCommand { get; }
    public ICommand SortByDurationCommand { get; }
    public ICommand CreatePlaylistCommand { get; }
    public ICommand DeletePlaylistCommand { get; }
    public ICommand AddToPlaylistCommand { get; }
    public ICommand RemoveFromPlaylistCommand { get; }
    public ICommand ToggleFavoriteCommand { get; }
    public ICommand SelectTrackCommand { get; }

    private async Task LoadDiscoveryAsync()
    {
        if (IsDiscoveryLoading) return;
        IsDiscoveryLoading = true;
        Status = "Refreshing discovery mix...";
        try
        {
            var sections = await OnlineMusicService.GetDiscoverySectionsAsync();
            DiscoverySections.Clear();
            foreach (var section in sections)
                DiscoverySections.Add(section);

            Status = "Discovery mix refreshed!";
        }
        catch
        {
            Status = "Offline mode: could not refresh discovery mix.";
        }
        finally
        {
            IsDiscoveryLoading = false;
        }
    }

    private async Task BackfillArtworkAsync(Func<IItemStore, Task>? saveAsync)
    {
        await Task.Delay(800);

        var updated = false;
        foreach (var track in _store.All().OfType<StudioTrack>().ToList())
        {
            if (!string.IsNullOrWhiteSpace(track.ArtworkUrl))
                continue;

            var mainArtist = track.Credit.Artist.Split([',', '&'], StringSplitOptions.TrimEntries)[0];
            var matches = await OnlineMusicService.SearchTracksAsync($"{track.Title} {mainArtist}", 1);
            if (matches.OfType<StudioTrack>().FirstOrDefault() is { ArtworkUrl: { Length: > 0 } url })
            {
                track.ArtworkUrl = url;
                updated = true;
            }
        }

        if (updated)
        {
            Refill();
            Announce(nameof(SelectedArtworkUrl));
            if (saveAsync is not null)
                await saveAsync(_store);
            Status = "Album artwork updated!";
        }
    }

    private void CreateCustomTrack()
    {
        var title = NewTitle.Trim();
        var artist = NewArtist.Trim();
        if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(artist))
        {
            Status = "Enter both a Title and an Artist to add a custom track.";
            return;
        }

        var album = string.IsNullOrWhiteSpace(NewAlbum) ? "Single" : NewAlbum.Trim();
        var id = $"custom-{Guid.NewGuid():N}"[..16];
        var track = new StudioTrack
        {
            Id = id,
            Title = title,
            Credit = new Credit(artist),
            Duration = TimeSpan.FromMinutes(3) + TimeSpan.FromSeconds(20),
            Genre = NewGenre,
            Year = DateTime.Now.Year,
            AlbumTitle = album
        };

        _store.Add(track);
        Selected = track;
        IsDiscoverView = false;

        NewTitle = string.Empty;
        NewArtist = string.Empty;
        NewAlbum = string.Empty;
        Status = $"Created custom track \"{title}\" by {artist}.";
    }

    private void CreatePlaylist()
    {
        var name = NewPlaylistName.Trim();
        if (string.IsNullOrWhiteSpace(name)) return;

        var playlist = new UserPlaylist { Name = name };
        Playlists.Add(playlist);
        TargetPlaylist = playlist;
        NewPlaylistName = string.Empty;
        PlaylistStorage.Save(Playlists);
        Status = $"Created playlist \"{name}\".";
    }

    private void DeletePlaylist(UserPlaylist playlist)
    {
        if (!playlist.CanDelete) return;
        if (ReferenceEquals(ActivePlaylist, playlist))
            ActivePlaylist = null;

        Playlists.Remove(playlist);
        if (TargetPlaylist is null)
            TargetPlaylist = Playlists.FirstOrDefault();

        PlaylistStorage.Save(Playlists);
        Status = $"Deleted playlist \"{playlist.Name}\".";
    }

    private void AddSelectedToTargetPlaylist()
    {
        if (_selected is null || TargetPlaylist is null) return;

        if (_store.All().All(x => x.Id != _selected.Id))
            _store.Add(_selected);

        if (!TargetPlaylist.TrackIds.Contains(_selected.Id))
        {
            TargetPlaylist.TrackIds.Add(_selected.Id);
            TargetPlaylist.RefreshCount();
            PlaylistStorage.Save(Playlists);
            Status = $"Added \"{_selected.DisplayName}\" to {TargetPlaylist.Name}.";
        }

        Announce(nameof(FavoriteButtonText));
        if (ReferenceEquals(ActivePlaylist, TargetPlaylist))
            Refill();
    }

    private void RemoveSelectedFromActivePlaylist()
    {
        if (_selected is null || ActivePlaylist is null) return;

        if (ActivePlaylist.TrackIds.Remove(_selected.Id))
        {
            ActivePlaylist.RefreshCount();
            PlaylistStorage.Save(Playlists);
            Announce(nameof(FavoriteButtonText));
            Refill();
        }
    }

    private void ToggleFavorite()
    {
        if (_selected is null) return;
        var fav = Playlists.FirstOrDefault(p => p.Name.Equals("Favorites", StringComparison.OrdinalIgnoreCase));
        if (fav is null) return;

        if (_store.All().All(x => x.Id != _selected.Id))
            _store.Add(_selected);

        if (!fav.TrackIds.Remove(_selected.Id))
        {
            fav.TrackIds.Add(_selected.Id);
            Status = $"Added \"{_selected.DisplayName}\" to Favorites.";
        }
        else
        {
            Status = $"Removed \"{_selected.DisplayName}\" from Favorites.";
        }

        fav.RefreshCount();
        PlaylistStorage.Save(Playlists);
        Announce(nameof(FavoriteButtonText));

        if (ReferenceEquals(ActivePlaylist, fav))
            Refill();
    }

    private void ToggleSort(string field)
    {
        if (_sortField == field)
            _sortAscending = !_sortAscending;
        else
        {
            _sortField = field;
            _sortAscending = true;
        }
        Refill();
    }

    private async Task SaveInternalAsync(Func<IItemStore, Task> saveAsync)
    {
        if (_isSaving || _saveCommand is null) return;
        _isSaving = true;
        _saveCommand.RaiseCanExecuteChanged();
        Status = "Saving...";

        try
        {
            await saveAsync(_store);
            PlaylistStorage.Save(Playlists);
            Status = $"Saved {_store.All().Count} track(s) and {Playlists.Count} playlist(s).";
        }
        catch (Exception ex)
        {
            Status = $"Save failed: {ex.Message}";
        }
        finally
        {
            _isSaving = false;
            _saveCommand.RaiseCanExecuteChanged();
        }
    }

    private async Task ImportOnlineInternalAsync()
    {
        if (_isImporting) return;
        _isImporting = true;    
        _importOnlineCommand.RaiseCanExecuteChanged();

        var query = string.IsNullOrWhiteSpace(_filter) ? "Daft Punk" : _filter.Trim();
        Status = $"Searching iTunes for \"{query}\"...";

        try
        {
            var tracks = await OnlineMusicService.SearchTracksAsync(query, 5);
            Filter = string.Empty;
            SelectedGenre = "All Genres";
            ActivePlaylist = null;
            IsDiscoverView = false;

            var addedCount = 0;
            foreach (var track in tracks)
            {
                if (_store.All().All(existing => existing.Id != track.Id))
                {
                    _store.Add(track);
                    addedCount++;
                }
            }

            Status = $"Imported {addedCount} new track(s) for \"{query}\".";
        }
        catch (Exception ex)
        {
            Status = $"Online import failed: {ex.Message}";
        }
        finally
        {
            _isImporting = false;
            _importOnlineCommand.RaiseCanExecuteChanged();
        }
    }

    private void OnItemAdded(IItem item)
    {
        if (MatchesAllFilters(item) && !_shown.Any(x => x.Id == item.Id))
        {
            _shown.Add(item);
            AnnounceCollectionStats();
        }
    }

    private void Refill()
    {
        _shown.Clear();
        IEnumerable<IItem> query = _store.All().Where(MatchesAllFilters);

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

        foreach (var item in query)
            _shown.Add(item);

        AnnounceCollectionStats();
        Announce(nameof(TitleHeaderText));
        Announce(nameof(AlbumHeaderText));
        Announce(nameof(TimeHeaderText));

        if (_selected is not null && !_shown.Any(x => x.Id == _selected.Id) && !IsDiscoverView)
            Selected = null;
    }

    private void AnnounceCollectionStats()
    {
        Announce(nameof(Count));
        Announce(nameof(TotalLength));
        Announce(nameof(TotalLengthText));
    }

    private bool MatchesAllFilters(IItem item)
    {
        if (_activePlaylist is not null && !_activePlaylist.TrackIds.Contains(item.Id))
            return false;

        if (_selectedGenre != "All Genres")
        {
            if (item is not PlayableItem gp ||
                !gp.Genre.ToString().Equals(_selectedGenre, StringComparison.OrdinalIgnoreCase))
                return false;
        }

        if (string.IsNullOrWhiteSpace(_filter))
            return true;

        if (item.Id.Contains(_filter, StringComparison.OrdinalIgnoreCase))
            return true;

        return item is PlayableItem p && (
            p.Title.Contains(_filter, StringComparison.OrdinalIgnoreCase)
            || (p.Credit.ToString()?.Contains(_filter, StringComparison.OrdinalIgnoreCase) ?? false)
            || p.DisplayName.Contains(_filter, StringComparison.OrdinalIgnoreCase));
    }

    private void Announce([CallerMemberName] string? propertyName = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}