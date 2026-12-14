# Authors: Bent, with Claude Opus 5.5 (Anthropic)
#
# Checks that an MCReporting workbook holds no Media Center data and nothing of the owner's: every
# table must be empty below its heading row, every cell in a defined name starting with "data_" must
# be empty, no chart may keep a cached copy of the values it shows, no sheet may hold a hyperlink,
# and the title - A1 of every sheet and the Title property - must be the default one.
# Exit code 0 if clean, 1 if data was found (each finding is printed), 2 if the file cannot be read.
param(
    [Parameter(Mandatory)] [string] $Path,
    [string] $Name = $Path
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem

# HEADING_1 in modMCReporting.bas: the workbook puts it back before every save
$DefaultTitle = 'JRiver Media Center Music and Video Collection'

function Get-ColumnNumber([string] $letters) {
    $n = 0
    foreach ($ch in $letters.ToUpperInvariant().ToCharArray()) { $n = $n * 26 + ([int]$ch - 64) }
    $n
}

function ConvertTo-Area([string] $ref) {
    # "A4:F20" or "$A$2" -> @{ C1; R1; C2; R2 }
    $parts = $ref.Replace('$', '').Split(':')
    $cells = foreach ($p in $parts) {
        if ($p -notmatch '^([A-Za-z]+)(\d+)$') { throw "Unsupported cell reference '$ref'." }
        [pscustomobject]@{ C = Get-ColumnNumber $Matches[1]; R = [int]$Matches[2] }
    }
    $last = $cells[-1]
    [pscustomobject]@{ C1 = $cells[0].C; R1 = $cells[0].R; C2 = $last.C; R2 = $last.R }
}

function Get-Xml($zip, [string] $entryName) {
    $entry = $zip.GetEntry($entryName)
    if (-not $entry) { return $null }
    $reader = New-Object System.IO.StreamReader($entry.Open())
    try { [xml]$reader.ReadToEnd() } finally { $reader.Dispose() }
}

function Get-FilledCells($sheetXml, $area) {
    # Cells inside the area that carry a value (<v>) or an inline string (<is>)
    foreach ($c in $sheetXml.worksheet.sheetData.row.c) {
        if (-not ($c.v -or $c.is)) { continue }
        if ($c.r -notmatch '^([A-Z]+)(\d+)$') { continue }
        $col = Get-ColumnNumber $Matches[1]; $row = [int]$Matches[2]
        if ($col -ge $area.C1 -and $col -le $area.C2 -and $row -ge $area.R1 -and $row -le $area.R2) { $c.r }
    }
}

function Get-CellText($sheetXml, $sharedStrings, [string] $ref) {
    # The text of one cell: a shared string, an inline string or a plain value; empty if the cell is empty
    $c = $sheetXml.worksheet.sheetData.row.c | Where-Object { $_.r -eq $ref } | Select-Object -First 1
    if (-not $c) { return '' }
    switch ($c.t) {
        's' { if ($sharedStrings) { return $sharedStrings.sst.si[[int]$c.v].InnerText } else { return '' } }
        'inlineStr' { return $c.is.InnerText }
        default { if ($c.v) { return [string]$c.v } else { return '' } }
    }
}

function Resolve-Target([string] $base, [string] $target) {
    if ($target.StartsWith('/')) { return $target.TrimStart('/') }
    $parts = New-Object System.Collections.Generic.List[string]
    foreach ($p in ($base.Split('/') + $target.Split('/'))) {
        if ($p -eq '..') { $parts.RemoveAt($parts.Count - 1) } elseif ($p -and $p -ne '.') { $parts.Add($p) }
    }
    $parts -join '/'
}

try {
    $zip = [System.IO.Compression.ZipFile]::OpenRead($Path)
} catch {
    Write-Host "${Name}: cannot be read as a workbook: $($_.Exception.Message)"
    exit 2
}

$findings = New-Object System.Collections.Generic.List[string]
try {
    $workbook = Get-Xml $zip 'xl/workbook.xml'
    $wbRels = Get-Xml $zip 'xl/_rels/workbook.xml.rels'
    $relTarget = @{}
    foreach ($r in $wbRels.Relationships.Relationship) { $relTarget[$r.Id] = Resolve-Target 'xl' $r.Target }

    $sheetFile = @{}   # sheet name -> xl/worksheets/sheetN.xml
    foreach ($s in $workbook.workbook.sheets.sheet) {
        $rid = $s.GetAttribute('id', 'http://schemas.openxmlformats.org/officeDocument/2006/relationships')
        $sheetFile[$s.name] = $relTarget[$rid]
    }

    $sharedStrings = Get-Xml $zip 'xl/sharedStrings.xml'

    foreach ($sheetName in $sheetFile.Keys) {
        $file = $sheetFile[$sheetName]
        $sheetXml = Get-Xml $zip $file

        # The title in A1, from [Owner] Title, may hold names: only the default may be saved
        $a1 = Get-CellText $sheetXml $sharedStrings 'A1'
        if ($a1 -and ($a1 -ne $DefaultTitle)) { $findings.Add("sheet '$sheetName' has the title '$a1' in A1, not the default") }

        # Hyperlinks: a price link holds the album's address on a site
        $links = @($sheetXml.worksheet.hyperlinks.hyperlink)
        if ($links.Count -gt 0 -and $links[0]) { $findings.Add("sheet '$sheetName' has $($links.Count) hyperlinks, first in $($links[0].ref)") }

        # Tables: everything below the heading row must be empty
        $relsName = (Split-Path $file -Parent).Replace('\', '/') + '/_rels/' + (Split-Path $file -Leaf) + '.rels'
        $rels = Get-Xml $zip $relsName
        if ($rels) {
            foreach ($r in $rels.Relationships.Relationship | Where-Object { $_.Type -like '*/table' }) {
                $table = Get-Xml $zip (Resolve-Target (Split-Path $file -Parent).Replace('\', '/') $r.Target)
                $area = ConvertTo-Area $table.table.ref
                $headerRows = if ($table.table.headerRowCount -eq '0') { 0 } else { 1 }
                $area.R1 += $headerRows
                $filled = @(Get-FilledCells $sheetXml $area)
                if ($filled.Count -gt 0) {
                    $findings.Add("table '$($table.table.displayName)' on sheet '$sheetName' has data ($($filled.Count) cells, first $($filled[0]))")
                }
            }
        }
    }

    # data_* names: every cell must be empty
    foreach ($dn in $workbook.workbook.definedNames.definedName) {
        if (-not $dn.name.StartsWith('data_', [StringComparison]::OrdinalIgnoreCase)) { continue }
        if ($dn.'#text' -notmatch "^'?(.+?)'?!(.+)$") { continue }
        $sheetName = $Matches[1].Replace("''", "'"); $ref = $Matches[2]
        if ($ref -eq '#REF!') { continue } # Its rows were deleted before the save (ROW_NAMES): no cells, so no data
        if (-not $sheetFile.ContainsKey($sheetName)) { continue }
        $filled = @(Get-FilledCells (Get-Xml $zip $sheetFile[$sheetName]) (ConvertTo-Area $ref))
        if ($filled.Count -gt 0) { $findings.Add("name '$($dn.name)' ($sheetName!$ref) has a value in $($filled -join ', ')") }
    }

    # Charts: Excel saves the values a chart shows in its own cache, inside the file
    foreach ($entry in $zip.Entries | Where-Object { $_.FullName -like 'xl/charts/chart*.xml' }) {
        $chart = Get-Xml $zip $entry.FullName
        $cached = @($chart.SelectNodes("//*[local-name()='numCache' or local-name()='strCache']/*[local-name()='pt']/*[local-name()='v']") |
            Where-Object { $_.InnerText.Trim().Length -gt 0 })
        if ($cached.Count -gt 0) { $findings.Add("chart '$($entry.FullName)' has $($cached.Count) cached values") }
    }

    # The Title property, set from [Owner] Title like A1
    $core = Get-Xml $zip 'docProps/core.xml'
    if ($core) {
        $titleNode = $core.SelectSingleNode("//*[local-name()='title']")
        if ($titleNode -and $titleNode.InnerText -and ($titleNode.InnerText -ne $DefaultTitle)) {
            $findings.Add("the Title property is '$($titleNode.InnerText)', not the default")
        }
    }
} finally {
    $zip.Dispose()
}

if ($findings.Count -gt 0) {
    Write-Host "${Name}: holds Media Center or owner data:"
    foreach ($f in $findings) { Write-Host "  - $f" }
    exit 1
}
exit 0
