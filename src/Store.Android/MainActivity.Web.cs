using Android.Animation;
using Android.App;
using Android.Content;
using Android.Graphics;
using Android.OS;
using Android.Views;
using Android.Webkit;
using Android.Window;
using Jirka.Store;
using L = Jirka.Store.AndroidApp.PhoneText;
using Uri = Android.Net.Uri;

namespace Jirka.Store.AndroidApp;

public sealed partial class MainActivity
{
    AlertDialog? confirmation;
    BackHandler? backHandler;
    bool backPending;
    bool lastReducedMotion;
    static bool PrefersReducedMotion => OperatingSystem.IsAndroidVersionAtLeast(26)
        && !ValueAnimator.AreAnimatorsEnabled();

    void CreateLocalPage()
    {
        page = new WebView(this);
        var settings = page.Settings;
        settings.AllowFileAccess = false;
        settings.AllowContentAccess = false;
        settings.BlockNetworkLoads = true;
        settings.BlockNetworkImage = true;
        settings.MixedContentMode = MixedContentHandling.NeverAllow;
        settings.DomStorageEnabled = false;
        settings.SetGeolocationEnabled(false);
        settings.SetSupportMultipleWindows(false);
        settings.JavaScriptCanOpenWindowsAutomatically = false;
        settings.JavaScriptEnabled = true;
        settings.MediaPlaybackRequiresUserGesture = true;
        WebView.SetWebContentsDebuggingEnabled(false);
        if (OperatingSystem.IsAndroidVersionAtLeast(33))
        {
            backHandler = new BackHandler(this);
            OnBackInvokedDispatcher.RegisterOnBackInvokedCallback(IOnBackInvokedDispatcher.PriorityDefault, backHandler);
        }
        byte[] Asset(string file)
        {
            using var input = Assets!.Open(file);
            using var output = new MemoryStream();
            input.CopyTo(output);
            return output.ToArray();
        }
        string html = PhoneBridge.Compose(file => System.Text.Encoding.UTF8.GetString(Asset(file)), Asset);
        page.SetWebViewClient(new LocalClient(this, html));
        if (OperatingSystem.IsAndroidVersionAtLeast(35))
        {
            // Android 15+ draws edge to edge. Reserve the actual system bars, cutout and keyboard.
            var frame = new global::Android.Widget.FrameLayout(this);
            frame.SetOnApplyWindowInsetsListener(new SafeArea());
            frame.AddView(page);
            SetContentView(frame);
        }
        else SetContentView(page);
        // PhoneWindow needs its DecorView before it can return an insets controller.
        ApplyBars();
        page.LoadDataWithBaseURL(PhoneBridge.Origin, html, "text/html", "UTF-8", PhoneBridge.Origin);
    }

    [System.Runtime.Versioning.SupportedOSPlatform("android35.0")]
    sealed class SafeArea : Java.Lang.Object, View.IOnApplyWindowInsetsListener
    {
        public WindowInsets OnApplyWindowInsets(View view, WindowInsets insets)
        {
            var edges = insets.GetInsets(WindowInsets.Type.SystemBars() | WindowInsets.Type.DisplayCutout() | WindowInsets.Type.Ime());
            view.SetPadding(edges.Left, edges.Top, edges.Right, edges.Bottom);
            return insets;
        }
    }

    void ApplyBars()
    {
        bool light = skin == "desk";
        var color = light ? Color.Rgb(241, 242, 248) : Color.Rgb(69, 49, 142);
        if (OperatingSystem.IsAndroidVersionAtLeast(35))
            Window!.DecorView.SetBackgroundColor(color);
        else
        {
            Window!.SetStatusBarColor(color);
            Window.SetNavigationBarColor(color);
        }
        if (OperatingSystem.IsAndroidVersionAtLeast(30))
        {
            // Let the framework reserve space for system bars and resize the page for the keyboard.
            if (!OperatingSystem.IsAndroidVersionAtLeast(35)) Window.SetDecorFitsSystemWindows(true);
            const int lightBars = 8 | 16; // APPEARANCE_LIGHT_STATUS_BARS and APPEARANCE_LIGHT_NAVIGATION_BARS
            Window.InsetsController?.SetSystemBarsAppearance(light ? lightBars : 0, lightBars);
        }
        else
        {
#pragma warning disable CS0618, CA1422
            Window.DecorView.SystemUiVisibility = light
                ? (StatusBarVisibility)(SystemUiFlags.LightStatusBar |
                    (OperatingSystem.IsAndroidVersionAtLeast(26) ? SystemUiFlags.LightNavigationBar : 0)) : 0;
#pragma warning restore CS0618, CA1422
        }
    }

