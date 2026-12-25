using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Dropwave
{
    public sealed partial class MainView
    {
        bool IsWide => prefs.Housing is "Gundam" or "Pixie" or "Vortex";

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
            bool wide=IsWide;
            double width=wide ? 1360 : 736, height=wide ? 600 : 504;
            ClearClubLayout();
            var area=SystemParameters.WorkArea;
            double scale=Math.Min(1,Math.Min((area.Width-10)/width,(area.Height-10)/height));
            // Keep the player centred where it was dragged as the side controls unfold.
            double left=Window.Left+(Window.Width-width*scale)/2;
            double top=Window.Top+(Window.Height-height*scale)/2;
            foreach(var name in new[]{"Shell","Deck","SoftModel","Housing","Form","Inputs"})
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
            Show("GlassDisplay",prefs.Housing=="Vortex");
            Place("GlassDisplay",531,227,298,114);
            Show("PetDisplay",prefs.Housing=="Pixie");
            Place("PetDisplay",551,166,258,236);
            Show("MediaLabel",false);
            Show("ClipGlass",wide);
            Show("Pipes",false);
            Label("Hint").Text=wide ? "Paste a media link" : "Paste a YouTube or other media link";
            var url=Get<Border>("UrlBox");
            if(wide) url.SetResourceReference(Border.BackgroundProperty,"Glass");
            else url.Background=SkinArt.Paint("#18FFFFFF");
            // The same controls and event handlers move between the compact deck
            // and the two side panels. Switching never recreates a text field.
            if(!wide)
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
            if(wide) FitClub(); else FitPocket();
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
            if(IsWide) ArrangeClubClip(compact);
            else Place("LengthBox",452,278,161);
        }

        void ArrangeMenu(bool open)
        {
            bool wide=IsWide;
            Show("MenuBed",open);
            Show("WingBed",open&&wide);
            Show("Wordmark",!wide||!open);
            if (!wide)
            {
                Place("PageTitle",148,158);
                Place("History",open ? 480 : 446, open ? 153 : 225,117,open ? 38 : 44);
                Button("History").SetResourceReference(Control.ForegroundProperty,open ? "Ink" : "KeyText");
            }
            Label("PageTitle").SetResourceReference(TextBlock.ForegroundProperty,wide?"PlateText":"Ink");
            if(IsWide) { ArrangeClubMenu(open); return; }
            Place("WingBed",784,180,302,220);
            if(!open) return;
            Place("MenuBed",wide ? 34 : 122,wide ? 180 : 225,wide ? 302 : 492,wide ? 220 : 240);
            foreach(var name in new[]{"Gallery","ColourMenu","Options","Recents"})
                Place(name,wide ? 34 : 122,wide ? 180 : 225,wide ? 1052 : 492,wide ? 220 : 240);
            if(Element("Gallery").Visibility==Visibility.Visible)
            {
                Place("Skin"+cases[0],6,2,480,77);
                for(int i=1;i<cases.Length;i++)
                    Place("Skin"+cases[i],6+240*((i-1)%2),79+77*((i-1)/2),240,77);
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
