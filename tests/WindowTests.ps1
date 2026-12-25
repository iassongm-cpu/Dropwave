# Windows PowerShell 5.1 -STA. Offline unless -YouTube or -Update is requested.
param([switch]$YouTube, [switch]$Update, [string]$AssemblyPath = 'Dropwave.exe')
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$test = [IO.Directory]::CreateDirectory((Join-Path $root 'build\ui')).FullName
Add-Type -AssemblyName PresentationFramework,PresentationCore,WindowsBase,System.Xaml
if (![IO.Path]::IsPathRooted($AssemblyPath)) { $AssemblyPath = Join-Path $root $AssemblyPath }
[void][Reflection.Assembly]::LoadFrom($AssemblyPath)
$app = [Windows.Application]::new()
[Threading.SynchronizationContext]::SetSynchronizationContext([Windows.Threading.DispatcherSynchronizationContext]::new($app.Dispatcher))
$app.ShutdownMode = 'OnExplicitShutdown'
$settings = Join-Path $test 'test-profile.json'
$pref = [Dropwave.Preferences]::new()
$pref.Folder = if ($YouTube) { $test } else { [Dropwave.Preferences]::Downloads }
if (!$pref.Save($settings)) { throw "Could not prepare test profile" }
function Open-TestView {
    $script:view = [Dropwave.MainView]::new($settings)
    $script:win = $view.Window
    $win.WindowStartupLocation = 'Manual'
    $win.Top = -2400
    $win.Left = -2400
    $win.ShowInTaskbar = $false
    $win.ShowActivated = $false
    $win.Show()
    Reset-TestCursor
    Invoke-Ui
}
function Invoke-Ui {
    $win.Dispatcher.Invoke([Action]{},[Windows.Threading.DispatcherPriority]::ApplicationIdle)
    $win.UpdateLayout()
}
function Save-Preview($name){
    Invoke-Ui
    # Draw the vector tree at each resolution, preserving the window's alpha.
    foreach ($scale in 1, 2) {
        $width = [Math]::Ceiling($win.ActualWidth * $scale)
        $height = [Math]::Ceiling($win.ActualHeight * $scale)
        $dpi = 96 * $scale
        $img = [Windows.Media.Imaging.RenderTargetBitmap]::new($width,$height,$dpi,$dpi,[Windows.Media.PixelFormats]::Pbgra32)
        $img.Render($win)
        $encoder = [Windows.Media.Imaging.PngBitmapEncoder]::new()
        $encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($img))
        $suffix = if ($scale -eq 2) { '@2x' } else { '' }
        $file = [IO.File]::Create("$test\$name$suffix.png")
        try { $encoder.Save($file) } finally { $file.Dispose() }
    }
}
$privateInstance = [Reflection.BindingFlags]'NonPublic, Instance'
function Test-ControlTarget([string]$name) {
    $control = $win.FindName($name)
    $centre = $control.TranslatePoint([Windows.Point]::new($control.ActualWidth/2,$control.ActualHeight/2),$win)
    $hit = $win.InputHitTest($centre)
    if ($null -eq $hit -or ($hit -ne $control -and !$control.IsAncestorOf($hit))) {
        throw "Another element receives mouse input over $name"
    }
}
function Invoke-Button($name){
    $button = $win.FindName($name)
    if (!$button.IsEnabled -or !$button.IsVisible) { throw "Button unavailable: $name" }
    if ($name -like 'Skin*' -or $name -in 'Colours','UseColour','Amber','Lime','Ice','Violet') {
        Test-ControlTarget $name
    }
    # OnClick toggles CheckBox and RadioButton before sending the Click event.
    $button.GetType().GetMethod('OnClick', $privateInstance).Invoke($button, $null)
    Invoke-Ui
}
function Invoke-ViewMethod([string]$name, [object[]]$arguments = @()) {
    $view.GetType().GetMethod($name, $privateInstance).Invoke($view, $arguments)
}
function Test-Settings([bool]$remember, [bool]$reveal) {
    $saved = [Dropwave.Preferences]::Read($settings)
    if ($win.FindName('Remember').IsChecked -ne $remember -or $saved.KeepHistory -ne $remember -or
        $win.FindName('AutoReveal').IsChecked -ne $reveal -or $saved.RevealAfterSaving -ne $reveal) {
        throw 'Settings controls and saved preferences disagree'
    }
}
$swatches = @{}
function Test-Accent([string]$name) {
    $button = $win.FindName('Colours')
    if (!$win.FindName('Form').IsVisible -or $win.FindName('ColourMenu').IsVisible -or
        !$button.IsVisible -or $button.Background -isnot [Windows.Media.SolidColorBrush]) {
        throw 'Expected the current colour on the round button after returning to the form'
    }
    foreach ($preset in 'Lime','Ice','Violet','Amber') {
        if ($win.FindName($preset).IsVisible) { throw "Preset $preset is visible outside the colour menu" }
    }
    $colour = $button.Background.Color
    $hex = '#{0:X2}{1:X2}{2:X2}' -f $colour.R,$colour.G,$colour.B
    $saved = [Dropwave.Preferences]::Read($settings)
    if ($saved.Skin -cne $name -or ($name.StartsWith('#') -and $hex -cne $name) -or
        ($swatches.ContainsKey($name) -and $swatches[$name] -cne $hex)) {
        throw "Expected $name, got saved accent $($saved.Skin) and button colour $hex"
    }
    $swatches[$name] = $hex
}
function Open-ColourMenu {
    Invoke-Button 'Colours'
    if (!$win.FindName('ColourMenu').IsVisible -or $win.FindName('Form').IsVisible) {
        throw 'The colour picker did not open in place of the form'
    }
    foreach ($name in 'Lime','Ice','Violet','Amber','Hex','UseColour') {
        if (!$win.FindName($name).IsVisible) { throw "Missing colour picker control $name" }
    }
    Test-ControlTarget 'ColourField'
    Test-ControlTarget 'Hue'
    Test-ControlTarget 'Hex'
}
function Set-Accent([string]$name) {
    Open-ColourMenu
    Invoke-Button $name
    Test-Accent $name
}
function Set-CustomColour {
    Open-ColourMenu
    $win.FindName('Hex').Text = '#37b89c'
    Invoke-Button 'UseColour'
    Test-Accent '#37B89C'
}
function Test-Colours {
    Test-Accent 'Lime'
    Open-ColourMenu
    Save-Preview 'colours'
    $picker = $win.FindName('ColourField')
    $startingHex = $win.FindName('Hex').Text
    $key = [Windows.Input.KeyEventArgs]::new([Windows.Input.Keyboard]::PrimaryDevice,
        [Windows.PresentationSource]::FromVisual($picker), 0, [Windows.Input.Key]::Down)
    $key.RoutedEvent = [Windows.Input.Keyboard]::KeyDownEvent
    $picker.RaiseEvent($key)
    if (!$key.Handled -or $startingHex -eq $win.FindName('Hex').Text) { throw 'Colour field did not adjust brightness' }
    $win.FindName('Hex').Text = '#FF0000'
    $key = [Windows.Input.KeyEventArgs]::new([Windows.Input.Keyboard]::PrimaryDevice,
        [Windows.PresentationSource]::FromVisual($picker), 0, [Windows.Input.Key]::Right)
    $key.RoutedEvent = [Windows.Input.Keyboard]::KeyDownEvent
    $win.FindName('Hue').RaiseEvent($key)
    if (!$key.Handled -or $win.FindName('Hex').Text -eq '#FF0000') { throw 'Hue control did not change the sample' }
    foreach ($invalid in '#12345','#12XY56') {
        $win.FindName('Hex').Text = $invalid
        Invoke-Button 'UseColour'
        if (!$win.FindName('ColourMenu').IsVisible -or !$win.FindName('ColourNotice').IsVisible -or
            !$win.FindName('ColourNotice').Text -or [Dropwave.Preferences]::Read($settings).Skin -cne 'Lime') {
            throw "Expected a visible correction and unchanged accent after entering $invalid"
        }
    }
    Save-Preview 'colour-error'
    Invoke-Button 'History'
    Test-Accent 'Lime'
    foreach ($code in '#000000','#FFFFFF','#001260') {
        Open-ColourMenu
        $win.FindName('Hex').Text = $code
        Invoke-Button 'UseColour'
        Test-Accent $code
        if ($code -eq '#001260') {Save-Preview 'dark-colour'}
    }
    Set-CustomColour
    Save-Preview 'custom-colour'
    Set-Accent 'Lime'
    Write-Host 'Passed custom hex, invalid colour corrections, preset and current colour button'
}
function Select-Housing([string]$name, [string]$accent, [switch]$Preview) {
    Invoke-Button 'Skins'
    if (!$win.FindName('Gallery').IsVisible -or $win.FindName('Form').IsVisible) {
        throw 'Expected skin previews in place of the form'
    }
    if ($win.FindName('SkinTiles').Children.Count -ne 5) { throw 'Expected five player models' }
    foreach ($tile in 'SkinGundam','SkinPixie','SkinVortex','SkinTidal','SkinPlum') {
        if (!$win.FindName($tile).IsVisible) { throw "Missing skin preview $tile" }
    }
    if ($Preview -and $name -eq 'Tidal') { Save-Preview 'skins' }
    Invoke-Button "Skin$name"
    Reset-TestCursor
    $saved = [Dropwave.Preferences]::Read($settings)
    if (!$win.FindName('Form').IsVisible -or $win.FindName('Gallery').IsVisible -or
        !$win.FindName('Length').IsEnabled -or !$win.FindName('Housing').Source -or
        $saved.Housing -cne $name -or $saved.Skin -cne $accent) {
        throw "Expected $name with $accent backlight, got $($saved.Housing) with $($saved.Skin)"
    }
    Test-Accent $accent
    if ($Preview) {
        Save-Preview ($name.ToLowerInvariant())
        if ($name -ne 'Gundam') {
            if ([Windows.SystemParameters]::ClientAreaAnimation) {
                Move-TestCursor ([Windows.Point]::new(-245,250)) X -1
                Save-Preview ($name+'-turned')
                Move-TestCursor ([Windows.Point]::new(340,250))
            }
            Invoke-Button 'Video'
            Save-Preview ($name+'-video')
            Invoke-Button 'Audio'
            Test-WingControls
        }
    }
}
function Reset-TestCursor {
    # The test window is offscreen. Drive its actual easing code without moving
    # the user's pointer or letting the desktop position override the test.
    $timer = $view.GetType().GetField('watchCursor',$privateInstance).GetValue($view)
    if ($timer) { $timer.Stop() }
    if ([Windows.SystemParameters]::ClientAreaAnimation) {
        Move-TestCursor ([Windows.Point]::new(680,300))
    }
}
function Move-TestCursor([Windows.Point]$point, [string]$axis = '', [int]$sign = 0) {
    $following = $view.GetType().GetField('following',$privateInstance)
    $looking = $view.GetType().GetField('looking',$privateInstance)
    $model = $win.FindName('SoftModel')
    $deck = $win.FindName('Deck')
    $rotations = [Collections.Generic.HashSet[double]]::new()
    Invoke-ViewMethod 'Aim' @($point)
    $clock = [Diagnostics.Stopwatch]::StartNew()
    while ($following.GetValue($view)) {
        if ($clock.ElapsedMilliseconds -gt 3000) { throw "Gundam did not settle at $point" }
        Start-Sleep -Milliseconds 10
        # Pump WPF normally, then explicitly advance if an offscreen window
        # did not receive another CompositionTarget.Rendering event.
        Invoke-Ui
        if ($following.GetValue($view)) { Invoke-ViewMethod 'Follow' @($null,[EventArgs]::Empty) }
        if ($axis -and $model.IsVisible -and $deck.Opacity -eq 0 -and $following.GetValue($view)) {
            # Inspect the model's actual transformed forward vector. A smooth
            # target driving a handful of discrete poses must still fail.
            $matrix = $model.Children[0].Transform.Value
            $component = if ($axis -eq 'X') { $matrix.M31 } else { $matrix.M32 }
            [void]$rotations.Add([Math]::Round($component,6))
        }
    }
    Invoke-Ui
    $at = $looking.GetValue($view)
    if (!$axis) {
        if ([Math]::Abs($at.X) + [Math]::Abs($at.Y) -gt .001 -or !$model.IsVisible -or
            !$model.Children[0].Transform.Value.IsIdentity -or !$deck.IsHitTestVisible) {
            throw "Pointer inside the player must restore the neutral interactive view at $point"
        }
        return
    }
    if ($at.$axis * $sign -le 0 -or !$model.IsVisible -or !$model.Children.Count -or
        $deck.Opacity -ne 0 -or !$deck.IsHitTestVisible) {
        throw "Expected a 3D turn toward $point with a hit-testable deck, got $at"
    }
    if ($rotations.Count -lt 10) { throw "Only $($rotations.Count) intermediate 3D orientations toward $point" }
    Test-ControlTarget 'Download'
}
function Test-WingControls {
    foreach ($name in 'Colours','Skins','Audio','Video','History','Settings','Link','Paste',
        'Format','Quality','Length','Choose','OpenFolder','Download','Minimize','Close') {
        $control = $win.FindName($name)
        Test-ControlTarget $name
        if (!$control.IsVisible -or !$control.IsEnabled -or $control.ActualWidth -le 0 -or $control.ActualHeight -le 0) {
            throw "Missing or disabled wing control $name"
        }
        $centre = $control.TranslatePoint([Windows.Point]::new($control.ActualWidth/2, $control.ActualHeight/2), $win)
        if ($centre.X -lt 0 -or $centre.X -ge $win.ActualWidth -or $centre.Y -lt 0 -or $centre.Y -ge $win.ActualHeight) {
            throw "Wing control $name is outside the player"
        }
    }
}
function Test-ClubDock {
    $quality = $win.FindName('Quality')
    $previous = $quality.SelectedIndex
    foreach ($name in 'UrlBox','FolderInset','PickerLid') {
        $stops = $win.FindName($name).Background.GradientStops
        if (!$stops.Count -or ($stops | Where-Object { $_.Color.A -ge 128 })) {
            throw "Expected a translucent glass surface on $name"
        }
    }
    foreach ($name in 'Format','Quality') {
        Test-ControlTarget $name
        $tab = $win.FindName($name)
        $down = [Windows.Input.MouseButtonEventArgs]::new([Windows.Input.Mouse]::PrimaryDevice,
            [Environment]::TickCount, [Windows.Input.MouseButton]::Left)
        $down.RoutedEvent = [Windows.UIElement]::PreviewMouseLeftButtonDownEvent
        $tab.RaiseEvent($down)
        Invoke-Ui
        $items = $win.FindName('PickerItems').Children
        if (!$down.Handled -or $tab.IsDropDownOpen -or $tab.Tag -ne 'Active' -or
            !$win.FindName('PickerList').IsHitTestVisible -or $items.Count -ne $tab.Items.Count) {
            throw "Expected $name to open in the LCD dock"
        }
    }
    $next = ($previous + 1) % $quality.Items.Count
    $items[$next].RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent))
    Invoke-Ui
    if ($quality.SelectedIndex -ne $next -or $win.FindName('PickerList').IsHitTestVisible) {
        throw 'Choosing a quality should update the setting and dismiss the dock'
    }
    $quality.SelectedIndex = $previous
    Invoke-Ui
}
function Test-ClubLights {
    Invoke-Button 'Colours'
    if (!$win.FindName('LightMenu').IsVisible -or !$win.FindName('Form').IsVisible -or
        $win.FindName('Hex').IsVisible -or $win.FindName('LightOptions').Children.Count -ne 6) {
        throw 'Gundam should open a six-preset menu over the player'
    }
    $timer = [Diagnostics.Stopwatch]::StartNew()
    while ($timer.ElapsedMilliseconds -lt 250) { Invoke-Ui; Start-Sleep -Milliseconds 12 }
    foreach ($name in 'Lime','Seafoam','Ice','Violet','Rose','Amber') { Test-ControlTarget "Light$name" }
    Save-Preview 'softclub-colour'
    Invoke-Button 'LightRose'
    Test-Accent 'Rose'
    if ($win.FindName('LightMenu').IsVisible) { throw 'Choosing a light should dismiss the dropdown' }

    # Inspect rendered light sources, not just the colour stored in preferences.
    $frame = [Windows.Media.Imaging.RenderTargetBitmap]::new(1360,600,
        96*1360/$win.ActualWidth,96*600/$win.ActualHeight,[Windows.Media.PixelFormats]::Pbgra32)
    $frame.Render($win)
    $pixel = [byte[]]::new(4)
    foreach ($point in (680,210),(620,392),(739,392),(490,362),(870,362),(274,185),(1086,185)) {
        $frame.CopyPixels([Windows.Int32Rect]::new($point[0],$point[1],1,1),$pixel,4,0)
        if ($pixel[2] -lt ($pixel[1]+35)) { throw "Rose emission missing at $point" }
    }
    foreach ($x in 180,1170) {
        $frame.CopyPixels([Windows.Int32Rect]::new($x,330,1,1),$pixel,4,0)
        if ($pixel[3] -lt 245 -or ($pixel[0..2] | Measure-Object -Maximum).Maximum -gt 46) { throw 'Black glass was lost on preset change' }
    }
    Invoke-Button 'Colours'
    Invoke-Button 'LightSeafoam'
    Test-Accent 'Seafoam'
}
function Test-SoftClub {
    $shell = $win.FindName('Shell')
    $area = [Windows.SystemParameters]::WorkArea
    if ($shell.Width -ne 1360 -or $shell.Height -ne 600 -or
        $win.ActualWidth -gt $area.Width -or $win.ActualHeight -gt $area.Height -or
        !$win.FindName('SoftHead').IsVisible -or !$win.FindName('SoftHead').Source -or
        $win.FindName('Meter').IsVisible -or $null -ne $win.FindName('Visor')) {
        throw 'Expected the Gundam player fitted to the work area'
    }
    Test-WingControls
    Test-ClubDock
    Test-ClubLights
    if ([Windows.SystemParameters]::ClientAreaAnimation) {
        Move-TestCursor ([Windows.Point]::new(-225,300)) X -1
        Save-Preview 'softclub-look-1'
        Move-TestCursor ([Windows.Point]::new(1600,300)) X 1
        Save-Preview 'softclub-look-2'
        Move-TestCursor ([Windows.Point]::new(680,-230)) Y -1
        Save-Preview 'softclub-look-3'
        Move-TestCursor ([Windows.Point]::new(680,850)) Y 1
        Save-Preview 'softclub-look-4'
        Move-TestCursor ([Windows.Point]::new(100,450))
        Test-WingControls
        Save-Preview 'softclub-neutral'
    }
    Invoke-Button 'Video'
    if (!$win.FindName('SoftVideo').IsVisible -or !$win.FindName('SoftVideo').Source -or
        $win.FindName('Format').SelectedItem -ne 'MP4') { throw 'Gundam video mode failed' }
    Test-WingControls
    Save-Preview 'softclub-video'
    Invoke-Button 'Colours'
    Invoke-Button 'LightIce'
    Test-Accent 'Ice'
    $win.Close()
    Open-TestView
    if ([Dropwave.Preferences]::Read($settings).Housing -cne 'Gundam' -or
        !$win.FindName('SoftHead').IsVisible -or !$win.FindName('SoftVideo').IsVisible -or
        !$win.FindName('Video').IsChecked) { throw 'Gundam or video mode lost on restart' }
    Test-Accent 'Ice'
    Invoke-Button 'Audio'
    if ($win.FindName('SoftVideo').IsVisible -or $win.FindName('Format').SelectedItem -ne 'MP3') {
        throw 'Gundam did not return to audio mode'
    }
    Invoke-Button 'Settings'
    Test-Settings $true $false
    foreach ($name in 'AutoReveal','Remember','Update','History') { Test-ControlTarget $name }
    Save-Preview 'softclub-settings'
    Invoke-Button 'History'
    $win.FindName('Length').SelectedIndex = 1
    $win.FindName('ClipStart').Text = '0115'
    $win.FindName('ClipEnd').Text = '0200'
    Save-Preview 'softclub-clip'
    foreach ($name in 'ClipStart','ClipEnd','Length','Choose','Download') { Test-ControlTarget $name }
    Invoke-Button 'Skins'
    foreach ($tile in $win.FindName('SkinTiles').Children) { Test-ControlTarget $tile.Name }
    Save-Preview 'softclub-skins'
    $key = [Windows.Input.KeyEventArgs]::new([Windows.Input.Keyboard]::PrimaryDevice,
        [Windows.PresentationSource]::FromVisual($win), 0, [Windows.Input.Key]::Escape)
    $key.RoutedEvent = [Windows.Input.Keyboard]::PreviewKeyDownEvent
    $win.RaiseEvent($key)
    Invoke-Ui
    if (!$key.Handled -or $win.FindName('Gallery').IsVisible -or !$win.FindName('ClipStart').IsVisible -or
        $win.FindName('ClipDuration').Text -ne '00:45') { throw 'Escape failed to restore the Gundam clip' }
    $win.FindName('ClipEnd').Text = '0045'
    Test-Correction 'CHECK END TIME' 'later than 01:15'
    Save-Preview 'softclub-error'
    Test-ControlTarget 'Retry'
    Invoke-ViewMethod 'NewLink'
    Test-OfflineStates 'softclub-'
}
function Test-Skins {
    Select-Housing 'Tidal' 'Ice' -Preview
    Set-Accent 'Violet'
    Select-Housing 'Plum' 'Lime' -Preview
    Set-Accent 'Ice'
    Select-Housing 'Pixie' '#C6D79A' -Preview
    Invoke-Button 'PetDisplay'
    Save-Preview 'pixie-play'
    Test-ClubDock
    Select-Housing 'Vortex' '#FF4519' -Preview
    Invoke-Button 'GlassDisplay'
    Invoke-Button 'GlassDisplay'
    Test-ClubDock
    Select-Housing 'Gundam' 'Seafoam' -Preview
    Test-SoftClub
    Select-Housing 'Plum' 'Ice'
    Set-Accent 'Amber'
    Set-CustomColour
    $win.Close()
    Open-TestView
    if ([Dropwave.Preferences]::Read($settings).Housing -cne 'Plum') { throw 'Model lost on restart' }
    Test-Accent '#37B89C'
    Set-Accent 'Ice'
    Select-Housing 'Tidal' 'Violet'
    Select-Housing 'Plum' 'Ice'
    Select-Housing 'Gundam' 'Ice'
    Select-Housing 'Tidal' 'Violet'
    if (@('Lime','Ice','Violet','Amber' | ForEach-Object { $swatches[$_] } | Sort-Object -Unique).Count -ne 4) {
        throw 'The four presets did not produce four distinct colours'
    }
    Write-Host 'Passed gallery, all five skins, saved backlights and restart'
}