    void DestroyLocalPage()
    {
        pageReady = false;
        if (OperatingSystem.IsAndroidVersionAtLeast(33) && backHandler != null)
            OnBackInvokedDispatcher.UnregisterOnBackInvokedCallback(backHandler);
        page.StopLoading();
        (page.Parent as ViewGroup)?.RemoveView(page);
        page.Destroy();
    }

    sealed class LocalClient(MainActivity owner, string html) : WebViewClient
    {
        // Most WebViews load the supplied document directly. If a provider intercepts
        // the bootstrap request, serve exactly the same bytes from memory, never a URL.
        byte[]? bootstrap = System.Text.Encoding.UTF8.GetBytes(html);

        public override void OnPageFinished(WebView? view, string? url)
        {
            if (owner.destroyed || owner.pageReady || url != PhoneBridge.Origin || view?.Url != PhoneBridge.Origin) return;
            Interlocked.Exchange(ref bootstrap, null);
            owner.pageReady = true;
            owner.EnterStore();
        }

        public override bool ShouldOverrideUrlLoading(WebView? view, IWebResourceRequest? request)
        {
            if (owner.pageReady && owner.foreground && !owner.destroyed && view?.Url == PhoneBridge.Origin &&
                request is { IsForMainFrame: true, IsRedirect: false, Method: "GET" } &&
                PhoneBridge.TryParse(request.Url?.ToString(), out var command))
                owner.Dispatch(command);
            return true; // Consume every navigation, including unknown schemes and subframe requests.
        }

        public override WebResourceResponse? ShouldInterceptRequest(WebView? view, IWebResourceRequest? request)
        {
            if (request is { IsForMainFrame: true, IsRedirect: false, Method: "GET" } &&
                Volatile.Read(ref bootstrap) is { } document && PhoneBridge.IsBootstrap(request.Url?.ToString()))
                return new WebResourceResponse("text/html", "utf-8", new MemoryStream(document, writable: false));
            if (request is { IsForMainFrame: false } && request.Url?.Scheme == "data")
            {
                var value = request.Url.ToString() ?? "";
                if (PhoneBridge.IsEmbeddedImageOrFont(value)) return null;
            }
            return new WebResourceResponse("text/plain", "utf-8", 403, "Blocked", null, new MemoryStream());
        }
    }

    public override void OnBackPressed() => Back();
    sealed class BackHandler(MainActivity owner) : Java.Lang.Object, IOnBackInvokedCallback
    {
        public void OnBackInvoked() => owner.Back();
    }
    sealed class BackResult(MainActivity owner) : Java.Lang.Object, IValueCallback
    {
        public void OnReceiveValue(Java.Lang.Object? value)
        {
            owner.backPending = false;
            if (!owner.destroyed && value?.ToString() != "true") owner.Finish();
        }
    }
    void Back()
    {
        if (destroyed || backPending) return;
        if (!pageReady || page.Url != PhoneBridge.Origin) { Finish(); return; }
        backPending = true;
        page.EvaluateJavascript("window.storeBack()", new BackResult(this));
    }

    void Evaluate(string js)
    {
        if (pageReady && !destroyed && !IsFinishing && page.Url == PhoneBridge.Origin)
            page.EvaluateJavascript(js, null);
    }

    void Progress()
    {
        shownProgress = pendingProgress;
        Evaluate(PhoneBridge.Progress(shownProgress ?? "", busy || (Configured && !started)));
    }

    void Render()
    {
        if (!pageReady || destroyed || !foreground) return;
        List<AppCard> apps = [];
        if (Configured)
        {
            foreach (var item in catalog.Apps.Where(Visible))
            {
                string? current = null;
                long installed = item.Kind == "apk" ? InstalledVersion(item, out current) : 0;
                apps.Add(new AppCard(item.Id, item.DisplayName, item.DisplayDescription, item.Kind, item.Version,
                    current ?? "", installed > 0 && installed < item.VersionCode, item.PackageName == PackageName,
                    !string.IsNullOrEmpty(item.Repository)));
            }
        }
        // EnterStore also renders on resume, including after a trip to system settings.
        lastReducedMotion = PrefersReducedMotion;
        Evaluate(PhoneBridge.State(new PageState(language, skin, wall, favorites.Order().ToArray(),
            source, version, apps, lastReducedMotion, motionStyle)));
        Progress();
        SendPictures();
    }

