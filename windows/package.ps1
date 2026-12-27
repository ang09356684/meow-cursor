# Builds dist/Meow-Cursor-<version>-Windows-x64.zip and checks it. Installs nothing. Can be run again at any time.
# To use the cat on this computer, open "dist\Meow Cursor\MeowCursor.exe" afterwards.
#
#   powershell -ExecutionPolicy Bypass -File package.ps1
#
# The zip brings its own .NET, so people do not have to install anything:
#   Meow Cursor\MeowCursor.exe, MeowCursor.Guard.exe, runtime\ (.NET, unchanged files of Microsoft), licenses\, README.txt
param([switch]$SkipRun)   # without the last check, which starts the program for a few seconds

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot; $repo = Split-Path $root; $dist = Join-Path $root 'dist'
$version = ([xml](Get-Content "$root\Directory.Build.props")).Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1
$zip = Join-Path $dist "Meow-Cursor-$version-Windows-x64.zip"
$work = Join-Path ([IO.Path]::GetTempPath()) "MeowCursor.package.$PID"
$folder = Join-Path $work 'Meow Cursor'
Add-Type -AssemblyName System.IO.Compression.FileSystem

function Invoke-Publish([string]$Project) {
    # One file for each program, and .NET is looked for in the folder "runtime" and nowhere else. ReadyToRun: compiled now, so the
    # program does not have to do it at every start.
    dotnet publish "$root\$Project" -c Release -r win-x64 -o $folder --nologo -v quiet -p:Platform=x64 -p:SelfContained=false -p:PublishSingleFile=true `
        -p:DebugType=none -p:PublishReadyToRun=true -p:AppHostDotNetSearch=AppRelative -p:AppHostRelativeDotNet=runtime -p:ValidateExecutableReferencesMatchSelfContained=false
    if ($LASTEXITCODE) { throw "$Project was not built." }
    # What is left here looks like the program, but cannot start without the folder "runtime" next to it.
    Remove-Item "$root\$Project\bin\x64\Release\net10.0-windows\win-x64" -Recurse -Force -ErrorAction SilentlyContinue
}

function Copy-ToUse {
    # Unpacked and ready to open. Not while it runs from there: its files cannot be replaced then.
    $ready = Join-Path $dist 'Meow Cursor'
    $busy = Get-Process MeowCursor, MeowCursor.Guard -ErrorAction SilentlyContinue | Where-Object { $_.Path -like "$ready\*" }
    if ($busy) { return "Meow Cursor is running, so $ready is still the old one. Quit it and unpack the zip there." }
    Remove-Item $ready -Recurse -Force -ErrorAction SilentlyContinue
    Copy-Item $folder $ready -Recurse
    "to use it: $ready\MeowCursor.exe"
}

function Copy-Runtime {
    # The newest .NET 10 on this computer. Update the SDK before a release: it brings the security updates.
    $found = dotnet --list-runtimes | ForEach-Object { if ($_ -match '^(Microsoft\.WindowsDesktop\.App) (10\.\S+) \[(.+)\\shared\\') { [pscustomobject]@{ Version = $Matches[2]; Root = $Matches[3] + '' } } }
    $newest = $found | Where-Object { $_.Version -notmatch '-' } | Sort-Object { [version]$_.Version } | Select-Object -Last 1
    if (-not $newest) { throw 'No .NET 10 desktop runtime was found.' }
    $parts = 'host\fxr', 'shared\Microsoft.NETCore.App', 'shared\Microsoft.WindowsDesktop.App'
    foreach ($part in $parts) {
        New-Item -ItemType Directory -Force "$folder\runtime\$part" | Out-Null
        Copy-Item -Recurse "$($newest.Root)\$part\$($newest.Version)" "$folder\runtime\$part\"
    }
    # Error messages of .NET in languages the program does not have.
    Get-ChildItem "$folder\runtime\shared\*\*" -Directory | Get-ChildItem -Directory |
        Where-Object { $_.Name -notin 'es', 'ja', 'ko', 'zh-Hans', 'zh-Hant' -and (Get-ChildItem $_.FullName -Filter *.resources.dll) } | Remove-Item -Recurse -Force
    foreach ($name in 'LICENSE.txt', 'ThirdPartyNotices.txt') { Copy-Item "$($newest.Root)\$name" "$folder\licenses\dotnet-$name" }
    return $newest.Version
}

function Copy-Text([string]$From, [string]$To) {
    # With a mark at the start and Windows line ends, so that every editor shows it correctly.
    $text = [IO.File]::ReadAllText($From) -replace "`r?`n", "`r`n"
    [IO.File]::WriteAllText($To, $text, (New-Object Text.UTF8Encoding $true))
}

function Test-Contents {
    $files = Get-ChildItem $folder -Recurse -File
    if ($files | Where-Object { $_.Extension -eq '.meowcat' -or $_.Name -eq 'settings.json' -or $_.Extension -eq '.pdb' }) { throw 'There is a file inside that does not belong there.' }
    # The repo is public, and so is the zip: nothing of this computer, and none of the cats of the author.
    $private = @($env:USERPROFILE, "\$env:USERNAME\", $env:COMPUTERNAME, $repo, ($repo -replace '\\', '/')) | Where-Object { $_ -and $_.Length -gt 3 }
    $cats = Get-ChildItem "$repo\my-cats" -Filter *.meowcat | ForEach-Object { $_.BaseName }
    foreach ($file in $files | Where-Object { $_.FullName -notlike "$folder\runtime\*" -and $_.FullName -notlike "$folder\licenses\dotnet-*" }) {
        $bytes = [IO.File]::ReadAllBytes($file.FullName)
        $texts = [Text.Encoding]::UTF8.GetString($bytes), [Text.Encoding]::Unicode.GetString($bytes), [Text.Encoding]::Unicode.GetString($bytes, 1, $bytes.Length - 1)
        foreach ($word in $private + $cats) {
            if ($texts | Where-Object { $_.IndexOf($word, [StringComparison]::OrdinalIgnoreCase) -ge 0 }) { throw "$($file.Name) contains something private or a cat of the author." }
        }
    }
}

function Test-Run {
    # From the zip, in a folder with a space and Chinese letters, and as a file from the internet. The pointer is not hidden here.
    if (Get-Process MeowCursor, MeowCursor.Guard -ErrorAction SilentlyContinue) { throw 'Close Meow Cursor first, or use -SkipRun.' }
    $place = Join-Path $work ([string][char]0x8C93 + ' test')
    [IO.Compression.ZipFile]::ExtractToDirectory($zip, $place)
    $there = Join-Path $place 'Meow Cursor'
    foreach ($exe in Get-ChildItem $there -Filter *.exe) { Set-Content -Path $exe.FullName -Stream Zone.Identifier -Value "[ZoneTransfer]`r`nZoneId=3" }
    # Not with Start-Process: like a double-click it would ask the person at this computer whether to trust the file.
    $start = New-Object Diagnostics.ProcessStartInfo "$there\MeowCursor.exe", "--test-keep-cursor --test-data `"$place\data`""
    $start.UseShellExecute = $false
    $main = [Diagnostics.Process]::Start($start)
    try {
        $clock = [Diagnostics.Stopwatch]::StartNew()
        do {
            Start-Sleep -Milliseconds 100
            $log = Get-Content "$there\logs\MeowCursor.log" -ErrorAction SilentlyContinue
        } until (($log -match 'guard ready') -or $main.HasExited -or $clock.Elapsed.TotalSeconds -gt 30)
        if (-not ($log -match 'guard ready')) { throw 'The program from the zip does not start.' }
        $used = Get-Process -Id $main.Id -Module | Where-Object { $_.ModuleName -eq 'coreclr.dll' } | ForEach-Object { $_.FileName }
        if ($used -notlike "$there\runtime\*") { throw 'The program does not use the .NET it brings along.' }
        taskkill /PID $main.Id | Out-Null
        if (-not $main.WaitForExit(5000)) { throw 'The program does not close.' }
        Start-Sleep -Seconds 2
        if (Get-Process MeowCursor.Guard -ErrorAction SilentlyContinue) { throw 'The guard is still there.' }
    }
    finally { Get-Process MeowCursor, MeowCursor.Guard -ErrorAction SilentlyContinue | Stop-Process -Force }
}

