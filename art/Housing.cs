// Rebuild the fixed metalwork at 3x resolution. The display, controls,
// lamps, animation and labels are independent WPF elements.
using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using static System.Math;

class Housing
{
    const int S=3, W=736*S, H=504*S;
    static readonly uint[] rgba=new uint[W*H];
    static readonly float[] metal=new float[W*H];
    static double Clamp(double a) => Max(0, Min(1,a));
    static double G(double d) => Exp(-d*d);
    static double Blend(double u, double a, double b) => a+(b-a)*Clamp(u);
    static double Band(double v, params double[] stops)
    {
        for(int k=2;k<stops.Length;k+=2)
            if(v<=stops[k]) return Blend((v-stops[k-2])/(stops[k]-stops[k-2]),stops[k-1],stops[k+1]);
        return stops[stops.Length-1];
    }

    static uint Steel(double l, double tint=1)
    {
        double t=Clamp(l/140)*tint;
        return 0xff000000 | ((uint)(Clamp((l-6*t)/255)*255)<<16)
             | ((uint)(Clamp(l/255)*255)<<8) | (uint)(Clamp((l+9*t)/255)*255);
    }

    // The variable-radius bevel follows the contour, including concave shoulders.
    static float[] Relief(string path)
    {
        var visual = new DrawingVisual();
        using (var ctx=visual.RenderOpen()) ctx.DrawGeometry(Brushes.White, null, Geometry.Parse(path));
        var bmp=new RenderTargetBitmap(W,H,96*S,96*S,PixelFormats.Pbgra32);
        bmp.Render(visual);
        var mask=new uint[W*H];
        bmp.CopyPixels(mask,4*W,0);
        var d=new float[W*H];
        for(int p=0;p<d.Length;p++) d[p]=mask[p]>0x7fffffff?10000:0;
        for(int p=W+1;p<d.Length-W-1;p++) if(d[p]>0)
            d[p]=Min(Min(d[p-1],d[p-W])+1, Min(d[p-W-1],d[p-W+1])+1.4142f);
        for(int p=d.Length-W-2;p>=W+1;p--) if(d[p]>0)
            d[p]=Min(d[p], Min(Min(d[p+1],d[p+W])+1, Min(d[p+W-1],d[p+W+1])+1.4142f));
        // Soften the normals; preserve a precise silhouette.
        var tmp=new float[d.Length];
        for(int p=2;p<d.Length-2;p++)
            tmp[p]=(d[p-2]+2*d[p-1]+3*d[p]+2*d[p+1]+d[p+2])/9;
        for(int p=2*W;p<d.Length-2*W;p++) if (d[p]>0)
            d[p]=(tmp[p-2*W]+2*tmp[p-W]+3*tmp[p]+2*tmp[p+W]+tmp[p+2*W])/(9*S);
        return d;
    }

