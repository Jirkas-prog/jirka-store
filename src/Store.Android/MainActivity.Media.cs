using Android.Content.Res;
using Android.Graphics;
using Jirka.Store;
using OperationCanceledException = System.OperationCanceledException;

namespace Jirka.Store.AndroidApp;

public sealed partial class MainActivity
{
    Dictionary<(string Id, bool Icon), Bitmap> pictures = [];
    CancellationTokenSource? mediaOperation;

    void ClearPictures()
    {
        mediaOperation?.Cancel();
        foreach (var image in pictures.Values) image.Dispose();
        pictures.Clear();
    }

    async void LoadPictures(Catalog snapshot, bool fetch)
    {
        mediaOperation?.Cancel();
        using var cts = new CancellationTokenSource();
        mediaOperation = cts;
        var token = cts.Token;
        var assets = Application.Context.Assets!;
        var mobile = snapshot with { Apps = snapshot.Apps.Where(a => a.Category == "android").ToList() };
        Dictionary<(string Id, bool Icon), Bitmap> next = [];
        try
        {
            await Task.Run(async () =>
            {
                if (fetch)
                {
                    try { await GitHubIndex.CacheMediaAsync(mobile, profileRoot, token); }
                    catch (Exception) when (!token.IsCancellationRequested) { /* Use cached and bundled images. */ }
                }
                // Reserve pixels for every card, including the last app in a large collection.
                long remaining = 20 * 1024 * 1024;
                long pixelsPerCard = remaining / (4L * Math.Max(1, mobile.Apps.Count));
                long iconPixels = Math.Min(192 * 192, pixelsPerCard / 6);
                foreach (bool icon in new[] { true, false })
                foreach (var app in mobile.Apps)
                {
                    token.ThrowIfCancellationRequested();
                    var bitmap = ReadPicture(assets, app, icon, icon ? iconPixels : pixelsPerCard - iconPixels);
                    if (bitmap == null) continue;
                    if (bitmap.ByteCount > remaining) { bitmap.Dispose(); return; }
                    remaining -= bitmap.ByteCount;
                    next.Add((app.Id, icon), bitmap);
                }
            }, token);
            if (!destroyed && !token.IsCancellationRequested && ReferenceEquals(snapshot, catalog))
            {
                (pictures, next) = (next, pictures);
                Render();
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        finally
        {
            foreach (var image in next.Values) image.Dispose();
            if (ReferenceEquals(mediaOperation, cts)) mediaOperation = null;
        }
    }

    Bitmap? ReadPicture(AssetManager assets, StoreApp app, bool icon, long maxPixels)
    {
        var path = GitHubIndex.MediaPath(app, profileRoot, icon);
        if (path != null && File.Exists(path) && Decode(() => File.OpenRead(path)) is { } cached)
            return cached;
        return Decode(() => assets.Open($"media/{app.Id}.{(icon ? "png" : "jpg")}"));

        Bitmap? Decode(Func<Stream> open)
        {
            try
            {
                using var options = new BitmapFactory.Options { InJustDecodeBounds = true };
                using (var stream = open()) BitmapFactory.DecodeStream(stream, null, options);
                int w = options.OutWidth, h = options.OutHeight;
                if (w is <= 0 or > 4096 || h is <= 0 or > 4096 || w * h > 10_000_000) return null;
                int sample = 1;
                while (Math.Max(w, h) / sample > (icon ? 192 : 880) ||
                    ((w + sample - 1) / sample) * ((h + sample - 1) / sample) > maxPixels)
                    sample *= 2;
                options.InJustDecodeBounds = false;
                options.InSampleSize = sample;
                using var pixels = open();
                return BitmapFactory.DecodeStream(pixels, null, options);
            }
            catch (Exception) { return null; } // A single missing or damaged picture is optional.
        }
    }
}
