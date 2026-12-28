# AsmBrowser

AsmBrowser 0.3.0 — pure AArch64 Assembly Android shell.

## Version 0.3

- Responsive 360-unit logical layout scaled uniformly to the actual NativeActivity window width.
- Logical viewport height calculated from the real window dimensions; bottom navigation stays anchored to the available content area.
- All drawing rectangles are clipped to the actual ANativeWindow buffer.
- Touch coordinates are converted using the same scale as drawing, so hit areas match the visible controls on high-density phones.
- Android system bars retain their normal reserved area: target SDK is 34 to avoid Android 15's target-35 forced edge-to-edge mode before insets support is implemented.
- Input queue is attached to the NativeActivity UI thread's existing ALooper.
- ARM64-v8a only; no app-authored Java, Kotlin, C, or C++ source.

## Current limitations

This is still an early native browser shell, not a daily-use web browser. The URL bar is a visual control only; the keyboard is not integrated. Back/refresh/tabs indicators respond visually but do not yet navigate pages. DNS, HTTP/HTTPS, HTML, CSS, JavaScript, bookmarks, downloads, and real tabs are not implemented. Device-specific runtime testing is still required.

## Build

Requirements: JDK 17, Android SDK Platform 35, NDK 27.2.12479018, and Gradle 8.9.

The workflow assembles `app/src/main/cpp/native_activity.S` directly with the NDK Clang toolchain, links `libasmbrowser.so`, packages it in `lib/arm64-v8a/`, and builds:

`app/build/outputs/apk/debug/app-debug.apk`

Run locally after preparing the native library with the equivalent commands in `.github/workflows/build-asmbrowser.yml`:

```bash
gradle --no-daemon :app:assembleDebug
```

## Source layout

- `app/src/main/cpp/native_activity.S` — all app-native logic in AArch64 Assembly.
- `app/src/main/AndroidManifest.xml` — platform NativeActivity declaration.
- `.github/workflows/build-asmbrowser.yml` — SDK setup, Assembly compilation, APK packaging, and Artifact upload.

The Android platform supplies `android.app.NativeActivity`; the project itself has no Java/Kotlin activity source. The manifest uses `android:hasCode="false"`.

## Next milestones

1. Soft-keyboard integration and editable URL input.
2. URL parsing and DNS.
3. HTTP and secure HTTPS transport.
4. HTML tokenizer, parser, and small DOM.
5. Text/image layout and limited CSS.
6. Storage, history, and tabs.

The workflow uploads an artifact named `AsmBrowser-arm64-debug-apk` for each matching build.
