using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Text.Json;

namespace Capstone.Ui;

public sealed class UserPlaylist : INotifyPropertyChanged
{
    public string Name { get; set; } = string.Empty;
    public List<string> TrackIds { get; set; } = [];

    public bool CanDelete => !Name.Equals("Favorites", StringComparison.OrdinalIgnoreCase);
    public string CountText => $"{TrackIds.Count} {(TrackIds.Count == 1 ? "track" : "tracks")}";

    public event PropertyChangedEventHandler? PropertyChanged;
    public void RefreshCount() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(CountText)));
}

public static class PlaylistStorage
{
    private static readonly string FilePath =
        Path.Combine(AppContext.BaseDirectory, "data", "playlists.json");

    public static ObservableCollection<UserPlaylist> Load()
    {
        if (!File.Exists(FilePath))
            return [new UserPlaylist { Name = "Favorites" }];

        var json = File.ReadAllText(FilePath);
        var list = JsonSerializer.Deserialize<List<UserPlaylist>>(json) ?? [];
        if (!list.Any(p => p.Name.Equals("Favorites", StringComparison.OrdinalIgnoreCase)))
            list.Insert(0, new UserPlaylist { Name = "Favorites" });

        return new ObservableCollection<UserPlaylist>(list);
    }

    public static void Save(IEnumerable<UserPlaylist> playlists)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        var json = JsonSerializer.Serialize(playlists, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(FilePath, json);
    }
}