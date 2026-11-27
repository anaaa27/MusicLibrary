namespace Capstone.Core.Models;

public class StudioTrack : PlayableItem
{
    public required string AlbumTitle { get; init; }
    public string? ArtworkUrl { get; set; }
    public string? PreviewUrl { get; init; }

    public override string Describe() =>
        $"{Card()} [Studio cut from \"{AlbumTitle}\"]";
}