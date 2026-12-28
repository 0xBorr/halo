# Halo terminal: banner, prompt and Linux commands for this one window. Started by Halo with -File; nothing is added to your own profile or to cmd.
if ($Host.Name -ne 'ConsoleHost' -or $ExecutionContext.SessionState.LanguageMode -ne 'FullLanguage') { return }
if ([Console]::IsInputRedirected -or [Console]::IsOutputRedirected) { return }

$global:HaloDir = $PSScriptRoot
$global:HaloHome = $env:USERPROFILE
$global:HaloUser = $env:USERNAME.ToLower()
$global:HaloEsc = [string][char]27
$haloBin = "$env:LOCALAPPDATA\Programs\Halo\bin"; if (-not (Get-Command halo -ErrorAction SilentlyContinue) -and [IO.File]::Exists("$haloBin\halo.cmd")) { $env:PATH += ";$haloBin" }

function global:halo-fetch([string]$What) {
    $f = "$HaloDir\banner.txt"
    if ($What -eq 'refresh' -or -not [IO.File]::Exists($f) -or ([DateTime]::Now - [IO.File]::GetLastWriteTime($f)).TotalDays -gt 1) { try { & "$HaloDir\banner.ps1" } catch { } }
    if (-not [IO.File]::Exists($f)) { return }
    $s = [Diagnostics.Stopwatch]::GetTimestamp() / [Diagnostics.Stopwatch]::Frequency
    $d = [int][Math]::Floor($s / 86400); $h = [int][Math]::Floor($s % 86400 / 3600); $m = [int][Math]::Floor($s % 3600 / 60)
    $up = "$m min" + $(if ($m -ne 1) { 's' }); if ($h) { $up = "$h hour" + $(if ($h -ne 1) { 's' }) + ", $up" }; if ($d) { $up = "$d day" + $(if ($d -ne 1) { 's' }) + ", $up" }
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
            if ([IO.File]::Exists("$g\HEAD")) { $t = [IO.File]::ReadAllText("$g\HEAD").Trim(); if ($t.StartsWith('ref: refs/heads/')) { return $t.Substring(16) } return $t.Substring(0, 7) }
            $Dir = [IO.Path]::GetDirectoryName($Dir)
        }
    } catch { }
    ''
}
function global:prompt {
    $ok = $?; $e = $HaloEsc; $p = $PWD.ProviderPath; $file = $PWD.Provider.Name -eq 'FileSystem'; $o = ''; $b = ''
    if ($file) {
        $o = "$e]9;9;$p$e\"; $b = HaloBranch $p
        if ($p -eq $HaloHome) { $p = '~' } elseif ($p.StartsWith("$HaloHome\", 'OrdinalIgnoreCase')) { $p = '~' + $p.Substring($HaloHome.Length) }
        $p = $p.Replace('\', '/')
    } else { $p = $PWD.Path }
    $arrow = if ($ok) { '255;178;140' } else { '242;120;140' }
    if ($b) { $b = "$e[38;2;195;163;245m$b$e[0m " }
    "$o$e]0;$p$e\$e[38;2;168;196;255m$HaloUser@halo$e[0m $e[1;38;2;242;244;248m$p$e[0m $b$e[38;2;${arrow}m$([string][char]0x276F * [Math]::Max(1, $NestedPromptLevel + 1))$e[0m "
}

# ls, cat, cp, mv, rm, pwd, man, clear and history already exist here and keep returning objects. These fill the gaps.
function global:ll { Get-ChildItem @args }
function global:la { Get-ChildItem -Force @args }
function global:which { foreach ($n in $args) { Get-Command $n -All -ErrorAction SilentlyContinue | ForEach-Object { if ($_.Path) { $_.Path } elseif ($_.CommandType -eq 'Alias') { "$($_.Name) -> $($_.Definition)" } else { "$($_.CommandType) $($_.Name)" } } } }
function global:open { if ($args) { Start-Process -FilePath ($args -join ' ') } else { Start-Process . } }
function global:.. { Set-Location .. }
function global:... { Set-Location ..\.. }
$haloGit = foreach ($d in "$env:ProgramFiles\Git\usr\bin", "$env:LOCALAPPDATA\Programs\Git\usr\bin") { if ([IO.File]::Exists("$d\grep.exe")) { $d; break } }
if ($haloGit) {
    $global:HaloGrep = "$haloGit\grep.exe"
    function global:grep { if ($MyInvocation.ExpectingInput) { $input | & $HaloGrep --color=auto @args } else { & $HaloGrep --color=auto @args } }
    foreach ($n in 'touch', 'head', 'tail', 'wc', 'sed', 'less', 'du', 'df', 'nano', 'vim', 'uname') { if (-not (Get-Command $n -ErrorAction SilentlyContinue)) { Set-Alias -Scope Global $n "$haloGit\$n.exe" } }
    if (-not (Get-Command awk -ErrorAction SilentlyContinue)) { Set-Alias -Scope Global awk "$haloGit\gawk.exe" }
} else {
    function global:grep { $input | Select-String @args }
    function global:touch { foreach ($f in $args) { if (Test-Path -LiteralPath $f) { (Get-Item -LiteralPath $f).LastWriteTime = Get-Date } else { [void](New-Item -ItemType File -Path $f) } } }
}
try { Set-PSReadLineOption -PromptText '' } catch { }                  # else it swaps our arrow for its own ">"
# A link by itself and Enter: open it in the browser. Everything else goes on as always.
try { Set-PSReadLineKeyHandler -Key Enter -ScriptBlock {
    $l = $null; $c = 0; [Microsoft.PowerShell.PSConsoleReadLine]::GetBufferState([ref]$l, [ref]$c)
    # PowerShell takes curly quotes for quotes too. Doubled they stay part of the link, so nothing in it can run as a command.
    if ($l -match '^\s*(https?://\S+)\s*$') { $u = $Matches[1].Replace('"', '%22') -replace "['\u2018-\u201B]", '$0$0'; [Microsoft.PowerShell.PSConsoleReadLine]::Replace(0, $l.Length, "open '$u'") }
    [Microsoft.PowerShell.PSConsoleReadLine]::AcceptLine()
} } catch { }
# Without Windows Terminal there is no colour scheme, so the plain console gets Halo's background and text colour.
if (-not $env:WT_SESSION) { $Host.UI.Write("$HaloEsc]10;rgb:e8/ec/f6$HaloEsc\$HaloEsc]11;rgb:0b/0e/1a$HaloEsc\") }
$Host.UI.Write("$HaloEsc[2J$HaloEsc[H")
halo-fetch
Remove-Variable haloGit, n, d -ErrorAction SilentlyContinue
