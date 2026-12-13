$env:DOTNET_SYSTEM_GLOBALIZATION_INVARIANT="1"
dotnet build "Thai OpenUtau.sln" -c Release --no-incremental

$env:DOTNET_SYSTEM_GLOBALIZATION_INVARIANT="0"
dotnet test --project "OpenUtau.Test\OpenUtau.Test.csproj" -c Release --no-build

git add -A
git commit -m "Release Thai OpenUtau v3.7.0: Sub-1s SLA, FileSystemSafety, Worldline C++ & Packaging"
git push origin Main