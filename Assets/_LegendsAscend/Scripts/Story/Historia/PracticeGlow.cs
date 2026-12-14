using System.Collections.Generic;
using UnityEngine;

namespace LegendsAscend.Story
{
    // Solo las copias temporales del objetivo activo reciben emisión.
    public sealed class PracticeGlow : MonoBehaviour
    {
        readonly List<(MeshRenderer renderer,Material[] original)> targets=new();
        readonly Dictionary<Material,Material> copies=new();
        static readonly int Emission=Shader.PropertyToID("_EmissionColor");
        World.AsteriaGate gate;
        float intensity;
        internal float Intensity=>intensity;

        void Awake()
        {
            gate=GetComponent<World.AsteriaGate>();
            foreach(var r in GetComponentsInChildren<MeshRenderer>())
            {
                if(!r.enabled)continue;
                var mats=r.sharedMaterials;
                targets.Add((r,r.sharedMaterials));
                for(int i=0;i<mats.Length;i++)
                {
                    var source=mats[i];
                    if(!source)continue;
                    if(!copies.TryGetValue(source,out var copy))
                    {
                        copies[source]=copy=new Material(source);
                        if(copy.HasProperty(Emission))copy.EnableKeyword("_EMISSION");
                    }
                    mats[i]=copy;
                }
                r.sharedMaterials=mats;
            }
        }

        void Update()
        {
            intensity=Mathf.MoveTowards(intensity,1f,Time.deltaTime*4);
            float pulse=intensity*(.75f+.25f*Mathf.Sin(Time.time*3.5f));
            foreach(var pair in copies)
            {
                var mat=pair.Value;
                if(!mat || !pair.Key)continue;
                var gold=new Color(1,.52f,.065f,0)*pulse;
                if(mat.HasProperty(Emission))mat.SetColor(Emission,pair.Key.GetColor(Emission)+gold*(gate ? .85f : 1.6f));
                if(mat.HasProperty("_BaseColor"))mat.color=pair.Key.color+gold*.32f;
            }
        }

        public void Clear()
        {
            enabled=false;
            foreach(var pair in targets)if(pair.renderer)pair.renderer.sharedMaterials=pair.original;
            foreach(var mat in copies.Values)if(mat)Destroy(mat);
            targets.Clear();
            copies.Clear();
        }
        void OnDestroy()=>Clear();
    }
}
