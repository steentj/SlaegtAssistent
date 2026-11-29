#!/usr/bin/env bash
set -euo pipefail

project_dir="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
if [[ "$(uname -s)" != Darwin ]]; then
    printf '%s\n' 'Kør dette script på macOS.' >&2
    exit 1
fi

case "$(uname -m)" in
    arm64) runtime=osx-arm64 ;;
    x86_64) runtime=osx-x64 ;;
    *)
        printf '%s\n' 'Denne Mac-arkitektur understøttes ikke.' >&2
        exit 1
        ;;
esac

cd "$project_dir"
bundle="$project_dir/bin/GedcomChecker.app"
mkdir -p "$project_dir/bin"
staging="$(mktemp -d "$project_dir/bin/gedcomchecker.XXXXXX")"
trap 'rm -rf "$staging"' EXIT
prepared="$staging/GedcomChecker.app"
mkdir -p "$prepared/Contents/MacOS" "$prepared/Contents/Resources"
cp packaging/macos/Info.plist "$prepared/Contents/Info.plist"
cp src/GedcomChecker.App/Assets/GedcomValidator.icns "$prepared/Contents/Resources/"
dotnet publish src/GedcomChecker.App -c Release -r "$runtime" --self-contained true \
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=embedded \
    -o "$prepared/Contents/MacOS"
codesign --force --sign - "$prepared"
codesign --verify "$prepared"

if [[ -e "$bundle" ]]; then
    mv "$bundle" "$staging/forrige.app"
fi
if ! mv "$prepared" "$bundle"; then
    if [[ -d "$staging/forrige.app" ]]; then
        mv "$staging/forrige.app" "$bundle"
    fi
    exit 1
fi
printf '\n%s\n' "$bundle"
