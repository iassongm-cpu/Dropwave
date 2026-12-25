using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;

namespace Dropwave
{
    public sealed partial class MainView
    {
        // A second UV set samples the studio lights by surface orientation.
        // Leave the control planes and the first-generation helmet untouched.
        static BitmapSource softboxes;
        ImageBrush metalCoat;
        TranslateTransform reflectionAngle;
        GeometryModel3D highlights;

        static BitmapSource MakeSoftboxes()
        {
            const int size=384;
            var pixels=new byte[size*size*4];
            for(int y=0;y<size;y++)
            for(int x=0;x<size;x++)
            {
                double nx=(x+.5-size*.5)/(size*.4);
                double ny=(size*.5-y-.5)/(size*.4);
                double Strip(double u,double v,double length,double width) {
                    double a=u/length,b=v/width;
                    return Math.Exp(-a*a*a*a-b*b);
                }
                double key=Strip(nx+.16,ny-.245+.23*nx,.52,.063);
                double fill=Strip(ny-.05,nx-.436-.13*ny,.49,.038);
                double rim=Strip(ny-.2,nx+.715+.08*ny,.40,.087);
                double bounce=Strip(nx-.26,ny+.298-.08*nx,.48,.033);
                int i=(y*size+x)*4;
                pixels[i]=255; pixels[i+1]=248; pixels[i+2]=239;
                pixels[i+3]=(byte)Math.Min(255,60*key+40*fill+63*rim+25*bounce);
            }
            var b=BitmapSource.Create(size,size,96,96,PixelFormats.Bgra32,null,pixels,size*4);
            b.Freeze();
            return b;
        }

        void ReadCoating(BinaryReader reader,MeshGeometry3D body)
        {
            var normals=new PointCollection(body.Positions.Count);
            var vertices=new Point3DCollection(body.Positions.Count);
            foreach(Point3D p in body.Positions)
            {
                var u=reader.ReadSingle();
                var v=reader.ReadSingle();
                normals.Add(new Point(.5+.4*u,.5-.4*v));
                vertices.Add(new Point3D(p.X,p.Y,p.Z+.14));
            }
            var layer=new MeshGeometry3D { Positions=vertices,TextureCoordinates=normals,TriangleIndices=body.TriangleIndices };
            layer.Freeze();
            reflectionAngle=new TranslateTransform();
            metalCoat=new ImageBrush(softboxes ??= MakeSoftboxes()){
                ViewportUnits=BrushMappingMode.Absolute,Viewport=new Rect(0,0,1,1),
                Transform=reflectionAngle,Opacity=0
            };
            highlights=new GeometryModel3D(layer,new DiffuseMaterial(metalCoat));
        }

        void LightTurn()
        {
            if(metalCoat==null) return;
            double x=Math.Sin(looking.X*Math.PI/180), y=Math.Sin(looking.Y*Math.PI/180);
            reflectionAngle.X=-.4*x;
            reflectionAngle.Y=-.4*y;
            // Blend into the high-resolution still as the deck parks.
            double blend=Math.Min(1,Math.Sqrt(x*x+y*y)/.057);
            metalCoat.Opacity=blend*blend*(3-2*blend);
        }
    }
}
