# Assembly Calculator (Android ARM64)

Native Android calculator with a Java UI and an AArch64 Assembly arithmetic core.
Only the arm64-v8a ABI is packaged.

## Build locally
Open this folder in Android Studio, install Android SDK 35, NDK and CMake 3.22.1,
then use Build > Build Bundle(s) / APK(s) > Build APK(s).

## Output
app/build/outputs/apk/debug/app-debug.apk

Arithmetic operations (+, -, ×, ÷) are implemented in app/src/main/cpp/calc_arm64.S.
The JNI C file is only a bridge between Java and Assembly.
