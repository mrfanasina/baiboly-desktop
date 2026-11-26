#!/usr/bin/env bash
# Lance BaibolyDesktop.
# Utilise le SDK .NET local (.dotnet) s'il existe, sinon celui du système.
# Usage : ./run.sh [arguments passés à l'application]
#set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
PROJECT="$ROOT/src/BaibolyDesktop/BaibolyDesktop.csproj"

# 1. Trouver le SDK .NET
if [[ -x "$ROOT/.dotnet/dotnet" ]]; then
    export DOTNET_ROOT="$ROOT/.dotnet"
    export PATH="$DOTNET_ROOT:$PATH"
elif ! command -v dotnet >/dev/null 2>&1; then
    echo "ERREUR : SDK .NET introuvable." >&2
    echo "Installez .NET 9 (https://dotnet.microsoft.com/download) ou placez-le dans $ROOT/.dotnet" >&2
    exit 1
fi

echo "SDK .NET : $(dotnet --version)"

# 2. La base SQLite est copiée dans bin/ par le csproj ; on prévient si elle manque
if [[ ! -f "$ROOT/data/baiboly_mg.db" ]]; then
    echo "AVERTISSEMENT : data/baiboly_mg.db est absent, les lectures bibliques échoueront." >&2
    echo "Copiez app/src/main/assets/baiboly_mg.db vers data/baiboly_mg.db." >&2
fi

# 3. Lancer (restauration + build implicites)
exec dotnet run --project "$PROJECT" "$@"
