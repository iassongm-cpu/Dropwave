using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using static System.Math;

namespace Dropwave
{
    // Draw Tidal at twice the logical resolution, plus gallery miniatures.
    internal sealed partial class SkinArt
    {
        readonly DrawingContext dc;
        SkinArt(DrawingContext context) { dc = context; }
        static Color ColorOf(string hex) => (Color)ColorConverter.ConvertFromString(hex);
        internal static SolidColorBrush Paint(string hex) => new SolidColorBrush(ColorOf(hex));
        static GradientStopCollection Stops(string[] colors)
        {
            var stops = new GradientStopCollection();
            for(int i=0;i<colors.Length;i++) stops.Add(new GradientStop(ColorOf(colors[i]),(double)i/(colors.Length-1)));
            return stops;
        }
        internal static LinearGradientBrush Linear(params string[] colors) =>
            new LinearGradientBrush(Stops(colors),new Point(.5,0),new Point(.5,1));
        static LinearGradientBrush Slant(params string[] colors) =>
            new LinearGradientBrush(Stops(colors),new Point(.13,-.02),new Point(.88,1.03));
        static Brush Rad(double x,double y,params string[] colors) =>
            new RadialGradientBrush(Stops(colors)) { GradientOrigin=new Point(x,y), RadiusX=.53, RadiusY=.53 };
        static Pen Edge(Brush brush,double width) => brush == null ? null : new Pen(brush,width) {
            LineJoin=PenLineJoin.Round, StartLineCap=PenLineCap.Round, EndLineCap=PenLineCap.Round };
        void Path(string shape,Brush fill,Brush stroke=null,double width=1) =>
            dc.DrawGeometry(fill,Edge(stroke,width),Geometry.Parse(shape));
        void Trace(string shape,string color,double width=1) => Path(shape,null,Paint(color),width);
        void Line(double x,double y,double xx,double yy,string color,double width=1) =>
            dc.DrawLine(Edge(Paint(color),width),new Point(x,y),new Point(xx,yy));
        void Oval(double x,double y,double rx,double ry,Brush fill,Brush stroke=null,double width=1) =>
            dc.DrawEllipse(fill,Edge(stroke,width),new Point(x,y),rx,ry);
        void Disc(double x,double y,double r,Brush fill,Brush stroke=null,double width=1) =>
            Oval(x,y,r,r,fill,stroke,width);
        void Plate(double x,double y,double w,double h,double r,Brush fill,Brush stroke=null,double width=1) =>
            dc.DrawRoundedRectangle(fill,Edge(stroke,width),new Rect(x,y,w,h),r,r);

        static BitmapSource Draw(int width, int height, int scale, Action<SkinArt> draw)
        {
            var visual = new DrawingVisual();
            using(var context=visual.RenderOpen()) draw(new SkinArt(context));
            var bitmap = new RenderTargetBitmap(width*scale,height*scale,96*scale,96*scale,PixelFormats.Pbgra32);
            bitmap.Render(visual);
            bitmap.Freeze();
            return bitmap;
        }
        internal static ImageSource Create() => Draw(736,504,2, a => a.Tidal());

        // Draw privacy-safe miniatures with the actual shell and backlight.
        internal static ImageSource Preview(ImageSource image,string name,Color accent)
        {
            bool helmet=name is "Ronin" or "Visor" or "Pixie" or "Vortex";
            int w=helmet?1120:736,h=helmet?540:504;
            return Draw(w,h,1,a=>{
                a.dc.DrawImage(image,new Rect(0,0,w,h));
                var lens = new SolidColorBrush(accent);
                var metal=Linear("#FFFFFF","#7C8FAD","#E6EFF8");
                var black=Paint("#101722");
                if(helmet)
                {
                    a.Plate(34,206,302,43,9,lens,black,4);
                    a.Plate(34,264,150,44,14,lens,black,4);
                    a.Plate(187,264,149,44,14,metal,black,4);
                    a.Plate(34,339,110,41,8,black);
                    a.Plate(153,339,183,41,8,black);
                    foreach(int y in new[]{207,278}) a.Plate(784,y,302,41,9,black);
                    a.Plate(784,335,302,54,24,lens,black,5);
                    a.Plate(784,132,160,36,12,metal,black,4);
                      if(name=="Pixie")
                      {
                          a.Oval(560,250,129,118,lens);
                          foreach(int x in new[]{503,588}) a.Plate(x,215,28,35,0,black);
                          a.Plate(538,269,44,18,0,black);
                          return;
                      }
                      if(name!="Ronin")
                      {
                          for(int j=0;j<14;j++)
                          {
                              double h=18+48*Abs(Sin(j*.57));
                              a.Plate(436+18*j,284-h,14,h,0,lens);
                          }
                          return;
                      }
                      for(int side=0;side<2;side++)
                    {
                        if(side==1) a.dc.PushTransform(new ScaleTransform(-1,1,560,0));
                        a.dc.PushTransform(new TranslateTransform(400,132));
                        a.Path(MainView.EyeShape,lens);
                        a.dc.Pop();
                        if(side==1) a.dc.Pop();
                    }
                }
                else
                {
                    a.Plate(122,68,492,137,32,lens);
                    a.Plate(145,99,110,44,7,Paint("#B6172540"));
                    a.Plate(145,162,437,19,8,Paint("#9D0B2030"));
                    a.Plate(122,225,150,44,16,lens,black,4);
                    a.Plate(273,225,150,44,16,metal,black,4);
                    a.Plate(447,225,164,44,16,metal,black,4);
                    a.Plate(123,294,118,41,8,black);
                    a.Plate(252,294,189,41,8,black);
                    a.Plate(452,294,161,41,8,black);
                    a.Plate(123,360,490,41,9,black);
                    foreach(int x in new[]{202,402,574}) a.Plate(x,298,33,33,6,metal);
                    a.Plate(522,365,86,31,7,metal);
                    a.Plate(208,411,320,53,24,lens,black,4);
                }
                for(int i=0;!helmet && i<27;i++){
                    double level=17+33*Abs(Sin(i*.51)*Cos(i*.17));
                    a.Plate(312+10*i,145-level,7,level,0,black);
                }
                a.Disc(helmet?51:136,helmet?150:36,14,lens,black,3);
                a.Disc(helmet?89:174,helmet?150:36,14,metal,black,3);
                foreach(int x in new[]{563,600}) a.Disc(helmet?x+468:x,helmet?150:36,15,metal,black,3);
            });
        }

