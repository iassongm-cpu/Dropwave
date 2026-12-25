# Build using Windows PowerShell 5.1 -STA, .NET 4.8 and the Roslyn compiler from an installed .NET SDK.
param([string] $Output = "Dropwave.exe")
$ErrorActionPreference = "Stop"
Set-Location -LiteralPath $PSScriptRoot
$framework = Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319"
$sdk = dotnet --list-sdks | Select-Object -Last 1
if ($sdk -notmatch '^(\S+) \[(.*)\]') { throw 'Install the .NET 5 or newer SDK to build Dropwave.' }
$csc = Join-Path $Matches[2] "$($Matches[1])\Roslyn\bincore\csc.dll"
New-Item -ItemType Directory -Path build -Force | Out-Null
Add-Type -AssemblyName PresentationCore,PresentationFramework,WindowsBase
$mark = [Windows.Markup.XamlReader]::Parse([IO.File]::ReadAllText("$PSScriptRoot\src\Icon.xaml"))
$sizes = 16,20,24,32,40,48,64,96,128,256
$icon = New-Object IO.BinaryWriter([IO.File]::Create("$PSScriptRoot\build\Dropwave.ico"))
try {
    $icon.Write([uint16]0)
    $icon.Write([uint16]1)
    $icon.Write([uint16]$sizes.Count)
    $offset = 6 + 16 * $sizes.Count
    $frames = [Collections.Generic.List[byte[]]]::new()
    foreach ($px in $sizes) {
        $mark.Measure([Windows.Size]::new($px,$px))
        $mark.Arrange([Windows.Rect]::new(0,0,$px,$px))
        $mark.UpdateLayout()
        $bmp = [Windows.Media.Imaging.RenderTargetBitmap]::new($px,$px,96,96,[Windows.Media.PixelFormats]::Pbgra32)
        $bmp.Render($mark)
        $encoder = [Windows.Media.Imaging.PngBitmapEncoder]::new()
        $encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bmp))
        $stream = [IO.MemoryStream]::new()
        $encoder.Save($stream)
        $bytes = $stream.ToArray()
        $stream.Dispose()
        $frames.Add($bytes)
        $icon.Write([byte]($px % 256))
        $icon.Write([byte]($px % 256))
        $icon.Write([uint16]0)
        $icon.Write([uint16]1)
        $icon.Write([uint16]32)
        $icon.Write([int]$bytes.Length)
        $icon.Write([int]$offset)
        $offset += $bytes.Length
    }
    foreach ($frame in $frames) { $icon.Write([byte[]]$frame) }
} finally { $icon.Dispose() }
$refs = 'mscorlib','System','System.Core','System.Xml','System.Xaml','System.Web.Extensions','System.Net.Http','WPF\PresentationCore','WPF\PresentationFramework','WPF\WindowsBase'
$opts = @('/nologo','/nostdlib+','/utf8output','/langversion:9','/target:winexe','/platform:x64','/optimize+','/win32icon:build\Dropwave.ico','/win32manifest:src\app.manifest',"/out:$Output")
foreach ($ref in $refs) { $opts += "/reference:$framework\$ref.dll" }
foreach ($style in 'Plum','Pixie','Vortex','Tidal') {
    foreach ($assetName in 'plate.png','video.png','body.bin','preview.png') {
        $asset = Get-Item -LiteralPath "mac\assets\Series\$style\$assetName" -ErrorAction Stop
        $opts += "/resource:$($asset.FullName),$style.$assetName"
    }
}
$opts += "/resource:mac\assets\Series\Pixie\body-atlas.png,Pixie.body-atlas.png"
$needed = @('plate.png','preview.png','video.png','head-3-2.png','head.bin','wings.bin','head-atlas.png','wings-atlas.png','glass.png')
foreach ($name in $needed) {
    $asset = Get-Item -LiteralPath "mac\assets\SoftClub\$name"
    $opts += "/resource:$($asset.FullName),SoftClub.$name"
}
foreach ($xaml in Get-ChildItem -LiteralPath src -Filter "*.xaml") { $opts += "/resource:$($xaml.FullName),$($xaml.Name)" }
$files = (Get-ChildItem -LiteralPath src -Filter "*.cs").FullName
dotnet $csc @opts @files
if ($LASTEXITCODE -ne 0) { throw "Compilation failed" }
Get-Item -LiteralPath $Output | Select-Object FullName,Length