    async void Dispatch(PageCommand command)
    {
        try
        {
            if (destroyed || !foreground || IsFinishing || confirmation != null || updateDialog != null) return;
            if (command.Name == "exit") { Finish(); return; }
            if (command.Name == "cancel") { operation?.Cancel(); return; }
            if (command.Name == "language" || (language.Length != 0 && command.Name == "skin"))
            {
                StorePreference(command);
                return;
            }
            if (!Configured || !started || awaitingPermission != null) return;
            if (command.Name is "wall" or "motionStyle") { StorePreference(command); return; }
            if (command.Name == "favorite" && catalog.Apps.Any(a => a.Id == command.Value && Visible(a)))
            { StorePreference(command); return; }
            if (busy) { Evaluate(PhoneBridge.Notice(L.Wait)); return; }
            if (command.Name == "refresh") { await Refresh(); return; }
            if (command.Name == "source")
            {
                var address = command.Value == CatalogIO.DefaultSource ? CatalogIO.DesktopSource : command.Value;
                if (address == CatalogIO.DesktopSource || address == source) await Refresh(newSource: address);
                else Confirm(L.ChangeSource, L.CustomWarning + "\n\n" + address, L.LoadSource, () => Refresh(newSource: address));
                return;
            }
            var item = catalog.Apps.Find(a => a.Id == command.Value);
            if (item == null || !Current(item)) return;
            switch (command.Name)
            {
                case "install" when item.Kind == "apk":
                    long installed = InstalledVersion(item, out _);
                    if (installed >= item.VersionCode) { Render(); return; }
                    if (item.PackageName == PackageName) { OfferStoreUpdate(item, manual: true); return; }
                    var action = installed > 0 ? L.Update : L.Install;
                    var text = item.DisplayName + " · " + L.Version(item.Version) + "\n\n" + L.VerifyPackage;
                    if (loadedSource != CatalogIO.DesktopSource)
                        text += "\n\n" + L.CustomWarning + "\n" + loadedSource + "\n" + item.Url;
                    Confirm(action, text, action, () => Install(item));
                    break;
                case "open" when item.Kind == "apk" && item.PackageName != PackageName && InstalledVersion(item, out _) > 0:
                    var intent = PackageManager!.GetLaunchIntentForPackage(item.PackageName)
                        ?? throw new InvalidOperationException(L.NoLauncher);
                    StartActivity(intent);
                    break;
                case "open" when item.Kind == "link": Visit(item, item.InstallUrl); break;
                case "project" when !string.IsNullOrEmpty(item.Repository): Visit(item, item.Repository); break;
            }
        }
        catch (Exception ex) { ShowError(ex); }
    }

    void Visit(StoreApp item, string target)
    {
        if (!PhoneBridge.IsHttps(target)) throw new InvalidDataException(L.BadAddress);
        Task Open()
        {
            if (Current(item)) StartActivity(new Intent(Intent.ActionView, Uri.Parse(CatalogIO.Https(target).AbsoluteUri)));
            return Task.CompletedTask;
        }
        if (loadedSource == CatalogIO.DesktopSource) _ = Open();
        else Confirm(L.OpenLink, L.CustomWarning + "\n\n" + target, L.OpenLink, Open);
    }

    void Confirm(string title, string message, string positive, Func<Task> accept)
    {
        if (confirmation != null || destroyed || !foreground || busy || IsFinishing) return;
        var dialog = new AlertDialog.Builder(this)!.SetTitle(title)!.SetMessage(message)!
            .SetNegativeButton(L.CancelAction, (_, _) => { })!
            .SetPositiveButton(positive, async (_, _) =>
            {
                if (destroyed || !foreground || busy || IsFinishing) return;
                try { await accept(); } catch (Exception ex) { ShowError(ex); }
            })!.Create()!;
        dialog.DismissEvent += (_, _) => { if (ReferenceEquals(confirmation, dialog)) confirmation = null; };
        confirmation = dialog;
        dialog.Show();
    }

    void ShowError(Exception ex)
    {
        if (destroyed || !foreground || IsFinishing) return;
        pendingProgress = ErrorText(ex);
        Progress();
        new AlertDialog.Builder(this)!.SetTitle("Jirka Store")!.SetMessage(pendingProgress)!.SetPositiveButton("OK", (_, _) => { })!.Show();
    }
}