# Deliberately save a different quality per format, then revisit them after a restart.
$modes = [ordered]@{
    Audio = [ordered]@{ MP3 = 1; M4A = 3; WAV = 0; FLAC = 0; Opus = 2 }
    Video = [ordered]@{ MP4 = 3; MKV = 6; WebM = 1 }
}
function Test-Formats([switch]$Restored) {
    $format = $win.FindName('Format')
    $quality = $win.FindName('Quality')
    foreach ($mode in $modes.Keys) {
        $win.FindName($mode).IsChecked = $true
        $formats = $modes[$mode]
        if (($format.Items -join ',') -cne ($formats.Keys -join ',')) { throw "Unexpected $mode formats" }
        if ($Restored -and $format.SelectedItem -cne @($formats.Keys)[-1]) { throw "Lost $mode selection" }
        foreach ($ext in $formats.Keys) {
            $format.SelectedItem = $ext
            $values = if ($mode -eq 'Video') { 'Best', '2160p', '1440p', '1080p', '720p', '480p', '360p' }
                      elseif ($ext -in 'WAV','FLAC') { 'Best' }
                      else { '320 kbps', '256 kbps', '192 kbps', '128 kbps' }
            $values = @($values)
            if ($format.SelectedItem -cne $ext -or $win.FindName('DownloadText').Text -notmatch $ext -or
                $quality.Items.Count -ne $values.Count -or $quality.IsEnabled -ne ($values.Count -gt 1)) {
                throw "Wrong controls for $ext"
            }
            if ($Restored) {
                if ($quality.SelectedIndex -ne $formats[$ext]) { throw "Lost $ext quality" }
                continue
            }
            for ($i = 0; $i -lt $values.Count; $i++) {
                $quality.SelectedIndex = $i
                if ((Invoke-ViewMethod 'CurrentQuality') -cne $values[$i]) { throw "Wrong $ext quality at $i" }
            }
            $quality.SelectedIndex = $formats[$ext]
        }
    }
}

