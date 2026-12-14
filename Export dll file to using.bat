dotnet publish OpenUtau\OpenUtau.csproj -c Release -r win-x64 --self-contained true -o Publish
copy /Y "Publish\OpenUtau*.dll" "E:\Program Files\Thai_OpenUtau_v3.7.0_Standalone\"