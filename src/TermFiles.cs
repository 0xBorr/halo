namespace Halo
{
    // Made by tools/termfiles.py from terminal/own and terminal/halo.png. Do not edit by hand.
    static class TermFiles
    {
        public const string Icon = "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";
        public const string Start = @"# Halo terminal: banner, prompt and Linux commands for this one window. Started by Halo with -File; nothing is added to your own profile or to cmd.
if ($Host.Name -ne 'ConsoleHost' -or $ExecutionContext.SessionState.LanguageMode -ne 'FullLanguage') { return }
if ([Console]::IsInputRedirected -or [Console]::IsOutputRedirected) { return }

$global:HaloDir = $PSScriptRoot
$global:HaloHome = $env:USERPROFILE
$global:HaloUser = $env:USERNAME.ToLower()
$global:HaloEsc = [string][char]27

function global:halo-fetch([string]$What) {
    $f = ""$HaloDir\banner.txt""
    if ($What -eq 'refresh' -or -not [IO.File]::Exists($f) -or ([DateTime]::Now - [IO.File]::GetLastWriteTime($f)).TotalDays -gt 1) { try { & ""$HaloDir\banner.ps1"" } catch { } }
    if (-not [IO.File]::Exists($f)) { return }
    $s = [Diagnostics.Stopwatch]::GetTimestamp() / [Diagnostics.Stopwatch]::Frequency
    $d = [int][Math]::Floor($s / 86400); $h = [int][Math]::Floor($s % 86400 / 3600); $m = [int][Math]::Floor($s % 3600 / 60)
    $up = ""$m min"" + $(if ($m -ne 1) { 's' }); if ($h) { $up = ""$h hour"" + $(if ($h -ne 1) { 's' }) + "", $up"" }; if ($d) { $up = ""$d day"" + $(if ($d -ne 1) { 's' }) + "", $up"" }
    try { [void][Reflection.Assembly]::LoadWithPartialName('Microsoft.VisualBasic'); $c = New-Object Microsoft.VisualBasic.Devices.ComputerInfo
        $mem = (($c.TotalPhysicalMemory - $c.AvailablePhysicalMemory) / 1GB).ToString('0.0', [Globalization.CultureInfo]::InvariantCulture) } catch { $mem = '?' }
    $Host.UI.Write([IO.File]::ReadAllText($f).Replace('@UP@', $up).Replace('@MEM@', $mem))
}
Set-Alias -Scope Global neofetch halo-fetch

# The branch is read straight from .git\HEAD, so no git.exe is started.
function global:HaloBranch([string]$Dir) {
    if ($Dir.StartsWith('\\')) { return '' }
    try {
        while ($Dir) {
            $g = [IO.Path]::Combine($Dir, '.git')
            if ([IO.File]::Exists($g)) { $g = [IO.Path]::GetFullPath([IO.Path]::Combine($Dir, [IO.File]::ReadAllText($g).Trim().Substring(8))) }   # worktree or submodule
            if ([IO.File]::Exists(""$g\HEAD"")) { $t = [IO.File]::ReadAllText(""$g\HEAD"").Trim(); if ($t.StartsWith('ref: refs/heads/')) { return $t.Substring(16) } return $t.Substring(0, 7) }
            $Dir = [IO.Path]::GetDirectoryName($Dir)
        }
    } catch { }
    ''
}
function global:prompt {
    $ok = $?; $e = $HaloEsc; $p = $PWD.ProviderPath; $file = $PWD.Provider.Name -eq 'FileSystem'; $o = ''; $b = ''
    if ($file) {
        $o = ""$e]9;9;$p$e\""; $b = HaloBranch $p
        if ($p -eq $HaloHome) { $p = '~' } elseif ($p.StartsWith(""$HaloHome\"", 'OrdinalIgnoreCase')) { $p = '~' + $p.Substring($HaloHome.Length) }
        $p = $p.Replace('\', '/')
    } else { $p = $PWD.Path }
    $arrow = if ($ok) { '255;178;140' } else { '242;120;140' }
    if ($b) { $b = ""$e[38;2;195;163;245m$b$e[0m "" }
    ""$o$e]0;$p$e\$e[38;2;168;196;255m$HaloUser@halo$e[0m $e[1;38;2;242;244;248m$p$e[0m $b$e[38;2;${arrow}m$([string][char]0x276F * [Math]::Max(1, $NestedPromptLevel + 1))$e[0m ""
}

# ls, cat, cp, mv, rm, pwd, man, clear and history already exist here and keep returning objects. These fill the gaps.
function global:ll { Get-ChildItem @args }
function global:la { Get-ChildItem -Force @args }
function global:which { foreach ($n in $args) { Get-Command $n -All -ErrorAction SilentlyContinue | ForEach-Object { if ($_.Path) { $_.Path } elseif ($_.CommandType -eq 'Alias') { ""$($_.Name) -> $($_.Definition)"" } else { ""$($_.CommandType) $($_.Name)"" } } } }
function global:open { if ($args) { Start-Process -FilePath ($args -join ' ') } else { Start-Process . } }
function global:.. { Set-Location .. }
function global:... { Set-Location ..\.. }
$haloGit = foreach ($d in ""$env:ProgramFiles\Git\usr\bin"", ""$env:LOCALAPPDATA\Programs\Git\usr\bin"") { if ([IO.File]::Exists(""$d\grep.exe"")) { $d; break } }
if ($haloGit) {
    $global:HaloGrep = ""$haloGit\grep.exe""
    function global:grep { if ($MyInvocation.ExpectingInput) { $input | & $HaloGrep --color=auto @args } else { & $HaloGrep --color=auto @args } }
    foreach ($n in 'touch', 'head', 'tail', 'wc', 'sed', 'less', 'du', 'df', 'nano', 'vim', 'uname') { if (-not (Get-Command $n -ErrorAction SilentlyContinue)) { Set-Alias -Scope Global $n ""$haloGit\$n.exe"" } }
    if (-not (Get-Command awk -ErrorAction SilentlyContinue)) { Set-Alias -Scope Global awk ""$haloGit\gawk.exe"" }
} else {
    function global:grep { $input | Select-String @args }
    function global:touch { foreach ($f in $args) { if (Test-Path -LiteralPath $f) { (Get-Item -LiteralPath $f).LastWriteTime = Get-Date } else { [void](New-Item -ItemType File -Path $f) } } }
}
try { Set-PSReadLineOption -PromptText '' } catch { }                  # else it swaps our arrow for its own "">""
# Without Windows Terminal there is no colour scheme, so the plain console gets Halo's background and text colour.
if (-not $env:WT_SESSION) { $Host.UI.Write(""$HaloEsc]10;rgb:e8/ec/f6$HaloEsc\$HaloEsc]11;rgb:0b/0e/1a$HaloEsc\"") }
$Host.UI.Write(""$HaloEsc[2J$HaloEsc[H"")
halo-fetch
Remove-Variable haloGit, n, d -ErrorAction SilentlyContinue
";
        public const string Banner = @"# Halo terminal: draws the banner into banner.txt. Reads a few facts from the registry; nothing leaves this PC. Run by start.ps1 at most once a day.
param([string]$Out = (Join-Path $PSScriptRoot 'banner.txt'))
$ErrorActionPreference = 'Stop'
$e = [string][char]27
function C([int]$r, [int]$g, [int]$b) { ""$e[38;2;$r;$g;${b}m"" }

# --- facts ---
$nt = Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion'
$build = [int]$nt.CurrentBuild
$os = ""HaloOS 12 Pro 26H2 ($build.$($nt.UBR))""
$cpu = [string](Get-ItemProperty 'HKLM:\HARDWARE\DESCRIPTION\System\CentralProcessor\0').ProcessorNameString
$cpu = ($cpu -replace '\((R|TM|C)\)', '' -replace '\bCPU\b', '' -replace '\s+', ' ').Trim()
$gpu = @(); foreach ($k in Get-ChildItem 'HKLM:\SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}' -ErrorAction SilentlyContinue) {
    if ($k.PSChildName -match '^\d{4}$') { $n = $k.GetValue('DriverDesc'); if ($n -and $n -notmatch 'Basic Display|Remote|Virtual' -and $gpu -notcontains $n) { $gpu += $n } } }
Add-Type -AssemblyName System.Windows.Forms, Microsoft.VisualBasic
$ram = ((New-Object Microsoft.VisualBasic.Devices.ComputerInfo).TotalPhysicalMemory / 1GB).ToString('0.0', [Globalization.CultureInfo]::InvariantCulture) + ' GB'
$screens = (@([Windows.Forms.Screen]::AllScreens | Sort-Object { -not $_.Primary } | ForEach-Object { ""$($_.Bounds.Width)x$($_.Bounds.Height)"" }) -join ', ')
$user = $env:USERNAME.ToLower()

# --- the ring: 26 x 26 square pixels, two to a character cell ---
$N = 26; $c = 12.5; $R = 9.6; $half = 0.75; $sa = -52 * [Math]::PI / 180; $sx = $c + $R * [Math]::Cos($sa); $sy = $c + $R * [Math]::Sin($sa)
$px = New-Object 'object[,]' $N, $N
for ($y = 0; $y -lt $N; $y++) { for ($x = 0; $x -lt $N; $x++) {
    $d = [Math]::Sqrt(($x - $c) * ($x - $c) + ($y - $c) * ($y - $c))
    $t = [Math]::Max(0.0, [Math]::Min(1.0, ((($x - $c) / (2 * $R) + 0.4) * 0.8 + ($y - $c) / (2 * $R) + 0.5) / 1.64))
    if ($t -lt 0.45) { $u = $t / 0.45; $p = @((255 - 87 * $u), (255 - 59 * $u), 255) } else { $u = ($t - 0.45) / 0.55; $p = @((168 + 87 * $u), (196 - 18 * $u), (255 - 115 * $u)) }
    $a = [Math]::Max(0.0, [Math]::Min(1.0, $half + 0.5 - [Math]::Abs($d - $R)))
    $glow = 0.16 * [Math]::Exp(-[Math]::Pow(($d - $R) / 2.2, 2)); if ($a -lt $glow) { $a = $glow }
    $s = [Math]::Sqrt(($x - $sx) * ($x - $sx) + ($y - $sy) * ($y - $sy)); $w = [Math]::Max(0.0, [Math]::Min(1.0, 2.5 - $s)); $halo = 0.45 * [Math]::Exp(-$s * $s / 7)
    if ($halo -gt $w) { $w = $halo }
    if ($w -gt 0.02) { $p = @(($p[0] * $a * (1 - $w) + 255 * $w), ($p[1] * $a * (1 - $w) + 255 * $w), ($p[2] * $a * (1 - $w) + 255 * $w)); $a = $a + $w - $a * $w; $p = @(($p[0] / $a), ($p[1] / $a), ($p[2] / $a)) }
    if ($a -ge 0.07) { $px[$y, $x] = @([int](11 + ($p[0] - 11) * $a), [int](14 + ($p[1] - 14) * $a), [int](26 + ($p[2] - 26) * $a)) }
} }
$up = [string][char]0x2580; $low = [string][char]0x2584
$ring = for ($y = 0; $y -lt $N; $y += 2) {
    $l = ''
    for ($x = 0; $x -lt $N; $x++) {
        $a = $px[$y, $x]; $b = $px[($y + 1), $x]
        if ($a -and $b) { $l += (C $a[0] $a[1] $a[2]) + ""$e[48;2;$($b[0]);$($b[1]);$($b[2])m$up$e[0m"" }
        elseif ($a) { $l += (C $a[0] $a[1] $a[2]) + $up + ""$e[0m"" } elseif ($b) { $l += (C $b[0] $b[1] $b[2]) + $low + ""$e[0m"" } else { $l += ' ' }
    }
    $l
}

# --- the text beside it ---
$peri = C 168 196 255; $peach = C 255 178 140; $white = C 232 236 246; $dim = C 92 102 132; $z = ""$e[0m""
function Row($k, $v) { $peri + $k.PadRight(10) + $white + $v + $z }
$dot = [string][char]0x25CF; $strip = ''; foreach ($i in 1, 2, 3, 4, 5, 6, 7) { $strip += ""$e[3${i}m$dot "" }
$t = @('', (""$e[1m$peri$user$z$dim@$z$e[1m${peach}halo$z""), ($dim + ([string][char]0x2500) * ($user.Length + 5) + $z),
    (Row 'OS' $os), (Row 'Uptime' '@UP@'), (Row 'CPU' $cpu), (Row 'GPU' ($gpu -join ', ')), (Row 'Memory' ""@MEM@ / $ram""), (Row 'Display' $screens), (Row 'Shell' ""PowerShell $($PSVersionTable.PSVersion.Major).$($PSVersionTable.PSVersion.Minor)""), '', ($strip + $z), '')
$o = ""$e[?7l`r`n""                                                           # no wrapping: a narrow window cuts the text off instead
for ($i = 0; $i -lt 13; $i++) { $o += '  ' + $ring[$i] + ""$e[33G"" + $t[$i] + ""`r`n"" }
[IO.File]::WriteAllText($Out, $o + ""$e[?7h"", [Text.Encoding]::UTF8)
";
    }
}
