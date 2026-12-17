using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using static System.Math;

namespace Dropwave
{
    public sealed partial class MainView
    {
        readonly DispatcherTimer beat = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(96) };
        double phase;
        int previewTicks;
        string glyph;
        string activeState = "Download";

        void SetupDeck()
        {
            SetupSkins();
            SetupColours();
            foreach (var x in new[] {108,628})
                for (int k = 0; k < 3; k++)
                {
                    var lamp = new Border { Width = 3, Height = 17, CornerRadius = new CornerRadius(1.5),
                        BorderThickness = new Thickness(.55) };
                    lamp.SetResourceReference(Border.BackgroundProperty, "Lens");
                    lamp.SetResourceReference(Border.BorderBrushProperty, "Mint");
                    Canvas.SetLeft(lamp, x-1.5);
                    Canvas.SetTop(lamp, 302.5+26*k);
                    Get<Canvas>("Pipes").Children.Add(lamp);
                }
            // Move the shaped window by its shell or its display. Controls
            // continue to own the mouse, including text selection and menus.
            Window.MouseLeftButtonDown += (_, e) =>
            {
                for (DependencyObject c = e.OriginalSource as Visual; c != null; c = VisualTreeHelper.GetParent(c))
                    if (c is ButtonBase || c is TextBoxBase || c is ComboBox || c is ScrollBar) return;
                if (e.ButtonState == MouseButtonState.Pressed) Window.DragMove();
            };
            Get<Path>("SpectrumGrid").Data = Matrix.Spectrum(0,true);
            DrawMeter(0);
            Button("Meter").Click += ToggleMeter;
            Button("GlassDisplay").Click += ToggleMeter;
            Button("PetDisplay").Click += (_,__) => { previewTicks=34; DrawMeter(2); beat.Start(); };
            Button("Visor").Click += ToggleMeter;
            void ToggleMeter(object sender, RoutedEventArgs e)
            {
                prefs.ShowWave = !prefs.ShowWave;
                prefs.Save(prefsPath);
                DrawMeter(0);
                if (SystemParameters.ClientAreaAnimation && activeState != "Busy")
                {
                    previewTicks = 24;
                    beat.Start();
                }
            }
            beat.Tick += (_, __) =>
            {
                if (Window.WindowState == WindowState.Minimized) return;
                if (activeState != "Busy" && --previewTicks <= 0)
                {
                    beat.Stop();
                    DrawMeter(0);
                    return;
                }
                phase += .34;
                DrawMeter(phase);
            };
            Window.Closed += (_, __) => beat.Stop();
        }

        void DrawMeter(double time)
        {
            if(prefs.Housing=="Pixie") { DrawPet(time); return; }
            if(prefs.Housing=="Ronin")
            {
                var segments = Matrix.EyeMeter(time, prefs.ShowWave);
                foreach(var display in eyePixels) display.Data=segments;
                return;
            }
            Get<Path>("Spectrum").Data = prefs.ShowWave ? Matrix.Wave(time) : Matrix.Spectrum(time);
        }

