# Runs one QA scenario in the real game, unattended, and puts the user's setup back afterwards.
#   powershell -NoProfile -ExecutionPolicy Bypass -File qa\Run-QA.ps1 -Scenario swap-basic
#   -Profile user     use another mod list from qa\profiles
#   -CheckOnly        show the mod list that would be used; change nothing, start nothing
#   -Recover <folder> only put the setup back, from the records of an interrupted run in qa\runs
# Run it in the Terminal panel: registry writes from Claude's own shell may not reach the game.
param(
    [string]$Scenario,
    [string]$Profile,
    [int]$StallSeconds = 300,
    [switch]$CheckOnly,
    [string]$Recover
)
$ErrorActionPreference = 'Stop'

Add-Type -Namespace ModQa -Name Native -MemberDefinition '[DllImport("kernel32.dll", CharSet=CharSet.Unicode)] public static extern int GetCurrentPackageFullName(ref int length, System.Text.StringBuilder name); [DllImport("user32.dll")] public static extern System.IntPtr GetForegroundWindow();'
$packageLength = 0
if ([ModQa.Native]::GetCurrentPackageFullName([ref]$packageLength, $null) -ne 15700) { throw 'Run this in the Terminal panel, not in Claude''s own shell.' }

$repo      = Split-Path $PSScriptRoot
$steamApps = 'C:\Program Files (x86)\Steam\steamapps'
$gameDir   = "$steamApps\common\Timberborn"
$workshop  = "$steamApps\workshop\content\1062090"
$userDir   = Join-Path ([Environment]::GetFolderPath('MyDocuments')) 'Timberborn'
$modsDir   = "$userDir\Mods"
$log       = "$env:USERPROFILE\AppData\LocalLow\Mechanistry\Timberborn\Player.log"
$regKey    = 'HKCU\Software\Mechanistry\Timberborn'
$restore   = "$userDir\Mod list backup\Restore-ModList.ps1"
$watched   = 'Mods', 'Saves', 'ExperimentalSaves', 'Error reports'

if ($Recover) {
    $old = Get-Content "$PSScriptRoot\runs\$Recover\run.json" -Raw | ConvertFrom-Json
    $Scenario = $old.scenario; $Profile = $old.profile
}
if (-not $Scenario) { throw 'Say which -Scenario to run.' }
$scenarioFile = "$PSScriptRoot\scenarios\$Scenario.json"
$plan = Get-Content $scenarioFile -Raw | ConvertFrom-Json
if (-not $Profile) { $Profile = $plan.profile }
$profileLines = @(Get-Content "$PSScriptRoot\profiles\$Profile.txt" | Where-Object { $_ -and $_ -notmatch '^#' })
$underTest = Get-Content "$PSScriptRoot\mod.json" -Raw | ConvertFrom-Json
$modId = (Get-Content "$repo\$($underTest.manifest)" -Raw | ConvertFrom-Json).Id
$includeMod = $profileLines -contains '@mod'
$keepList   = $profileLines -contains '@keep'
$wantedIds  = @($profileLines | Where-Object { $_ -notmatch '^@' }) + @(if ($includeMod) { $modId })

