using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using static System.Math;

namespace Dropwave
{
    // A smoke-tinted polycarbonate shell. The two rounded contours share
    // the same studio lighting, but the inner lip slopes back into the display.
    internal static class Plum
    {
        const int W = 1472, H = 1008;
        // Most pixels are far outside each narrow band of reflected light.
        static double G(double x) => Abs(x)>3.1 ? 0 : Exp(-x*x);
        static double Sat(double v) => Max(0, Min(1, v));
        static uint Channel(double v) => (uint)Max(0, Min(255, v));

        static double Contour(double x, double y, double w, double h, double r, out double light)
        {
            double a = Abs(x) - w + r, b = Abs(y) - h + r;
            double nx = Max(0,a), ny = Max(0,b);
            double len = Sqrt(nx*nx + ny*ny);
            if (len > 0)
                light = -(.85*Sign(x)*nx + .66*Sign(y)*ny)/len;
            else light = a > b ? -.85*Sign(x) : -.66*Sign(y);
            return len + Min(0,Max(a,b)) - r;
        }

        static BitmapSource Mould()
        {
            var pixels = new uint[W*H];
            Parallel.For(0,H,j=>ShadeRow(pixels,j));
            return BitmapSource.Create(W,H,192,192,PixelFormats.Bgra32,null,pixels,4*W);
        }

        static void ShadeRow(uint[] pixels, int j)
        {
            var grain = new Random(521+761*j);
            for (int i=150;i<1322;i++)
            {
                double x = i*.5+.25, y = j*.5+.25;
                double d = -Contour(x-368,y-251.5,292,244.5,51,out double l);
                if (d < -.25) continue;

                // Dim through the centre, saturated where the material is thicker.
                double purple = 87 + 10*(1-y/504) - 13*x/736 + 3*Sin((y+x*.33)/62);
                double saturation = 1;
                double shine = 0;
                if (d < 44)
                {
                    saturation += .32*G((d-11)/15);
                    purple += (l*29-21)*G((d-10)/11) - 28*G(d/1.7);
                    purple -= 12*G((d-20)/4);
                    double strip = .5+.5*G((y-127)/223);
                    shine = (58+32*l)*G((d-1.1)/.83)
                        + Max(0,l)*strip*(102*G((d-8)/2.45) + 34*G((d-9)/6))
                        + 20*G((d-22)/1.4)*Max(0,l)
                        + Max(0,-l)*26*G((d-4.1)/2.4);
                }

                // Broader sidewalls refract the inset screen. Three small
                // reflections sit inside the clear rim above the charcoal seal.
                if (y<233)
                {
                    double b = Contour((x-368)*.965,y-136.5,237.4,68.5,32,out double n);
                    if (b < 28 && b > -2)
                    {
                        double lip = Sat(n+.25);
                        purple -= 37*G((b-16)/7) + 24*G((b-17)/2.6);
                        purple += 16*n*G((b-15)/6);
                        shine += (17+122*lip)*G((b-20)/2.0) + 13*G((b-21)/3.7);
                        if (b < 13)
                        {
                            purple = 85 + n*10 + 13*G((b-9)/5) - 23*G((b-4)/2);
                            saturation = .81;
                            shine = (44+29*lip)*G((b-11)/2.1) + 19*G((b-7)/.8)
                                + (31-21*n)*G((b-4)/.47);
                        }
                        if (b < 1.6) { purple=23; saturation=.26; shine=0; }
                    }
                }
                double v = purple + shine + (grain.NextDouble()-.5)*3.6;
                pixels[j*W+i] = Channel(255*Sat((d+.25)*2))<<24 | Channel(v+3*saturation)<<16 |
                    Channel(v-17*saturation+shine*.08)<<8 | Channel(v+44*saturation+shine*.12);
            }
        }

