using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net.Http;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Threading;

namespace Capstone.Ui;

public static class RemoteImage
{
    private static readonly HttpClient Http = CreateClient();
    private static readonly ConcurrentDictionary<string, Bitmap> Cache = new();

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("SharpQuestMusic/1.0");
        return client;
    }

    public static readonly AttachedProperty<string?> UrlProperty =
        AvaloniaProperty.RegisterAttached<Image, string?>("Url", typeof(RemoteImage));

    static RemoteImage()
    {
        UrlProperty.Changed.AddClassHandler<Image>((img, e) =>
            _ = LoadAsync(img, e.NewValue as string));
    }

    public static void SetUrl(AvaloniaObject obj, string? value) => obj.SetValue(UrlProperty, value);
    public static string? GetUrl(AvaloniaObject obj) => obj.GetValue(UrlProperty);

    private static async Task LoadAsync(Image img, string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            img.Source = null;
            return;
        }

        if (Cache.TryGetValue(url, out var cached))
        {
            img.Source = cached;
            return;
        }

        try
        {
            var bytes = await Http.GetByteArrayAsync(url);
            using var ms = new MemoryStream(bytes);
            var bmp = new Bitmap(ms);
            Cache[url] = bmp;

            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                if (GetUrl(img) == url)
                    img.Source = bmp;
            });
        }
        catch
        {
        }
    }
}