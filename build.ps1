param(
    [string]$ManagedDir = "${env:ProgramFiles(x86)}\Steam\steamapps\common\REPO\REPO_Data\Managed",
    [string]$BepInExDir = "$env:APPDATA\com.kesomannen.gale\repo\profiles\Default\BepInEx",
    [switch]$BuildOnly
)
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    dotnet build SolidPatches.csproj -c Release --nologo "-p:ManagedDir=$ManagedDir" "-p:BepInExDir=$BepInExDir"
    if ($LASTEXITCODE) { throw 'Build failed.' }
    $dll = Get-Item bin/Release/netstandard2.1/SolidPatches.dll
    $version = [Reflection.AssemblyName]::GetAssemblyName($dll.FullName).Version.ToString(3)
    $manifest = Get-Content manifest.json -Raw | ConvertFrom-Json
    if ($manifest.name -cne 'SolidPatches' -or $version -ne $manifest.version_number -or
        !(Get-Content src/Plugin.cs -Raw).Contains(('BepInPlugin(Id, "SolidPatches", "{0}")' -f $version))) {
        throw 'Check the plugin name and version in the project, Plugin.cs and manifest.'
    }
    if ($BuildOnly) { return }
    if (!(Test-Path icon.png -PathType Leaf)) {
        Write-Output 'DLL ready. Add icon.png next to build.bat and rebuild to create the ZIP.'
        return
    }
    Add-Type -AssemblyName System.Drawing
    $image = [Drawing.Image]::FromFile((Resolve-Path icon.png).Path)
    try {
        if ($image.Width -ne 256 -or $image.Height -ne 256 -or $image.RawFormat.Guid -ne [Drawing.Imaging.ImageFormat]::Png.Guid) {
            throw 'Expected a 256x256 PNG icon.'
        }
    } finally { $image.Dispose() }
    $zip = Join-Path $PSScriptRoot "SolidPatches-$version.zip"
    $files = @($dll.FullName, 'manifest.json', 'README.md', 'CHANGELOG.md', 'icon.png')
    Compress-Archive -LiteralPath $files -DestinationPath $zip -Force
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $archive = [IO.Compression.ZipFile]::OpenRead((Resolve-Path $zip).Path)
    try {
        if ($archive.Entries.Count -ne $files.Count) { throw 'Unexpected ZIP contents.' }
        foreach ($file in $files) {
            $entry = $archive.GetEntry([IO.Path]::GetFileName($file))
            if (!$entry -or $entry.Length -ne (Get-Item $file).Length) { throw "Invalid entry $file" }
        }
    } finally { $archive.Dispose() }
    Write-Output "Built $zip"
} finally { Pop-Location }
