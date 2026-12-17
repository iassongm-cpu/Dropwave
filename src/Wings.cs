using System;
using System.Windows;
using System.Windows.Media;
using static System.Math;

namespace Dropwave
{
    public sealed partial class MainView
    {
        static readonly string[] sprite={
            "..##........##..",
            "..###......###..",
            "..#..######..#..",
            "..#..........#..",
            ".#............#.",
            ".#..##....##..#.",
            ".#..##....##..#.",
            "#......##......#",
            ".#....#..#....#.",
            ".##..........##.",
            "...#........#...",
            "..#..#....#..#..",
            "..###......###..",
            "....##.##.##....",
            ".....##..##....."
        };
        void DrawPet(double time)
        {
            var g=new StreamGeometry { FillRule=FillRule.Nonzero };
            using(var c=g.Open())
            {
                void Dot(int x,int y,int w=8)
                {
                    c.BeginFigure(new Point(x,y),true,true);
                    c.LineTo(new Point(x+w,y),true,false);
                    c.LineTo(new Point(x+w,y+w),true,false);
                    c.LineTo(new Point(x,y+w),true,false);
                }
                int lift=(int)Round(Abs(Sin(time))*2)*6;
                for(int i=0;i<sprite.Length;i++)
                    for(int j=0;j<sprite[i].Length;j++)
                        if(sprite[i][j]=='#' && !(lift>6 && i==5))
                            Dot(16+j*8,18+i*8-lift);
                if(time>0)
                {
                    string[] heart={"0110110","1111111","1111111","0111110","0011100","0001000"};
                    for(int i=0;i<heart.Length;i++)
                        for(int j=0;j<7;j++)
                            if(heart[i][j]=='1') Dot(135+4*j,13+i*4-lift,4);
                }
            }
            g.Freeze();
            Get<System.Windows.Shapes.Path>("PetPixels").Data=g;
        }
    }

