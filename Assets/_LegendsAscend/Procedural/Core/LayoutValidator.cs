using System;
using System.Collections.Generic;
using System.Linq;
namespace LegendsAscend.Procedural.Core
{
    public static class LayoutValidator
    {
        public static bool Finite(float v)=>!float.IsNaN(v)&&!float.IsInfinity(v);
        private static void Range(float v,float min,float max,string name)
        { if(!Finite(v)||v<min||v>max)throw new ArgumentException(name+" out of range"); }
        public static void CheckConfig(GenerationConfig c)
        {
            if(c==null||c.Mobility==null||c.Catalog==null)throw new ArgumentException("Missing configuration");
            Range(c.Floor,1,100,"Floor");Range(c.MainModules,5,128,"MainModules");
            Range(c.TotalHeight,0.1f,500,"TotalHeight");Range(c.Difficulty,0,1,"Difficulty");
            var m=c.Mobility;
            Range(m.AgentRadius,0.1f,2,"AgentRadius");Range(m.LandingInset,m.AgentRadius,3,"LandingInset");
            Range(m.JumpGap,0.1f,30,"JumpGap");Range(m.JumpRise,0.1f,20,"JumpRise");
            Range(m.DashGap,0.1f,30,"DashGap");Range(m.WallRunDistance,0.1f,40,"WallRunDistance");
            Range(m.WallRunRise,0,20,"WallRunRise");Range(m.MaxRampDegrees,1,40,"MaxRampDegrees");
            Range(c.ConnectorWidth,2*m.LandingInset+0.2f,10,"ConnectorWidth");
            if(c.Catalog.Length==0||c.Catalog.Length>128)throw new ArgumentException("Catalog size");
            var ids=new HashSet<string>();
            foreach(var s in c.Catalog)
            {
                if(s==null||string.IsNullOrWhiteSpace(s.Id)||!ids.Add(s.Id)||!Enum.IsDefined(typeof(ModuleKind),s.Kind))
                    throw new ArgumentException("Invalid or duplicate module ID/kind");
                Range(s.Width,c.ConnectorWidth+1,50,"Module width");Range(s.Length,c.ConnectorWidth+1,50,"Module length");
                Range(s.Thickness,0.1f,5,"Thickness");
            }
            foreach(ModuleKind kind in Enum.GetValues(typeof(ModuleKind)))
                if((kind!=ModuleKind.Secret||c.AlternateRoute)&&!c.Catalog.Any(s=>s.Kind==kind))
                    throw new ArgumentException("Missing module kind: "+kind);
        }
        private static bool OnPort(Point p,Module n,float width)
        {
            var d=p-n.Top;float x=Math.Abs(d.X),z=Math.Abs(d.Z);
            return Math.Abs(d.Y)<0.001f &&
                ((Math.Abs(x-n.Spec.Width/2)<0.001f && z+width/2<=n.Spec.Length/2+0.001f)||
                 (Math.Abs(z-n.Spec.Length/2)<0.001f && x+width/2<=n.Spec.Width/2+0.001f));
        }
        public static List<string> Validate(FloorLayout map,GenerationConfig c)
        {
            CheckConfig(c);var errors=new List<string>();
            if(map==null||map.Modules.Count==0) { errors.Add("Empty layout");return errors; }
            var nodes=new Dictionary<int,Module>();
            foreach(var n in map.Modules)
            {
                if(n==null||n.Spec==null||!Finite(n.Top.X)||!Finite(n.Top.Y)||!Finite(n.Top.Z)||nodes.ContainsKey(n.Id))
                { errors.Add("Invalid module/duplicate ID");continue; }
                nodes.Add(n.Id,n);
            }
            var starts=map.Modules.Where(n=>n!=null&&n.Spec!=null&&n.Spec.Kind==ModuleKind.Start).ToArray();
            var ends=map.Modules.Where(n=>n!=null&&n.Spec!=null&&n.Spec.Kind==ModuleKind.Portal).ToArray();
            if(starts.Length!=1||ends.Length!=1)errors.Add("Exactly one start and portal required");
            for(int i=0;i<map.Modules.Count;i++)for(int j=i+1;j<map.Modules.Count;j++)
            {
                var a=map.Modules[i];var b=map.Modules[j];if(a?.Spec==null||b?.Spec==null)continue;
                // Conservative: prohibit stacked platforms too; no hidden headroom assumptions.
                if(Math.Abs(a.Top.X-b.Top.X)<(a.Spec.Width+b.Spec.Width)/2-0.001f &&
                   Math.Abs(a.Top.Z-b.Top.Z)<(a.Spec.Length+b.Spec.Length)/2-0.001f)errors.Add("Platform footprint overlap");
            }
            var valid=new List<Connection>();
            foreach(var e in map.Connections)
            {
                if(e==null||!nodes.TryGetValue(e.From,out var a)||!nodes.TryGetValue(e.To,out var b)||e.From==e.To)
                { errors.Add("Invalid edge endpoint");continue; }
                var delta=e.Entry-e.Exit;float run=delta.HorizontalLength,rise=delta.Y;
                bool ok=Finite(run)&&Finite(rise)&&Finite(e.Width)&&e.Width>=2*c.Mobility.LandingInset+0.2f&&
                    run>0.01f&&rise>=-0.001f&&OnPort(e.Exit,a,e.Width)&&OnPort(e.Entry,b,e.Width);
                // The first grammar uses cardinal connectors only. Both ports must face the gap.
                bool alongX=Math.Abs(delta.Z)<0.001f&&Math.Abs(delta.X)>0.01f;
                bool alongZ=Math.Abs(delta.X)<0.001f&&Math.Abs(delta.Z)>0.01f;
                ok&=(alongX&&(e.Exit.X-a.Top.X)*delta.X>0&&(e.Entry.X-b.Top.X)*delta.X<0)||
                    (alongZ&&(e.Exit.Z-a.Top.Z)*delta.Z>0&&(e.Entry.Z-b.Top.Z)*delta.Z<0);
                // Reserve a clear corridor in plan view, including the lateral margin.
                foreach(var obstacle in nodes.Values)
                {
                    if(obstacle.Id==e.From||obstacle.Id==e.To)continue;
                    float minX=Math.Min(e.Exit.X,e.Entry.X)-(alongZ?e.Width/2:0);
                    float maxX=Math.Max(e.Exit.X,e.Entry.X)+(alongZ?e.Width/2:0);
                    float minZ=Math.Min(e.Exit.Z,e.Entry.Z)-(alongX?e.Width/2:0);
                    float maxZ=Math.Max(e.Exit.Z,e.Entry.Z)+(alongX?e.Width/2:0);
                    if(minX<obstacle.Top.X+obstacle.Spec.Width/2-0.001f&&maxX>obstacle.Top.X-obstacle.Spec.Width/2+0.001f&&
                        minZ<obstacle.Top.Z+obstacle.Spec.Length/2-0.001f&&maxZ>obstacle.Top.Z-obstacle.Spec.Length/2+0.001f)ok=false;
                }
                var m=c.Mobility;
                switch(e.Travel)
                {
                    case Travel.Ramp: ok&=Math.Atan2(Math.Max(0,rise),run)*180/Math.PI<=m.MaxRampDegrees+0.001;break;
                    case Travel.Jump: ok&=(run+2*m.LandingInset)/m.JumpGap+Math.Max(0,rise)/m.JumpRise<=1.0001f;break;
                    case Travel.Dash: ok&=m.AllowDash&&Math.Abs(rise)<0.001f&&run+2*m.LandingInset<=m.DashGap;break;
                    // Wall-run geometry/entry physics not certified: never accept an unsupported edge.
                    case Travel.WallRun: ok=false;break;
                    default: ok=false;break;
                }
                if(ok)valid.Add(e);else errors.Add("Incompatible connection "+e.From+"->"+e.To);
            }
            if(starts.Length==1&&ends.Length==1)
            {
                foreach(bool mainOnly in new[]{false,true})
                {
                    var seen=new HashSet<int>{starts[0].Id};bool changed;
                    do { changed=false;foreach(var e in valid)if((!mainOnly||e.Main)&&seen.Contains(e.From))changed|=seen.Add(e.To); }while(changed);
                    if(!seen.Contains(ends[0].Id))errors.Add(mainOnly?"Main portal unreachable":"Portal unreachable");
                    if(!mainOnly&&seen.Count!=nodes.Count)errors.Add("Orphan module");
                }
                if(Math.Abs(ends[0].Top.Y-starts[0].Top.Y-c.TotalHeight)>0.01f)errors.Add("Wrong total height");
                if(nodes.Values.Any(n=>n.Top.Y>ends[0].Top.Y+0.001f))errors.Add("Portal is not summit");
            }
            foreach(var marker in map.Markers)
            {
                if(marker==null||!nodes.TryGetValue(marker.ModuleId,out var n)) { errors.Add("Invalid marker module");continue; }
                var d=marker.Position-n.Top;float inset=c.Mobility.LandingInset;
                if(!Finite(d.X)||!Finite(d.Y)||!Finite(d.Z)||Math.Abs(d.Y)>0.001f||
                    Math.Abs(d.X)>n.Spec.Width/2-inset||Math.Abs(d.Z)>n.Spec.Length/2-inset)errors.Add("Unsafe marker");
            }
            if(map.Markers.Count(m=>m!=null&&m.Kind==MarkerKind.Start)!=1||map.Markers.Count(m=>m!=null&&m.Kind==MarkerKind.Portal)!=1)
                errors.Add("Missing/duplicate start or portal marker");
            return errors;
        }
    }
}
