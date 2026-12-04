using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Capstone.Core.Data;

public sealed class PlaylistRow
{
    public int Position { get; set; }
    public required string Name { get; set; }
    public List<TrackRow> Tracks { get; } = [];
}

public sealed class TrackRow
{
    public int Position { get; set; }
    public required string Id { get; set; }
    public required string Kind { get; set; }
    public required string Title { get; set; }
    public required string Artist { get; set; }
    public string? FeaturedArtist { get; set; }
    public required string Genre { get; set; }
    public int Year { get; set; }
    public long DurationTicks { get; set; }

    // Câmpuri specifice subclaselor (nullable în tabelă)
    public string? AlbumTitle { get; set; }
    public string? Venue { get; set; }
    public int? Rating { get; set; }
    public string? ArtworkUrl { get; set; }
    public string? PreviewUrl { get; set; }

    // Foreign key către PlaylistRow (nullable: o piesă poate să nu fie într-un playlist)
    public int? PlaylistPosition { get; set; }
    public PlaylistRow? Playlist { get; set; }
}

public sealed class CapstoneDb(DbContextOptions<CapstoneDb> options) : DbContext(options)
{
    public DbSet<TrackRow> Tracks => Set<TrackRow>();
    public DbSet<PlaylistRow> Playlists => Set<PlaylistRow>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<TrackRow>(t =>
        {
            t.HasKey(r => r.Position);
            t.HasIndex(r => r.Id).IsUnique();
            t.Property(r => r.Id).IsRequired();
            t.Property(r => r.Kind).IsRequired();
            t.Property(r => r.Title).IsRequired();
            t.Property(r => r.Artist).IsRequired();
            t.Property(r => r.Genre).IsRequired();

            t.HasOne(r => r.Playlist)
             .WithMany(p => p.Tracks)
             .HasForeignKey(r => r.PlaylistPosition)
             .OnDelete(DeleteBehavior.SetNull);
        });

        model.Entity<PlaylistRow>(p =>
        {
            p.HasKey(r => r.Position);
            p.HasIndex(r => r.Name).IsUnique();
            p.Property(r => r.Name).IsRequired();
        });
    }
}

public sealed class CapstoneDbFactory : IDesignTimeDbContextFactory<CapstoneDb>
{
    public CapstoneDb CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<CapstoneDb>()
            .UseSqlite("Data Source=design.db")
            .Options;
        return new CapstoneDb(options);
    }
}