# After a Windows build, run powershell.exe -NoProfile -STA -File mac\export-art.ps1
# The PNGs are checked in so the macOS build does not need Windows or WPF.
param([string]$AssemblyPath = (Join-Path $PSScriptRoot '..\Dropwave.exe'))
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationFramework,PresentationCore,WindowsBase,System.Xaml
$app = [Reflection.Assembly]::LoadFrom((Resolve-Path -LiteralPath $AssemblyPath).Path)
$dest = [IO.Directory]::CreateDirectory((Join-Path $PSScriptRoot 'assets')).FullName

function Save-Artwork([string]$name, [Windows.Media.Imaging.BitmapSource]$image) {
    $size = "$($image.PixelWidth)x$($image.PixelHeight)"
    $expected = if ($name -eq 'icon') { '1024x1024' } elseif ($name -in 'Original','Tidal','Plum') { '1472x1008' } else { '2240x1080' }
    if ($size -ne $expected) { throw "Unexpected $name dimensions $size" }
    $png = [Windows.Media.Imaging.PngBitmapEncoder]::new()
    $png.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($image))
    $stream = [IO.File]::Create((Join-Path $dest "$name.png"))
    try { $png.Save($stream) } finally { $stream.Dispose() }
    Write-Output "$name.png $size"
}

# The original plate is stored at 3x. Downsample it once to match the other skins.
$stream = $app.GetManifestResourceStream('Housing.png')
try {
    $source = [Windows.Media.Imaging.BitmapFrame]::Create($stream,
        [Windows.Media.Imaging.BitmapCreateOptions]::None, [Windows.Media.Imaging.BitmapCacheOption]::OnLoad)
} finally { $stream.Dispose() }
$visual = [Windows.Media.DrawingVisual]::new()
[Windows.Media.RenderOptions]::SetBitmapScalingMode($visual, [Windows.Media.BitmapScalingMode]::HighQuality)
$dc = $visual.RenderOpen()
$dc.DrawImage($source, [Windows.Rect]::new(0,0,736,504))
$dc.Close()
$plate = [Windows.Media.Imaging.RenderTargetBitmap]::new(1472,1008,192,192,[Windows.Media.PixelFormats]::Pbgra32)
$plate.Render($visual)
Save-Artwork Original $plate

# Invoke the same drawing routines as MainView.CaseImage, without creating a window.
$flags = [Reflection.BindingFlags]'Public,NonPublic,Static'
foreach ($name in 'Tidal','Plum','Ronin','Visor','Pixie','Vortex') {
    $type = switch ($name) {
        'Visor' { 'VisorShell' }
        'Ronin' { 'Ronin' }
        'Plum'  { 'Plum' }
        default { 'SkinArt' }
    }
    $class = $app.GetType("Dropwave.$type", $true)
    if ($name -in 'Pixie','Vortex') {
        $bitmap = $class.GetMethod('Wings', $flags).Invoke($null, [object[]]@(($name -eq 'Pixie')))
    } else {
        $bitmap = $class.GetMethod('Create', $flags).Invoke($null, $null)
    }
    Save-Artwork $name $bitmap
}

$icon = [Windows.Markup.XamlReader]::Parse([IO.File]::ReadAllText("$PSScriptRoot\..\src\Icon.xaml"))
$icon.Measure([Windows.Size]::new(1024,1024))
$icon.Arrange([Windows.Rect]::new(0,0,1024,1024))
$icon.UpdateLayout()
$canvas = [Windows.Media.Imaging.RenderTargetBitmap]::new(1024,1024,96,96,[Windows.Media.PixelFormats]::Pbgra32)
$canvas.Render($icon)
Save-Artwork icon $canvas
