@echo off
cd /d C:\Users\mato\FokusZeit-Win
"C:\Program Files\dotnet\dotnet.exe" publish FokusZeit.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -v q --nologo -o C:\Users\mato\fkz_pub
