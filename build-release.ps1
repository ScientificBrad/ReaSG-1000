$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    dotnet test 'Sega SG-1000.sln' -c Release
    if ($LASTEXITCODE -ne 0) { throw 'Release tests failed.' }
    dotnet publish 'src\Sega SG-1000.Desktop' -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:DebugType=None -o artifacts\publish
    if ($LASTEXITCODE -ne 0) { throw 'Release publish failed.' }
    Copy-Item 'artifacts\publish\Sega SG-1000.exe' .
    Get-FileHash 'Sega SG-1000.exe' -Algorithm SHA256
}
finally {
    Pop-Location
}