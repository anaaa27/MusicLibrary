using System.IO;
using System.Windows;
using Capstone.Core.Storage;
using Capstone.Core.ViewModels;
using Capstone.Core.Wiring;

namespace Capstone.Ui;

public partial class App
{
    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var wiring = new Lab09Wiring();
        var dataPath = Path.Combine(AppContext.BaseDirectory, "data", "music-library.json");

        var store = await MusicLibraryFile.LoadAsync(dataPath, () => wiring.CreateStore());
        if (store.All().Count == 0)
        {
            try
            {
                var onlineTracks = await OnlineMusicService.GetMixedTracksAsync();
                foreach (var track in onlineTracks)
                    store.Add(track);
            }
            catch
            {
                foreach (var track in RealTrackCatalog.InitialTracks())
                    store.Add(track);
            }
        }

        var vm = new CatalogueViewModel(
            store,
            s => MusicLibraryFile.SaveAsync(s, dataPath));

        var window = new MainWindow { DataContext = vm };
        window.Show();
    }
}