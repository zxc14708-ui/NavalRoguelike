Add-Type -AssemblyName System.Drawing
function Write-Sheet($name, $items, $columns) {
    $rows = [int][Math]::Ceiling($items.Count / $columns)
    $sheet = [Drawing.Bitmap]::new(360*$columns, 235*$rows)
    $g = [Drawing.Graphics]::FromImage($sheet)
    $font = [Drawing.Font]::new('Segoe UI',12)
    try {
        $g.Clear([Drawing.Color]::FromArgb(28,42,48))
        for ($i=0; $i -lt $items.Count; $i++) {
            $record = $items[$i]
            $im = [Drawing.Image]::FromFile((Join-Path $PSScriptRoot ($record+'.png')))
            $x=360*($i%$columns)
            $y=235*[Math]::Floor($i/$columns)
            try { $g.DrawImage($im,[Drawing.Rectangle]::new($x,$y,360,202)) } finally { $im.Dispose() }
            $g.DrawString($record,$font,[Drawing.Brushes]::White,$x+8,$y+204)
        }
        $sheet.Save((Join-Path $PSScriptRoot $name),[Drawing.Imaging.ImageFormat]::Png)
    } finally { $font.Dispose(); $g.Dispose(); $sheet.Dispose() }
}
$names=(Get-Content (Join-Path $PSScriptRoot 'sockets.json') -Raw | ConvertFrom-Json).psobject.Properties.Name
Write-Sheet 'socket_sheet.png' @($names | ForEach-Object { $_+'_sockets' }) 3
Write-Sheet 'region_comparison.png' @('Archipelago_battle','Archipelago_close','Channel_battle','Channel_close','Open_battle','Open_close','Inland_battle','Inland_close') 2