# ---------- helpers ----------
function Get-PrefHash([string]$Text) {
    # Unity's PlayerPrefs name suffix
    [uint64]$x = 5381
    foreach ($b in [Text.Encoding]::UTF8.GetBytes($Text)) { $x = (($x * 33) -band 4294967295) -bxor $b }
    $x
}
function Read-Prefs([string]$ExportTo) {
    # registry value name -> raw .reg data
    & reg.exe export $regKey $ExportTo /y | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'Could not export the game settings.' }
    , (Read-PrefsFile $ExportTo)
}
function Read-PrefsFile([string]$File) {
    $map = New-Object 'System.Collections.Generic.Dictionary[string,string]' ([StringComparer]::Ordinal)
    $text = [IO.File]::ReadAllText($File) -replace '\\\r?\n\s*', ''
    foreach ($m in [regex]::Matches($text, '(?m)^"((?:[^"\\]|\\.)*)"=(.*?)\r?$')) { $map[$m.Groups[1].Value] = $m.Groups[2].Value }
    , $map
}
function Write-Prefs([string[]]$Lines, [string]$File) {
    if ($Lines.Count -eq 0) { return }
    $content = @('Windows Registry Editor Version 5.00', '', '[HKEY_CURRENT_USER\Software\Mechanistry\Timberborn]') + $Lines + ''
    [IO.File]::WriteAllText($File, ($content -join "`r`n"), [Text.Encoding]::Unicode)
    $p = Start-Process reg.exe -ArgumentList 'import', "`"$File`"" -Wait -PassThru -WindowStyle Hidden
    if ($p.ExitCode -ne 0) { throw "Could not import $File" }
}
function Find-ManifestFolder([string]$Folder) {
    # same choice as the game: highest version-* folder that is not newer than the game
    $current = [version](Get-Content "$gameDir\Timberborn_Data\StreamingAssets\VersionNumbers.json" -Raw | ConvertFrom-Json).CurrentVersion
    $versions = @(Get-ChildItem -LiteralPath $Folder -Directory -Filter 'version-*')
    if ($versions.Count -eq 0) { return $Folder }
    $best = $null; $bestVersion = [version]'0.0.0.0'
    foreach ($d in $versions) {
        $t = $d.Name.Substring(8)
        if ($t) {
            $parts = @($t -split '\.') + '0', '0', '0', '0'
            $v = [version]($parts[0..3] -join '.')
        } else { $v = $current }
        if ($v -le $current -and $v -ge $bestVersion) { $best = $d.FullName; $bestVersion = $v }
    }
    $best
}
function Get-InstalledMods {
    foreach ($source in @(@('Local', $modsDir), @('Steam Workshop', $workshop))) {
        foreach ($d in Get-ChildItem -LiteralPath $source[1] -Directory) {
            $folder = Find-ManifestFolder $d.FullName
            if (-not $folder -or -not (Test-Path -LiteralPath "$folder\manifest.json")) { continue }
            # Not ConvertFrom-Json: some manifests have trailing commas. Nested lists are removed so only the mod's own id is left.
            $text = [regex]::Replace([IO.File]::ReadAllText("$folder\manifest.json"), '(?s)"(Required|Optional)Mods"\s*:\s*\[.*?\]', '')
            $id = [regex]::Match($text, '"Id"\s*:\s*"([^"]+)"').Groups[1].Value
            $name = [regex]::Match($text, '"Name"\s*:\s*"((?:[^"\\]|\\.)*)"').Groups[1].Value
            if (-not $id) { continue }
            $key = "ModEnabled.$($source[0]).$($d.Name).$id"
            [pscustomobject]@{ Id = $id; Name = $name; Pref = "${key}_h$(Get-PrefHash $key)" }
        }
    }
}
function Get-FileList {
    foreach ($w in $watched) {
        if (Test-Path "$userDir\$w") {
            Get-ChildItem -LiteralPath "$userDir\$w" -Recurse -File | ForEach-Object { "$($_.FullName.Substring($userDir.Length + 1))|$($_.Length)|$($_.LastWriteTimeUtc.Ticks)" }
        }
    }
}
function Invoke-Restore([string[]]$Options) {
    (& powershell.exe -NoProfile -ExecutionPolicy Bypass -File $restore @Options) | ForEach-Object { "$_" }
}
function Get-OwnGame {
    # Only a process that carries this run's id is ours. Call as @(Get-OwnGame): a single process has no Count of its own.
    @(Get-CimInstance Win32_Process -Filter "Name='Timberborn.exe'" | Where-Object { $_.CommandLine -and $_.CommandLine.Contains($runId) })
}
function Get-LoadedMods {
    $inside = $false; $done = $false; $names = @()
    if (Test-Path $log) {
        $stream = New-Object IO.FileStream($log, 'Open', 'Read', 'ReadWrite')
        $reader = New-Object IO.StreamReader($stream)
        try {
            while ($null -ne ($line = $reader.ReadLine())) {
                if ($line -match '^Modded:') { $inside = $true }
                elseif ($inside -and $line -match '^- (.*) \(v[^)]*\)$') { $names += $matches[1] }
                elseif ($inside) { $done = $true; break }
            }
        } finally { $reader.Close() }
    }
    [pscustomobject]@{ Ready = $done; Names = $names }
}

# ---------- before ----------
if (Get-Process -Name 'Timberborn*' -ErrorAction SilentlyContinue) { throw 'Timberborn is already running. Nothing was changed.' }
$dry = Invoke-Restore '-DryRun'
if (-not $Recover -and -not ($dry -match '^Registry: 0 differing')) {
    $dry
    throw 'The mod list differs from the user''s backup, so restoring would lose a change. Nothing was changed.'
}

$runId = if ($Recover) { $old.run } else { "$(Get-Date -Format 'yyyyMMdd-HHmmss')-$Scenario" }
$settlement = "QA-$runId"
$out = "$PSScriptRoot\runs\$runId-$Profile"
New-Item -ItemType Directory -Force "$out\data" | Out-Null
$report = New-Object Collections.Generic.List[string]
function Add-Report([string]$Line) { $report.Add($Line); Write-Host $Line }
$status = 'blocked'; $problems = New-Object Collections.Generic.List[string]
$launched = $false

if ($CheckOnly) {
    $prefs = Read-Prefs "$out\before.reg"
    foreach ($m in Get-InstalledMods) {
        $on = if ($keepList) { -not $prefs.ContainsKey($m.Pref) -or $prefs[$m.Pref] -eq 'dword:00000001' } else { $wantedIds -ccontains $m.Id }
        '{0} {1} [{2}]' -f $(if ($on) { 'ON ' } else { 'off' }), $m.Name, $m.Id
    }
    Remove-Item $out -Recurse
    return
}

if (-not $Recover) {
Write-Host "Run $runId, mod list '$Profile'"
Write-Host 'Building...'
foreach ($project in "$PSScriptRoot\QaDriver\QaDriver.csproj", "$repo\$($underTest.project)") {
    $buildLog = & dotnet build $project -c Release -v q -nologo
    if ($LASTEXITCODE -ne 0) { $buildLog; throw "Build failed: $project" }
}

# Local mods that are not part of the user's setup are parked by their own restore script, as it always does.
if ($dry -match '^Local mod to park') { Invoke-Restore @() | Set-Content "$out\restore-before.txt" }

$before = Read-Prefs "$out\before.reg"
$filesBefore = @(Get-FileList)
[IO.File]::WriteAllLines("$out\files-before.txt", [string[]]$filesBefore)
Copy-Item "$userDir\PlayerData" "$out\PlayerData-before" -Recurse
[IO.File]::WriteAllText("$out\run.json", (@{ run = $runId; scenario = $Scenario; profile = $Profile } | ConvertTo-Json))
} else {
    Write-Host "Recovering from $runId"
    $before = Read-PrefsFile "$out\before.reg"
    $filesBefore = [IO.File]::ReadAllLines("$out\files-before.txt")
}

try {
    if ($Recover) { throw 'recovery only, nothing was tested' }
    # ---------- install ----------
    function Install-Mod([string]$Name, [string]$Manifest, [string[]]$Dll) {
        New-Item -ItemType Directory -Force "$modsDir\$Name\version-1.1\Scripts" | Out-Null
        Copy-Item $Manifest "$modsDir\$Name\version-1.1"
        foreach ($file in $Dll) { Copy-Item $file "$modsDir\$Name\version-1.1\Scripts" }
    }
    Install-Mod 'MoD QA Driver' "$PSScriptRoot\QaDriver\manifest.json" "$PSScriptRoot\QaDriver\bin\Release\netstandard2.1\MoDQaDriver.dll"
    if ($includeMod) {
        Install-Mod $underTest.folder "$repo\$($underTest.manifest)" @($underTest.dll | ForEach-Object { "$repo\$_" })
        foreach ($f in @($plan.modFiles | Where-Object { $_ })) { New-Item -ItemType File "$modsDir\$($underTest.folder)\version-1.1\$f" | Out-Null }
    }

    # ---------- mod list and intro ----------
    $lines = @('"DisableIntro_h{0}"=dword:00000001' -f (Get-PrefHash 'DisableIntro'))
    $expected = @(foreach ($m in Get-InstalledMods) {
        if ($keepList) {
            if (-not $before.ContainsKey($m.Pref) -or $before[$m.Pref] -eq 'dword:00000001') { $m.Name }
        } else {
            $on = $wantedIds -ccontains $m.Id
            $lines += '"{0}"=dword:0000000{1}' -f $m.Pref, [int]$on
            if ($on) { $m.Name }
        }
    })
    Write-Prefs $lines "$out\settings-for-run.reg"

    # ---------- launch ----------
    $env:SteamAppId = '1062090'
    $gameArgs = "-skipModManager -errorUrl http://127.0.0.1:9 -modQa `"$scenarioFile`" -modQaOut `"$out`" -modQaRun $runId -modDataDir `"$out\data`" -modQaFocus $([ModQa.Native]::GetForegroundWindow().ToInt64())"
    $launchTime = Get-Date
    Start-Process "$gameDir\Timberborn.exe" -ArgumentList $gameArgs -WorkingDirectory $gameDir
    $launched = $true
    Write-Host 'Game started.'

    # ---------- watch ----------
    $lastChange = Get-Date; $lastStamp = $null; $modsChecked = $false; $results = $null; $seen = $false
    while ($true) {
        Start-Sleep -Seconds 2
        $own = @(Get-OwnGame)
        $anyGame = @(Get-Process -Name 'Timberborn*' -ErrorAction SilentlyContinue).Count
        if ($own.Count) { $seen = $true }
        if (-not $modsChecked -and (Test-Path $log) -and (Get-Item $log).LastWriteTime -gt $launchTime) {
            $loaded = Get-LoadedMods
            if ($loaded.Ready) {
                $modsChecked = $true
                $diff = @(Compare-Object @($expected) @($loaded.Names))
                if ($diff.Count) {
                    $diff | ForEach-Object { $problems.Add("Mod list: '$($_.InputObject)' $(if ($_.SideIndicator -eq '<=') { 'did not load' } else { 'loaded but should not' })") }
                    $own | ForEach-Object { Stop-Process -Id $_.ProcessId -Force }
                    break
                }
                Write-Host "Mods loaded as planned: $($loaded.Names -join ', ')"
            }
        }
        if (Test-Path "$out\results.json") {
            $stamp = (Get-Item "$out\results.json").LastWriteTimeUtc
            if ($stamp -ne $lastStamp) { $lastStamp = $stamp; $lastChange = Get-Date }
        }
        if (-not $anyGame -and ($seen -or ((Get-Date) - $launchTime).TotalSeconds -gt 60)) { break }
        if (((Get-Date) - $lastChange).TotalSeconds -gt $StallSeconds) {
            $problems.Add("No progress for $StallSeconds seconds; closed the game.")
            $own | ForEach-Object { Stop-Process -Id $_.ProcessId -Force }
            Start-Sleep -Seconds 5
            break
        }
    }

    # ---------- results ----------
    if ((Test-Path $log) -and (Get-Item $log).LastWriteTime -gt $launchTime) { Copy-Item $log "$out\Player.log" }
    if (Test-Path "$out\results.json") { $results = Get-Content "$out\results.json" -Raw | ConvertFrom-Json }
    if (-not $modsChecked) { $problems.Add('The game never reported its mod list.') }
    if (-not $results) { $problems.Add('The driver never started.') }
    elseif ($results.status -eq 'running') { $problems.Add('The game closed before the scenario ended.') }
    else {
        $status = if ($results.status -eq 'finished') { 'pass' } else { 'fail' }
        if ($results.failure) { $problems.Add("Step $(@($results.steps).Count): $(($results.failure -split '\r?\n')[0])") }
        $logText = Get-Content "$out\Player.log" -Raw
        foreach ($text in @($plan.expectLog | Where-Object { $_ })) {
            if (-not $logText.Contains($text)) { $status = 'fail'; $problems.Add("Log does not contain: $text") }
        }
        if (@($results.steps | Where-Object { $_.ok -and $_.step.do -eq 'saveGame' }).Count) {
            & python -I "$PSScriptRoot\check_save.py" "$out\Player.log" "$out\new-game.timber" | Set-Content "$out\save-check.json"
            $save = Get-Content "$out\save-check.json" -Raw | ConvertFrom-Json
            if (-not $save) { $status = 'fail'; $problems.Add('The save could not be checked.') }
            else {
                $bad = @($save.checks | Where-Object { -not $_.ok })
                $bad | ForEach-Object { $status = 'fail'; $problems.Add("Save: $($_.name) is $($_.actual), expected $($_.expected)") }
                foreach ($p in @($plan.expectMode.PSObject.Properties)) {
                    if ($save.mode.($p.Name) -ne $p.Value) { $status = 'fail'; $problems.Add("New game got $($p.Name) = $($save.mode.($p.Name)), expected $($p.Value)") }
                }
                Add-Report "Save check: $(@($save.checks).Count - $bad.Count) of $(@($save.checks).Count) settings match"
            }
        }
        $errors = @($results.errors | Group-Object message | Sort-Object Count -Descending)
        $errors | ForEach-Object { "$($_.Count)x $($_.Name)" } | Set-Content "$out\errors.txt"
        if (-not $plan.allowModErrors) {
            $errors | Where-Object { $_.Name.Contains($underTest.logPrefix) } | ForEach-Object { $status = 'fail'; $problems.Add("Our mod logged an error: $($_.Name)") }
        }
        Add-Report "Steps done: $(@($results.steps | Where-Object { $_.ok }).Count) of $(@($plan.steps).Count); distinct errors in the log: $($errors.Count)"
    }
}
catch {
    $status = 'blocked'
    $problems.Add("Runner: $($_.Exception.Message) (line $($_.InvocationInfo.ScriptLineNumber))")
}
finally {
    # ---------- clean up; every step runs even if another one fails ----------
    $dirty = New-Object Collections.Generic.List[string]
    function Invoke-Cleanup([string]$What, [scriptblock]$Do) { try { & $Do } catch { $dirty.Add("${What}: $($_.Exception.Message)") } }

    $deadline = (Get-Date).AddSeconds(20)
    while (@(Get-OwnGame).Count -and (Get-Date) -lt $deadline) { Start-Sleep -Seconds 1 }
    @(Get-OwnGame) | Where-Object { $_ } | ForEach-Object { $problems.Add('Had to close the game by force.'); Stop-Process -Id $_.ProcessId -Force }
    $deadline = (Get-Date).AddSeconds(10)
    while ((Get-Process -Name 'Timberborn*' -ErrorAction SilentlyContinue) -and (Get-Date) -lt $deadline) { Start-Sleep -Seconds 1 }
    if (Get-Process -Name 'Timberborn*' -ErrorAction SilentlyContinue) { $dirty.Add('Timberborn is still running, so settings could not be restored. Close it and run Restore-ModList.ps1.') }

    Invoke-Cleanup 'Installed mods' {
        foreach ($n in @('MoD QA Driver') + @(if ($includeMod) { $underTest.folder })) {
            if (Test-Path -LiteralPath "$modsDir\$n") { Remove-Item -LiteralPath "$modsDir\$n" -Recurse -Force }
        }
    }
    Invoke-Cleanup 'Test settlement' {
        foreach ($s in "$userDir\Saves\$settlement", "$userDir\ExperimentalSaves\$settlement") {
            if (Test-Path -LiteralPath $s) { Remove-Item -LiteralPath $s -Recurse -Force }
        }
    }
    Invoke-Cleanup 'Error reports' {
        Get-ChildItem "$userDir\Error reports" -File | Where-Object { $name = $_.Name; -not ($filesBefore | Where-Object { $_.StartsWith("Error reports\$name|") }) } | ForEach-Object {
            Move-Item -LiteralPath $_.FullName -Destination $out
            $problems.Add("The game wrote an error report: $($_.Name)")
            $script:errorReport = $true
        }
    }
    Invoke-Cleanup 'Game settings' {
        $after = Read-Prefs "$out\after.reg"
        $fix = @()
        foreach ($k in $before.Keys) { if ($k -notmatch '^Mod(Enabled|Priority|Setting)\.' -and (-not $after.ContainsKey($k) -or $after[$k] -cne $before[$k])) { $fix += "`"$k`"=$($before[$k])" } }
        foreach ($k in $after.Keys) { if ($k -notmatch '^Mod(Enabled|Priority|Setting)\.' -and -not $before.ContainsKey($k)) { $fix += "`"$k`"=-" } }
        Write-Prefs $fix "$out\settings-restored.reg"
    }
    Invoke-Cleanup 'Mod list' {
        $r = Invoke-Restore @()
        $r | Set-Content "$out\restore-after.txt"
        if (-not ($r -match '^RESTORED: mod list matches the backup\.')) { throw "restore said: $($r -join ' / ')" }
    }
    Invoke-Cleanup 'Settings check' {
        $now = Read-Prefs "$out\final.reg"
        $left = @(foreach ($k in $before.Keys) { if (-not $now.ContainsKey($k) -or $now[$k] -cne $before[$k]) { $k } }) + @(foreach ($k in $now.Keys) { if (-not $before.ContainsKey($k)) { $k } })
        if ($left.Count) { throw "still different: $($left -join ', ')" }
    }
    Invoke-Cleanup 'Player data' {
        $live = "$userDir\PlayerData"; $copy = "$out\PlayerData-before"
        foreach ($f in Get-ChildItem $copy -File) {
            if (-not (Test-Path "$live\$($f.Name)") -or (Get-FileHash "$live\$($f.Name)").Hash -ne (Get-FileHash $f.FullName).Hash) { Copy-Item $f.FullName $live -Force }
        }
        Get-ChildItem $live -File | Where-Object { -not (Test-Path "$copy\$($_.Name)") } | ForEach-Object { Move-Item $_.FullName "$out\PlayerData-new-$($_.Name)" }
    }
    Invoke-Cleanup 'File lists' {
        $d = @(Compare-Object $filesBefore @(Get-FileList))
        if ($d.Count) { throw "changed: $(($d | ForEach-Object { $_.SideIndicator + ' ' + $_.InputObject }) -join '; ')" }
    }

    if ($script:errorReport -and $status -eq 'pass') { $status = 'fail' }
    $problems | ForEach-Object { Add-Report "PROBLEM: $_" }
    $dirty | ForEach-Object { Add-Report "NOT CLEANED UP: $_" }
    Add-Report "Your setup: $(if ($dirty.Count) { 'DIFFERENT, see above' } else { 'identical to before' })"
    Add-Report "RESULT: $($status.ToUpper())  $runId  ($Profile)"
    $report | Set-Content "$out\summary.txt" -Encoding UTF8
}
if ($status -ne 'pass' -or $dirty.Count) { exit 1 }
