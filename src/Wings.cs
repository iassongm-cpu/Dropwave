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
}
