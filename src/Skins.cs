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
        static readonly string[] cases = { "Gundam", "Pixie", "Vortex", "Tidal", "Plum" };
        readonly Dictionary<string,ImageSource> artwork = new Dictionary<string,ImageSource>();
        Brush silver, socket;

        void SetupSkins()
        {
            silver = Brush("Chrome");
            socket = Brush("Socket");
            if (prefs.Backlights.TryGetValue("SoftClub",out var saved))
            {
                if (!prefs.Backlights.ContainsKey("Gundam")) prefs.Backlights["Gundam"]=saved;
                prefs.Backlights.Remove("SoftClub");
            }
            if (prefs.Housing=="SoftClub") prefs.Housing="Gundam";
            if (prefs.Housing=="Afterburn") prefs.Housing="Plum";
            if (Array.IndexOf(cases,prefs.Housing)<0)
            {
                prefs.Housing="Gundam";
                prefs.Skin=Backlight("Gundam");
            }
            prefs.Backlights[prefs.Housing] = prefs.Skin;
            ApplyCase(prefs.Housing);
            Button("Skins").Click += (_, __) => Page(Element("Gallery").IsVisible ? "Form" : "Gallery");
        }

        string Backlight(string name) => prefs.Backlights.TryGetValue(name, out var saved) && IsColour(saved) ? saved :
            name == "Tidal" ? "Ice" : name == "Vortex" ? "#FF4519" : name == "Pixie" ? "#C6D79A" : name == "Gundam" ? "Seafoam" : "Lime";

        ImageSource CaseImage(string name)
        {
            if (artwork.TryGetValue(name, out var cached)) return cached;
            ImageSource result = name=="Gundam" ? ClubBitmap("plate") : SeriesBitmap(name,"plate");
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
                IsWide ? SkinArt.Linear("#EFF2FF", "#FFFFFF", "#ECF0F9", "#B0BAD3", "#DFE7F5") : silver;
            resources["Socket"] = blue ? SkinArt.Linear("#001433","#012961","#124A92","#2060A1") :
                plum ? SkinArt.Linear("#170D29","#271D3E","#372A52") : socket;
            resources["KeyText"] = SkinArt.Paint(plum ? "#FCF4A6" : blue ? "#102956" : "#141A22");
            if(IsWide)
            {
                resources["Chrome"]=SkinArt.Linear("#43405D","#292744","#201D33","#252442");
                resources["PlateText"]=resources["KeyText"]=SkinArt.Paint("#F0EFFF");
                resources["Socket"]=SkinArt.Linear("#191A32","#111429","#121628");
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
                tile.Tag = IsWide && current ? "Primary" : "12";
                tile.SetResourceReference(Control.BackgroundProperty, current ? "Lens" : "Chrome");
                tile.SetResourceReference(Control.ForegroundProperty, current ? "Ink" : "KeyText");
                var row = new StackPanel { Orientation = Orientation.Horizontal };
                string title = name;
                var preview = new Image { Width = IsWide ? 69 : 96, Height = 41, Stretch = Stretch.Uniform,
                    Source = name=="Gundam" ? SoftPreview : SeriesBitmap(name,"preview") };
                RenderOptions.SetBitmapScalingMode(preview, BitmapScalingMode.HighQuality);
                row.Children.Add(preview);
                var caption = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Width = IsWide ? 67 : 85, Margin = new Thickness(5,0,0,0) };
                caption.Children.Add(new TextBlock { Text = title, FontSize = IsWide ? 13 : 14 });
                if (!IsWide)
                    caption.Children.Add(new TextBlock { Text = current ? "SELECTED" : "APPLY  ›", FontSize = 11, Opacity = .8, Margin = new Thickness(1,2,0,0) });
                else if (current)
                    caption.Children.Add(new TextBlock { Text = "Selected", FontSize = 11, Opacity = .78, Margin = new Thickness(0,1,0,0) });
                row.Children.Add(caption);
                tile.Content = row;
                tile.ToolTip = current ? title + " is selected" : "Switch to " + title;
            }
        }
    }
}
