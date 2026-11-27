using System.Globalization;
using System.Windows;
using Capstone.Core.Models;

namespace Capstone.Ui;

public partial class AddTrackDialog
{
    public StudioTrack? CreatedTrack { get; private set; }

    public AddTrackDialog()
    {
        InitializeComponent();
        GenreCombo.ItemsSource = Enum.GetValues<Genre>();
        GenreCombo.SelectedIndex = 0;
    }

    private void OnCreateClick(object sender, RoutedEventArgs e)
    {
        var title = TitleInput.Text.Trim();
        var artist = ArtistInput.Text.Trim();
        var album = AlbumInput.Text.Trim();

        if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(artist))
        {
            MessageBox.Show("Please enter both a Track Title and an Artist.", "Missing Info");
            return;
        }

        if (!int.TryParse(YearInput.Text.Trim(), out var year) || year < 1900 || year > 2100)
            year = DateTime.Now.Year;

        if (!TimeSpan.TryParseExact(DurationInput.Text.Trim(), @"m\:ss", CultureInfo.InvariantCulture, out var duration) &&
            !TimeSpan.TryParseExact(DurationInput.Text.Trim(), @"mm\:ss", CultureInfo.InvariantCulture, out duration))
        {
            duration = TimeSpan.FromMinutes(3.5);
        }

        var feat = string.IsNullOrWhiteSpace(FeatInput.Text) ? null : FeatInput.Text.Trim();

        CreatedTrack = new StudioTrack
        {
            Id = $"trk-{Guid.NewGuid().ToString("N")[..6]}",
            Title = title,
            Credit = new Credit(artist, feat),
            AlbumTitle = string.IsNullOrWhiteSpace(album) ? "Single" : album,
            Genre = GenreCombo.SelectedItem is Genre g ? g : Genre.Pop,
            Duration = duration,
            Year = year
        };

        DialogResult = true;
    }

    private void OnCancelClick(object sender, RoutedEventArgs e) => DialogResult = false;
}