#!/usr/bin/env bash
set -euo pipefail

ROOT="$(cd "$(dirname "$0")/.." && pwd)"
cd "$ROOT"
export DOTNET_CLI_TELEMETRY_OPTOUT=1
export DOTNET_NOLOGO=1
mkdir -p "$ROOT/build"

echo "Xcode:"
xcodebuild -version || true
dotnet --version

dotnet workload install ios

set +e
dotnet publish "$ROOT/ios/Sandwright.iOS/Sandwright.iOS.csproj" \
  -c Release \
  -f net10.0-ios \
  -r ios-arm64 \
  -p:BuildIpa=true \
  -p:ArchiveOnBuild=true \
  -p:EnableCodeSigning=true \
  -p:CodesignRequireProvisioningProfile=true \
  -p:DisableCodesignVerification=true \
  -p:EnableDefaultCodesignEntitlements=false \
  -p:UseInterpreter=true \
  -p:TrimMode=copy \
  -p:IpaPackagePath="$ROOT/build/Sandwright.ipa" \
  -p:ValidateXcodeVersion=false \
  -p:ApplicationVersion="${GITHUB_RUN_NUMBER:-1}"
status=$?
set -e
echo "dotnet publish exit ${status}"

if [ ! -f "$ROOT/build/Sandwright.ipa" ]; then
  IPA="$(find "$ROOT/ios/Sandwright.iOS/bin" -name '*.ipa' -print | head -n 1 || true)"
  if [ -n "${IPA}" ]; then
    cp "$IPA" "$ROOT/build/Sandwright.ipa"
  fi
fi

if [ ! -f "$ROOT/build/Sandwright.ipa" ]; then
  APP="$(find "$ROOT/ios/Sandwright.iOS/bin" -name '*.app' -type d -print | head -n 1 || true)"
  if [ -z "${APP}" ]; then
    echo "Publish did not produce an .ipa or an .app."
    exit 1
  fi
  echo "Packing ${APP}"
  codesign --force --deep --sign - "$APP" || true
  STAGE="$ROOT/build/ipa-stage"
  rm -rf "$STAGE"
  mkdir -p "$STAGE/Payload"
  cp -R "$APP" "$STAGE/Payload/"
  (cd "$STAGE" && zip -qry "$ROOT/build/Sandwright.ipa" Payload)
fi

bytes="$(stat -f%z "$ROOT/build/Sandwright.ipa")"
echo "IPA bytes: ${bytes}"
if [ "${bytes}" -lt 1000000 ]; then
  echo "IPA is too small to be the app."
  exit 1
fi
ls -lh "$ROOT/build/Sandwright.ipa"
