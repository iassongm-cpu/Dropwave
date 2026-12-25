// Generate Soft Club VI's smoked display coating. The curve is the actual inner edge
// exported from the left retaining ring in Blender, reflected across the deck.
using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using static System.Math;

class ScreenGlass
{
    const string Rim="M 47.568 0.0 C 72.628 0.0 96.973 7.791 121.214 13.268 C 141.958 17.955 161.79 20.771 183.09 21.093 C 201.545 21.372 219.323 19.748 237.515 16.74 C 255.789 13.719 274.046 9.302 292.451 7.375 C 304.158 6.15 315.493 6.048 327.213 7.181 C 341.768 8.588 352.088 10.657 362.916 21.3 C 368.359 26.65 372.683 33.189 375.053 40.468 C 377.234 47.165 377.508 53.701 377.805 60.666 C 377.991 65.023 378.12 69.387 378.23 73.746 C 378.484 83.793 378.604 93.843 378.604 103.893 C 378.604 124.961 378.105 146.17 376.896 167.205 C 376.437 175.183 375.892 183.868 372.743 191.295 C 368.515 201.27 359.958 209.646 349.771 213.407 C 345.207 215.092 340.789 215.646 335.974 216.016 C 324.006 216.934 311.11 217.05 299.076 217.05 C 279.498 217.05 260.188 216.158 240.678 214.593 C 220.567 212.98 200.499 210.744 180.329 209.986 C 158.103 209.15 137.259 210.452 115.15 212.275 C 94.792 213.954 73.67 215.8 53.261 215.355 C 43.501 215.143 36.387 214.327 28.298 208.344 C 18.393 201.018 12.115 190.231 9.201 178.394 C 6.987 169.406 5.599 159.193 4.426 149.984 C 1.375 126.024 0.0 101.578 0.0 77.428 C 0.0 71.121 0.104 64.808 0.316 58.504 C 0.554 51.397 0.797 43.826 2.448 36.895 C 5.652 23.444 16.37 8.97 29.124 3.248 C 35.286 0.484 40.915 0.0 47.568 0.0 Z";
    const int Width=2720, Height=1200;
    static double Bell(double n)=>Exp(-n*n);
    static byte Byte(double n)=>(byte)Min(255,Max(0,n+.5));

    [STAThread] static void Main(string[] args)
    {
        var glass=Geometry.Parse(Rim);
        var visual=new DrawingVisual();
        using(var dc=visual.RenderOpen())
        {
            dc.PushTransform(new ScaleTransform(2,2));
            foreach(int side in new[]{1,-1})
            {
                dc.PushTransform(new MatrixTransform(side,0,0,1,side==1?83.7124:1276.2876,194.9808));
                dc.DrawGeometry(Brushes.White,null,glass);
                // Fall off into the gasket before the last highlight on the chrome.
                foreach(int width in new[]{22,14,9,6,4,3,2,1})
                    dc.DrawGeometry(null,new Pen(new SolidColorBrush(Color.FromArgb((byte)(width>4?34:95),0,0,0)),width),glass);
                dc.Pop();
            }
            dc.Pop();
        }
        var image=new RenderTargetBitmap(Width,Height,96,96,PixelFormats.Pbgra32);
        image.Render(visual);
        var bytes=new byte[Width*Height*4];
        image.CopyPixels(bytes,Width*4,0);
        for(int y=0;y<Height;y++)for(int x=0;x<Width;x++)
        {
            int k=4*(y*Width+x);
            double edge=bytes[k]/255d;
            if(edge==0) { bytes[k+3]=0; continue; }
            double u=(Min(x,Width-x-1)*.5-83.7124)/378.6038;
            double v=(y*.5-194.9808)/217.0496;
            // Transparent smoked glass. Keep the existing Blender reflections and
            // scan lines visible through a black filter, lit softly on the right.
            if(x>=Width/2) u=1-u;
            double fill=Bell((u-.83+.055*v)/.23)*Bell((v-.48)/.70);
            double shade=Bell((u-.46)/.6)*Bell((v-.61)/.77);
            bytes[k]=Byte(edge*(3+5*shade+10*fill));
            bytes[k+1]=Byte(edge*(5+6*shade+11*fill));
            bytes[k+2]=Byte(edge*(5+5*shade+3*fill));
            bytes[k+3]=Byte(174+42*(1-edge));
        }
        var png=new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(BitmapSource.Create(Width,Height,96,96,PixelFormats.Bgra32,null,bytes,Width*4)));
        using(var output=File.Create(args[0])) png.Save(output);
    }
}
