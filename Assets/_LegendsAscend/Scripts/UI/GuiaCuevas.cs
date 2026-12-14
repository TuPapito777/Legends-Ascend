using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace LegendsAscend.UI
{
    internal sealed class GuiaCuevas
    {
        public int Zone { get; private set; } = -1;
        public int Target { get; private set; } = -1;
        public readonly List<Vector2> Points = new List<Vector2>();
        readonly NavMeshPath path = new NavMeshPath();
        readonly Vector3[] corners = new Vector3[256];
        Vector2 planned;
        int previousZone = -1;
        float retry;

        public void Clear()
        {
            Zone = Target = previousZone = -1;
            Points.Clear();
        }

        public void Toggle(int zone, int target, AtlasExploracion data)
        {
            bool remove = Zone == zone && Target == target;
            Clear();
            if (remove) return;
            Zone = zone;
            Target = target;
            Refresh(data);
        }

        public void Refresh(AtlasExploracion data)
        {
            if (Target < 0) return;
            if (Zone != data.Current || !data.Ready)
            {
                previousZone = -1;
                Points.Clear();
                return;
            }
            var from = data.Position;
            if (previousZone == Zone && (from-planned).sqrMagnitude < 16 && Time.unscaledTime < retry)
            {
                Points[0] = from;
                return;
            }
            previousZone = Zone;
            planned = from;
            retry = Time.unscaledTime + 1.5f;
            var to = data.Destinations[Zone][Target];
            Points.Clear();
            Points.Add(from);
            // El NavMesh de las bestias solo cubre una parte del mundo en Hielo.
            // No dirigir al jugador hacia el final de un camino parcial.
            if (data.Cave == 0 && NavMesh.SamplePosition(data.PlayerPosition,out var start,12,NavMesh.AllAreas))
            {
                var goal = new Vector3(to.x,start.position.y,to.y);
                foreach (var terrain in Terrain.activeTerrains)
                {
                    var local = goal - terrain.transform.position;
                    var size = terrain.terrainData.size;
                    if (local.x<0 || local.z<0 || local.x>size.x || local.z>size.z) continue;
                    goal.y = terrain.SampleHeight(goal)+terrain.transform.position.y;
                    break;
                }
                if (NavMesh.SamplePosition(goal,out var end,18,NavMesh.AllAreas)
                    && NavMesh.CalculatePath(start.position,end.position,NavMesh.AllAreas,path)
                    && path.status == NavMeshPathStatus.PathComplete)
                {
                    int n = path.GetCornersNonAlloc(corners);
                    if (n < corners.Length)
                        for (int i=1;i<n;i++) Points.Add(new Vector2(corners[i].x,corners[i].z));
                }
            }
            Points.Add(to);
        }
    }
}
