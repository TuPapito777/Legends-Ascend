using System;
using UnityEngine;
namespace LegendsAscend.SwordThrow.Vfx
{
    [DefaultExecutionOrder(11200), DisallowMultipleComponent]
    public sealed class ZVfxPool : MonoBehaviour
    {
        [Serializable] public struct Entry { public ZVfxInstance Prefab; [Min(1)] public int Capacity; }
        public Entry[] Entries=Array.Empty<Entry>();
        ZVfxInstance[][] slots; Transform root;
        public int DroppedRequests { get; private set; }
        public void Warm()
        {
            if(slots!=null)return;
            root=new GameObject("Z VFX pool (world)").transform;
            slots=new ZVfxInstance[Entries.Length][];
            for(int i=0;i<Entries.Length;i++)
            {
                slots[i]=new ZVfxInstance[Mathf.Max(1,Entries[i].Capacity)];
                if(!Entries[i].Prefab)continue;
                for(int j=0;j<slots[i].Length;j++) { var v=Instantiate(Entries[i].Prefab,root); v.Initialize(); v.Return(); slots[i][j]=v; }
            }
        }
        public ZVfxInstance Rent(ZVfxInstance prefab,Vector3 point,Quaternion rotation,float life,float scale,Color energy,Color core,Color dark,float intensity,float quantity)
        {
            if(!isActiveAndEnabled || !prefab)return null; Warm();
            for(int i=0;i<Entries.Length;i++)if(Entries[i].Prefab==prefab)
                for(int j=0;j<slots[i].Length;j++)if(slots[i][j] && !slots[i][j].Busy)
                { var v=slots[i][j]; v.Begin(point,rotation,life,scale,energy,core,dark,intensity,quantity); return v; }
            DroppedRequests++; return null;
        }
        void LateUpdate()
        { if(slots==null)return; for(int i=0;i<slots.Length;i++)for(int j=0;j<slots[i].Length;j++)if(slots[i][j] && slots[i][j].Busy)slots[i][j].Tick(Time.deltaTime); }
        public void ReturnAll()
        { if(slots==null)return; for(int i=0;i<slots.Length;i++)for(int j=0;j<slots[i].Length;j++)if(slots[i][j])slots[i][j].Return(); }
        void OnDisable() { ReturnAll(); }
        void OnDestroy() { if(root)Destroy(root.gameObject); }
    }
}
