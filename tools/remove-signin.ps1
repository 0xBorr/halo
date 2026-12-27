# Removes the Halo sign-in screen completely. Needs administrator rights. Also works in Safe Mode.
$ErrorActionPreference = 'Continue'
$me = New-Object Security.Principal.WindowsPrincipal ([Security.Principal.WindowsIdentity]::GetCurrent())
if (-not $me.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) { throw 'Run this as administrator.' }
$s = Get-Service -Name HaloSignIn -ErrorAction SilentlyContinue
if ($s) { if ($s.Status -ne 'Stopped') { Stop-Service HaloSignIn -Force; try { $s.WaitForStatus('Stopped', [TimeSpan]::FromSeconds(15)) } catch { 'The service did not stop in time; it is gone after a restart.' } }; & sc.exe delete HaloSignIn | Out-Null }
foreach ($name in @(@($env:ProgramFiles, 'HaloSignIn.exe', 'HaloSignInView.exe', 'log.txt', 'off.txt', 'before.txt'), @($env:ProgramData, 'signin.txt'))) {
    $d = Join-Path $name[0] 'Halo Sign-in'; if (-not (Test-Path -LiteralPath $d)) { continue }
    if ((Get-Item -LiteralPath $d -Force).Attributes -band [IO.FileAttributes]::ReparsePoint) { "$d points somewhere else: left alone."; continue }
    foreach ($f in $name[1..9]) { $x = Join-Path $d $f; if (Test-Path -LiteralPath $x) { Remove-Item -LiteralPath $x -Force } }   # only our own files
    if (-not (Get-ChildItem -LiteralPath $d -Force)) { Remove-Item -LiteralPath $d -Force } else { "$d is not empty: left." }
}
'Removed.'
