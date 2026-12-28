# AsmBrowser

AsmBrowser 0.4.0 — ARM64 Android browser prototype with an Assembly application core.

## Version 0.4

- Uses Android System WebView through JNI from AArch64 Assembly.
- Loads real HTTPS and HTTP websites inside the app rather than drawing a placeholder page.
- Includes a lightweight start page with direct URL entry and web search.
- Domain input without a scheme is normalized to HTTPS; ordinary text is sent to Google Search.
- A WebViewClient keeps regular links and redirects inside the app.
- JavaScript, DOM storage, mobile viewport scaling, and pinch zoom are enabled.
- WebView pause/resume/destroy lifecycle callbacks are connected to NativeActivity.
- Releases NativeActivity's surface/input-queue takeover so Android's regular View system handles browser taps and the on-screen keyboard.
- Soft keyboard uses resize behavior; HTTP cleartext is allowed for sites that still require it.
- The application source remains AArch64 Assembly plus Android XML/build files. There is no app-authored Java, Kotlin, C, or C++ code.

## Current limitations

This is an early browser prototype, not yet a full daily-use browser. The start page is the address/search entry point; a persistent address bar while viewing a website and reliable browser-history Back handling are not implemented yet. Tabs, bookmarks, downloads, browser settings, permission prompts, a custom SSL interstitial, and a full download manager are not implemented. Site compatibility depends on the Android System WebView provider installed on the device. Some websites may require features such as file upload, popup windows, DRM, or browser APIs that this prototype does not yet expose. Physical-device testing is still required.

## Build

Requirements: JDK 17, Android SDK Platform 35, NDK 27.2.12479018, and Gradle 8.9.

The workflow assembles `app/src/main/cpp/native_activity.S` directly with the NDK Clang toolchain, links `libasmbrowser.so`, packages it in `lib/arm64-v8a/`, and builds:

`app/build/outputs/apk/debug/app-debug.apk`

Run locally after preparing the native library with the equivalent commands in `.github/workflows/build-asmbrowser.yml`:

```bash
gradle --no-daemon :app:assembleDebug
```

## Source layout

- `app/src/main/cpp/native_activity.S` — all app-native logic in AArch64 Assembly, including JNI calls into Android System WebView.
- `app/src/main/AndroidManifest.xml` — NativeActivity, Internet permission, and web keyboard/window configuration.
- `.github/workflows/build-asmbrowser.yml` — SDK setup, Assembly compilation, APK packaging, and Artifact upload.

The Android platform supplies `android.app.NativeActivity` and `android.webkit.WebView`; the project itself has no Java/Kotlin Activity or WebView source. The manifest uses `android:hasCode="false"`.

## Next milestones

1. Persistent address/toolbar UI over website content.
2. Reload, forward, and reliable Back handling.
3. Download handling and file chooser support.
4. Cookies, permissions, history, bookmarks, and tabs.
5. Find-in-page and basic privacy controls.

The workflow uploads an artifact named `AsmBrowser-arm64-debug-apk` for each matching build.
