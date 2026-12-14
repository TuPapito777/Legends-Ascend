using System;
using System.Collections.Generic;
namespace LegendsAscend.Procedural.Core
{
    public sealed class MeshData
    {
        public readonly List<Point> Vertices=new List<Point>();
        public readonly List<int> Triangles=new List<int>();
        // Independent vertices per face: hard normals, no accidental smoothed edges.
        public void Quad(Point a,Point b,Point c,Point d)
        { int i=Vertices.Count;Vertices.AddRange(new[]{a,b,c,d});Triangles.AddRange(new[]{i,i+1,i+2,i,i+2,i+3}); }
    }
    public sealed class BoxShape { public Point Center,Size;public float Yaw; }
    public sealed class Piece
    {
        public string Name;public Surface Surface;public MeshData Visual;
        public readonly List<BoxShape> Boxes=new List<BoxShape>();
        public MeshData Collision;
    }
    public static class Geometry
    {
        private static void Positive(float v) { if(!LayoutValidator.Finite(v)||v<=0)throw new ArgumentException("Positive finite dimension required"); }
        public static MeshData Box(Point size)
        {
            Positive(size.X);Positive(size.Y);Positive(size.Z);
            float x=size.X/2,y=size.Y/2,z=size.Z/2;
            return Prism(new Point(-x,-y,-z),new Point(x,-y,-z),new Point(x,-y,z),new Point(-x,-y,z),
                new Point(-x,y,-z),new Point(x,y,-z),new Point(x,y,z),new Point(-x,y,z));
        }
        private static MeshData Prism(Point a,Point b,Point c,Point d,Point e,Point f,Point g,Point h)
        {
            var m=new MeshData();m.Quad(a,b,c,d);m.Quad(e,h,g,f);m.Quad(a,e,f,b);
            m.Quad(b,f,g,c);m.Quad(c,g,h,d);m.Quad(d,h,e,a);return m;
        }
        public static Piece Block(string name,Point center,Point size,Surface surface)
        {
            var p=new Piece { Name=name,Surface=surface,Visual=Box(size) };
            Translate(p.Visual,center);p.Boxes.Add(new BoxShape { Center=center,Size=size });return p;
        }
        public static Piece Ramp(Point start,Point end,float width,float thickness)
        {
            Positive(width);Positive(thickness);var d=end-start;Positive(d.HorizontalLength);
            if(d.Y<0)throw new ArgumentException("Ramp must ascend");
            var side=new Point(d.Z/d.HorizontalLength,0,-d.X/d.HorizontalLength)*(width/2);
            var bottom=new Point(0,-thickness,0);
            // Bottom follows the slope: thin closed six-face prism, top meets ports exactly.
            var mesh=Prism(start-side+bottom,start+side+bottom,end+side+bottom,end-side+bottom,
                start-side,start+side,end+side,end-side);
            var collision=new MeshData();collision.Vertices.AddRange(mesh.Vertices);collision.Triangles.AddRange(mesh.Triangles);
            return new Piece { Name="Ramp",Surface=Surface.WornStone,Visual=mesh,Collision=collision };
        }
        public static Piece CurvedWall(Point center,float radius,float arcDegrees,float height,float thickness,int segments)
        {
            Positive(radius);Positive(height);Positive(thickness);
            if(!LayoutValidator.Finite(arcDegrees)||arcDegrees<=0||arcDegrees>90||segments<2||segments>64||thickness>=radius)
                throw new ArgumentException("Gentle wall arc requires 0..90 degrees, 2..64 segments, thickness < radius");
            var p=new Piece { Name="CurvedWall",Surface=Surface.VolcanicRock,Visual=new MeshData() };
            float step=arcDegrees*(float)Math.PI/180/segments;
            for(int i=0;i<segments;i++)
            {
                float a=-arcDegrees*(float)Math.PI/360+i*step,b=a+step;
                Point At(float angle,float r,float y)=>center+new Point((float)Math.Cos(angle)*r,y,(float)Math.Sin(angle)*r);
                var part=Prism(At(a,radius-thickness/2,0),At(a,radius+thickness/2,0),At(b,radius+thickness/2,0),At(b,radius-thickness/2,0),
                    At(a,radius-thickness/2,height),At(a,radius+thickness/2,height),At(b,radius+thickness/2,height),At(b,radius-thickness/2,height));
                int offset=p.Visual.Vertices.Count;p.Visual.Vertices.AddRange(part.Vertices);foreach(int t in part.Triangles)p.Visual.Triangles.Add(t+offset);
                float mid=(a+b)/2;
                float innerChord=(radius-thickness/2)*(float)Math.Cos(step/2),outer=radius+thickness/2;
                p.Boxes.Add(new BoxShape { Center=At(mid,(innerChord+outer)/2,height/2),
                    Size=new Point(outer-innerChord,height,2*outer*(float)Math.Sin(step/2)),
                    Yaw=-mid*180/(float)Math.PI });
            }
            return p;
        }
        public static void Translate(MeshData m,Point d) { for(int i=0;i<m.Vertices.Count;i++)m.Vertices[i]=m.Vertices[i]+d; }
        public static List<Piece> Build(FloorLayout map)
        {
            var pieces=new List<Piece>();
            foreach(var n in map.Modules)
            {
                pieces.Add(Block("Floor_"+n.Id,n.Top-new Point(0,n.Spec.Thickness/2,0),
                    new Point(n.Spec.Width,n.Spec.Thickness,n.Spec.Length),Surface.Basalt));
                float h=n.Top.Y+6;
                pieces.Add(Block("Column_"+n.Id,n.Top-new Point(0,n.Spec.Thickness+h/2,0),
                    new Point(n.Spec.Width*0.65f,h,n.Spec.Length*0.65f),Surface.VolcanicRock));
                // Left-side wall only: front/back/right ports and marker clearance remain open.
                if(n.Main)pieces.Add(Block("Wall_"+n.Id,n.Top+new Point(-n.Spec.Width/2-0.3f,1.5f,0),
                    new Point(0.6f,3,n.Spec.Length),Surface.VolcanicRock));
            }
            foreach(var e in map.Connections)if(e.Travel==Travel.Ramp)pieces.Add(Ramp(e.Exit,e.Entry,e.Width,0.3f));
            // Independent architectural sample well outside the traversable corridor.
            pieces.Add(CurvedWall(new Point(-25,0,10),12,50,6,0.6f,12));
            return pieces;
        }
    }
}
