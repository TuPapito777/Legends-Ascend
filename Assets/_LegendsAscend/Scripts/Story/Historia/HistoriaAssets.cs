using UnityEngine;
namespace LegendsAscend.Story
{
    /// <summary>Referencias a prefabs existentes; no contiene estado mutable de partida.</summary>
    public sealed class HistoriaAssets : ScriptableObject
    {
        public StoryCastVisuals Cast;
        public GameObject Zoe, Ren;
        public float ElfHealth = 90, YetiHealth = 810, MinotaurHealth = 800;
        public float AllyDamage = 24, AllyInterval = 2.5f, EscortSpeed = 3.5f;
        public float AmbientInterval = 12f;
    }
}
