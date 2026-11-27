using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Capstone.Core.Models;
using SharpQuest.Contracts;

namespace Capstone.Core.Services;

public sealed record DiscoverySection(
    string Title,
    string Subtitle,
    IReadOnlyList<StudioTrack> Tracks);

public static class OnlineMusicService
{
    private static readonly HttpClient Http = CreateClient();

    private static readonly (string Title, string Subtitle, Genre Genre, string[] Artists)[] GenreShelves =
    [
        ("Pop Hits", "Chart-topping pop & dance anthems", Genre.Pop,
            ["Dua Lipa", "The Weeknd", "Taylor Swift", "Billie Eilish", "Bruno Mars"]),
        ("Alternative & Rock", "Indie, modern rock & classics", Genre.Rock,
            ["Arctic Monkeys", "Tame Impala", "Coldplay", "Radiohead", "Foo Fighters"]),
        ("Electronic & Club", "House, synth & festival beats", Genre.Electronic,
            ["Daft Punk", "Fred again..", "Disclosure", "Calvin Harris", "ODESZA"]),
        ("Hip-Hop & R&B", "Essential beats & lyricism", Genre.HipHop,
            ["Kendrick Lamar", "Drake", "Frank Ocean", "Travis Scott", "Tyler, The Creator"])
    ];

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("SharpQuestMusic/1.0");
        return client;
    }

    public static async Task<IReadOnlyList<IItem>> SearchTracksAsync(string query, int limit = 10)
    {
        if (string.IsNullOrWhiteSpace(query))
            return [];

        try
        {
            var encoded = Uri.EscapeDataString(query.Trim());
            var url = $"https://itunes.apple.com/search?term={encoded}&entity=song&limit={limit}";
            var response = await Http.GetFromJsonAsync<ItunesSearchResponse>(url);

            if (response?.Results is null || response.Results.Count == 0)
                return [];

            var tracks = new List<IItem>();
            foreach (var item in response.Results)
            {
                var track = MapToStudioTrack(item);
                if (track is not null)
                    tracks.Add(track);
            }

            return tracks;
        }
        catch
        {
            return [];
        }
    }

    public static async Task<IReadOnlyList<IItem>> GetMixedTracksAsync(int perArtist = 2)
    {
        var mixed = new List<IItem>();

        foreach (var (_, _, genre, artists) in GenreShelves)
        {
            var results = await SearchTracksAsync(artists[0], perArtist);
            foreach (var track in results.OfType<StudioTrack>())
            {
                mixed.Add(new StudioTrack
                {
                    Id = track.Id,
                    Title = track.Title,
                    Credit = track.Credit,
                    Genre = genre,
                    Duration = track.Duration,
                    Year = track.Year,
                    AlbumTitle = track.AlbumTitle,
                    ArtworkUrl = track.ArtworkUrl,
                    PreviewUrl = track.PreviewUrl
                });
            }
        }

        return mixed;
    }

    public static async Task<IReadOnlyList<DiscoverySection>> GetDiscoverySectionsAsync()
    {
        var sections = new List<DiscoverySection>();

        foreach (var (title, subtitle, genre, artists) in GenreShelves)
        {
            var artist = artists[Random.Shared.Next(artists.Length)];
            var results = await SearchTracksAsync(artist, 8);

            var studioTracks = results
                .OfType<StudioTrack>()
                .Select(t => new StudioTrack
                {
                    Id = t.Id,
                    Title = t.Title,
                    Credit = t.Credit,
                    Genre = genre,
                    Duration = t.Duration,
                    Year = t.Year,
                    AlbumTitle = t.AlbumTitle,
                    ArtworkUrl = t.ArtworkUrl,
                    PreviewUrl = t.PreviewUrl
                })
                .ToList();

            if (studioTracks.Count > 0)
            {
                sections.Add(new DiscoverySection(
                    title,
                    $"{subtitle} • Featuring {artist}",
                    studioTracks));
            }
        }

        return sections;
    }

    public static async Task EnrichMissingArtworkAsync(IEnumerable<IItem> items)
    {
        foreach (var track in items.OfType<StudioTrack>())
        {
            if (!string.IsNullOrWhiteSpace(track.ArtworkUrl))
                continue;

            var matches = await SearchTracksAsync($"{track.Title} {track.Credit.Artist}", 1);
            if (matches.OfType<StudioTrack>().FirstOrDefault() is { ArtworkUrl: { Length: > 0 } url })
            {
                track.ArtworkUrl = url;
            }
        }
    }

    private static StudioTrack? MapToStudioTrack(ItunesTrackDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.TrackName) || string.IsNullOrWhiteSpace(dto.ArtistName))
            return null;

        var id = dto.TrackId > 0
            ? $"itunes-{dto.TrackId}"
            : $"itunes-{Guid.NewGuid():N}";

        var duration = dto.TrackTimeMillis > 0
            ? TimeSpan.FromMilliseconds(dto.TrackTimeMillis)
            : TimeSpan.FromMinutes(3);

        var year = DateTime.TryParse(dto.ReleaseDate, out var released)
            ? released.Year
            : DateTime.Now.Year;

        var artwork = !string.IsNullOrWhiteSpace(dto.ArtworkUrl100)
            ? dto.ArtworkUrl100.Replace("100x100bb", "300x300bb")
            : null;

        return new StudioTrack
        {
            Id = id,
            Title = dto.TrackName.Trim(),
            Credit = new Credit(dto.ArtistName.Trim(), null),
            Genre = ParseGenre(dto.PrimaryGenreName),
            Duration = duration,
            Year = year,
            AlbumTitle = string.IsNullOrWhiteSpace(dto.CollectionName) ? "Single" : dto.CollectionName.Trim(),
            ArtworkUrl = artwork,
            PreviewUrl = dto.PreviewUrl
        };
    }

    private static Genre ParseGenre(string? rawGenre)
    {
        if (string.IsNullOrWhiteSpace(rawGenre))
            return Genre.Pop;

        if (Enum.TryParse<Genre>(rawGenre.Replace("-", "").Replace(" ", ""), true, out var parsed))
            return parsed;

        var lower = rawGenre.ToLowerInvariant();
        if (lower.Contains("rock") || lower.Contains("alt") || lower.Contains("indie"))
            return Genre.Rock;
        if (lower.Contains("hip") || lower.Contains("rap") || lower.Contains("r&b"))
            return Genre.HipHop;
        if (lower.Contains("elec") || lower.Contains("dance") || lower.Contains("house"))
            return Genre.Electronic;
        if (lower.Contains("jazz"))
            return Genre.Jazz;
        if (lower.Contains("class"))
            return Genre.Classical;

        return Genre.Pop;
    }

    private sealed record ItunesSearchResponse(
        [property: JsonPropertyName("results")] List<ItunesTrackDto>? Results);

    private sealed record ItunesTrackDto(
        [property: JsonPropertyName("trackId")] long TrackId,
        [property: JsonPropertyName("trackName")] string? TrackName,
        [property: JsonPropertyName("artistName")] string? ArtistName,
        [property: JsonPropertyName("collectionName")] string? CollectionName,
        [property: JsonPropertyName("primaryGenreName")] string? PrimaryGenreName,
        [property: JsonPropertyName("trackTimeMillis")] long TrackTimeMillis,
        [property: JsonPropertyName("releaseDate")] string? ReleaseDate,
        [property: JsonPropertyName("artworkUrl100")] string? ArtworkUrl100,
        [property: JsonPropertyName("previewUrl")] string? PreviewUrl = null);
}