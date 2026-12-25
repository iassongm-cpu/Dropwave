# Feed simulated desktop coordinates into the shipping Viewport3D without moving the real pointer.
param([string] $AssemblyPath='Dropwave.exe')
$ErrorActionPreference='Stop'
Add-Type -AssemblyName WindowsBase,PresentationCore,PresentationFramework,System.Xaml
$root=Split-Path -Parent $PSScriptRoot
$exe=if([IO.Path]::IsPathRooted($AssemblyPath)){$AssemblyPath}else{Join-Path $root $AssemblyPath}
[void][Reflection.Assembly]::LoadFrom($exe)
Add-Type -ReferencedAssemblies WindowsBase,PresentationCore,PresentationFramework,System.Xaml -TypeDefinition @'
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

public static class MotionTest {
    public static void Check(object view, Window win) {
        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var type = view.GetType();
        var timer = (DispatcherTimer)type.GetField("watchCursor",flags).GetValue(view);
        timer.Stop();
        var aim = (Action<Point>)Delegate.CreateDelegate(typeof(Action<Point>),view,type.GetMethod("Aim",flags));
        var angles = type.GetField("looking",flags);
        var times = new List<double>();
        var spans = new List<double>();
        var frame = new DispatcherFrame();
        var wall = Stopwatch.StartNew();
        var last = 0d;
        var largest = 0d;
        var previous = new Point();
        var renderingTime = TimeSpan.MinValue;
        EventHandler sweep = (s,e) => {
            var stamp=((RenderingEventArgs)e).RenderingTime;
            if (stamp == renderingTime) return;
            renderingTime=stamp;
            var t = wall.Elapsed.TotalSeconds;
            if(t >= 6.7) { frame.Continue=false; return; }
            var p = (Point)angles.GetValue(view);
            if(t>1 && t<5.8) {
                times.Add(1000*(t-last));
                spans.Add((p-previous).Length);
                largest=Math.Max(largest,Math.Abs(p.X));
            }
            previous=p;
            last=t;
            double phase=t*2.35;
            if(t>4) phase=4*2.35-(t-4)*2.35;
            aim(t>5.8 ? new Point(100,300) : new Point(680+890*Math.Cos(phase),300+510*Math.Sin(phase)));
        };
        var timeout=new DispatcherTimer {Interval=TimeSpan.FromSeconds(10)};
        timeout.Tick+=(s,e)=>{frame.Continue=false;};
        timeout.Start();
        CompositionTarget.Rendering+=sweep;
        try {Dispatcher.PushFrame(frame);}
        finally {CompositionTarget.Rendering-=sweep; timeout.Stop();}
        if(times.Count<15 || largest<4.8 || ((Point)angles.GetValue(view))!=new Point())
            throw new Exception("No full turn or failed to return to centre.");
        times.Sort();spans.Sort();
        Console.WriteLine("WPF tier {0} | {1} timed frames | {2:F1} compositor callbacks/s | median {3:F2}ms | p95 {4:F2}ms | max {5:F2}ms | peak step {6:F3} degrees | centred",
            RenderCapability.Tier >> 16,times.Count,times.Count/4.8,times[times.Count/2],times[(int)(.95*times.Count)],times[times.Count-1],spans[spans.Count-1]);
    }
}
'@
$app=[Windows.Application]::new()
$app.ShutdownMode='OnExplicitShutdown'
$profile=Join-Path $root 'build\motion-test-profile.json'
$pref=[Dropwave.Preferences]::new()
$pref.Housing='SoftClub'
if (!$pref.Save($profile)){throw 'Cannot prepare local profile'}
$view=[Dropwave.MainView]::new($profile)
$w=$view.Window
$w.WindowStartupLocation='Manual'
$w.Left=-3000
$w.Top=-2200
$w.ShowActivated=$false
$w.ShowInTaskbar=$false
$w.Show()
try { [MotionTest]::Check($view,$w) } finally { $w.Close() }