    enum Finish { Frame, Silver, Grip, Face, Seal, Crest }
    static readonly double[] body = {0,177, 16,239, 38,202, 59,180, 88,217, 129,154, 173,135, 222,216, 254,195, 309,172, 365,213, 404,187, 456,153, 487,215,504,110};
    static readonly double[] rim = {0,20, .75,31, 1.2,98, 1.8,205, 2.6,157, 4,50, 5,33, 6.6,82, 9,45, 10,30,12,20};
    static readonly double[] lip = {0,29,.72,52,1.18,160,2,200,3,181,4.8,139,7,137,10,165};
    static readonly double[] shine = {0,25,.7,95,1.4,225,2.4,160,3.6,83,4.8,121,6,223,7.3,184,8.5,91,9.5,38,14,20};
    static void Layer(string path,Finish finish)
    {
        float[] d=Relief(path);
        for(int i=2*W;i<d.Length-2*W;i++)
        {
            if(d[i]==0) continue;
            double f=Max(.01,d[i]-.17),x=(i%W+.5)/S,y=(i/W+.5)/S;
            double gx=d[i+2]-d[i-2], gy=d[i+2*W]-d[i-2*W];
            double light=(.48*gx+.88*gy)/Max(.2,Sqrt(gx*gx+gy*gy));
            double specular=G((light-.78)*5)+.64*G((light+.8)*7);
            double tint=1;
            double v=0, grain=metal[i];
            switch(finish)
            {
                case Finish.Frame:
                    v=Band(f,rim)+light*44*G((f-2)*.5)+specular*48*G((f-2)*.4)+grain*.36;
                    break;
                case Finish.Silver:
                case Finish.Face:
                    double w=finish==Finish.Silver?14:6;
                    double planar=Band(y,body)+28*Cos((x+.34*y)*.025)+11*Sin(.013*x-.03*y)+grain;
                    if(finish==Finish.Face)
                        planar=201+16*Cos(x*.028+y*.01)+12*Sin(.036*y)-32*G((y-397)/27)+grain;
                    double edge=Band(f,lip)+light*84*G((f-2.8)/4)+65*specular*G((f-3)/4);
                    v=Blend((f-2.8)/w,edge,planar)+30*G((f-1.8)*3)
                        +G((f-5.8)/1.6)*(45*light+specular*52)+grain*.35;
                    break;
                case Finish.Seal:
                    v=Band(f,shine)-47*light*G((f-2.5)/3)+53*light*G((f-6.4)/1.8)+grain*.3+28*specular*G((f-6)/2);
                    break;
                case Finish.Grip:
                    double rows=.5+.5*Cos((y-6)*PI/3.2);
                    v=Blend((f-1.8)/3, Band(f,lip)*.56+light*34, 37+rows*45+16*Cos(.22*x)+grain*.5);
                    break;
                case Finish.Crest:
                    v=Blend((f-1.2)/3, Band(f,lip)+light*70, 179+30*Cos(.09*y)+25*Cos(.038*x)+grain*.9);
                    break;
            }
            rgba[i]=Steel(v,tint);
        }
    }

    static void RoundPart(double cx,double cy,double radius,Func<double,double,double,double,double> shade)
    {
        int n=(int)Ceiling(radius*S);
        for(int j=-n;j<n;j++) for(int k=-n;k<n;k++)
        {
            double x=(k+.5)/S,y=(j+.5)/S,r=Sqrt(x*x+y*y);
            if(r>radius) continue;
            int index=((int)(cy*S)+j)*W+(int)(cx*S)+k;
            double a=Atan2(y,x);
            double light=-Cos(a-1.04);
            double v=shade(r,a,light,metal[index]);
            rgba[index]=Steel(v,.84);
        }
    }

    static readonly double[] rings={0,25, 11,29, 13,15, 15,104, 18,81, 22,66, 28,42, 30,26, 31,12, 32,58, 34,26, 36,17, 37,9, 38,67, 39,167, 40,57, 41,15, 42,44, 43,73, 44,24, 45,5, 46.2,53, 48,178, 49,111, 50,36, 51,12, 52,159, 53,202};
    static void Speaker(double cx,double cy)
    {
        RoundPart(cx,cy,53,(r,a,l,n)=>{
            double v=Band(r,rings);
            if (r>50.5) return v-l*62;
            if (r>45.2 || (r>38 && r<40.5))
                return v+67*l+61*Cos(a*5+1)+48*Cos(a*3)+14*Cos(a*13)+n*.8;
            if (r>40.5) return v+l*34+(Cos(92*a)>.25 ? 18:0);
            if (r>30.4) return v+Max(0,1-Abs(r-33)/4)*(33*l+38*Max(0,l)*G((r-32.7)/1.2));
            if (r>13.3)
                return v-(30*l+10*Sin(a*2))*Clamp((r-13)/5) +4*Cos(r*6.1)+n*.5+
                    14*Max(0,-l)-40*G((r-14.5)/2);
            if (r>11.8) return v+l*11;
            double x=Cos(a)*r,y=Sin(a)*r;
            return 44+143*Sqrt(Clamp(1-r*r/142))+50*l*(r/12)
                +94*G((x+3)/5)*G((y+6)/3)-56*G((y-6)/3)+n*.36;
        });
    }
    static readonly double[] thread={0,196,3.4,186,4.5,87,5.3,21,6.0,32,6.5,128,7.3,187};
    static void Screw(double x,double y,double angle)
    {
        RoundPart(x,y,7.3,(r,a,l,n)=>{
            if (r<3.6 && (Abs(Sin(a-angle)*r)<.69 || Abs(Cos(a-angle)*r)<.69)) return 20+6*l;
            return Band(r,thread)+l*(r>5.7?-64:53)+12*Cos(a*4.0)+n*.35;
        });
    }