function Set-OfflineSource([string]$url) {
    # Use the paste handler without touching the clipboard. Stop the debounce
    # before pumping the dispatcher so the offline suite never sends a request.
    Invoke-ViewMethod 'Fill' @($url)
    $enabled = $win.FindName('Length').IsEnabled
    $status = $win.FindName('DisplayStatus').Text
    Invoke-ViewMethod 'CancelDurationLookup'
    if (!$enabled -or !$win.FindName('Length').IsEnabled) { throw 'Length was disabled during lookup' }
    if ($status -ne 'READING LINK') { throw 'Missing link verification status' }
}
function Test-Correction([string]$title, [string]$pattern) {
    # Guard the offline test against inadvertently submitting a real request.
    if ($title -eq 'CHECK LINK') {
        if ($view.GetType().GetField('durationLookup', $privateInstance).GetValue($view)) {
            Invoke-ViewMethod 'CancelDurationLookup'
            throw 'Invalid input triggered a network lookup'
        }
    } else {
        $range = [object[]]@($false, 0.0, $null)
        if ($view.GetType().GetMethod('ReadClip', $privateInstance).Invoke($view, $range)) {
            throw "Invalid time was accepted, expected $title"
        }
    }
    Invoke-Button 'Download'
    $message = $win.FindName('Message').Text
    if (!$win.FindName('Error').IsVisible -or $win.FindName('DisplayStatus').Text -cne $title -or
        $message -notmatch $pattern -or !$win.FindName('Length').IsEnabled) {
        throw "Expected $title with '$pattern', got '$($win.FindName('DisplayStatus').Text)' and '$message'"
    }
}
function Test-ClipEditor {
    $length = $win.FindName('Length')
    $start = $win.FindName('ClipStart')
    $end = $win.FindName('ClipEnd')
    $duration = $win.FindName('ClipDuration')
    $meter = $win.FindName('Meter')
    $link = $win.FindName('Link')
    if ($length.SelectedItem -ne 'Full length' -or !$meter.IsVisible -or $start.IsVisible) {throw 'Wrong default length'}
    if (!$length.IsEnabled -or $link.Text) {throw 'Expected an enabled Length on launch, before any link'}
    $length.SelectedIndex = 1
    Save-Preview 'clip-empty'
    if (!$start.IsVisible -or !$end.IsVisible -or $meter.IsVisible) {throw 'Clip controls missing'}
    if ($start.Text -or $end.Text -or $start.Tag -ne '00:00' -or $end.Tag -ne '--:--') {throw 'Wrong hints for an unknown duration'}
    $start.Text = '01'
    if ($start.Text -cne '01:') { throw 'First colon was not inserted after the second digit' }
    $start.CaretIndex = $start.Text.Length
    $start.SelectedText = '15'
    if ($start.Text -cne '01:15') { throw 'Digits did not extend the first automatic colon' }
    $start.Clear()
    $start.Text = '0115'
    $end.Text = '0200'
    Save-Preview 'clip'
    if ($start.Text -ne '01:15' -or $end.Text -ne '02:00' -or $duration.Text -ne '00:45') {
        throw 'Expected raw four-digit times to work before entering a link'
    }
    $data = [Windows.DataObject]::new([Windows.DataFormats]::UnicodeText, 'https://example.invalid/test')
    $paste = [Windows.DataObjectPastingEventArgs]::new($data, $false, [Windows.DataFormats]::UnicodeText)
    $end.RaiseEvent($paste)
    Invoke-ViewMethod 'CancelDurationLookup'
    if (!$paste.CommandCancelled -or $link.Text -ne 'https://example.invalid/test' -or $end.Text -ne '02:00') {
        throw 'Pasting a URL into the time field should set the link without changing the time'
    }
    $link.Clear()
    $data = [Windows.DataObject]::new([Windows.DataFormats]::UnicodeText, '01:02.5')
    $paste = [Windows.DataObjectPastingEventArgs]::new($data, $false, [Windows.DataFormats]::UnicodeText)
    $start.RaiseEvent($paste)
    if ($paste.CommandCancelled -or $link.Text) {throw 'Ordinary time paste was intercepted'}
    Test-Correction 'CHECK LINK' 'paste a link'
    $link.Text = 'not a media link'
    Test-Correction 'CHECK LINK' 'web link|full address'
    Save-Preview 'link-error'
    $link.Text = 'https://www.youtube.com/playlist?list=PLtest'
    Test-Correction 'CHECK LINK' 'playlist'
    $link.Text = 'https://www.youtube.com/watch?v=abc'
    Test-Correction 'CHECK LINK' 'incomplete'
    Set-OfflineSource 'https://example.invalid/test'
    $view.GetType().GetField('sourceFound', $privateInstance).SetValue($view, $true)
    Invoke-ViewMethod 'SetSourceDuration' @(3661.0)
    Invoke-ViewMethod 'UpdateLength'
    if ($start.Tag -ne '00:00:00' -or $end.Tag -ne '01:01:01' -or
        $start.Text -ne '01:15' -or $end.Text -ne '02:00' -or $duration.Text -ne '00:45') {
        throw 'A long video must update both hints and preserve the pre-entered range'
    }
    $start.Clear()
    $end.Clear()
    Save-Preview 'clip-hours'
    if ($duration.Text -ne '01:01:01') { throw 'Blank fields lost the full duration' }
    $start.Text = '010203'
    if ($start.Text -cne '01:02:03') { throw 'Expected automatic HH:MM:SS for six digits' }
    Test-Correction 'CHECK START TIME' 'before 01:01:01'
    $start.Text = '010000'
    $end.Text = '010102'
    Test-Correction 'CHECK END TIME' '01:01:01'
    Save-Preview 'clip-bounds'
    $end.Text = '010101'
    if ($duration.Text -ne '01:01') { throw 'The exact end of the file should be valid' }
    Invoke-Button 'Clear'
    if ($link.Text -or !$length.IsEnabled -or $length.SelectedIndex -ne 1 -or
        $start.Text -ne '01:00:00' -or $end.Text -ne '01:01:01' -or
        $start.Tag -ne '00:00' -or $end.Tag -ne '--:--') { throw 'Clearing a link must reset only its hints' }
    $win.FindName('Video').IsChecked = $true
    $start.Text = '01:02:03.5'
    $end.Text = '01:03:04'
    if ($duration.Text -ne '01:00.5') {throw 'Hour and decimal time parsing failed'}
    Save-Preview 'clip-video'
    Invoke-Button 'History'
    if (!$meter.IsVisible -or $end.IsVisible) {throw 'History layout overlapped'}
    Invoke-Button 'History'
    if (!$end.IsVisible -or $duration.Text -ne '01:00.5') {throw 'Lost the current clip on back'}
    $start.Text = '0115'
    $end.Clear()
    if ($duration.Text -ne 'To end') {throw 'Blank end was rejected'}
    $end.Text = '0115'
    Test-Correction 'CHECK END TIME' 'later than 01:15'
    $end.Text = '00:45'
    Test-Correction 'CHECK END TIME' 'later than 01:15'
    Save-Preview 'clip-error'
    $start.Text = '01!x'
    Test-Correction 'CHECK START TIME' '01:15.*01:02:03'
    Save-Preview 'clip-format'
    $start.Text = '01'
    Test-Correction 'CHECK START TIME' 'finish.*01:15'
    $start.Text = '01:60:00'
    Test-Correction 'CHECK START TIME' 'minutes.*00 to 59'
    $start.Text = '00:90'
    Test-Correction 'CHECK START TIME' 'seconds.*00 to 59'
    $start.Clear()
    if ($duration.Text -ne '00:45') {throw 'Blank start failed'}
    $length.SelectedIndex = 0
    if (!$meter.IsVisible -or $end.IsVisible -or $duration.Text) {throw 'Switching to full length failed'}
    $length.SelectedIndex = 1
    Set-OfflineSource 'https://example.invalid/replaced'
    if ($end.Text -ne '00:45' -or $length.SelectedIndex -ne 1) { throw 'Pasting a link reset the custom clip' }
    Select-Housing 'Plum' 'Ice'
    if ($end.Text -ne '00:45' -or $link.Text -ne 'https://example.invalid/replaced' -or !$end.IsVisible) {
        throw 'Switching skins lost the clip or link'
    }
    Select-Housing 'Tidal' 'Violet'
    $view.GetType().GetField('sourceError', $privateInstance).SetValue($view, 'No video or song found here.')
    Invoke-ViewMethod 'OnLinkChecked'
    if (!$win.FindName('Error').IsVisible -or $win.FindName('Retry').Content -ne 'Recheck' -or
        $win.FindName('Message').Text -notmatch 'No video' -or !$length.IsEnabled -or $end.Text -ne '00:45') {
        throw 'A failed lookup should explain how to retry without losing time edits'
    }
    Invoke-ViewMethod 'NewLink'
    if ($link.Text -or !$length.IsEnabled -or $length.SelectedIndex -ne 0 -or $start.Text -or $end.Text) {
        throw 'Starting a new download did not restore Full length'
    }
    $win.FindName('Audio').IsChecked = $true
    Write-Host 'Clip UI, validation and reset passed'
}
function Open-YouTubeClip([string]$from, [string]$to) {
    $length = $win.FindName('Length')
    $start = $win.FindName('ClipStart')
    $end = $win.FindName('ClipEnd')
    if ($win.FindName('Link').Text -or !$length.IsEnabled) { throw 'Length must be available before a link' }
    $length.SelectedIndex = 1
    $start.Text = $from
    $end.Text = $to
    Invoke-ViewMethod 'Fill' @('https://www.youtube.com/watch?v=gHKT4uU8Zng')
    if (!$length.IsEnabled -or !$start.IsVisible -or $start.Text -ne $from -or $end.Text -ne $to) {
        throw 'The lookup disabled or changed the clip editor'
    }
    if ($win.FindName('DisplayStatus').Text -ne 'READING LINK') { throw 'Missing YouTube lookup status' }
    $clock = [Diagnostics.Stopwatch]::StartNew()
    if ($win.FindName('Format').SelectedItem -eq 'MP3') { Save-Preview 'reading-link' }
    while ($win.FindName('DisplayStatus').Text -eq 'READING LINK' -and $clock.Elapsed.TotalSeconds -lt 40) {
        Start-Sleep -Milliseconds 80
        Invoke-Ui
    }
    if ($win.FindName('DisplayStatus').Text -ne 'LINK LOADED') { throw "YouTube lookup failed: $($win.FindName('Message').Text)" }
    if ($end.Tag -notmatch '^00:05(\.\d+)?$') { throw "Expected the five-second fixture duration, got '$($end.Tag)'" }
    if (!$length.IsEnabled -or !$start.IsVisible -or !$end.IsVisible -or $start.Text -ne $from -or $end.Text -ne $to) {
        throw 'The duration result overwrote the pre-entered timestamps'
    }
}
function Test-ClipHints {
    $start = $win.FindName('ClipStart')
    $end = $win.FindName('ClipEnd')
    $duration = $win.FindName('ClipDuration')
    $hint = [string]$end.Tag
    Invoke-Ui
    if ($start.Text -ne '00:01' -or $end.Text -ne '00:03' -or $duration.Text -ne '00:02') {
        throw 'Manual clip times did not override the source hints'
    }
    $end.Clear()
    Invoke-Ui
    if ($end.Text -or $end.Tag -ne $hint -or $duration.Text -notmatch '^00:04(\.\d+)?$') {
        throw "Clearing the end did not restore the hint and remaining length: $($end.Tag), $($duration.Text)"
    }
    $start.Clear()
    Save-Preview 'clip-hints'
    if ($start.Tag -ne '00:00' -or $end.Tag -ne $hint) { throw 'Missing source timestamps' }
    foreach ($box in $start, $end) {
        $placeholder = $box.Template.FindName('Placeholder', $box)
        if ($box.Text.Length -ne 0 -or !$placeholder.IsVisible -or $placeholder.Text -ne $box.Tag -or
            $placeholder.Opacity -le 0 -or $placeholder.Opacity -ge 1) { throw "Expected a muted hint in $($box.Name)" }
    }
    # Two blank fields must still request the entire source, without a synthetic end time.
    $range = [object[]]@($false, 0.0, $null)
    if (!$view.GetType().GetMethod('ReadClip', $privateInstance).Invoke($view, $range) -or
        $range[1] -ne 0 -or $null -ne $range[2]) { throw 'Blank hints changed the full-length request' }
    Write-Host "Verified muted clip hints 00:00 to $hint, manual edits and clearing"
}
function Test-OfflineStates([string]$prefix = '') {
    # Populate the real view in memory. No URL is submitted and no media is opened.
    Set-OfflineSource 'https://example.invalid/music/midnight-mix'
    Invoke-ViewMethod 'State' @('Busy')
    Invoke-Ui
    Invoke-ViewMethod 'Progress' @('Downloading audio', 0.64, '4.8 MB   /   2.1 MB/s   /   0:02 left')
    Save-Preview ($prefix + 'progress')
    if ($prefix -eq 'softclub-') { Test-ControlTarget 'Cancel' }
    if ($win.FindName('Percent').Text -ne '64%' -or $win.FindName('Inputs').IsEnabled -or
        !$win.FindName('Cancel').IsVisible) { throw 'Invalid busy state' }
    $entries = $view.GetType().GetField('prefs', $privateInstance).GetValue($view).History
    foreach ($file in 'Midnight Mix.mp3','Studio Session.mp4','Ocean Waves.flac') {
        $entry = [Dropwave.RecentFile]::new()
        $entry.File = Join-Path $test $file
        $entry.Bytes = @(7500000, 46800000, 25400000)[$entries.Count]
        $entry.When = [datetime]::UtcNow.AddHours(-$entries.Count)
        $entries.Add($entry)
    }
    $win.FindName('Saved').Text = 'Saved  ' + [char]0xb7 + '  7.5 MB'
    $win.FindName('Filename').Text = [IO.Path]::GetFileName($entries[0].File)
    Invoke-ViewMethod 'State' @('Result')
    Save-Preview ($prefix + 'finished')
    if ($prefix -eq 'softclub-') {
        foreach ($name in 'PlayFile','Reveal','Another') { Test-ControlTarget $name }
    }
    Invoke-Button 'History'
    Save-Preview ($prefix + 'history')
    if ($win.FindName('Items').Children.Count -ne 3 -or $win.FindName('Empty').IsVisible) { throw 'Missing history rows' }
    if ($prefix -eq 'softclub-') {
        Test-ControlTarget 'Forget'
        foreach ($action in $win.FindName('Items').Children[0].Child.Children[0,1]) {
            if ($action.Content.Stroke.Color -ne [Windows.Media.Colors]::White) { throw 'Expected white history icons' }
        }
        $scroll = $win.FindName('HistoryScroll')
        $bar = $scroll.Template.FindName('PART_VerticalScrollBar',$scroll)
        $thumb = $bar.Track.Thumb
        $grip = $thumb.Template.FindName('Grip',$thumb)
        if (!$bar.IsVisible -or !$grip -or $grip.ActualWidth -gt 6 -or $thumb.ActualWidth -lt 15) {
            throw 'Expected a slim Gundam history scrollbar with a wider drag target'
        }
        $page = $bar.Track.IncreaseRepeatButton
        $page.GetType().GetMethod('OnClick', $privateInstance).Invoke($page, $null)
        Invoke-Ui
        if ($scroll.VerticalOffset -le 0) { throw 'Clicking the history track did not scroll the list' }
        $scroll.ScrollToTop()
        Invoke-Ui
    }
    $entries.Clear()
    Invoke-Button 'History'
    Invoke-Button 'Another'
    if ($win.FindName('Link').Text -or !$win.FindName('Download').IsVisible) { throw 'New download did not reset the form' }
    if (!$win.FindName('Length').IsEnabled -or $win.FindName('Length').SelectedIndex -ne 0 -or
        $win.FindName('ClipEnd').Tag -ne '--:--') { throw 'New download retained the old clip state' }
}
try {
    Open-TestView
    if ($pref.Skin -cne 'Seafoam' -or $pref.Housing -cne 'Gundam' -or !$win.FindName('SoftHead').IsVisible) { throw 'Expected Gundam on first launch' }
    Save-Preview 'first-launch'
    Select-Housing 'Plum' 'Lime'
    Save-Preview 'audio'
    Test-Colours
    Test-Skins
    Test-ClipEditor
    Invoke-Button 'Settings'
    Save-Preview 'options'
    Test-Settings $true $false
    Invoke-Button 'Remember'
    Test-Settings $false $false
    Invoke-Button 'AutoReveal'
    Test-Settings $false $true
    if ($Update) {
        Invoke-Button 'Update'
        $clock = [Diagnostics.Stopwatch]::StartNew()
        while (!$win.FindName('History').IsEnabled -and $clock.Elapsed.TotalSeconds -lt 95) {
            Start-Sleep -Milliseconds 50
            Invoke-Ui
        }
        Write-Host $win.FindName('UpdateNotice').Text
        Save-Preview 'updated'
        if ($win.FindName('UpdateNotice').Text -notmatch 'latest stable version|Updated yt-dlp') {throw 'In-app updater failed'}
    }
    Invoke-Button 'History'
    $win.FindName("Video").IsChecked=$true
    $win.FindName("Quality").SelectedIndex=3
    Save-Preview 'video'
    if ($win.FindName('Format').SelectedItem -ne 'MP4') {throw 'Video switch failed'}
    Invoke-Button 'Download'
    Save-Preview 'invalid'
    if (!$win.FindName('Error').IsVisible) {throw 'Invalid input did not show feedback'}
    $win.FindName("Audio").IsChecked=$true
    if ($win.FindName('Format').SelectedItem -ne 'MP3') {throw 'Audio switch failed'}
    $win.FindName("Format").SelectedIndex=2
    if ($win.FindName('Quality').IsEnabled) {throw 'Lossless bitrate selector still enabled'}
    $win.FindName("Format").SelectedIndex=0
    Invoke-Button 'History'
    Save-Preview 'empty'
    Invoke-Button 'History'
    Set-Accent 'Ice'
    Save-Preview 'ice'
    Invoke-Button 'Meter'
    if (![Dropwave.Preferences]::Read($settings).ShowWave) { throw 'Visualizer choice was not saved' }
    Save-Preview 'wave'
    Invoke-Button 'Meter'
    Set-Accent 'Violet'
    Save-Preview 'violet'
    Test-Formats
    $win.Close()
    Open-TestView
    if (!$win.FindName('Video').IsChecked -or [Dropwave.Preferences]::Read($settings).Skin -cne 'Violet') {
        throw 'Mode or accent lost on restart'
    }
    Test-Accent 'Violet'
    Save-Preview 'restored'
    Test-Formats -Restored
    Set-Accent 'Lime'
    Invoke-Button 'Settings'
    Test-Settings $false $true
    Invoke-Button 'Remember'
    Invoke-Button 'AutoReveal'
    Test-Settings $true $false
    Invoke-Button 'History'
    $win.FindName('Format').SelectedItem = 'MP4'
    $win.FindName('Audio').IsChecked = $true
    $win.FindName('Format').SelectedItem = 'MP3'
    $win.FindName('Quality').SelectedIndex = 0
    if (!$YouTube) { Test-OfflineStates }
    if ($YouTube) {
        # Download clicked while the metadata lookup is still pending. The UI
        # should flag this six-second start before downloading the five-second file.
        $win.FindName('Length').SelectedIndex = 1
        $win.FindName('ClipStart').Text = '0006'
        Invoke-ViewMethod 'Fill' @('https://www.youtube.com/watch?v=gHKT4uU8Zng')
        Invoke-Button 'Download'
        $clock = [Diagnostics.Stopwatch]::StartNew()
        while ($win.FindName('Busy').IsVisible -and $clock.Elapsed.TotalSeconds -lt 40) {
            Start-Sleep -Milliseconds 80
            Invoke-Ui
        }
        if ($win.FindName('DisplayStatus').Text -ne 'CHECK START TIME' -or
            $win.FindName('Message').Text -notmatch 'before 00:05' -or !$win.FindName('Length').IsEnabled) {
            throw "Immediate clip validation failed: $($win.FindName('Message').Text)"
        }
        Invoke-ViewMethod 'NewLink'
        Write-Host 'Verified early clip validation during a pending lookup'
        Open-YouTubeClip '00:01' '00:03'
        Test-ClipHints
        $win.FindName('ClipStart').Text = '00:01'
        $win.FindName('ClipEnd').Text = '00:03'
        Invoke-Button 'Download'
        if ($win.FindName('ClipStart').IsVisible -or !$win.FindName('Meter').IsVisible) { throw 'Range field still active during download' }
        Save-Preview 'progress'
        $clock = [Diagnostics.Stopwatch]::StartNew()
        while ($win.FindName('Busy').IsVisible -and $clock.Elapsed.TotalSeconds -lt 120) {
            Start-Sleep -Milliseconds 80
            Invoke-Ui
        }
        Save-Preview 'finished'
        if (!$win.FindName('Result').IsVisible) {throw "Download failed: $($win.FindName('Message').Text)"}
        $output = Join-Path $test $win.FindName('Filename').Text
        if (!(Test-Path -LiteralPath $output)) { throw "Missing $output" }
        $audioProbe = & "$root\tools\ffprobe.exe" -v error -show_entries stream=codec_name,bit_rate:format=duration -of json $output | ConvertFrom-Json
        if ($LASTEXITCODE -or $audioProbe.streams.codec_name -notcontains 'mp3' -or [math]::Abs([double]$audioProbe.format.duration - 2) -gt 0.1) {throw 'Unexpected MP3 clip'}
        Write-Host "Verified MP3 clip length of $($audioProbe.format.duration) seconds"
        Invoke-Button 'History'
        Save-Preview 'history'
        Invoke-Button 'History'
        Invoke-Button 'Another'
        if ($win.FindName('Link').Text.Length -ne 0) {throw 'New download did not reset link'}
        if ($win.FindName('Length').SelectedIndex -ne 0 -or !$win.FindName('Length').IsEnabled) {throw 'New download did not reset length'}
        if ($win.FindName('ClipStart').Text -or $win.FindName('ClipEnd').Text -or $win.FindName('ClipEnd').Tag -ne '--:--') {
            throw 'New download retained a timestamp or the previous source duration'
        }
        $win.FindName('Video').IsChecked=$true
        if ($win.FindName('Quality').SelectedIndex -ne 3) {throw 'Video quality was not retained'}
        Open-YouTubeClip '00:01.5' '00:04'
        Invoke-Button 'Download'
        $clock.Restart()
        while ($win.FindName('Busy').IsVisible -and $clock.Elapsed.TotalSeconds -lt 120) {
            Start-Sleep -Milliseconds 80
            Invoke-Ui
        }
        if (!$win.FindName('Result').IsVisible) {throw "Video download failed: $($win.FindName('Message').Text)"}
        $videoFile = Join-Path $test $win.FindName('Filename').Text
        $probe = & "$root\tools\ffprobe.exe" -v error -show_entries stream=codec_name,height:format=duration -of json $videoFile | ConvertFrom-Json
        if ($LASTEXITCODE -or $probe.streams.codec_name -notcontains 'h264' -or $probe.streams.codec_name -notcontains 'aac' -or [math]::Abs([double]$probe.format.duration - 2.5) -gt 0.1) {throw 'Unexpected MP4 clip'}
        Write-Host "Verified MP4 clip length of $($probe.format.duration) seconds"
        Write-Host "Video and audio verified in $videoFile"
        if ([Dropwave.Preferences]::Read($settings).History.Count -ne 2) {throw 'Missing download history'}
    }
    Write-Host "Window tests passed"
} finally {
    if ($win -and $win.IsVisible -and !$win.FindName('Busy').IsVisible) { $win.Close() }
    $app.Shutdown()
}