try {
    New-Item -ItemType Directory -Force "$folder\licenses", $dist | Out-Null
    '1/4 build'
    Invoke-Publish 'MeowCursor.Guard'
    Invoke-Publish 'MeowCursor'
    # The programs know this already; it is only read when they are started in another way.
    Remove-Item "$folder\*.runtimeconfig.json" -ErrorAction SilentlyContinue
    '2/4 .NET {0} and texts' -f (Copy-Runtime)
    Copy-Text "$root\package\README.txt" "$folder\README.txt"
    Copy-Text "$root\package\THIRD-PARTY.txt" "$folder\licenses\THIRD-PARTY.txt"
    Copy-Text "$repo\LICENSE" "$folder\licenses\LICENSE.txt"
    Test-Contents
    '3/4 zip'
    if (Test-Path $zip) { Remove-Item $zip }
    [IO.Compression.ZipFile]::CreateFromDirectory($folder, $zip, 'Optimal', $true)
    if ($SkipRun) { '4/4 not started, as wanted' } else { '4/4 start it from the zip'; Test-Run }
    Copy-ToUse
    'done: {0} ({1:N0} MB, SHA-256 {2})' -f $zip, ((Get-Item $zip).Length / 1MB), (Get-FileHash $zip).Hash
}
catch {
    if (Test-Path $zip) { Remove-Item $zip }   # never leave a zip that failed a check
    throw
}
finally { Remove-Item $work -Recurse -Force -ErrorAction SilentlyContinue }
