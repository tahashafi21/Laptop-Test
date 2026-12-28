# AsmBrowser

AsmBrowser 0.1 — ARM64 NativeActivity bootstrap

This is the first buildable foundation for an Android browser experiment whose application code is written in AArch64 GNU Assembly.

## Current milestone

- Android NativeActivity entry point implemented in native_activity.S.
- Native window lifecycle callbacks registered directly from Assembly.
- A simple dark placeholder screen is drawn through ANativeWindow_lock and ANativeWindow_unlockAndPost.
- The app targets only arm64-v8a.
- No Java, Kotlin, C, or C++ source files are used in the app.
- A GitHub Actions workflow builds and uploads a debug APK.

## Not a web browser yet

The address bar and content area are visual placeholders. This milestone does not implement touch handling, DNS, HTTP/HTTPS, HTML, CSS, JavaScript, tabs, downloads, or history. Those will be separate milestones. Do not use this build as a daily browser.

## Build locally

Requirements: JDK 17, Android SDK Platform 35, NDK 27.2.12479018, and Gradle 8.9.

First assemble the native ARM64 shared library with the NDK Clang toolchain:

```bash
NDK="$ANDROID_SDK_ROOT/ndk/27.2.12479018"
TOOLCHAIN="$NDK/toolchains/llvm/prebuilt/linux-x86_64"
OUT="app/src/main/jniLibs/arm64-v8a"
mkdir -p "$OUT"
"$TOOLCHAIN/bin/clang" --target=aarch64-linux-android24 \
  --sysroot="$TOOLCHAIN/sysroot" -fPIC -c \
  app/src/main/cpp/native_activity.S -o /tmp/native_activity.o
"$TOOLCHAIN/bin/clang" --target=aarch64-linux-android24 \
  --sysroot="$TOOLCHAIN/sysroot" -shared -fPIC \
  -Wl,-soname,libasmbrowser.so -Wl,-z,max-page-size=16384 \
  -o "$OUT/libasmbrowser.so" /tmp/native_activity.o -landroid
```

Then build the APK:

```bash
gradle --no-daemon :app:assembleDebug
```

The debug APK is written to app/build/outputs/apk/debug/app-debug.apk.

## Source layout

- app/src/main/cpp/native_activity.S — all app-native logic, AArch64 Assembly only.
- app/src/main/AndroidManifest.xml — declares the platform NativeActivity and native library.
- .github/workflows/build-asmbrowser.yml — assembles the ARM64 .so with NDK Clang, packages it, and uploads the APK.

The Android platform supplies the android.app.NativeActivity framework class; the project itself has no Java/Kotlin activity source. The manifest sets android:hasCode="false".

## Next milestones

1. Input queue and touch handling.
2. URL editing / keyboard integration.
3. HTTP and secure HTTPS transport.
4. HTML tokenizer, parser, and small DOM.
5. Layout, text, images, and limited CSS.
6. Storage, history, and tabs.

Every matching push or manual workflow run uploads an artifact named AsmBrowser-arm64-debug-apk.
