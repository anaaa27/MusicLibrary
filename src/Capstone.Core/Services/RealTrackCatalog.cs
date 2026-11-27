using Capstone.Core.Models;
using SharpQuest.Contracts;

namespace Capstone.Core.Services;

public static class RealTrackCatalog
{
    private static int _index;

    private static readonly (string Title, string Artist, string? Feat, string Album, int Year, int Min, int Sec)[] Tracks =
    [
        ("Blinding Lights", "The Weeknd", null, "After Hours", 2020, 3, 20),
        ("Get Lucky", "Daft Punk", "Pharrell Williams", "Random Access Memories", 2013, 4, 8),
        ("Do I Wanna Know?", "Arctic Monkeys", null, "AM", 2013, 4, 32),
        ("Levitating", "Dua Lipa", null, "Future Nostalgia", 2020, 3, 23),
        ("The Less I Know The Better", "Tame Impala", null, "Currents", 2015, 3, 36),
        ("Delilah (pull me out of this)", "Fred again..", null, "Actual Life 3", 2022, 4, 11),
        ("Starboy", "The Weeknd", "Daft Punk", "Starboy", 2016, 3, 50),
        ("Midnight City", "M83", null, "Hurry Up, We're Dreaming", 2011, 4, 3)
    ];

    public static IReadOnlyList<IItem> InitialTracks()
    {
        _index = 6;
        return Enumerable.Range(0, 6).Select(CreateAt).ToList();
    }

    public static IItem NextTrack()
    {
        var item = CreateAt(_index);
        _index++;
        return item;
    }

    private static StudioTrack CreateAt(int idx)
    {
        var genres = Enum.GetValues<Genre>();
        var t = Tracks[idx % Tracks.Length];
        return new StudioTrack
        {
            Id = $"trk-{idx + 1:D3}",
            Title = t.Title,
            Credit = new Credit(t.Artist, t.Feat),
            AlbumTitle = t.Album,
            Genre = genres[idx % genres.Length],
            Duration = new TimeSpan(0, t.Min, t.Sec),
            Year = t.Year
        };
    }
}