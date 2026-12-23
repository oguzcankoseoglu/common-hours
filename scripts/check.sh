#!/usr/bin/env sh
set -eu
cd "$(dirname "$0")/.."
dotnet restore --locked-mode
dotnet build -c Release --no-restore
dotnet test -c Release --no-build
dotnet publish src/CommonHours.Api -c Release --no-restore --output artifacts/server
dotnet publish src/CommonHours.Web -c Release --no-restore --output artifacts/client
test -s artifacts/server/wwwroot/index.html
test -s artifacts/client/wwwroot/index.html
touch artifacts/client/wwwroot/.nojekyll
for directory in artifacts/client/wwwroot artifacts/server/wwwroot; do
    test -s "$directory/_framework/blazor.webassembly.js"
    test -s "$directory/_framework/dotnet.js"
    grep -q 'src="_framework/blazor.webassembly.js"' "$directory/index.html"
done
