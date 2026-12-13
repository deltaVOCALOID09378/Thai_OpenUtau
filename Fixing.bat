powershell -NoProfile -Command "$p='OpenUtau.Test\Classic\PluginRunnerTest.cs'; $c=Get-Content $p -Raw; if($c -notmatch 'using OpenUtau\.Core\.Format;'){$c=$c -replace 'using OpenUtau\.Core;','using OpenUtau.Core;'+\"`r`nusing OpenUtau.Core.Format;\"; [IO.File]::WriteAllText($p,$c,(New-Object Text.UTF8Encoding $false))}"
set DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1
dotnet build "Thai OpenUtau.sln" -c Release --no-incremental
set DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=0
dotnet test --project "OpenUtau.Test\OpenUtau.Test.csproj" -c Release --no-build
call Release_Cycle.bat
git add -A
git commit -m "Release Thai OpenUtau v3.7.0: Sub-1s SLA, FileSystemSafety, Worldline C++ & PluginRunnerTest fix"
git push origin Main