        void Seal()
        {
            var dark=Paint("#092963");
            Plate(107,53,522,167,47,dark,Linear("#26313E","#E7F5FF"),2);
            Plate(109,55,518,163,45,Slant("#FAFDFF","#97A7BB","#415370","#F9FFFF","#7087A2","#364055","#C5D2DA"),dark,1);
            Plate(113,59,510,155,41,Linear("#9DCBFA","#101727","#313B46","#D7E2EE"),dark,1);
            Plate(116,62,504,149,38,Linear("#000710","#1B212A","#155F9D"),dark,1.6);
            Plate(120,66,496,141,34,dark,Linear("#07101F","#6BD2FF"),1.2);
        }

        void Bolt(double x,double y,double r)
        {
            Disc(x,y,r+1,Linear("#061024","#C2DEEC"));
            Disc(x,y,r,Rad(.3,.2,"#FFFFFF","#637287","#253040"),Paint("#101828"),1);
            Disc(x,y,r*.76,Slant("#FFFFFF","#A3B1C4","#45566E","#D6DDFA"));
            dc.PushTransform(new RotateTransform(-28,x,y));
            Line(x-r*.46,y+1,x+r*.46,y+1,"#DBF0FF",1.5);
            Line(x-r*.46,y,x+r*.46,y,"#121D31",1.5);
            dc.Pop();
        }

