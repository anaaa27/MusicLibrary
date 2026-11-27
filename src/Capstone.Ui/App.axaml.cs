using System.IO;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Capstone.Core.Services;
using Capstone.Core.Storage;
using Capstone.Core.ViewModels;
using Capstone.Core.Wiring;

namespace Capstone.Ui;

public partial class App : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var wiring = new Lab09Wiring();
            var dataPath = Path.Combine(AppContext.BaseDirectory, "data", "music-library.json");
            var store = wiring.CreateStore();

            var vm = new CatalogueViewModel(store, s => MusicLibraryFile.SaveAsync(s, dataPath));
            desktop.MainWindow = new MainWindow { DataContext = vm };

            _ = LoadInitialTracksAsync(store, dataPath, wiring);
        }

        base.OnFrameworkInitializationCompleted();
    }

    private static async Task LoadInitialTracksAsync(
        SharpQuest.Contracts.IItemStore store,
        string dataPath,
        Lab09Wiring wiring)
    {
        var loaded = await MusicLibraryFile.LoadAsync(dataPath, () => wiring.CreateStore());
        if (loaded.All().Count > 0)
        {
            foreach (var track in loaded.All())
                store.Add(track);
            return;
        }

        try
        {
            foreach (var track in await OnlineMusicService.GetMixedTracksAsync())
                store.Add(track);
        }
        catch
        {
            foreach (var track in RealTrackCatalog.InitialTracks())
                store.Add(track);
        }
    }
}