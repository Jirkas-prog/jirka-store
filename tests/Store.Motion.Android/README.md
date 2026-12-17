# Android Store gesture checks

Run these checks before shipping changes to the Android WebView interface. They load the project's HTML, CSS, JavaScript and artwork in an offline Chromium page with a synthetic catalog. Each scenario starts in a fresh browser context.

## Requirements

- Node.js 20 or later
- Playwright 1.45 or later available to Node as `playwright`
- A Chromium browser supported by Playwright

From the repository root, run the following command using Playwright's bundled Chromium.

```sh
node tests/Store.Motion.Android/gestures.cjs
```

If only Microsoft Edge is available, set the browser channel in PowerShell.

```powershell
$env:STORE_CHROMIUM_CHANNEL = 'msedge'
node tests/Store.Motion.Android/gestures.cjs
```

Use `chrome` for Google Chrome. The script does not install dependencies, download browsers, contact the Store or use a connected phone.

## Coverage

The suite drives touch input through the Chrome DevTools Protocol. Playwright controls the JavaScript animation clock so tests can interrupt a moving page at the same point on each run. Nine scenarios cover swipes, cancellation, taps on moving icons, Back, reduced motion, rotation, delayed catalog and image delivery, vertical scrolling, categories, and detail sheets. Unexpected Store commands, network requests and page errors fail the test.

A successful run prints nine `PASS` lines and exits with code zero. These browser checks complement the native Android bridge tests. They do not verify device-specific WebView behavior or APK installation.

## Swipe styles

Run `node tests/Store.Motion.Android/variants.cjs .` from the repository root. This verifies the actual intermediate frames of Flow, Cards, Cube and Wave, cancellation, both languages, simulated preference restoration and reduced motion. The test runs offline and does not install the application.
