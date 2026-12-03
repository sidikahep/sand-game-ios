#!/usr/bin/env bash
set -euo pipefail

ROOT="$(cd "$(dirname "$0")/.." && pwd)"
cd "$ROOT"

PROJ="$(find build -name '*.xcodeproj' -print | head -n 1 || true)"
if [ -z "$PROJ" ]; then
  echo "Unity did not produce an Xcode project under build/"
  find build -maxdepth 3 -type d -print || true
  exit 1
fi
echo "Xcode project: $PROJ"
PROJ_DIR="$(cd "$(dirname "$PROJ")" && pwd)"
SCHEME="Unity-iPhone"

if [ -n "${APPLE_CERTIFICATE_BASE64:-}" ] && [ -n "${APPLE_PROVISIONING_PROFILE_BASE64:-}" ]; then
  KEYCHAIN="$RUNNER_TEMP/sandwright.keychain"
  security create-keychain -p "" "$KEYCHAIN"
  security default-keychain -s "$KEYCHAIN"
  security unlock-keychain -p "" "$KEYCHAIN"
  echo "$APPLE_CERTIFICATE_BASE64" | base64 --decode > "$RUNNER_TEMP/cert.p12"
  security import "$RUNNER_TEMP/cert.p12" -k "$KEYCHAIN" -P "${APPLE_CERTIFICATE_PASSWORD:-}" -T /usr/bin/codesign
  security set-key-partition-list -S apple-tool:,apple: -s -k "" "$KEYCHAIN"
  mkdir -p "$HOME/Library/MobileDevice/Provisioning Profiles"
  echo "$APPLE_PROVISIONING_PROFILE_BASE64" | base64 --decode > "$HOME/Library/MobileDevice/Provisioning Profiles/sandwright.mobileprovision"
  SIGN_ARGS=(CODE_SIGN_STYLE=Manual DEVELOPMENT_TEAM="${APPLE_TEAM_ID:-}" CODE_SIGNING_ALLOWED=YES)
else
  echo "No Apple signing secrets. Packing an ad-hoc IPA."
  SIGN_ARGS=(CODE_SIGN_IDENTITY="-" CODE_SIGNING_ALLOWED=YES CODE_SIGNING_REQUIRED=NO CODE_SIGN_STYLE=Manual DEVELOPMENT_TEAM="")
fi

xcodebuild \
  -project "$PROJ" \
  -scheme "$SCHEME" \
  -configuration Release \
  -sdk iphoneos \
  -destination "generic/platform=iOS" \
  -derivedDataPath "$ROOT/build/derived" \
  ENABLE_USER_SCRIPT_SANDBOXING=NO \
  ENABLE_BITCODE=NO \
  "${SIGN_ARGS[@]}" \
  build

APP="$(find "$ROOT/build/derived" -name '*.app' -type d | head -n 1)"
if [ -z "$APP" ]; then
  echo "xcodebuild did not produce an .app"
  exit 1
fi

if [ -z "${APPLE_CERTIFICATE_BASE64:-}" ]; then
  codesign --force --deep --sign - "$APP" || true
fi

STAGE="$ROOT/build/ipa-stage"
rm -rf "$STAGE"
mkdir -p "$STAGE/Payload"
cp -R "$APP" "$STAGE/Payload/"
cd "$STAGE"
zip -qry "$ROOT/build/Sandwright.ipa" Payload
echo "IPA: $ROOT/build/Sandwright.ipa"
ls -lh "$ROOT/build/Sandwright.ipa"
