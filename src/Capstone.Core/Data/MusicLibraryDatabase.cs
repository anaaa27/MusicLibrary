using System.Text;
using Capstone.Core.Models;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using SharpQuest.Contracts;

namespace Capstone.Core.Data;

public sealed class MusicLibraryDatabase : IItemDatabase
{
    private static readonly byte[] SqliteHeader = Encoding.ASCII.GetBytes("SQLite format 3\0");
    private readonly DbContextOptions<CapstoneDb> _options;

    private MusicLibraryDatabase(DbContextOptions<CapstoneDb> options)
    {
        _options = options;
    }

    public static MusicLibraryDatabase Open(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        var fullPath = Path.GetFullPath(path);
        var dir = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        if (File.Exists(fullPath))
            ValidateSqliteHeader(fullPath);

        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = fullPath,
            Pooling = false
        }.ToString();

        var options = new DbContextOptionsBuilder<CapstoneDb>()
            .UseSqlite(connectionString)
            .Options;

        try
        {
            using var db = new CapstoneDb(options);
            db.Database.Migrate();
        }
        catch (SqliteException ex)
        {
            throw new InvalidDataException($"File '{path}' is not a valid SQLite database.", ex);
        }

        return new MusicLibraryDatabase(options);
    }

    public int Count
    {
        get
        {
            using var db = Connect();
            return db.Tracks.Count();
        }
    }

    public void Add(IItem item)
    {
        ArgumentNullException.ThrowIfNull(item);

        using var db = Connect();
        if (db.Tracks.Any(t => t.Id == item.Id))
            throw new ArgumentException($"An item with id '{item.Id}' already exists.", nameof(item));

        db.Tracks.Add(ToRow(item));

        try
        {
            db.SaveChanges();
        }
        catch (DbUpdateException ex)
        {
            throw new ArgumentException($"Could not add item '{item.Id}'.", nameof(item), ex);
        }
    }

    public bool Remove(string id)
    {
        if (string.IsNullOrWhiteSpace(id))
            return false;

        using var db = Connect();
        var row = db.Tracks.FirstOrDefault(t => t.Id == id);
        if (row is null)
            return false;

        db.Tracks.Remove(row);
        db.SaveChanges();
        return true;
    }

    public IItem? FindById(string id)
    {
        if (string.IsNullOrWhiteSpace(id))
            return null;

        using var db = Connect();
        var row = db.Tracks
            .AsNoTracking()
            .FirstOrDefault(t => t.Id == id);

        return row is null ? null : ToItem(row);
    }

    public IReadOnlyList<IItem> All()
    {
        using var db = Connect();
        return db.Tracks
            .AsNoTracking()
            .OrderBy(t => t.Position)
            .ToList()
            .Select(ToItem)
            .ToList();
    }

    public IReadOnlyList<string> Groups()
    {
        using var db = Connect();
        return db.Playlists
            .AsNoTracking()
            .OrderBy(p => p.Position)
            .Select(p => p.Name)
            .ToList();
    }

    public void AddGroup(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Group name cannot be blank.", nameof(name));

        using var db = Connect();
        if (db.Playlists.Any(p => p.Name == name))
            throw new ArgumentException($"Group '{name}' already exists.", nameof(name));

        db.Playlists.Add(new PlaylistRow { Name = name });

        try
        {
            db.SaveChanges();
        }
        catch (DbUpdateException ex)
        {
            throw new ArgumentException($"Group '{name}' already exists.", nameof(name), ex);
        }
    }

    public bool RemoveGroup(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return false;

        using var db = Connect();
        var playlist = db.Playlists.FirstOrDefault(p => p.Name == name);
        if (playlist is null)
            return false;

        db.Playlists.Remove(playlist);
        db.SaveChanges();
        return true;
    }

    public void Assign(string itemId, string group)
    {
        if (string.IsNullOrWhiteSpace(itemId))
            throw new ArgumentException("Item id cannot be blank.", nameof(itemId));
        if (string.IsNullOrWhiteSpace(group))
            throw new ArgumentException("Group name cannot be blank.", nameof(group));

        using var db = Connect();
        var track = db.Tracks.FirstOrDefault(t => t.Id == itemId)
            ?? throw new ArgumentException($"Unknown item id '{itemId}'.", nameof(itemId));
        var playlist = db.Playlists.FirstOrDefault(p => p.Name == group)
            ?? throw new ArgumentException($"Unknown group '{group}'.", nameof(group));

        track.Playlist = playlist;
        db.SaveChanges();
    }

    public string? GroupOf(string itemId)
    {
        if (string.IsNullOrWhiteSpace(itemId))
            return null;

        using var db = Connect();
        return db.Tracks
            .AsNoTracking()
            .Where(t => t.Id == itemId)
            .Select(t => t.Playlist != null ? t.Playlist.Name : null)
            .FirstOrDefault();
    }

    public IReadOnlyList<IItem> ItemsIn(string group)
    {
        if (string.IsNullOrWhiteSpace(group))
            return [];

        using var db = Connect();
        return db.Tracks
            .AsNoTracking()
            .Where(t => t.Playlist != null && t.Playlist.Name == group)
            .OrderBy(t => t.Position)
            .ToList()
            .Select(ToItem)
            .ToList();
    }

    public void Dispose()
    {
        // Fiecare operație își deschide și își închide propriul DbContext, iar Pooling=False eliberează fișierul imediat.
    }

    private CapstoneDb Connect() => new(_options);

    private static void ValidateSqliteHeader(string fullPath)
    {
        using var fs = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        if (fs.Length == 0)
            return;

        if (fs.Length < SqliteHeader.Length)
            throw new InvalidDataException($"File '{fullPath}' is not a valid SQLite database.");

        Span<byte> header = stackalloc byte[SqliteHeader.Length];
        fs.ReadExactly(header);
        if (!header.SequenceEqual(SqliteHeader))
            throw new InvalidDataException($"File '{fullPath}' is not a valid SQLite database.");
    }

    private static TrackRow ToRow(IItem item)
    {
        if (item is not PlayableItem p)
            throw new ArgumentException($"Unsupported item type: {item.GetType().Name}", nameof(item));

        return new TrackRow
        {
            Id = p.Id,
            Kind = p.GetType().Name,
            Title = p.Title,
            Artist = p.Credit.Artist,
            FeaturedArtist = p.Credit.FeaturedArtist,
            Genre = p.Genre.ToString(),
            Year = p.Year,
            DurationTicks = p.Duration.Ticks,
            AlbumTitle = p is StudioTrack s ? s.AlbumTitle : null,
            ArtworkUrl = p is StudioTrack st ? st.ArtworkUrl : null,
            PreviewUrl = p is StudioTrack sp ? sp.PreviewUrl : null,
            Venue = p is LiveTrack l ? l.Venue : null,
            Rating = p is Track t ? t.Rating : null
        };
    }

    private static IItem ToItem(TrackRow row)
    {
        var credit = new Credit(row.Artist, row.FeaturedArtist);
        var genre = Enum.TryParse<Genre>(row.Genre, ignoreCase: true, out var g) ? g : Genre.Pop;
        var duration = TimeSpan.FromTicks(row.DurationTicks);

        return row.Kind switch
        {
            nameof(StudioTrack) => new StudioTrack
            {
                Id = row.Id,
                Title = row.Title,
                Credit = credit,
                Genre = genre,
                Year = row.Year,
                Duration = duration,
                AlbumTitle = row.AlbumTitle ?? "Single",
                ArtworkUrl = row.ArtworkUrl,
                PreviewUrl = row.PreviewUrl
            },
            nameof(LiveTrack) => new LiveTrack
            {
                Id = row.Id,
                Title = row.Title,
                Credit = credit,
                Genre = genre,
                Year = row.Year,
                Duration = duration,
                Venue = row.Venue ?? "Live Arena"
            },
            _ => new Track
            {
                Id = row.Id,
                Title = row.Title,
                Credit = credit,
                Genre = genre,
                Year = row.Year,
                Duration = duration,
                Rating = row.Rating ?? 0
            }
        };
    }
}