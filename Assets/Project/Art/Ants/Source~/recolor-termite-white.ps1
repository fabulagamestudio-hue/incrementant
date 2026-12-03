param([string]$OutputRoot = (Join-Path (Split-Path $PSScriptRoot -Parent) 'InimigaAlada'))
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
# Troca exata de rampa: preserva contorno, asas, alpha, enquadramento e animacao.
$ramp = @{ '3A1A5C' = 'BBB29F'; '504D55' = 'F5EDD9'; '6B1F45' = 'BBB29F' }
$changed = 0
foreach ($view in @('Top', 'Walk', 'Fly', 'Land')) {
    foreach ($frame in 0..3) {
        $path = Join-Path $OutputRoot "Ant_${view}_$frame.png"
        $source = [Drawing.Bitmap]::FromFile($path)
        $image = $null
        try {
            $image = New-Object Drawing.Bitmap $source.Width, $source.Height
            for ($y = 0; $y -lt $source.Height; $y++) {
                for ($x = 0; $x -lt $source.Width; $x++) {
                    $color = $source.GetPixel($x, $y)
                    $hex = '{0:X2}{1:X2}{2:X2}' -f $color.R, $color.G, $color.B
                    if ($color.A -gt 0 -and $ramp.ContainsKey($hex)) {
                        $target = [Drawing.ColorTranslator]::FromHtml('#' + $ramp[$hex])
                        $color = [Drawing.Color]::FromArgb($color.A, $target.R, $target.G, $target.B)
                        $changed++
                    }
                    $image.SetPixel($x, $y, $color)
                    if ($image.GetPixel($x, $y).A -ne $source.GetPixel($x, $y).A) {
                        throw "Alpha alterado: $path ($x, $y)"
                    }
                }
            }
            $source.Dispose()
            $image.Save($path, [Drawing.Imaging.ImageFormat]::Png)
        } finally {
            $source.Dispose()
            if ($null -ne $image) { $image.Dispose() }
        }
    }
}
Write-Output "16 sprites de cupim brancos; $changed pixels recoloridos. Dimensoes, alpha e contornos preservados; metadados nao alterados."
