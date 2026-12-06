#!/usr/bin/env bash
set -euo pipefail

cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.."
: "${BEPINEX_PATH:?Set BEPINEX_PATH to the initialized BALL x PIT BepInEx directory.}"

if [[ ! -f "$BEPINEX_PATH/core/BepInEx.Unity.IL2CPP.dll" || ! -f "$BEPINEX_PATH/interop/Assembly-CSharp.dll" ]]; then
    printf 'BEPINEX_PATH must contain the BepInEx core and generated game interop assemblies.\n' >&2
    exit 1
fi
bepinex_path=$(cd -- "$BEPINEX_PATH" && pwd)

version=$(sed -nE 's/^\[BepInPlugin\(Id, "[^"]+", "([0-9]+\.[0-9]+\.[0-9]+)"\)\]$/\1/p' EvolutionTarget.cs)
tag=${1:-v$version}
if [[ ! "$tag" =~ ^v[0-9]+\.[0-9]+\.[0-9]+$ || "$tag" != "v$version" ]]; then
    printf 'Release tag %s must match the plugin version v%s.\n' "$tag" "$version" >&2
    exit 1
fi

dotnet build EvolutionTarget.csproj --configuration Release "-p:BepInEx=$bepinex_path"

package_dir=$(mktemp -d)
trap 'rm -rf -- "$package_dir"' EXIT
install -D -m 0644 bin/Release/net6.0/EvolutionTarget.dll "$package_dir/BepInEx/plugins/EvolutionTarget/EvolutionTarget.dll"
mkdir -p dist
archive="$PWD/dist/EvoTarget-$tag.zip"
(cd "$package_dir" && zip -q -X release.zip BepInEx/plugins/EvolutionTarget/EvolutionTarget.dll)
mv -- "$package_dir/release.zip" "$archive"
printf 'Packaged %s\n' "$archive"
