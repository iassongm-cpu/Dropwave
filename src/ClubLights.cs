using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Dropwave
{
    // The Blender exports contain the mint light, its bloom, and its reflections
    // in the UV textures. Keep the original samples so changing hue is reversible.
    sealed class ClubLightMap
    {
        readonly struct Sample
        {
            public readonly int Offset, Pixel;
            public readonly double Weight;
            public Sample(int offset,int pixel,double weight)
            {
                Offset=offset;
                Pixel=pixel;
                Weight=weight;
            }
        }

        static double Ramp(double lo,double hi,double x)
        {
            double t=Math.Max(0,Math.Min(1,(x-lo)/(hi-lo)));
            return t*t*(3-2*t);
        }

        public readonly WriteableBitmap Texture;
        readonly List<Sample> samples=new();
        readonly string housing;
        Color? current;

        // Premultiplied black glass over the original lens. The underlying
        // reflection and scanlines still show through the filter.
        static int Coat(int pixel,int glass)
        {
            int through=255-(int)((uint)glass>>24);
            int Channel(int shift)
            {
                int value=(pixel>>shift)&255, tint=(glass>>shift)&255;
                return (tint+(value*through+127)/255)<<shift;
            }
            return (pixel&unchecked((int)0xff000000))|Channel(16)|Channel(8)|Channel(0);
        }

        public ClubLightMap(BitmapSource source, BitmapSource glass=null,string skin="Gundam")
        {
            housing=skin;
            // Use straight alpha to keep the fine edges of the static fallback.
            Texture=new WriteableBitmap(source.Format==PixelFormats.Bgra32 ? source :
                new FormatConvertedBitmap(source,PixelFormats.Bgra32,null,0));
            int width=Texture.PixelWidth;
            var row=new int[width];
            var coating=new int[width];
            if(glass!=null)
            {
                if(glass.PixelWidth!=width)
                {
                    double ratio=width/(double)glass.PixelWidth;
                    glass=new TransformedBitmap(glass,new ScaleTransform(ratio,ratio));
                }
                glass=new FormatConvertedBitmap(glass,PixelFormats.Pbgra32,null,0);
            }
            Texture.Lock();
            try
            {
                for(int y=0;y<Texture.PixelHeight;y++)
                {
                    int start=y*Texture.BackBufferStride;
                    Marshal.Copy(Texture.BackBuffer+start,row,0,width);
                    if(glass!=null)
                    {
                        glass.CopyPixels(new Int32Rect(0,y,width,1),coating,width*4,0);
                        for(int x=0;x<width;x++)
                            if(coating[x]!=0) row[x]=Coat(row[x],coating[x]);
                        Marshal.Copy(row,0,Texture.BackBuffer+start,width);
                    }
                    for(int x=0;x<width;x++)
                    {
                        int pixel=row[x];
                        int r=(pixel>>16)&255, g=(pixel>>8)&255, b=pixel&255;
                        // Pixie's moulded turquoise casing is coloured resin.
                        // Only the two top light pipes and their bloom follow the preset.
                        if(skin=="Pixie" && (y<319 || y>353 || Math.Abs(Math.Abs(x-1360)-806)>90)) continue;
                        if(skin=="Vortex")
                        {
                            // The red key inserts are fixed pigment. Only the LEDs change hue.
                            if (y>=880 && y<1005 && (x<900 || x>1800)) continue;
                            double weightHot=Ramp(50,130,r-g)*Ramp(134,213,r);
                            if(weightHot>0) samples.Add(new Sample(start+x*4,pixel,weightHot));
                            continue;
                        }
                        if(g-r<=2 || b<=r || (pixel>>24)==0) continue;
                        double ratio=(b-r)/(double)(g-r);
                        // Keep the smoked screen, keys and neutral chrome out of the tint.
                        double weight=Ramp(44,70,Math.Max(g,b))*Ramp(2,24,g-r)*Ramp(.22,.62,ratio)*(1-Ramp(1,1.48,ratio));
                        if(weight>0) samples.Add(new Sample(start+x*4,pixel,weight));
                    }
                }
                if(glass!=null) Texture.AddDirtyRect(new Int32Rect(0,0,width,Texture.PixelHeight));
            }
            finally { Texture.Unlock(); }
        }

        // Only a preset change touches the pixels. Tilting uses the same geometry,
        // UVs and material, with no CPU colour work on animation frames.
        public void Set(Color colour)
        {
            if(current==colour) return;
            bool original=housing=="Vortex" ? colour==Color.FromRgb(255,69,25) :
                housing=="Pixie" ? false : colour==Color.FromRgb(73,255,207) || colour==Color.FromRgb(153,251,228);
            if(original && current==null) { current=colour; return; }
            int lo=Math.Min(colour.R,Math.Min(colour.G,colour.B));
            int hi=Math.Max(colour.R,Math.Max(colour.G,colour.B));
            double Unit(byte channel)=>hi==lo ? 1 : (channel-lo)/(double)(hi-lo);
            double lift=.10*(1-Unit(colour.G));
            double Hue(byte channel)=>lift+(1-lift)*Unit(channel);
            double red=Hue(colour.R),green=Hue(colour.G),blue=Hue(colour.B);
            Texture.Lock();
            try
            {
                foreach(var sample in samples)
                {
                    int pixel=sample.Pixel;
                    if(!original)
                    {
                        int r=(pixel>>16)&255, g=(pixel>>8)&255, b=pixel&255;
                        int baseTone=Math.Min(r,Math.Min(g,b));
                        int chroma=Math.Max(r,Math.Max(g,b))-baseTone;
                        int Channel(int v,double hue)=>(int)(v+sample.Weight*(baseTone+chroma*hue-v)+.5);
                        pixel=(pixel & unchecked((int)0xff000000)) |
                              (Channel(r,red)<<16) | (Channel(g,green)<<8) | Channel(b,blue);
                    }
                    Marshal.WriteInt32(Texture.BackBuffer,sample.Offset,pixel);
                }
                Texture.AddDirtyRect(new Int32Rect(0,0,Texture.PixelWidth,Texture.PixelHeight));
                current=colour;
            }
            finally { Texture.Unlock(); }
        }
    }

    public sealed partial class MainView
    {
        readonly List<ClubLightMap> clubLights=new();
        ClubLightMap previewLights;
        bool lightsOpen;

        void ToggleLights()
        {
            if(lightsOpen) { CloseLights(true); return; }
            ClosePicker(false);
            var options=Get<UniformGrid>("LightOptions");
            if(options.Children.Count==0)
            {
                foreach(var pair in presets)
                {
                    string name=pair.Key;
                    var choice=new RadioButton {
                        Name="Light"+name, GroupName="ClubLights", Content=name,
                        Background=SkinArt.Paint(pair.Value), Cursor=Cursors.Hand,
                        FontFamily=new FontFamily("Segoe UI"), FontSize=15, FontWeight=FontWeights.SemiBold,
                        Template=(ControlTemplate)Window.FindResource("LightChoice"),
                        FocusVisualStyle=(Style)Window.FindResource("ClubNav")
                    };
                    choice.SetResourceReference(Control.ForegroundProperty,"PlateText");
                    Window.RegisterName(choice.Name,choice);
                    AutomationProperties.SetName(choice,name);
                    choice.MouseEnter+=(_,__)=>ReflectKey(choice,true);
                    choice.MouseLeave+=(_,__)=>ReflectKey(choice,false);
                    choice.Click+=(_,__)=>SaveColour(name);
                    options.Children.Add(choice);
                }
            }
            RadioButton active=null;
            foreach(RadioButton choice in options.Children)
            {
                bool selected=ActualColour((string)choice.Content)==ActualColour(prefs.Skin);
                choice.IsChecked=selected;
                if(selected) active=choice;
            }
            // The palette shares this glass with the link and selectors.
            // Clear their ink before drawing the translucent menu.
            lightsOpen=true;
            SetBehindLights(0);
            var menu=Element("LightMenu");
            Show("LightMenu",true);
            var slide=new TranslateTransform(0,-5);
            menu.RenderTransform=slide;
            Move(slide,TranslateTransform.YProperty,0,SwitchTime);
            Fade(menu,0,0);
            Fade(menu,1,Feedback);
            (active??(RadioButton)options.Children[0]).Focus();
        }

        void SetBehindLights(double opacity)
        {
            foreach(var name in new[]{"UrlBox","ClubDocks","FormatBox","QualityBox"})
                Fade(Element(name),opacity,0);
            // Options, history and the skin gallery span both screens. Keep
            // the right-hand half in place when opening lights from those pages.
            foreach(var name in new[]{"Gallery","Options","Recents"})
                Element(name).Clip=opacity==0?new RectangleGeometry(new Rect(750,-10,400,145)):null;
        }

        void CloseLights(bool restoreFocus=false)
        {
            if(!lightsOpen) return;
            lightsOpen=false;
            Show("LightMenu",false);
            SetBehindLights(1);
            if(restoreFocus) Button("Colours").Focus();
        }

        bool LightKey(Key key)
        {
            if(key==Key.Escape) { CloseLights(true);return true; }
            var items=Get<UniformGrid>("LightOptions").Children;
            int i=Math.Max(0,items.IndexOf(Keyboard.FocusedElement as UIElement));
            switch(key)
            {
                case Key.Enter:case Key.Space:SaveColour((string)((RadioButton)items[i]).Content);return true;
                case Key.Left:i--;break;
                case Key.Right:i++;break;
                case Key.Up:i-=2;break;
                case Key.Down:i+=2;break;
                case Key.Home:i=0;break;
                case Key.End:i=items.Count-1;break;
                case Key.Tab:i+=Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)?-1:1;break;
                default:return false;
            }
            items[(i+items.Count)%items.Count].Focus();
            return true;
        }

        ImageSource SoftPreview
        {
            get
            {
                previewLights ??= new ClubLightMap(ClubBitmap("preview"),ClubBitmap("glass"));
                previewLights.Set(ActualColour(Backlight("Gundam")));
                return previewLights.Texture;
            }
        }

        ImageSource LightTexture(string asset)
        {
            var map=new ClubLightMap(ClubBitmap(asset),asset is "plate" or "wings-atlas" ? ClubBitmap("glass") : null);
            map.Set(ActualColour(prefs.Skin));
            clubLights.Add(map);
            return map.Texture;
        }

        void SetClubLights(Color colour)
        {
            foreach(var map in clubLights) map.Set(colour);
            if(IsGundam) previewLights?.Set(colour);
        }
    }
}
