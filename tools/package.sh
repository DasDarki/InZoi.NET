#!/usr/bin/env bash
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
output="$root/artifacts/package/ue4ss/Mods/DotNetHost/mods"

rm -rf "$root/artifacts/package"
for project in "$root"/src/* "$root"/mods/*; do
    name="$(basename "$project")"
    if [[ "$name" == InZoi.Sdk && ! -d "$project/Generated" ]]; then
        continue
    fi
    dotnet build "$project" --configuration Release --verbosity quiet --nologo
    mkdir -p "$output/$name"
    cp "$project/bin/Release/net10.0/"{"$name.dll","$name.pdb","$name.deps.json",mod.json} "$output/$name/"
done

echo "Package created in $root/artifacts/package"