        internal static ImageSource Create()
        {
            var visual = new DrawingVisual();
            using (var dc=visual.RenderOpen())
            {
                Color C(string hex) => (Color)ColorConverter.ConvertFromString("#"+hex);
                Brush B(string h) => new SolidColorBrush(C(h));
                Brush Line(string a,string b,bool across=false) =>
                    new LinearGradientBrush(C(a),C(b),across?0:90);
                void Plate(double x,double y,double w,double h,double r,Brush b) =>
                    dc.DrawRoundedRectangle(b,null,new Rect(x,y,w,h),r,r);
                void Spot(double x,double y,double w,double h,string color) =>
                    dc.DrawEllipse(new RadialGradientBrush(C(color),C("00A353FF")),null,new Point(x,y),w,h);
                void Circle(double x,double y,double r,Brush b) =>
                    dc.DrawEllipse(b,null,new Point(x,y),r,r);

                // A small ribbed moulding is visible through the right-hand seam.
                Plate(646,212,25,89,12,Line("271741","8362AA",true));
                Plate(654,222,19,69,5,Line("180A2E","4D3465"));
                Plate(652,234,20,45,3,Line("2D1838","120627",true));
                for (int k=0;k<8;k++)
                    Plate(654,237+5*k,18,3.5,1,Line("B6A2CD","443A5B"));

                dc.DrawImage(Mould(),new Rect(0,0,736,504));
                dc.PushClip(new RectangleGeometry(new Rect(76,7,584,489),51,51));

                // Resin catches light along the two shallow gates used in casting.
                foreach (int x in new[] { 158, 264 })
                {
                    Spot(x,16,50,12,"66D787FF");
                    Plate(x-27,8,54,12,3,Line("52BE76FF","2CDA9BFE"));
                    Plate(x-26,9,52,1,1,B("52F5D0FF"));
                }
                Spot(103,39,20,25,"7CFFF0FF");
                Spot(573,12,86,4,"48DFCAFF");
                Spot(650,436,13,76,"377144D4");
                Spot(115,63,17,18,"55FFF1FF");
                Spot(400,56,182,5,"44BE97FF");
                dc.DrawRoundedRectangle(null,new Pen(Line("7021153E","659975C6"),.9),
                    new Rect(116,62,504,149),38,38);
                dc.DrawRoundedRectangle(null,new Pen(Line("88C0ABEB","6844326C"),.85),
                    new Rect(117,63,502,147),37,37);

                // The PCB sits under the smoky face. Keep its edge traces
                // low contrast so labels and controls stay legible.
                foreach (int side in new[] {-1,1})
                {
                    dc.PushTransform(new MatrixTransform(side,0,0,1,side<0?736:0,0));
                    for(int k=0;k<3;k++)
                    {
                        dc.PushTransform(new TranslateTransform(-3.5*k,2*k));
                        dc.DrawGeometry(null,new Pen(B("237C59A7"),1.5),
                            Geometry.Parse("M154,461 H128 L108,441 V371 L115,364 V285 L100,270 V208"));
                        dc.Pop();
                    }
                    foreach (int y in new[] {241,300,361,398})
                    {
                        Spot(104,y,12,13,"56A35CFF");
                        Plate(100,y-4,7,9,1.5,B("3C8E55DF"));
                        Plate(100,y-4,7,2,1,B("439F81EC"));
                        Plate(100,y+4,7,1,1,B("401F1348"));
                    }
                    // Lower anchoring boss and a cluster of tiny capacitors.
                    Circle(132,444,10,Line("6A2E1647","60D2A9FF"));
                    Circle(132,444,8,Line("943C205C","784A386E"));
                    Circle(132,444,5,Line("388774CA","22291564"));
                    foreach (int x in new[]{153,166,180})
                    {
                        int y=x==166?432:439;
                        Spot(x,y,14,17,"519753EE");
                        Plate(x-4,y-5,8,11,1.8,Line("5B9F76EC","259462D8"));
                        Plate(x-4,y-5,8,2,.8,B("48CBB2FF"));
                    }
                    // Refracted locating pin in the curved screen flange.
                    dc.PushTransform(new RotateTransform(31,108,78));
                    dc.DrawEllipse(Line("D8E7BDFF","9EA36BE9"),null,new Point(108,78),4.2,7.4);
                    dc.DrawEllipse(Line("835B3899","B4442472"),null,new Point(108,78),2.8,5.7);
                    dc.Pop();
                    dc.Pop();
                }

                // Grip flutes run into, then disappear behind, the bottom seam.
                for(int k=-3;k<=3;k++)
                {
                    double x=368+k*24;
                    Plate(x-8,472,16,23,6,Line("51281745","09100728"));
                    Plate(x-7,473,14,22,5,Line("298976CE","127357AD"));
                    Plate(x-6,476,2,16,1,Line("288979CC","419469C4"));
                    Plate(x-6,492,12,2,.8,B("247B56A5"));
                }
                dc.Pop();
            }
            var result=new RenderTargetBitmap(W,H,192,192,PixelFormats.Pbgra32);
            result.Render(visual);
            result.Freeze();
            return result;
        }
    }
}
