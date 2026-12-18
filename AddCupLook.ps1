$ErrorActionPreference = 'Stop'
$scene = Join-Path $PSScriptRoot 'Form\Scene3D.cs'
$cups  = Join-Path $PSScriptRoot 'Form\CupsForm.cs'
$nl = "`r`n"

function Edit-Code($text, $pattern, $replacement) {
    $rx = [regex]$pattern
    if (-not $rx.IsMatch($text)) { throw "Line not found: $pattern (no file was changed)" }
    return $rx.Replace($text, $replacement, 1)
}

$s = [IO.File]::ReadAllText($scene)
$c = [IO.File]::ReadAllText($cups)
if ($s.Contains('IsCup') -or $c.Contains('IsCup')) { Write-Host 'Changes are already there.'; exit }

$s = Edit-Code $s 'internal static class Scene3D' 'internal static partial class Scene3D'
$s = Edit-Code $s 'if \(progress < 0\.82\) return;' ('if (IsCup) CupSky(size);' + $nl + '        $0')
$s = Edit-Code $s 'bool In\(double z\) => z >= z0 && z < z1;' ('$0' + $nl + '            if (IsCup && !tunnel) CupSide(z0, seg, time);')
$s = Edit-Code $s 'if \(!tunnel && \(int\)\(z0 / seg\) % 40 == 8\) Gantry\(z0, time, null\);' 'if (!tunnel && (int)(z0 / seg) % 40 == 8) { Gantry(z0, time, null); if (IsCup) CupBanner(z0); }'

$new = 'try { Scene3D.IsCup = true; if (RaceForm.Launch(this, request) == null) { LoadData(); return; } }' + $nl + '                finally { Scene3D.IsCup = false; }'
$c = Edit-Code $c 'if \(RaceForm\.Launch\(this, request\) == null\)\s*\{\s*LoadData\(\);\s*return;\s*\}' $new

Copy-Item $scene "$scene.bak" -Force
Copy-Item $cups "$cups.bak" -Force
[IO.File]::WriteAllText($scene, $s)
[IO.File]::WriteAllText($cups, $c)
Write-Host 'Done. Cup look added.'