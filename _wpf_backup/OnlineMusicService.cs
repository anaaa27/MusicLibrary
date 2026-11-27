using System.Net.Http;
using System.Text.Json;
using Capstone.Core.Models;
using SharpQuest.Contracts;

namespace Capstone.Ui;

public sealed record DiscoverySection(string Title, string Subtitle, string AccentColor, List<StudioTrack> Tracks);

public static class OnlineMusicService
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(5) };

    public static async Task<List<IItem>> SearchTracksAsync(string query, int limit = 10)
    {
        var url = $"https://itunes.apple.com/search?term={Uri.EscapeDataString(query)}&entity=song&limit={limit}";
        var json = await Http.GetStringAsync(url);

        using var doc = JsonDocument.Parse(json);
        var results = doc.RootElement.GetProperty("results");

        var tracks = new List<IItem>();
        foreach (var item in results.EnumerateArray())
        {
            var trackId = item.TryGetProperty("trackId", out var idEl)
                ? idEl.GetInt64().ToString()
                : Guid.NewGuid().ToString("N")[..6];

            var title = item.GetProperty("trackName").GetString() ?? "Unknown Title";
            var artist = item.GetProperty("artistName").GetString() ?? "Unknown Artist";
            var album = item.TryGetProperty("collectionName", out var albEl)
                ? albEl.GetString() ?? "Single"
                : "Single";
            var millis = item.TryGetProperty("trackTimeMillis", out var durEl)
                ? durEl.GetDouble()
                : 180_000;
            var genreStr = item.TryGetProperty("primaryGenreName", out var genEl)
                ? genEl.GetString() ?? ""
                : "";
            var year = 2020;

            if (item.TryGetProperty("releaseDate", out var dateEl) && dateEl.GetString() is { Length: >= 4 } dateStr)
                int.TryParse(dateStr[..4], out year);

            var artwork = item.TryGetProperty("artworkUrl100", out var artEl)
                ? artEl.GetString()?.Replace("100x100bb", "600x600bb")
                : null;

            var preview = item.TryGetProperty("previewUrl", out var prevEl)
                ? prevEl.GetString()
                : null;

            tracks.Add(new StudioTrack
            {
                Id = $"itunes-{trackId}",
                Title = title,
                Credit = new Credit(artist),
                AlbumTitle = album,
                ArtworkUrl = artwork,
                PreviewUrl = preview,
                Genre = MapGenre(genreStr),
                Duration = TimeSpan.FromMilliseconds(millis),
                Year = year
            });
        }

        return tracks;
    }

    public static async Task<List<IItem>> GetMixedTracksAsync()
    {
        string[] queries =
        [
            "Daft Punk Get Lucky",
            "Arctic Monkeys Do I Wanna Know",
            "Dua Lipa Levitating",
            "Tame Impala The Less I Know The Better",
            "Fred again Delilah",
            "Kendrick Lamar HUMBLE",
            "Coldplay Viva La Vida",
            "Gorillaz Feel Good Inc",
            "M83 Midnight City",
            "Billie Eilish Bad Guy"
        ];

        var tasks = queries.Select(q => SearchTracksAsync(q, 1));
        var results = await Task.WhenAll(tasks);

        return results
            .SelectMany(list => list)
            .DistinctBy(t => t.Id)
            .ToList();
    }

    public static async Task<List<DiscoverySection>> GetDiscoverySectionsAsync()
    {
        var categories = new (string Title, string Subtitle, string Color, string Query)[]
        {
            ("🎸 Rock Essentials", "Riff-uri clasice și alternative rock", "#EF4444", "rock hits arctic monkeys queen coldplay"),
            ("✨ Pop Hits", "Cele mai ascultate piese pop", "#EC4899", "pop hits dua lipa the weeknd billie eilish"),
            ("💃 Latino & Reggaeton", "Ritmuri latino de vară și dance", "#F59E0B", "latino hits bad bunny shakira j balvin karol g"),
            ("🎧 Electronic & House", "Synth, club și electronică", "#8B5CF6", "electronic dance daft punk fred again disclosure"),
            ("🎤 Hip-Hop & R&B", "Beat-uri moderne și piese iconice", "#10B981", "hip hop hits kendrick lamar drake travis scott")
        };

        try
        {
            var tasks = categories.Select(async c =>
            {
                var items = await SearchTracksAsync(c.Query, 6);
                return new DiscoverySection(c.Title, c.Subtitle, c.Color, items.OfType<StudioTrack>().ToList());
            });

            return (await Task.WhenAll(tasks)).ToList();
        }
        catch
        {
            var fallback = RealTrackCatalog.InitialTracks().OfType<StudioTrack>().ToList();
            return
            [
                new DiscoverySection("🔥 Recommended Mix (Offline)", "Piese salvate local", "#8B5CF6", fallback)
            ];
        }
    }

    private static Genre MapGenre(string apiGenre)
    {
        var values = Enum.GetValues<Genre>();
        return values.FirstOrDefault(g =>
            apiGenre.Contains(g.ToString(), StringComparison.OrdinalIgnoreCase));
    }
}