using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Dropwave
{
    public sealed partial class MainView
    {
        static readonly string[] cases = { "Original", "Tidal", "Plum", "Ronin", "Pixie", "Vortex", "Visor" };
        readonly Dictionary<string,ImageSource> artwork = new Dictionary<string,ImageSource>();
        Brush silver, socket;

        void SetupSkins()
        {
            silver = Brush("Chrome");
            socket = Brush("Socket");
            // Keep custom backlights from the retired casing.
            if (prefs.Housing == "Afterburn")
            {
                prefs.Housing = "Plum";
                if (prefs.Skin == "Amber") prefs.Skin="Lime";
            }
            if (Array.IndexOf(cases, prefs.Housing) < 0) prefs.Housing = "Original";
            prefs.Backlights[prefs.Housing] = prefs.Skin;
            ApplyCase(prefs.Housing);
            Button("Skins").Click += (_, __) => Page(Element("Gallery").IsVisible ? "Form" : "Gallery");
        }

        string Backlight(string name) => prefs.Backlights.TryGetValue(name, out var saved) && IsColour(saved) ? saved :
            name == "Tidal" ? "Ice" : name == "Vortex" ? "#FF4519" : name == "Pixie" ? "#C6D79A" : name == "Visor" || name == "Ronin" ? "Seafoam" : "Lime";

        ImageSource CaseImage(string name)
        {
            if (artwork.TryGetValue(name, out var cached)) return cached;
            ImageSource result;
            if (name == "Original")
            {
                using var stream = typeof(MainView).Assembly.GetManifestResourceStream("Housing.png");
                var bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.StreamSource = stream;
                bitmap.EndInit();
                bitmap.Freeze();
                result = bitmap;
            }
            else result = name switch { "Visor" => VisorShell.Create(), "Pixie" => SkinArt.Wings(true), "Vortex" => SkinArt.Wings(false), "Ronin" => Ronin.Create(), "Plum" => Plum.Create(), _ => SkinArt.Create() };
            artwork[name] = result;
            return result;
        }

        void ApplyCase(string name)
        {
            prefs.Housing = name;
            bool plum = name == "Plum", blue = name == "Tidal";
            Get<Image>("Housing").Source = CaseImage(name);
            var resources = Application.Current.Resources;
            resources["PlateText"] = SkinArt.Paint(plum ? "#FFF6B5" : blue ? "#122E58" : "#282D34");
            resources["Engraving"] = SkinArt.Paint(plum ? "#FFF7B2" : blue ? "#EFFCFF" : "#222832");
            resources["ReliefLight"] = plum ? Color.FromRgb(31,9,72) : Colors.White;
            resources["LogoShadow"] = plum || blue ? Color.FromRgb(0,16,42) : Colors.White;
            resources["Chrome"] = blue ? SkinArt.Linear("#82AEE0", "#FFFFFF", "#C9E6FF", "#96BFEA", "#EAF8FF", "#5284BB") :
                plum ? SkinArt.Linear("#756390", "#504366", "#312945", "#241938", "#46385E", "#2B203E") :
                IsRonin ? SkinArt.Linear("#EFF2FF", "#FFFFFF", "#ECF0F9", "#B0BAD3", "#DFE7F5") : silver;
            resources["Socket"] = blue ? SkinArt.Linear("#001433","#012961","#124A92","#2060A1") :
                plum ? SkinArt.Linear("#170D29","#271D3E","#372A52") : socket;
            resources["KeyText"] = SkinArt.Paint(plum ? "#FCF4A6" : blue ? "#102956" : "#141A22");
            if(name=="Vortex")
            {
                resources["PlateText"]=resources["Engraving"]=resources["KeyText"]=SkinArt.Paint("#FFF2E8");
                resources["LogoShadow"]=resources["ReliefLight"]=Colors.Black;
                resources["Chrome"]=SkinArt.Linear("#78787C","#39393E","#17171B","#29292E","#48484F");
            }
            SetPalette(Backlight(name));
            DrawMeter(0);
            FitCase();
        }

        void ShowGallery()
        {
            var tiles = Get<Panel>("SkinTiles");
            if (tiles.Children.Count == 0)
            {
                foreach (string name in cases)
                {
                    var button = new Button { Name = "Skin" + name, Margin = new Thickness(3), Tag = "12", Padding = new Thickness(0) };
                    Window.RegisterName(button.Name, button);
                    AutomationProperties.SetName(button, name + " skin");
                    button.Click += (_, __) =>
                    {
                        Page("Form");
                        ApplyCase(name);
                        prefs.Save(prefsPath);
                        Button("Skins").Focus();
                    };
                    tiles.Children.Add(button);
                }
            }
            foreach (string name in cases)
            {
                bool current = prefs.Housing == name;
                var tile = Button("Skin" + name);
                tile.SetResourceReference(Control.BackgroundProperty, current ? "Lens" : "Chrome");
                tile.SetResourceReference(Control.ForegroundProperty, current ? "Ink" : "KeyText");
                var row = new StackPanel { Orientation = Orientation.Horizontal };
                bool version=name=="Visor" || name=="Ronin";
                var preview = new Image { Width = version ? (IsRonin?78:56) : (IsRonin?130:104), Height = version?38:54, Stretch = Stretch.Uniform,
                    Source = SkinArt.Preview(CaseImage(name), name, ActualColour(Backlight(name))) };
                RenderOptions.SetBitmapScalingMode(preview, BitmapScalingMode.HighQuality);
                row.Children.Add(preview);
                var caption = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Width = version ? 42 : 86, Margin = new Thickness(3,0,0,0) };
                caption.Children.Add(new TextBlock { Text = version ? "Ronin" : name, FontSize = version?12:15 });
                caption.Children.Add(new TextBlock { Text = version ? (name=="Visor"?"V2":"V3")+(current?" ✓":"") : current ? "SELECTED" : "APPLY  ›", FontSize = 11,
                    Opacity = .8, Margin = new Thickness(1,5,0,0) });
                row.Children.Add(caption);
                tile.Content = row;
                tile.ToolTip = version ? (name=="Visor"?"Ronin V2 · Glass visor":"Ronin V3 · Twin eyes") : current ? name + " is selected" : "Switch to " + name;
            }
        }
    }
}
