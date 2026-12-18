using SharpQuest.Contracts;

namespace Capstone.Core.Models;

public abstract class PlayableItem : IItem
{
    public required string Id { get; init; }

    [Show("Title")]
    public required string Title { get; init; }

    [Show("Artist")]
    public required Credit Credit { get; init; }

    [Show("Genre")]
    public required Genre Genre { get; init; }

    [Show("Duration")]
    public required TimeSpan Duration { get; init; }

    [Show("Year")]
    public required int Year { get; init; }

    public string DisplayName => $"{Credit} - {Title}";

    public abstract string Describe();

    protected string Card() => $"{DisplayName} ({Duration:mm\\:ss})";
}