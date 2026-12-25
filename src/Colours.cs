using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using static System.Math;

namespace Dropwave
{
    public sealed partial class MainView
    {
        // Preserve the original preset names in existing preferences. Custom
        // colours are opaque sRGB values stored as canonical #RRGGBB strings.
        static readonly Dictionary<string,string> presets = new Dictionary<string,string> {
            ["Lime"]="#B3FF00", ["Seafoam"]="#49FFCF", ["Ice"]="#29DAFF",
            ["Violet"]="#E771FF", ["Rose"]="#FF4776", ["Amber"]="#FF8420"
        };
        static bool IsColour(string value) => value != null &&
            (presets.ContainsKey(value) || Regex.IsMatch(value,@"^#[A-Fa-f0-9]{6}\z"));
        static Color ActualColour(string value) => (Color)ColorConverter.ConvertFromString(
            presets.TryGetValue(value, out string preset) ? preset : value);
        static string HexCode(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";

        static Color Mix(Color a,Color b,double fraction)
        {
            byte Lerp(byte p,byte q) => (byte)Round(p+(q-p)*fraction);
            return Color.FromRgb(Lerp(a.R,b.R),Lerp(a.G,b.G),Lerp(a.B,b.B));
        }

        void SetPalette(string name)
        {
            if (!IsColour(name)) name = "Lime";
            prefs.Skin = name;
            Color exact = ActualColour(name);
            // Dark colours use a light typeface on the LCD. Independently
            // illuminate the text for the dark visor and recessed selectors.
            double Linear(byte b) => b<=10 ? b/3294.6 : Pow((b/255d+.055)/1.055,2.4);
            double luminance = .2126*Linear(exact.R)+.7152*Linear(exact.G)+.0722*Linear(exact.B);
            bool dark = luminance < .18;
            Color black = Colors.Black, white = Colors.White;
            Color[] custom = dark ?
                new[] { Mix(exact,white,.95), Mix(exact,black,.64), Mix(exact,black,.38),
                        Mix(exact,black,.08), Mix(exact,white,.08) } :
                new[] { Mix(exact,black,.88), Mix(exact,black,.46), Mix(exact,black,.10),
                        Mix(exact,white,.13), Mix(exact,white,.44) };
            string[] preset = name switch
            {
                "Lime" => new[] { "#142603", "#457C0A", "#82C708", "#B8F923", "#E3FF74" },
                "Ice" => new[] { "#031F35", "#11678D", "#32B7EC", "#73E7FF", "#C1F7FF" },
                "Violet" => new[] { "#2B073C", "#71339B", "#B578E4", "#E8A1FF", "#F6D6FF" },
                "Amber" => new[] { "#361304", "#AA3700", "#FF7100", "#FFAC32", "#FFE59C" },
                _ => null
            };
            var colors = preset==null ? custom : Array.ConvertAll(preset, hex => (Color)ColorConverter.ConvertFromString(hex));
            var r = Application.Current.Resources;
            r["SelectedColour"] = new SolidColorBrush(exact);
            r["KeyColor"] = exact;
            r["Ink"] = new SolidColorBrush(colors[0]);
            r["Mint"] = new SolidColorBrush(preset!=null ? colors[4] : Mix(exact,white,.57));
            r["Accent"] = new SolidColorBrush(colors[3]);
            r["VisorLight"] = new SolidColorBrush(Mix(exact,white,Max(.025,.65-luminance)));
            r["BadgeFace"] = new SolidColorBrush(dark ? colors[1] : colors[4]);
            r["TimeFocus"] = SkinArt.Paint(dark ? "#59000000" : "#74FFFFFF");
            LinearGradientBrush Gloss(params double[] stops)
            {
                var brush = new LinearGradientBrush { StartPoint = new Point(.5,0), EndPoint = new Point(.5,1) };
                for (int i=0; i<stops.Length; i+=2)
                    brush.GradientStops.Add(new GradientStop(colors[(int)stops[i+1]],stops[i]));
                brush.Freeze();
                return brush;
            }
            r["Lens"] = Gloss(0,1, .09,4, .46,3, .52,2, .82,3, 1,1);
            r["Glass"] = Gloss(0,1, .14,3, .4,4, .70,3, .92,2, 1,1);
            if (Window!=null && IsWide) SetClubLights(exact);
            if (Window!=null && !IsWide)
            {
                var glass=(Border)Get<Grid>("Screen").Children[0];
                glass.Opacity=dark ? .94 : name==(prefs.Housing=="Tidal" ? "Ice" : "Lime") ? .17 : .62;
            }

        }

        double hue, saturation, brightness;
        bool settingHex;
        TextBox hexBox;

        void SetupColours()
        {
            Button("Colours").Click += (_, __) => Page(Element("ColourMenu").IsVisible ? "Form" : "ColourMenu");
            foreach (var pair in presets)
            {
                string name = pair.Key;
                var button = new Button { Name=name, Width=30, Height=30, Style=(Style)Window.FindResource("Jewel"),
                    ToolTip=name, Background=SkinArt.Paint(pair.Value) };
                AutomationProperties.SetName(button, name);
                button.Click += (_, __) => SaveColour(name);
                Window.RegisterName(name,button);
                Get<Panel>("Swatches").Children.Add(button);
            }

            hexBox = Get<TextBox>("Hex");
            hexBox.TextChanged += (_, __) =>
            {
                if (settingHex) return;
                Label("ColourNotice").Text = "";
                var code = TypedColour();
                if(code != null) SetMixer(ActualColour(code));
            };
            Button("UseColour").Click += (_, __) => ApplyHex();
            AttachPicker("ColourField", false);
            AttachPicker("Hue", true);
            Element("Mixer").SizeChanged += (_, __) => DrawMixer();
        }

        string TypedColour()
        {
            string value=hexBox.Text.Trim().ToUpperInvariant();
            if (!value.StartsWith("#")) value="#"+value;
            return IsColour(value) ? value : null;
        }

        void ApplyHex()
        {
            var code = TypedColour();
            if (code!=null) SaveColour(code);
            else
            {
                Label("ColourNotice").Text="Use a hex code like #37B89C.";
                hexBox.Focus();
                hexBox.SelectAll();
            }
        }

        void SaveColour(string value)
        {
            if (value.StartsWith("#") && ActualColour(value)==ActualColour(prefs.Skin))
                value=prefs.Skin;
            SetPalette(value);
            prefs.Backlights[prefs.Housing] = value;
            prefs.Save(prefsPath);
            if(IsWide) { CloseLights(true); return; }
            Page("Form");
            Button("Colours").Focus();
        }

        void OpenColours()
        {
            Label("ColourNotice").Text="";
            var selected = ActualColour(prefs.Skin);
            SetMixer(selected);
            WriteHex(selected);
        }

        void WriteHex(Color value)
        {
            settingHex=true;
            hexBox.Text=HexCode(value);
            settingHex=false;
        }

        void AttachPicker(string name,bool strip)
        {
            var field=Element(name);
            var mark=Element(strip?"HueMark":"ShadeMark");
            field.GotKeyboardFocus += (_,__) => mark.Effect = new System.Windows.Media.Effects.DropShadowEffect
                { BlurRadius=7, ShadowDepth=0, Color=Colors.Cyan };
            field.LostKeyboardFocus += (_,__) => mark.Effect=null;
            void Pick(Point p)
            {
                double x=Clamp01(p.X/Max(1,field.ActualWidth));
                if (strip) hue=x;
                else { saturation=x; brightness=1-Clamp01(p.Y/Max(1,field.ActualHeight)); }
                UpdateSample();
            }
            field.SizeChanged += (_, __) => DrawMixer();
            field.MouseLeftButtonDown += (_,e) =>
            {
                e.Handled=true;
                field.Focus();
                field.CaptureMouse();
                Pick(e.GetPosition(field));
            };
            field.MouseMove += (_,e) =>
            {
                if (field.IsMouseCaptured && e.LeftButton==MouseButtonState.Pressed)
                    Pick(e.GetPosition(field));
            };
            field.MouseLeftButtonUp += (_,e) =>
            {
                if (field.IsMouseCaptured) { field.ReleaseMouseCapture(); e.Handled=true; }
            };
            field.KeyDown += (_,e) =>
            {
                int dx=e.Key==Key.Right?1:e.Key==Key.Left?-1:0;
                int dy=e.Key==Key.Up?1:e.Key==Key.Down?-1:0;
                if(dx==0 && dy==0) return;
                double step = (Keyboard.Modifiers & ModifierKeys.Shift)==0 ? .01 : .1;
                if(strip) hue=Clamp01(hue+(dx+dy)*step);
                else { saturation=Clamp01(saturation+dx*step); brightness=Clamp01(brightness+dy*step); }
                UpdateSample();
                e.Handled=true;
            };
        }

        static double Clamp01(double x) => Max(0,Min(1,x));
        void SetMixer(Color c)
        {
            double r=c.R, g=c.G, b=c.B;
            double max=Max(Max(r,g),b), min=Min(Min(r,g),b), d=max-min;
            brightness=max/255;
            saturation=max==0 ? 0 : d/max;
            if(d>0)
            {
                double sector = max==r ? (g-b)/d : max==g ? 2+(b-r)/d : 4+(r-g)/d;
                hue=(sector+6)%6/6;
            }
            DrawMixer();
            Get<Border>("Sample").Background=new SolidColorBrush(c);
        }

        Color FromHue()
        {
            double h=hue*6;
            byte x=(byte)Round(255*(1-Abs(h%2-1)));
            return (int)h switch {
                0 => Color.FromRgb(255,x,0), 1 => Color.FromRgb(x,255,0),
                2 => Color.FromRgb(0,255,x), 3 => Color.FromRgb(0,x,255),
                4 => Color.FromRgb(x,0,255), _ => Color.FromRgb(255,0,x)
            };
        }

        void UpdateSample()
        {
            var c=Mix(Colors.Black,Mix(Colors.White,FromHue(),saturation),brightness);
            Get<Border>("Sample").Background=new SolidColorBrush(c);
            WriteHex(c);
            Label("ColourNotice").Text="";
            DrawMixer();
        }

        void DrawMixer()
        {
            var field=Get<Grid>("ColourField");
            field.Background=new SolidColorBrush(FromHue());
            Canvas.SetLeft(Element("ShadeMark"),saturation*field.ActualWidth);
            Canvas.SetTop(Element("ShadeMark"),(1-brightness)*field.ActualHeight);
            Canvas.SetLeft(Element("HueMark"),hue*Element("Hue").ActualWidth);
        }
    }
}
