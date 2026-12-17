using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

namespace Dropwave
{
    public sealed partial class MainView
    {
        // Coordinates relative to the optical assembly at (400,132). A single
        // set of changing segments feeds both mirrored lenses.
        internal const string EyeShape = "M10,67 L138,111 132,134 49,127 14,101 Z";
        readonly Path[] eyePixels = new Path[2];

        void BuildOptics()
        {
            var optics=Get<Canvas>("Optics");
            optics.Children.Clear();
            var light=(SolidColorBrush)Brush("VisorLight");
            Color glow=light.Color;
            Color Shade(double mix) => Mix(Color.FromRgb(0,6,13),glow,mix);
            var glass=new LinearGradientBrush { StartPoint=new Point(.7,.18), EndPoint=new Point(.38,1.04) };
            glass.GradientStops.Add(new GradientStop(Shade(.05),0));
            glass.GradientStops.Add(new GradientStop(Shade(.15),.47));
            glass.GradientStops.Add(new GradientStop(Shade(.38),.84));
            glass.GradientStops.Add(new GradientStop(Shade(.65),1));
            var lens=Geometry.Parse(EyeShape);
            lens.Freeze();
            for(int i=0;i<2;i++)
            {
                var side=new Canvas {Width=320,Height=150};
                if(i==1) side.RenderTransform=new ScaleTransform(-1,1,160,0);
                optics.Children.Add(side);
                side.Children.Add(new Path { Data=lens,Fill=glass,Stroke=light,StrokeThickness=1,
                    Effect=new DropShadowEffect { Color=glow, BlurRadius=11, ShadowDepth=0, Opacity=.57 } });
                var face=new Canvas { Clip=lens, Width=320, Height=150 };
                side.Children.Add(face);
                void Etch(string d, double w,double opacity) =>
                    face.Children.Add(new Path { Data=Geometry.Parse(d), Stroke=light, StrokeThickness=w, Opacity=opacity });
                // Etched rings behind the backlit bars, like the inner optics of
                // a camera. Keep the aperture faint enough to read the meter.
                foreach(int r in new[]{10,19,23,29})
                    face.Children.Add(new Path { Data=new EllipseGeometry(new Point(67,102),r,r),
                        Stroke=light,StrokeThickness=r==19?2:1,Opacity=r==23?.35:.21 });
                Etch("M15,86 L24,89 26,101 39,111 41,119 M33,74 L38,87 49,90 M45,102 H53 M79,102 H87 M74,115 L85,125 110,127 115,122 H140",1,.31);
                Etch("M14,71 L130,111 M14,80 L17,99 50,124 130,131",.9,.42);
                var pixels=eyePixels[i]=new Path { Fill=light, Data=Matrix.EyeMeter(0,prefs.ShowWave),
                    Effect=new DropShadowEffect { Color=glow, ShadowDepth=0, BlurRadius=4, Opacity=.85 } };
                face.Children.Add(pixels);
                face.Children.Add(new Path { Data=Geometry.Parse("M6,66 L83,92 Q45,85 22,110 L10,109Z"),
                    Fill=SkinArt.Linear("#5EFFFFFF","#00FFFFFF") });
                Etch("M15,73 L16,85 M18,75 L19,82 M55,125 L77,127",1.3,.86);
            }
        }
    }
}
