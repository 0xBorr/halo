# Halo terminal: draws the banner into banner.txt. Reads a few facts from the registry; nothing leaves this PC. Run by start.ps1 at most once a day.
param([string]$Out = (Join-Path $PSScriptRoot 'banner.txt'))
$ErrorActionPreference = 'Stop'
$e = [string][char]27
function C([int]$r, [int]$g, [int]$b) { "$e[38;2;$r;$g;${b}m" }

# --- facts ---
$nt = Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion'
$build = [int]$nt.CurrentBuild
$os = "HaloOS 12 Pro 26H2 ($build.$($nt.UBR))"
$cpu = [string](Get-ItemProperty 'HKLM:\HARDWARE\DESCRIPTION\System\CentralProcessor\0').ProcessorNameString
$cpu = ($cpu -replace '\((R|TM|C)\)', '' -replace '\bCPU\b', '' -replace '\s+', ' ').Trim()
$gpu = @(); foreach ($k in Get-ChildItem 'HKLM:\SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}' -ErrorAction SilentlyContinue) {
    if ($k.PSChildName -match '^\d{4}$') { $n = $k.GetValue('DriverDesc'); if ($n -and $n -notmatch 'Basic Display|Remote|Virtual' -and $gpu -notcontains $n) { $gpu += $n } } }
Add-Type -AssemblyName System.Windows.Forms, Microsoft.VisualBasic
$ram = ((New-Object Microsoft.VisualBasic.Devices.ComputerInfo).TotalPhysicalMemory / 1GB).ToString('0.0', [Globalization.CultureInfo]::InvariantCulture) + ' GB'
$screens = (@([Windows.Forms.Screen]::AllScreens | Sort-Object { -not $_.Primary } | ForEach-Object { "$($_.Bounds.Width)x$($_.Bounds.Height)" }) -join ', ')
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
        if ($a -and $b) { $l += (C $a[0] $a[1] $a[2]) + "$e[48;2;$($b[0]);$($b[1]);$($b[2])m$up$e[0m" }
        elseif ($a) { $l += (C $a[0] $a[1] $a[2]) + $up + "$e[0m" } elseif ($b) { $l += (C $b[0] $b[1] $b[2]) + $low + "$e[0m" } else { $l += ' ' }
    }
    $l
}

# --- the text beside it ---
$peri = C 168 196 255; $peach = C 255 178 140; $white = C 232 236 246; $dim = C 92 102 132; $z = "$e[0m"
function Row($k, $v) { $peri + $k.PadRight(10) + $white + $v + $z }
$dot = [string][char]0x25CF; $strip = ''; foreach ($i in 1, 2, 3, 4, 5, 6, 7) { $strip += "$e[3${i}m$dot " }
$t = @('', ("$e[1m$peri$user$z$dim@$z$e[1m${peach}halo$z"), ($dim + ([string][char]0x2500) * ($user.Length + 5) + $z),
    (Row 'OS' $os), (Row 'Uptime' '@UP@'), (Row 'CPU' $cpu), (Row 'GPU' ($gpu -join ', ')), (Row 'Memory' "@MEM@ / $ram"), (Row 'Display' $screens), (Row 'Shell' "PowerShell $($PSVersionTable.PSVersion.Major).$($PSVersionTable.PSVersion.Minor)"), '', ($strip + $z), '')
$o = "$e[?7l`r`n"                                                           # no wrapping: a narrow window cuts the text off instead
for ($i = 0; $i -lt 13; $i++) { $o += '  ' + $ring[$i] + "$e[33G" + $t[$i] + "`r`n" }
[IO.File]::WriteAllText($Out, $o + "$e[?7h", [Text.Encoding]::UTF8)