        void SetDisplay(string state)
        {
            if (format.SelectedIndex < 0 || quality.SelectedIndex < 0) return;
            string ext = ((string)format.SelectedItem).ToUpperInvariant();
            if (ext != glyph)
            {
                glyph = ext;
                Get<Path>("Readout").Data = Matrix.Letters(ext);
            }
            string value = CurrentQuality().ToUpperInvariant();
            Label("DisplayQuality").Text = value == "BEST" ? (prefs.IsVideo ? "BEST" : "LOSSLESS") :
                (prefs.IsVideo ? "MAX " : "") + value;
            Label("DisplayMode").Text = prefs.IsVideo ? "VIDEO" : "AUDIO";
            Label("DisplayStatus").Text = state switch
            {
                "Busy" => "WORKING", "Error" => errorTitle, "Result" => "SAVED",
                _ when string.IsNullOrWhiteSpace(link.Text) => "READY",
                _ when durationLookup != null => "READING LINK",
                _ => sourceFound ? "LINK LOADED" : "CHECK LINK"
            };
            if (state == "Busy" && SystemParameters.ClientAreaAnimation) beat.Start();
            else if (activeState == "Busy")
            {
                beat.Stop();
                DrawMeter(0);
            }
            activeState = state;
        }
    }

    static class Matrix
    {
        // Original 5 x 7 LCD alphabet. Only the format codes use large cells.
        static readonly Dictionary<char,string> glyphs = new Dictionary<char,string> {
            ['M']="7F 02 0C 02 7F",
            ['P']="7F 09 09 09 06", ['3']="22 41 49 49 36", ['4']="18 14 12 7F 10",
            ['A']="7E 09 09 09 7E", ['W']="7F 20 18 20 7F", ['V']="1F 20 40 20 1F",
            ['F']="7F 09 09 09 01", ['L']="7F 40 40 40 40", ['C']="3E 41 41 41 22",
            ['O']="3E 41 41 41 3E", ['U']="3F 40 40 40 3F", ['S']="46 49 49 49 31",
            ['K']="7F 08 14 22 41", ['E']="7F 49 49 49 41", ['B']="7F 49 49 49 36"
        };
        public static Geometry Letters(string value)
        {
            var shape = new StreamGeometry();
            using (var path=shape.Open())
            {
                int px=0;
                foreach (var ch in value)
                {
                    foreach (var col in glyphs[ch].Split(' '))
                    {
                        int mask=Convert.ToInt32(col,16);
                        for(int y=0;y<7;y++) if ((mask & (1<<y)) != 0)
                            Block(path, px*6, y*5, 5.3, 4.4);
                        px++;
                    }
                    px++;
                }
            }
            shape.Freeze();
            return shape;
        }

        static readonly int[] baseLevels = {
            4,6,8,7,5,4,7,9,10,8,6,5,4,5,4,2,3,5,6,4,3,2,3,4,3,
            2,3,4,6,8,7,6,7,5,4,3,4,5,6,4,3,4,2,3,2,1,2,3,1
        };
        public static Geometry Spectrum(double t, bool grid=false)
        {
            var shape = new StreamGeometry();
            using (var path=shape.Open())
            {
                for(int x=0;x<baseLevels.Length;x++)
                {
                    double level=baseLevels[x];
                    if(t>0) level=Max(1,Min(10,level*(.87+.39*Sin(.47*x+t)) + 1.75*Sin(t*1.8-.25*x)+1.35*Sin(x*2.8+t)));
                    int count=grid ? 11 : (int)Round(level);
                    for(int y=0;y<count;y++) Block(path,6*x,41-4*y,5,3);
                    if (!grid && count<10 && x%5!=2) Block(path,6*x,41-4*(count+1),5,1.4);
                }
            }
            shape.Freeze();
            return shape;
        }
        public static Geometry Wave(double t)
        {
            var shape = new StreamGeometry();
            using (var path = shape.Open())
            {
                for (int x = 0; x < 98; x++)
                {
                    double h = 2 + 19*Abs(Sin(.131*x+t*.5)*Cos(.047*x-t*.61)*(.78+.22*Cos(2.3*x+t)));
                    Block(path,3*x,22-h,2,2*h);
                }
            }
            shape.Freeze();
            return shape;
        }
        public static Geometry EyeMeter(double t, bool wave)
        {
            var shape=new StreamGeometry();
            using(var path=shape.Open())
            {
                // Follow the sloping brow and the lower rim without cutting
                // off the tallest columns at either end of the display.
                int columns=wave?42:23;
                for(int i=0;i<columns;i++)
                {
                    double x=20+i*110d/columns, top=74+(x-10)*44/128;
                    double bottom=(x<49?101+(x-14)*26/35:127+(x-49)*7/83)-5;
                    double h=bottom-top;
                    if(wave)
                    {
                        double half=h*(.045+.43*Abs(Sin(.28*i+.5*t)*Cos(.07*i-t*.7)));
                        Block(path,x,(bottom+top)*.5-half,1.8,2*half);
                    }
                    else
                    {
                        double level=baseLevels[i]+(t==0?0:1.75*Sin(t*1.8-.25*i)+1.35*Sin(i*2.8+t));
                        int count=Max(1,(int)Round(h/3.5*Min(1,level/9+.07)));
                        for(int j=0;j<count;j++) Block(path,x,bottom-j*3.5-2.4,3.7,2.4);
                        if(count>2 && i%4!=0) Block(path,x,bottom-count*3.5-2.4,3.7,1);
                    }
                }
            }
            shape.Freeze();
            return shape;
        }
        static void Block(StreamGeometryContext p,double x,double y,double w,double h)
        {
            p.BeginFigure(new Point(x,y),true,true);
            p.LineTo(new Point(x+w,y),false,false);
            p.LineTo(new Point(x+w,y+h),false,false);
            p.LineTo(new Point(x,y+h),false,false);
        }
    }
}
