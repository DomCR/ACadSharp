param([string]$Root = "eng/cleanroom/fixtures/tianzheng-t30/text-mtext-multivalue-witness")
$ErrorActionPreference = "Stop"
$rootFull = (Resolve-Path $Root).Path
function Get-Acad { [Runtime.InteropServices.Marshal]::GetActiveObject("AutoCAD.Application.24") }
function Read-Entities($doc) {
    $rows = @()
    for ($i = 0; $i -lt $doc.ModelSpace.Count; $i++) {
        $e = $doc.ModelSpace.Item($i)
        $min = $null; $max = $null
        $e.GetBoundingBox([ref]$min, [ref]$max)
        $min2 = $null; $max2 = $null
        $e.GetBoundingBox([ref]$min2, [ref]$max2)
        $rows += [ordered]@{
            index = $i; objectName = $e.ObjectName; handle = $e.Handle
            getters = [ordered]@{ Height = [string]$e.Height; Rotation = [double]$e.Rotation; Alignment = [string]$e.Alignment; Layer = [string]$e.Layer }
            bboxRead1 = @([double[]]$min, [double[]]$max)
            bboxRead2 = @([double[]]$min2, [double[]]$max2)
            bboxTwoReadsEqual = (($min -join ",") -eq ($min2 -join ",") -and ($max -join ",") -eq ($max2 -join ","))
        }
    }
    return ,$rows
}
$snaps = @()
$cycle0 = Join-Path $rootFull "dwg\pilot-seed.dwg"
$cycle1 = Join-Path $rootFull "dwg\cycle1-reopen-resave.dwg"
$cycle2 = Join-Path $rootFull "dwg\cycle2-reopen-resave.dwg"

$a = Get-Acad; $d = $a.ActiveDocument
if (($d.Name -ne "pilot-seed") -and ($d.Name -ne "pilot-seed.dwg")) { throw "Expected active pilot-seed, got $($d.Name)" }
$d.Close($false); Start-Sleep -Seconds 2
$a = Get-Acad; if ($a.Documents.Count -ne 0) { $a.Documents.Item(1).Activate() }
for ($cycle = 1; $cycle -le 2; $cycle++) {
    $src = if ($cycle -eq 1) { $cycle0 } else { $cycle1 }
    $dst = if ($cycle -eq 1) { $cycle1 } else { $cycle2 }
    $a = Get-Acad
    $d = $a.Documents.Open($src)
    Start-Sleep -Seconds 3
    $a = Get-Acad; $d = $a.ActiveDocument
    $before = Read-Entities $d
    $d.SaveAs($dst)
    Start-Sleep -Seconds 3
    $a = Get-Acad; $d = $a.ActiveDocument
    $after = Read-Entities $d
    $snaps += [ordered]@{ cycle = "cycle$cycle"; operation = "reopen previous on-disk DWG, read getters/bbox twice, SaveAs generated next DWG, read back in-memory current document"; reopenedFrom = [IO.Path]::GetFileName($src); savedAs = [IO.Path]::GetFileName($dst); docNameAfterSaveAs = $d.Name; modelSpaceCount = $d.ModelSpace.Count; entitiesBeforeSaveAs = $before; entitiesAfterSaveAs = $after }
    $snaps[-1] | ConvertTo-Json -Depth 12 | Set-Content -Encoding UTF8 (Join-Path $rootFull "observations\cycle$cycle.json")
    "CYCLE $cycle wrote " + [IO.Path]::GetFileName($dst)
    $d.Close($false); Start-Sleep -Seconds 2
}
$a = Get-Acad
$d = $a.Documents.Open($cycle2); Start-Sleep -Seconds 3
$a = Get-Acad; $d = $a.ActiveDocument
$final = Read-Entities $d
[ordered]@{ cycle = "cycle2-reread"; operation = "reopen final cycle2 DWG read-only for getter/bbox confirmation"; docName = $d.Name; modelSpaceCount = $d.ModelSpace.Count; entities = $final } | ConvertTo-Json -Depth 12 | Set-Content -Encoding UTF8 (Join-Path $rootFull "observations\cycle2-final-reread.json")
"DONE count=$($d.ModelSpace.Count)"
foreach ($e in $final) { "OBJ=" + $e.objectName + " handle=" + $e.handle + " H=" + $e.getters.Height + " ROT=" + $e.getters.Rotation + " ALIGN=" + $e.getters.Alignment + " LAYER=" + $e.getters.Layer + " BBOX=" + ($e.bboxRead1[0] -join ",") + ".." + ($e.bboxRead1[1] -join ",") + " equalTwoReads=" + $e.bboxTwoReadsEqual }
