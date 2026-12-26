# Reads the connection string and geolocation address from the gitignored dev settings and writes a temporary .cmd that sets
# them as environment variables. Used by import-all.bat (-Live) and import-all-local.bat; nothing is stored anywhere else.
# -Live: take the first "Default" connection string whose host is NOT localhost, whether or not its line is commented out.
param([Parameter(Mandatory)][string]$SettingsFile, [Parameter(Mandatory)][string]$CmdFile, [switch]$Live)
$lines = [IO.File]::ReadAllLines($SettingsFile)
function Pick([string]$name, [string]$valuePattern) {
  foreach ($l in $lines) {
    if ($l -match ('^\s*"' + $name + '"\s*:\s*"(' + $valuePattern + '[^"]*)"')) { return $Matches[1] }
  }
  return $null
}
function PickLive() {
  foreach ($l in $lines) {
    if ($l -match '^\s*(//)?\s*"Default"\s*:\s*"(Host=[^"]+)"') {
      $c = $Matches[2]
      if ($c -notmatch '(?i)Host=(localhost|127\.0\.0\.1)\b') { return $c }
    }
  }
  return $null
}
$conn = if ($Live) { PickLive } else { Pick 'Default' 'Host=' }
$geo = Pick 'BaseUrl' 'http'
$cmds = New-Object System.Collections.Generic.List[string]
if ($conn) { $cmds.Add('set "ConnectionStrings__Default=' + $conn.Replace('%', '%%') + '"') }
if ($geo) { $cmds.Add('set "Geolocation__BaseUrl=' + $geo.Replace('%', '%%') + '"') }
[IO.File]::WriteAllLines($CmdFile, $cmds.ToArray(), [Text.Encoding]::ASCII)
