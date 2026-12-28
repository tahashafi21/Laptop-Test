# AsmBrowser

AsmBrowser 0.2.0 — pure AArch64 Assembly Android shell.

## Version 0.2

- Receives Android NativeActivity input-queue events using the current thread's ALooper.
- Handles touch ACTION_UP events in Assembly.
- Tapping the URL field highlights it.
- Tapping one of the three lower navigation hit areas changes the active indicator.
- Redraws the native window after touch input.
- Targets ARM64-v8a only.
- Contains no app-authored Java, Kotlin, C, or C++ source.

The bottom navigation hit areas currently provide visual interaction only. The URL field is not an editable text field yet, and no network request or page navigation is implemented.

## Scope

This is still an early native browser shell, not a daily-use web browser. It does not yet include keyboard text entry, DNS, HTTP/HTTPS, HTML, CSS, JavaScript, history, downloads, or real tabs.

## Build

Requirements: JDK 17, Android SDK Platform 35, NDK 27.2.12479018, and Gradle 8.9.

The workflow assembles the AArch64 shared library directly with NDK Clang from:

`app/src/main/cpp/native_activity.S`

It packages the library as:

`lib/arm64-v8a/libasmbrowser.so`

Then Gradle produces:

`app/build/outputs/apk/debug/app-debug.apk`

Run locally after preparing the native library with the equivalent NDK Clang commands shown in `.github/workflows/build-asmbrowser.yml`:

```bash
gradle --no-daemon :app:assembleDebug
```

## Source layout

- `app/src/main/cpp/native_activity.S` — all app-native logic in AArch64 Assembly.
- `app/src/main/AndroidManifest.xml` — platform NativeActivity declaration.
- `.github/workflows/build-asmbrowser.yml` — SDK setup, Assembly compilation, APK packaging, and Artifact upload.

The Android platform supplies `android.app.NativeActivity`; the project itself has no Java/Kotlin activity source. The manifest uses `android:hasCode="false"`.

## Next milestones

1. Soft-keyboard integration and URL text entry.
2. URL parsing and DNS.
3. HTTP and secure HTTPS transport.
4. HTML tokenizer, parser, and small DOM.
5. Text/image layout and limited CSS.
6. Storage, history, and tabs.

The workflow uploads an artifact named `AsmBrowser-arm64-debug-apk` for each matching build.
