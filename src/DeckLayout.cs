using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Dropwave
{
    public sealed partial class MainView
    {
        bool IsRonin => prefs.Housing is "Ronin" or "Pixie" or "Visor" or "Vortex";

        void Place(string name, double x,double y,double w=double.NaN,double h=double.NaN)
        {
            var e=Element(name);
            Canvas.SetLeft(e,x);
            Canvas.SetTop(e,y);
            e.Width=w;
            e.Height=h;
        }

        void FitCase()
        {
            bool wide=IsRonin;
            double width=wide ? 1120 : 736, height=wide ? 540 : 504;
            var area=SystemParameters.WorkArea;
            double scale=Math.Min(1,Math.Min((area.Width-10)/width,(area.Height-10)/height));
            // Keep the player centred where it was dragged as the side controls unfold.
            double left=Window.Left+(Window.Width-width*scale)/2;
            double top=Window.Top+(Window.Height-height*scale)/2;
            foreach(var name in new[]{"Shell","Deck","Housing","Form","Inputs"})
            {
                Element(name).Width=width;
                Element(name).Height=height;
            }
            Window.Width=width*scale;
            Window.Height=height*scale;
            if (Window.IsLoaded && !double.IsNaN(left) && !double.IsNaN(top))
            {
                if(area.Contains(new Point(left+Window.Width/2,top+Window.Height/2)))
                {
                    left=Math.Max(area.Left,Math.Min(area.Right-Window.Width,left));
                    top=Math.Max(area.Top,Math.Min(area.Bottom-Window.Height,top));
                }
                Window.Left=left;
                Window.Top=top;
            }
            Show("Screen",!wide);
            Show("Display",!wide);
            Show("Visor",prefs.Housing=="Ronin");
            Show("GlassDisplay",prefs.Housing is "Visor" or "Vortex");
            Place("GlassDisplay",411,prefs.Housing=="Vortex"?197:210,298,114);
            Show("PetDisplay",prefs.Housing=="Pixie");
            Show("MediaLabel",wide);
            Show("ClipGlass",wide);
            Show("Pipes",prefs.Housing=="Original");
            Label("Hint").Text=wide ? "Paste a media link" : "Paste a YouTube or other media link";
            var url=Get<Border>("UrlBox");
            if(wide) url.SetResourceReference(Border.BackgroundProperty,"Glass");
            else url.Background=SkinArt.Paint("#18FFFFFF");
            // The same controls and event handlers move between the compact deck
            // and the two side panels. Switching never recreates a text field.
            if(wide)
            {
                Place("Personalise",35,134);
                Place("Wordmark",145,140,185,20);
                Place("Minimize",1014,136,34,29);
                Place("Close",1051,136,34,29);
                Place("UrlBox",34,207,302,43);
                Place("ModeRow",34,264,302,44);
                Place("FormatBox",34,322,110);
                Place("QualityBox",153,322,183);
                Place("Settings",908,132,41,37);
                Place("FolderBox",784,261,302);
                Place("Download",784,335,302,54);
                Place("ClipPanel",787,219,295,44);
                foreach(var name in new[]{"Busy","Result","Error"}) Place(name,784,330,302,66);
            }
            else
            {
                Place("Personalise",120,20);
                Place("Wordmark",275,23,186,20);
                Place("Minimize",546,22,34,29);
                Place("Close",583,22,34,29);
                Place("UrlBox",138,151,460,41);
                Place("ModeRow",122,225,302,44);
                Place("FormatBox",123,278,118);
                Place("QualityBox",252,278,189);
                Place("Settings",568,225,46,44);
                Place("FolderBox",123,344,490);
                Place("Download",208,411,320,53);
                Place("ClipPanel",293,100,295,44);
                foreach(var name in new[]{"Busy","Result","Error"}) Place(name,124,408,488,60);
            }
            Label("Message").FontSize=wide ? 12 : 13;
            Label("Saved").FontSize=wide ? 11 : 14;
            Label("Detail").FontSize=wide ? 11 : 12;
            Label("Stage").FontSize=wide ? 12 : 13;
            Label("Location").FontSize=wide ? 13 : 15;
            SetFolder();
            ArrangeClip(wide && length!=null && IsClip && activeState!="Busy");
            ArrangeMenu(false);
            if(length!=null) UpdateLength();
        }

        void ArrangeClip(bool compact)
        {
            Get<StackPanel>("LengthBox").Orientation=compact ? Orientation.Horizontal : Orientation.Vertical;
            var heading=Element("LengthHeading");
            heading.Width=compact ? 130 : double.NaN;
            heading.VerticalAlignment=VerticalAlignment.Center;
            heading.Margin=compact ? new Thickness(5,0,6,0) : new Thickness(5,0,5,3);
            Element("Length").Width=compact ? 161 : double.NaN;
            if(IsRonin)
            {
                Place("LengthBox",784,compact ? 176 : 190,302);
                Place("FolderBox",784,compact ? 267 : 261,302);
            }
            else Place("LengthBox",452,278,161);
        }

        void ArrangeMenu(bool open)
        {
            bool wide=IsRonin;
            Show("MenuBed",open);
            Show("WingBed",open&&wide);
            Show("Wordmark",!wide||!open);
            if (wide)
            {
                Place("PageTitle",116,139,222);
                Place("History",784,132,117,37);
            }
            else
            {
                Place("PageTitle",148,158);
                Place("History",open ? 480 : 446, open ? 153 : 225,117,open ? 38 : 44);
            }
            Label("PageTitle").SetResourceReference(TextBlock.ForegroundProperty,wide?"PlateText":"Ink");
            if(!open) return;
            Place("MenuBed",wide ? 34 : 122,wide ? 180 : 225,wide ? 302 : 492,wide ? 220 : 240);
            foreach(var name in new[]{"Gallery","ColourMenu","Options","Recents"})
                Place(name,wide ? 34 : 122,wide ? 180 : 225,wide ? 1052 : 492,wide ? 220 : 240);
            if(Element("Gallery").Visibility==Visibility.Visible)
            {
                for(int i=0;i<cases.Length;i++)
                {
                    bool variant=cases[i] is "Ronin" or "Visor";
                    int slot=cases[i]=="Visor"?3:i;
                    double w=wide?292:240;
                    double x=(wide?5:6)+(wide?750:240)*(slot%2);
                    double y=4+(wide?70:77)*(slot/2);
                    if(variant) w/=2;
                    Place("Skin"+cases[i],x+(cases[i]=="Visor"?w:0),y,w,wide?70:77);
                }
            }
            Place("Mixer",wide ? 17 : 18,wide ? 16 : 25,wide ? 268 : 252,188);
            Place("ColourValues",wide ? 784 : 286,wide ? 13 : 23,wide ? 234 : 190);
            Place("Toggles",wide ? 16 : 18,wide ? 11 : 5,wide ? 270 : 456);
            foreach(var name in new[]{"AutoReveal","Remember"}) Element(name).Height=wide ? 98 : 58;
            Place("EngineBox",wide ? 768 : 18,wide ? 24 : 135,wide ? 266 : 456);
            Button("Update").Margin=wide ? new Thickness(0,110,0,0) : new Thickness();
            Button("Update").HorizontalAlignment=wide ? HorizontalAlignment.Stretch : HorizontalAlignment.Right;
            Place("HistoryCount",wide ? 21 : 16,wide ? 22 : 19);
            Place("Forget",wide ? 82 : 356,wide ? 161 : 9,wide ? 138 : 120,36);
            Show("ArchiveMark",wide);
            Place("ArchiveMark",21,51,260);
            Place("HistoryScroll",wide ? 763 : 16,wide ? 10 : 49,wide ? 278 : 465,wide ? 200 : 181);
            Place("Empty",wide ? 801 : 146,wide ? 78 : 94,200);
        }
    }
}
