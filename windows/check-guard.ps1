<#
  Checks the guard with the real programs: crash, hang, hotkey, a guard that ends, a normal close, a second start.
  The system cursor is never hidden here, so this is safe to run at any time. Whether the cursor really comes back
  can only be seen by a person: docs/09_mac_windows.md, section 5.

    powershell -ExecutionPolicy Bypass -File windows\check-guard.ps1 [-Configuration Release]
#>
param([string]$Configuration = 'Debug', [string]$Platform = 'x64')
$ErrorActionPreference = 'Stop'
$bin = Join-Path $PSScriptRoot "MeowCursor\bin\$Platform\$Configuration\net10.0-windows"
$mainLog = "$bin\logs\MeowCursor.log"; $guardLog = "$bin\logs\MeowCursor.Guard.log"
$script:failed = 0
$data = Join-Path ([IO.Path]::GetTempPath()) 'MeowCursor.check'   # never the settings of the user

if (Get-Process MeowCursor, MeowCursor.Guard -ErrorAction SilentlyContinue) { throw 'Close Meow Cursor first.' }
Add-Type -Namespace Check -Name Native -MemberDefinition '[DllImport("user32.dll")] public static extern bool PostThreadMessage(uint thread, uint message, IntPtr w, IntPtr l);'

function Get-Guard { Get-Process MeowCursor.Guard -ErrorAction SilentlyContinue }
function Test-Running([int]$Id) { [bool](Get-Process -Id $Id -ErrorAction SilentlyContinue) }
# Windows uses process numbers again, sometimes within seconds, so older lines of the logs can carry the number of a program that
# has just started. Only lines from the latest start on count.
function Reset-Log { $script:began = [DateTime]::Now.ToString('yyyy-MM-dd HH:mm:ss.fff', [Globalization.CultureInfo]::InvariantCulture) }
function Test-Log([string]$Path, [string]$Pattern) {
    $found = Select-String -Path $Path -Pattern $Pattern -ErrorAction SilentlyContinue
    [bool]($found | Where-Object { [string]::CompareOrdinal($_.Line, $script:began) -ge 0 })
}
function Measure-Until([scriptblock]$Condition, [int]$Seconds = 10) {
    $watch = [Diagnostics.Stopwatch]::StartNew()
    while ($watch.Elapsed.TotalSeconds -lt $Seconds) {
        if (& $Condition) { return $watch.Elapsed.TotalSeconds }
        Start-Sleep -Milliseconds 20
    }
    return [double]::PositiveInfinity
}
function Write-Result([string]$Name, [bool]$Ok, [double]$Took) {
    if (-not $Ok) { $script:failed++ }
    '{0}  {1} ({2:N2} s)' -f $(if ($Ok) { 'ok  ' } else { 'FAIL' }), $Name, $Took
}
function Start-Main([string[]]$Options) {
    Reset-Log
    $main = Start-Process "$bin\MeowCursor.exe" -ArgumentList (@('--test-keep-cursor', '--test-data', "`"$data`"") + @($Options | Where-Object { $_ })) -PassThru
    if ([double]::IsInfinity((Measure-Until { Test-Log $mainLog "\[$($main.Id)\] guard ready" }))) { throw 'The guard did not report.' }
    return $main
}

try {
    $main = Start-Main; $guard = Get-Guard
    Stop-Process -Id $main.Id -Force
    $took = Measure-Until { Test-Log $guardLog "\[$($guard.Id)\] MainGone: cursor restored" }
    Write-Result 'main program ended by force: restored within 2 s' ($took -lt 2) $took

    [void](Measure-Until { -not (Get-Guard) })
    $main = Start-Main; $guard = Get-Guard
    Stop-Process -Id $guard.Id -Force
    $took = Measure-Until { $next = Get-Guard; $next -and $next.Id -ne $guard.Id -and (Test-Log $mainLog "guard ready, process $($next.Id)") }
    Write-Result 'guard ended by force: another one takes over' ($took -lt 2) $took

    Reset-Log
    $second = Start-Process "$bin\MeowCursor.exe" -ArgumentList '--test-keep-cursor', '--test-data', "`"$data`"" -PassThru
    $took = Measure-Until { Test-Log $mainLog "\[$($second.Id)\] start, cursor restored = True" }
    Write-Result 'second start restores the cursor before anything else' ($took -lt 3) $took
    Stop-Process -Id $second.Id -Force -ErrorAction SilentlyContinue

    $guard = Get-Guard
    foreach ($thread in $guard.Threads) { [void][Check.Native]::PostThreadMessage([uint32]$thread.Id, 0x0312, [IntPtr]1, [IntPtr]::Zero) }
    $took = Measure-Until { -not (Test-Running $main.Id) -and (Test-Log $guardLog "\[$($guard.Id)\] Hotkey: cursor restored") }
    Write-Result 'hotkey message: main program ended and cursor restored' ($took -lt 2) $took

    [void](Measure-Until { -not (Get-Guard) })
    $main = Start-Main; $guard = Get-Guard
    & taskkill.exe /PID $main.Id | Out-Null
    $took = Measure-Until { -not (Test-Running $main.Id) -and -not (Get-Guard) }
    Write-Result 'normal close: both programs leave' ($took -lt 3) $took

    $main = Start-Main @('--test-hang-after', '1'); $guard = Get-Guard
    [void](Measure-Until { Test-Log $mainLog "\[$($main.Id)\] test: hanging" })
    $took = Measure-Until { -not (Test-Running $main.Id) -and (Test-Log $guardLog "\[$($guard.Id)\] MainStuck: cursor restored") } 12
    Write-Result 'main program hangs: ended and restored within 7 s' ($took -lt 7) $took
}
finally {
    Get-Process MeowCursor, MeowCursor.Guard -ErrorAction SilentlyContinue | Stop-Process -Force
    Remove-Item $data -Recurse -Force -ErrorAction SilentlyContinue
}
if ($script:failed) { "$($script:failed) failed"; exit 1 }
'all passed'
