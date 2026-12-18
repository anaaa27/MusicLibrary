using SharpQuest.Contracts;

namespace Capstone.Core;

public sealed class MusicLibraryChecks
{
    private readonly MusicLibraryStore _store = new();
    private readonly MusicLibraryMap _mapper = new();

    private IItem CreateSampleTrack(string id) =>
        _mapper.FromJson($$"""
                           {
                             "id": "{{id}}",
                             "title": "Midnight Signal",
                             "artist": "Nova",
                             "genre": "Electronic",
                             "year": 2025,
                             "duration": "00:03:45"
                           }
                           """) ?? throw new InvalidOperationException($"Failed to create sample track '{id}'.");
    [Check]
    public void Added_track_can_be_found_by_id()
    {
        var track = CreateSampleTrack("chk-1");
        _store.Add(track);

        var found = _store.FindById("chk-1");
        if (found is null || found.Id != "chk-1")
            throw new InvalidOperationException("Expected added track 'chk-1' to be returned by FindById.");
    }

    [Check]
    public void Duplicate_track_id_is_rejected()
    {
        _store.Add(CreateSampleTrack("chk-dup"));

        try
        {
            _store.Add(CreateSampleTrack("chk-dup"));
        }
        catch (ArgumentException)
        {
            return;
        }

        throw new InvalidOperationException("Expected adding a duplicate track ID to throw ArgumentException.");
    }

    [Check]
    public void Removed_track_is_no_longer_in_store()
    {
        _store.Add(CreateSampleTrack("chk-del"));

        var removed = _store.Remove("chk-del");
        if (!removed || _store.FindById("chk-del") is not null)
            throw new InvalidOperationException("Expected Remove('chk-del') to return true and delete the track.");
    }
}