    internal sealed partial class SkinArt
    {
        internal static ImageSource Wings(bool pet)=>Draw(1120,540,2,a=>a.MakeWings(pet));
        void MakeWings(bool pet)
        {
            var chrome=Slant("#242426","#FFFFFF","#8B8986","#FCFCFB","#484949","#EEEFEF","#606164","#FFFFFF");
            var edge=Paint("#19181D");
            var alloy=Linear("#FFFFFF","#929396","#46464A","#111113","#99989B","#FFFFFF","#47474A");
            var coal=Linear("#888588","#353437","#181719","#302F33","#101013");
            var light=Paint("#FFFDF9");
            var fire=Paint("#FF4B1D");
            void rivet(double x,double y,double r,bool lime)
            {
                Disc(x,y,r,alloy,edge,1.3);
                Disc(x,y,r*.85,Rad(.3,.16,lime?"#FFFFDB":"#FFEFBC",lime?"#C5D851":"#FF4B0A",lime?"#636725":"#710700"),edge);
                Oval(x-r*.18,y-r*.48,r*.47,r*.21,Paint("#86FFFFFF"));
            }
            for(int i=0;i<2;i++)
            {
                if(i==1)dc.PushTransform(new ScaleTransform(-1,1,560,0));
                if(pet)
                {
                    string wing="M431,146 C355,142 341,93 357,43 Q325,60 315,99 C168,125 61,98 10,9 Q17,89 71,118 Q10,121 11,186 L14,342 Q13,414 86,421 Q35,437 18,410 C60,501 248,422 341,452 Q332,477 299,491 Q401,477 448,362Z";
                    Path(wing,chrome,edge,3);
                    Path(wing,null,light,1);
                    Path("M25,53 Q94,137 319,109 Q105,152 25,53 M69,447 Q215,407 316,433 Q220,417 69,447",edge);
                }
                else
                {
                    string fin=i==0?
                    "M483,157 C380,130 375,40 285,39 C202,38 231,106 124,99 Q15,82 9,178 L12,349 Q14,415 93,421 C192,429 310,379 381,477 L467,462Z":
                    "M464,123 Q410,7 373,14 Q340,17 346,65 Q324,125 162,88 C121,79 105,48 61,62 Q4,75 14,146 L13,369 Q5,432 77,442 Q101,444 124,485 Q151,544 244,511 Q286,495 276,444 Q284,402 399,417Z";
                    Path(fin,coal,edge,5);
                    Path(fin,null,Paint("#A19DA0"),1.3);
                    if(i==0){
                        rivet(285,79,33,false);
                        Trace("M270,84 L291,63 286,76 299,75 276,97 283,83Z","#4B1204",3);
                    } else {
                        for(int j=0;j<11;j++) {
                            double h=12+23*Abs(Sin(j*.52));
                            Plate(135+j*10,480-h,6,h,2,fire,edge);
                        }
                        rivet(65,96,19,false);
                    }
                }
                var panel="M386,117 Q262,125 77,115 Q22,110 22,164 L22,360 Q22,409 72,409 L390,411Z";
                Path(panel,pet?Linear("#FBFAF2","#D3D4C9","#F4F4ED","#B3B3AA","#E8E9E1"):Linear("#49484B","#252427","#171719","#323134"),edge,4);
                Path(panel,null,pet?light:Paint("#838083"),1.3);
                if(i==1)dc.Pop();
            }
            if(pet)
            {
                Disc(560,35,26,chrome,edge,2);
                Disc(560,35,14,edge,light);
                var egg="M560,48 C448,48 352,199 352,324 C352,452 451,514 560,514 C669,514 768,452 768,324 C768,199 672,48 560,48Z";
                Path(egg,chrome,edge,4);
                Path(egg,null,light,1.2);
                dc.PushTransform(new ScaleTransform(.951,.961,560,283));
                Path(egg,Rad(.35,.18,"#FFFFFF","#DDDCD7","#FFFDF6","#AEABA8","#49484C","#FFFFFF"),edge);
                dc.Pop();
                Oval(560,250,151,140,alloy,edge,2);
                Oval(560,250,143,132,chrome,light,2);
                Oval(560,250,133,122,edge,Paint("#555854"),3);
                for(int i=-1;i<=1;i++)rivet(560+66*i,446-15*i*i,22,true);
                // Ball chain follows the loop and falls behind the LCD.
                double lastX=560,lastY=34;
                for(int i=1;i<=600;i++)
                {
                    double t=i/600.0;
                    double x=560-176*Sin(2*PI*t);
                    double y=34+122*Pow(Sin(PI*t),4)+12*Sin(PI*4*t);
                    if(Pow(x-lastX,2)+Pow(y-lastY,2)<204) continue;
                    if(y<127 && lastY<127) Line(lastX,lastY,x,y,"#777337",3);
                    lastX=x; lastY=y;
                    if(y<127) Disc(x,y,7,Rad(.24,.14,"#FFFFEE","#D9DD8C","#76762B","#484221"),Paint("#685E39"));
                }
            }
            else
            {
                Path("M324,512 Q357,476 352,382 L352,246 C352,91 508,-4 663,39 C701,51 731,23 763,37 Q811,53 777,137 L764,313 Q746,465 589,467 Q513,461 454,508 Q375,551 324,512Z",coal,edge,4);
                Disc(560,254,204,Slant("#B3B0AD","#353437","#141316","#656266","#08080A"),edge,3);
                Disc(560,254,189,edge,Paint("#818084"),2);
                for(int j=0;j<96;j++){
                    dc.PushTransform(new RotateTransform(3.75*j,560,254));
                    Plate(557,68,6,12,1,j%8==0?fire:Paint("#585659"));
                    dc.Pop();
                }
                Disc(560,254,169,alloy,edge,3);
                Disc(560,254,160,Rad(.3,.2,"#862911","#350D08","#0D0809","#8F1A04"),edge,3);
                Disc(560,254,156,null,fire,2);
                Path("M426,179 C470,76 633,65 696,182 Q546,135 426,179",Linear("#D9FFF8EE","#36FFFFFF","#00FFFFFF"));
                for(int i=0;i<3;i++)Trace($"M{524+i*26},133 l-20,30 35,-30","#FF6832",4);
                for(int j=0;j<4;j++)Line(521,351+j*6,599,351+j*6,"#9A311B",2);
                rivet(390,468,41,false);
                Disc(390,468,29,chrome,edge,2);
                Line(390,448,390,458,"#29272B",3);
                rivet(745,76,23,false);
            }
        }
    }
}
