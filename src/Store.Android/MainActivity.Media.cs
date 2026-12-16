using Android.Content.Res;
using Android.Graphics;
using Jirka.Store;
using OperationCanceledException = System.OperationCanceledException;

namespace Jirka.Store.AndroidApp;

public sealed partial class MainActivity
{
    CancellationTokenSource? mediaOperation;
    Dictionary<string, (string Icon, string Shot)> pictures = new(StringComparer.Ordinal);
    Dictionary<string, (string Icon, string Shot)> sentPictures = new(StringComparer.Ordinal);

    void ClearPictures()
    {
        mediaOperation?.Cancel();
        pictures.Clear();
        sentPictures.Clear();
    }

    void SendPictures()
    {
        if (destroyed || IsFinishing || !pageReady || !foreground || loadedSource != CatalogIO.DesktopSource) return;
        if (ReferenceEquals(pictures, sentPictures)) return;
        foreach (var (id, pair) in pictures)
        {
            if (sentPictures.TryGetValue(id, out var existing) && existing == pair) continue;
            Evaluate(PhoneBridge.Media(id, pair.Icon, pair.Shot));
        }
        sentPictures = pictures;
    }

    async void LoadPictures(Catalog snapshot, bool fetch)
    {
        mediaOperation?.Cancel();
        using var cts = new CancellationTokenSource();
        mediaOperation = cts;
        var token = cts.Token;
        var assets = Application.Context.Assets!;
        var mobile = snapshot with { Apps = snapshot.Apps.Where(a => a.Category == "android").ToList() };
        try
        {
            async Task ReadCachedPictures()
            {
                var images = await Task.Run(DecodePictures, token);
                if (destroyed || token.IsCancellationRequested || !ReferenceEquals(snapshot, catalog) || loadedSource != CatalogIO.DesktopSource) return;
                pictures = images;
                SendPictures();
            }

            Dictionary<string, (string Icon, string Shot)> DecodePictures()
            {
                // Decode with fixed pixel limits. Re-encode raster data only and send each card separately.
                var next = new Dictionary<string, (string Icon, string Shot)>(StringComparer.Ordinal);
                int budget = 12 * 1024 * 1024;
                int pixels = 20 * 1024 * 1024 / (4 * Math.Max(1, mobile.Apps.Count));
                foreach (var app in mobile.Apps)
                {
                    token.ThrowIfCancellationRequested();
                    string Encode(bool icon)
                    {
                        try
                        {
                            using var bitmap = ReadPicture(assets, app, icon, icon ? Math.Min(192 * 192, pixels / 6) : pixels * 5 / 6);
                            if (bitmap == null) return "";
                            using var output = new MemoryStream();
                            if (!bitmap.Compress(icon ? Bitmap.CompressFormat.Png! : Bitmap.CompressFormat.Jpeg!, icon ? 100 : 84, output) ||
                                output.Length > (icon ? 160_000 : 380_000) || output.Length > budget) return "";
                            budget -= (int)output.Length;
                            return (icon ? "data:image/png;base64," : "data:image/jpeg;base64,") + Convert.ToBase64String(output.ToArray());
                        }
                        catch (Exception) { return ""; }
                    }
                    next[app.Id] = (Encode(true), Encode(false));
                }
                return next;
            }

            // A fast index refresh can supersede an in-flight local decode. The
            // bundled icons must still be visible while remote previews load.
            if (!fetch || pictures.Count == 0) await ReadCachedPictures();
            if (fetch && !token.IsCancellationRequested)
            {
                try { await Task.Run(() => GitHubIndex.CacheMediaAsync(mobile, profileRoot, token), token); }
                catch (Exception) when (!token.IsCancellationRequested) { /* Keep locally available pictures. */ }
                await ReadCachedPictures();
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        finally
        {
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