        // Curved polycarbonate with a translucent cobalt outer wall and a pearl insert.
        void Tidal()
        {
            const string outline="M117,22 C185,-3 268,17 371,14 C552,6 646,1 679,74 C719,162 665,231 706,316 C744,393 700,462 614,478 C499,499 391,468 278,482 C170,496 56,504 42,418 C35,373 72,315 36,250 C-7,173 12,58 117,22 Z";
            Path(outline,Slant("#D8FAFF","#4B8ADE","#E1FFFF","#2859B4","#122776","#B1E5FF"),Paint("#132B65"),4);
            dc.PushClip(Geometry.Parse(outline));
            Path(outline,Rad(.16,.15,"#B6F6FF","#3395ED","#0C65C8","#0A368C","#06155D"),Linear("#AAFFFFFF","#2D88F4","#3868C7","#C3EFFF"),15);
            Path(outline,null,Linear("#F5FFFF","#C6EDF2","#5896DF","#DFFBFF"),4);
            // Moulded ribs visible behind the blue resin.
            for(int i=0;i<134;i++){
                double y=i*3.6+17;
                Line(12,y,722,y-27,"#30B4F9FF",.85);
            }
            Path("M52,285 Q-33,98 112,35 C160,20 241,24 327,24 C171,28 118,102 102,157 Q92,224 52,285Z",
                Linear("#BAFFFFFF","#3D77EAFF","#0012A2FF"));
            Path("M40,389 C67,327 22,245 70,184 Q91,147 102,144 Q61,262 100,320 Q155,383 129,453 Q61,490 40,389Z",
                Rad(.6,.43,"#6EC5FFFF","#6A319AFF","#85112B96"));
            Path("M654,84 Q665,61 663,56 Q727,148 669,250 Q650,287 711,377 Q741,415 683,452 C733,392 637,315 651,242Z",Linear("#CEFAFFFF","#071549A5","#9CAAF7FF","#077ACDDA"));
            Trace("M38,232 C-1,99 86,22 195,24 M53,440 Q59,487 157,477 M377,471 Q672,522 700,398","#9BF5FDFF",4);
            Trace("M112,462 C219,508 365,416 574,473 Q660,501 725,381","#97D1F9FF",2);
            dc.Pop();

            // Floating ceramic deck.
            const string panel="M174,28 C249,33 432,21 553,21 Q641,15 651,90 Q672,190 638,222 C614,251 641,293 646,340 Q654,423 583,444 Q527,482 399,476 Q297,469 198,477 Q97,482 94,417 C92,337 116,297 91,247 C53,183 78,60 174,28Z";
            Path(panel,Slant("#344E89","#2F4480","#E8FAFF","#204E9A"),Paint("#041A59"),9);
            Path(panel,Linear("#FFFFFF","#A5CAEE","#FFFFFF","#87BBEE","#D3E6F4"),Slant("#FFFFFF","#2D78B5","#DDEEFF","#3160A4"),5);
            const string inner="M156,43 C248,26 504,41 583,40 C649,36 653,147 617,201 C597,234 635,277 630,346 Q635,414 573,430 Q521,462 427,463 Q331,459 217,466 Q109,478 104,419 C99,334 124,294 103,240 Q38,94 156,43Z";
            Path(inner,Rad(.34,.28,"#FFFFFF","#EFF5FF","#F5FFFF","#BFD4EF","#EEF9FF"),Paint("#8CADD5"),1.3);
            Trace("M108,241 Q132,300 112,369 Q96,460 176,460 M573,420 Q643,405 622,319","#EEFFFFFF",3);
            // Thin wave-grooves and a raised concentric lower rail.
            for(int i=0;i<10;i++){
                dc.PushTransform(new TranslateTransform(0,i*3.6));
                Trace("M132,411 Q195,424 244,409 M491,405 Q562,423 610,403",i%2==0?"#90FFFFFF":"#5393B4D2",1.6);
                dc.Pop();
            }
            Path("M165,29 Q292,17 502,16 Q568,16 579,27 L554,53 H188Z",Linear("#0D3D94","#1963C1","#2187DF","#092D87"),Paint("#538AD0"),1);
            Path("M229,26 L461,17 Q509,16 536,21 Q443,46 236,34Z",Linear("#D9FFFFFF","#2CF6FFFF"));
            Trace("M272,49 H471","#7BDEFF",1);
            // A pair of pivoting satellite pods, offset along the sweep of the case.
            Pearl(59,155,45);
            Pearl(662,368,48);
            for (int i=0;i<6;i++){
                double y=216+i*12;
                Disc(67+i*3,y,4,Linear("#142562","#D5F6FF"));
                Disc(67+i*3,y,2.8,Rad(.34,.2,"#E1FFFF","#34C7FF","#154FBB"));
            }
            Bolt(74,393,6);
            Bolt(658,104,6);
            Bolt(654,217,6);
            for(int i=0;i<3;i++)
            {
                double x=549+i*17;
                Disc(x,446-i*3,5.8,Linear("#185987","#D4F0FF"));
                Disc(x,446-i*3,4.5,Rad(.25,.2,"#FFFFFF","#9CFFFF","#2A92ED","#043593"));
            }
            Seal();
        }

        void Pearl(double x,double y,double r)
        {
            dc.PushTransform(new TranslateTransform(x,y));
            dc.PushTransform(new ScaleTransform(r/48,r/48));
            Disc(0,0,49,Linear("#CAE5FF","#1E6DC4","#122558","#CDFBFF"),Paint("#03247F"),1.4);
            Disc(0,0,45,Slant("#FCFFFF","#707FA6","#CDDFF6","#45689E","#BBCFFB"),Paint("#F8FFFF"));
            Disc(0,0,40,Rad(.57,.7,"#FFFFFF","#A4D4FF","#1269C9","#062065"),Paint("#153F92"),2);
            Disc(0,0,36,Rad(.59,.72,"#4BE4FF","#0880EF","#154996","#0B256F"),Paint("#90CBF5FF"));
            for (int i=0;i<32;i++){
                dc.PushTransform(new RotateTransform(i*11.25));
                Line(0,-32,0,-28,i%4==0?"#DDFFFFFF":"#66BDFFFF",1.4);
                dc.Pop();
            }
            Path("M-24,0 C-15,-17 -7,-16 6,-7 Q17,0 25,-7 Q14,8 0,0 Q-12,-7 -24,0Z M-25,10 Q-13,-3 1,5 Q14,14 22,4 Q11,24 -5,14 Q-18,5 -25,10Z",Linear("#FFFFFF","#B9F1FF","#E4FFFF"));
            Oval(-6,-18,24,10,Linear("#D6FFFFFF","#04FFFFFF"));
            Trace("M-26,17 Q-8,37 18,25","#7FB5F9FF",2.8);
            dc.Pop(); dc.Pop();
        }

    }
}
