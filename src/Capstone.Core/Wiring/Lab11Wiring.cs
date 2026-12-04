using Capstone.Core.Data;
using Capstone.Core.Models;
using SharpQuest.Contracts;

namespace Capstone.Core.Wiring;

public sealed class Lab11Wiring : ILab11Wiring
{
    private static readonly Type[] Types =
    [
        typeof(StudioTrack),
        typeof(LiveTrack),
        typeof(Track)
    ];

    public IReadOnlyList<Type> KindTypes => Types;

    public IItem CreateSample(int seed)
    {
        var rng = new Random(seed);
        return new StudioTrack
        {
            Id = $"sample-{seed}",
            Title = $"Sample Track {seed}",
            Credit = new Credit($"Artist {rng.Next(1, 50)}", "Julian Casablancas"),
            Genre = Genre.Electronic,
            Year = 2013,
            Duration = TimeSpan.FromMinutes(5) + TimeSpan.FromSeconds(37),
            AlbumTitle = "Random Access Memories"
        };
    }

    public IItem CreateOfKind(int kindIndex, int seed)
    {
        if (kindIndex < 0 || kindIndex >= Types.Length)
            throw new ArgumentOutOfRangeException(nameof(kindIndex));

        var rng = new Random(seed);
        var year = 1990 + rng.Next(0, 36);
        var duration = TimeSpan.FromSeconds(120 + rng.Next(0, 300));
        var id = $"item-{kindIndex}-{seed}";

        return kindIndex switch
        {
            0 => new StudioTrack
            {
                Id = id,
                Title = $"Studio Track {seed}",
                Credit = new Credit($"Artist {rng.Next(1, 50)}"),
                Genre = Genre.Electronic,
                Year = year,
                Duration = duration,
                AlbumTitle = $"Album {rng.Next(1, 20)}"
            },
            1 => new LiveTrack
            {
                Id = id,
                Title = $"Live Session {seed}",
                Credit = new Credit($"Artist {rng.Next(1, 50)}"),
                Genre = Genre.Electronic,
                Year = year,
                Duration = duration,
                Venue = $"Arena {rng.Next(1, 15)}"
            },
            _ => new Track
            {
                Id = id,
                Title = $"Single {seed}",
                Credit = new Credit($"Artist {rng.Next(1, 50)}"),
                Genre = Genre.Electronic,
                Year = year,
                Duration = duration,
                Rating = rng.Next(1, 6)
            }
        };
    }

    public IItemDatabase Open(string path) => MusicLibraryDatabase.Open(path);
}