    static double Distance(double x,double y,double width,double height,double rad) {
        x=Abs(x)-width/2+rad; y=Abs(y)-height/2+rad;
        return Sqrt(Pow(Max(x,0),2)+Pow(Max(y,0),2))+Min(Max(x,y),0)-rad;
    }
    static void Port(double cx,double cy,double width,double height,double slant,bool grill)
    {
        int w=(int)((width+Abs(slant)*height+5)*S/2),h=(int)((height+6)*S/2);
        for(int j=-h;j<h;j++) for(int k=-w;k<w;k++){
            double y=(j+.5)/S,x=(k+.5)/S+y*slant;
            double d=Distance(x,y,width,height,Min(width,height)/2);
            if(d>1.3)continue;
            double l=Clamp(.5+y/height);
            double v=d>0?Blend(l,66,251):d>-.8?Blend(l,15,72): (grill?26+Cos(x*2.5)*6:14);
            int i=(j+(int)(cy*S))*W+k+(int)(cx*S);
            rgba[i]=Steel(v);
        }
    }
    [STAThread]
    static void Main(string[] args)
    {
        var rand=new Random(609);
        for(int y=0;y<H;y++)
        {
            double bias=rand.NextDouble()*5-2.5,f=0;
            for(int x=0;x<W;x++){
                f=.92*f+rand.NextDouble()*8-4;
                metal[x+y*W]=(float)(f+bias+rand.NextDouble()*6-3);
            }
        }

        // Die-cast frame with sculpted speaker wings and a lower grip.
        Layer("M153,8 H583 Q627,8 650,39 C675,73 729,60 729,136 C729,204 667,204 662,251 L654,423 Q652,470 607,480 L451,486 L425,496 H311 L285,486 L129,480 Q84,470 82,423 L74,251 C69,204 7,204 7,136 C7,60 61,73 86,39 Q109,8 153,8 Z",Finish.Frame);
        Layer("M117,173 H619 L659,236 L651,429 Q648,464 607,476 L444,481 L419,490 H317 L292,481 L129,476 Q88,464 85,429 L77,236 Z",Finish.Grip);
        Layer("M150,14 H586 Q630,14 647,45 C665,75 723,67 723,136 C723,194 673,197 655,228 L629,269 H107 L81,228 C63,197 13,194 13,136 C13,67 71,75 89,45 Q106,14 150,14 Z",Finish.Silver);
        Layer("M122,189 Q115,213 96,232 L93,272 Q94,282 102,294 L102,378 Q94,393 94,409 L99,437 Q103,466 137,472 L299,475 Q308,483 321,483 H415 Q428,483 437,475 L599,472 Q633,466 637,437 L642,409 Q642,393 634,378 L634,294 Q642,282 643,272 L640,232 Q621,213 614,189 Z",Finish.Face);
        Layer("M166,55 H570 Q627,55 627,108 V173 Q627,214 584,218 H152 Q109,214 109,173 V108 Q109,55 166,55 Z",Finish.Seal);
        Layer("M235,14 H501 L479,43 Q473,53 456,53 H280 Q263,53 257,43 Z",Finish.Crest);
        for(int side=-1;side<=1;side+=2)
        {
            double X(double off)=>368+off*side;
            Speaker(X(304),136);
            Screw(X(267),52,.2*side);
            Screw(X(276),200,.54*side);
            Screw(X(253),443,.25*side);
            for(int k=0;k<5;k++){
                Port(X(177+12*k),437,5.2,31-k*3.2,side*.28,true);
                if (k<4) Port(X(149+6*k),36,2,16,-side*.48,true);
            }
            for(int k=0;k<3;k++)
                Port(X(260),311+k*26,5.8,20,0,false);
        }

        var image=BitmapSource.Create(W,H,96*S,96*S,PixelFormats.Bgra32,null,rgba,4*W);
        var png=new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(image));
        using var file=File.Create(args[0]);
        png.Save(file);
    }
}
