param()
Add-Type -AssemblyName System.Drawing
$records = Get-Content (Join-Path $PSScriptRoot 'manifest.json') -Raw | ConvertFrom-Json
function Write-Sheet($name, $items, $columns) {
    $rows = [int][Math]::Ceiling($items.Count / $columns)
    $sheet = [Drawing.Bitmap]::new(360*$columns, 235*$rows)
    $g = [Drawing.Graphics]::FromImage($sheet)
    $font = [Drawing.Font]::new('Segoe UI',12)
    try {
        $g.Clear([Drawing.Color]::FromArgb(28,42,48))
        for ($i=0; $i -lt $items.Count; $i++) {
            $record = $items[$i]
            $im = [Drawing.Image]::FromFile((Join-Path $PSScriptRoot ($record.name+'_detail.png')))
            $x=360*($i%$columns)
            $y=235*[Math]::Floor($i/$columns)
            try { $g.DrawImage($im,[Drawing.Rectangle]::new($x,$y,360,202)) } finally { $im.Dispose() }
            $g.DrawString($record.name,$font,[Drawing.Brushes]::White,$x+8,$y+204)
        }
        $sheet.Save((Join-Path $PSScriptRoot $name),[Drawing.Imaging.ImageFormat]::Png)
    } finally { $font.Dispose(); $g.Dispose(); $sheet.Dispose() }
}
Write-Sheet 'C_roles.png' @($records | Where-Object { $_.theme -eq 'C' -and $_.name -notlike 'MIL_FuelTank_LP*' }) 3
Write-Sheet 'A_samples.png' @($records | Select-Object -First 5) 3
Write-Sheet 'B_archipelago.png' @($records | Where-Object theme -eq 'B') 3

Write-Sheet 'D_strait.png' @($records | Where-Object theme -eq 'D') 3
Write-Sheet 'E_inland.png' @($records | Where-Object theme -eq 'E') 3
Write-Sheet 'F_open.png' @($records | Where-Object theme -eq 'F') 2
Write-Sheet 'G_harbor.png' @($records | Where-Object theme -eq 'G') 3
