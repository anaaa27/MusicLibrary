using Capstone.Core;

namespace Capstone.Core.Models;

public class StudioTrack : PlayableItem
{
    [Show("Album")]
    public required string AlbumTitle { get; init; }

    public string? ArtworkUrl { get; set; }

    [Show("Preview")]
    public string? PreviewUrl { get; init; }

    public override string Describe() =>
        $"{Card()} [Studio cut from \"{AlbumTitle}\"]";
}