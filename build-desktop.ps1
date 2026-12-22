# Builds Lavagon for macOS and Linux and packs it into dist\desktop (runs on Windows, macOS and Linux)
#   powershell -ExecutionPolicy Bypass -File build-desktop.ps1
#   powershell -ExecutionPolicy Bypass -File build-desktop.ps1 -Runtimes linux-x64
# Requires the .NET SDK 10. The packages contain the .NET runtime.
param([string[]]$Runtimes = @('osx-arm64', 'osx-x64', 'linux-x64', 'linux-arm64'))
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$project = Join-Path $root 'src/Lavagon.Desktop/Lavagon.Desktop.csproj'
$out = Join-Path $root 'dist/desktop'
$work = Join-Path $out 'publish'
$version = ([xml](Get-Content (Join-Path $root 'src/Lavagon/Lavagon.csproj'))).Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1

if (Test-Path $work) { Remove-Item $work -Recurse -Force }
New-Item -ItemType Directory -Force $work | Out-Null

# One restore covers all runtimes; after that they build and pack side by side in their own folders.
dotnet restore $project
if ($LASTEXITCODE -ne 0) { throw 'Restore failed' }
dotnet build (Join-Path $root 'tools/Pack.cs') -nologo -v q -o (Join-Path $work 'pack')
if ($LASTEXITCODE -ne 0) { throw 'Building tools/Pack.cs failed' }
$jobs = foreach ($rid in $Runtimes) {
    Start-Job -Name $rid -ArgumentList $project, $rid, $work, $root, $version, $out -ScriptBlock {
        param($project, $rid, $work, $root, $version, $out)
        $target = Join-Path $work $rid
        $log = dotnet publish $project -c Release -r $rid --self-contained true --no-restore -nologo -o $target -nodeReuse:false
        if ($LASTEXITCODE -ne 0) { throw "$rid failed:`n$($log -join "`n")" }
        dotnet (Join-Path $work 'pack/Pack.dll') $root $target $rid $version $out
        if ($LASTEXITCODE -ne 0) { throw "Packing $rid failed" }
    }
}
$jobs | Wait-Job | Receive-Job
$jobs | Remove-Job

Remove-Item $work -Recurse -Force
Write-Host "Packages ready in $out (version $version)"
