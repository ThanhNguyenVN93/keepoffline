# Check: every Loc.T("...")/Loc.F("...") literal containing Vietnamese must have an entry in LocEn.cs.
# Usage: powershell -File tools/check-loc.ps1   (exit code 1 when something is missing)
$root = Split-Path -Parent $PSScriptRoot
$utf8 = New-Object System.Text.UTF8Encoding($false)
$keyRx = '"((?:[^"\\]|\\.)*)"'
$mapText = [IO.File]::ReadAllText((Join-Path $root 'LocEn.cs'), $utf8)
$have = New-Object 'System.Collections.Generic.HashSet[string]'
foreach ($m in [regex]::Matches($mapText, '(?m)^\s*\{\s*' + $keyRx + '\s*,')) { [void]$have.Add($m.Groups[1].Value) }
$viChars = '[^\x00-\x7F]'   # non-ASCII = Vietnamese
$missing = New-Object 'System.Collections.Generic.SortedSet[string]'
$files = Get-ChildItem -Path $root -Recurse -Filter *.cs | Where-Object { $_.FullName.Substring($root.Length) -notmatch '\\(obj|bin)\\' -and $_.Name -ne 'LocEn.cs' -and $_.Name -ne 'SelfTest.cs' }
foreach ($f in $files) {
  $t = [IO.File]::ReadAllText($f.FullName, $utf8)
  foreach ($m in [regex]::Matches($t, 'Loc\.[TF]\(\s*' + $keyRx)) {
    $k = $m.Groups[1].Value
    if ($k -match $viChars -and -not $have.Contains($k)) { [void]$missing.Add("$($f.Name): $k") }
  }
}
if ($missing.Count -gt 0) { Write-Host "Missing translations ($($missing.Count)):"; $missing | ForEach-Object { Write-Host "  $_" }; exit 1 }
Write-Host "All translated ($($have.Count) entries)."
