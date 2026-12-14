using System;
using System.Collections.Generic;
namespace LegendsAscend.Procedural.Core
{
    [Serializable] public struct Point
    {
        public float X,Y,Z;
        public Point(float x,float y,float z) { X=x;Y=y;Z=z; }
        public static Point operator +(Point a,Point b)=>new Point(a.X+b.X,a.Y+b.Y,a.Z+b.Z);
        public static Point operator -(Point a,Point b)=>new Point(a.X-b.X,a.Y-b.Y,a.Z-b.Z);
        public static Point operator *(Point a,float b)=>new Point(a.X*b,a.Y*b,a.Z*b);
        public float HorizontalLength=>(float)Math.Sqrt(X*X+Z*Z);
    }
    public enum ModuleKind { Start,Parkour,Combat,Rest,Portal,Secret }
    public enum Travel { Ramp,Jump,Dash,WallRun }
    public enum MarkerKind { Start,Portal,Enemy,Chest,Secret }
    public enum Surface { Basalt,VolcanicRock,MagmaCracks,WornStone }
    [Serializable] public sealed class ModuleSpec
    {
        public string Id; public ModuleKind Kind; public float Width,Length,Thickness;
        public ModuleSpec(string id,ModuleKind kind,float width,float length,float thickness=0.6f)
        { Id=id;Kind=kind;Width=width;Length=length;Thickness=thickness; }
    }
    public sealed class Module
    {
        public int Id; public ModuleSpec Spec; public Point Top; public bool Main;
        public Point Front=>Top+new Point(0,0,Spec.Length/2);
        public Point Back=>Top-new Point(0,0,Spec.Length/2);
        public Point Right=>Top+new Point(Spec.Width/2,0,0);
    }
    public sealed class Connection
    {
        public int From,To; public Point Exit,Entry; public Travel Travel; public float Width; public bool Main;
    }
    public sealed class Marker { public MarkerKind Kind; public int ModuleId; public Point Position; }
    public sealed class FloorLayout
    {
        public const int AlgorithmVersion=1;
        public int Seed,Floor;
        public readonly List<Module> Modules=new List<Module>();
        public readonly List<Connection> Connections=new List<Connection>();
        public readonly List<Marker> Markers=new List<Marker>();
    }
    [Serializable] public sealed class MobilityLimits
    {
        // Provisional conservative envelope; not a simulation of the protagonist.
        public float JumpGap=4,JumpRise=2.5f,DashGap=6,WallRunDistance=8,WallRunRise=1;
        public bool AllowDash,AllowWallRun;
        public float MaxRampDegrees=25,LandingInset=0.6f,AgentRadius=0.4f;
    }
    [Serializable] public sealed class GenerationConfig
    {
        public int Seed=12345,Floor=1,MainModules=8;
        public float TotalHeight=7,Difficulty=0.35f,ConnectorWidth=2.4f;
        public bool AlternateRoute=true;
        public MobilityLimits Mobility=new MobilityLimits();
        public ModuleSpec[] Catalog=DefaultCatalog();
        public static ModuleSpec[] DefaultCatalog()=>new[] {
            new ModuleSpec("start",ModuleKind.Start,9,9),new ModuleSpec("parkour-small",ModuleKind.Parkour,4,4),
            new ModuleSpec("parkour-wide",ModuleKind.Parkour,5,5),new ModuleSpec("arena",ModuleKind.Combat,12,12),
            new ModuleSpec("arena-long",ModuleKind.Combat,10,14),new ModuleSpec("rest",ModuleKind.Rest,7,7),
            new ModuleSpec("portal",ModuleKind.Portal,10,10),new ModuleSpec("secret",ModuleKind.Secret,5,5) };
    }
    internal sealed class StableRandom
    {
        private uint state;
        public StableRandom(int seed,int floor) { state=unchecked((uint)seed^((uint)floor*0x9E3779B9u));if(state==0)state=1; }
        public uint Next() { uint x=state;x^=x<<13;x^=x>>17;x^=x<<5;return state=x; }
        public int Index(int count)=>(int)(Next()%(uint)count);
        public float Unit()=>(Next()>>8)/16777216f;
    }
}
