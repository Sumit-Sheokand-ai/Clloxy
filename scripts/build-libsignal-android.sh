#!/usr/bin/env bash
# =============================================================================
# Build libsignal AAR for the LinkUp Android binding project.
#
# Prerequisites:
#   - Rust toolchain: https://rustup.rs/
#   - Android NDK (set ANDROID_NDK_HOME)
#   - Java 17+
#   - cargo-ndk: cargo install cargo-ndk
#
# Usage:
#   chmod +x build-libsignal-android.sh
#   ANDROID_NDK_HOME=/path/to/ndk ./build-libsignal-android.sh
# =============================================================================
set -euo pipefail

LIBSIGNAL_DIR="$(pwd)/libsignal"
OUTPUT_DIR="$(pwd)/LinkUp.Android.Signal/Jars"

echo "=== Cloning libsignal (if needed) ==="
if [ ! -d "$LIBSIGNAL_DIR" ]; then
  git clone https://github.com/signalapp/libsignal.git "$LIBSIGNAL_DIR"
fi

cd "$LIBSIGNAL_DIR"

echo "=== Adding Android Rust targets ==="
rustup target add aarch64-linux-android
rustup target add armv7-linux-androideabi
rustup target add x86_64-linux-android
rustup target add i686-linux-android

echo "=== Building Rust core for Android (release) ==="
# cargo-ndk builds for all Android targets automatically
cargo ndk \
  -t armeabi-v7a \
  -t arm64-v8a \
  -t x86 \
  -t x86_64 \
  -o java/client/src/main/jniLibs \
  build --release

echo "=== Assembling Java AAR ==="
cd java
./gradlew :client:assembleRelease

AAR_PATH="client/build/outputs/aar/client-release.aar"
if [ -f "$AAR_PATH" ]; then
  mkdir -p "$OUTPUT_DIR"
  cp "$AAR_PATH" "$OUTPUT_DIR/libsignal-android-release.aar"
  echo ""
  echo "✅ AAR copied to: $OUTPUT_DIR/libsignal-android-release.aar"
  echo ""
  echo "Next steps:"
  echo "  1. cd LinkUp.Android.Signal"
  echo "  2. dotnet build"
  echo "  3. Add <ProjectReference> to LinkUp.csproj for Android target"
else
  echo "❌ AAR not found at expected path: $AAR_PATH"
  echo "Check the Gradle build output for errors."
  exit 1
fi
