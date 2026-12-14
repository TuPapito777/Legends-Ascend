using System;
using System.Collections.Generic;
using UnityEngine;

namespace LegendsAscend.Story
{
    /// <summary>
    /// Reparto visual de la historia (07-12-2026): nombre del actor → prefab del modelo (Tripo) que sustituye a la cápsula
    /// de reserva de <see cref="StoryActor"/>. Los nombres que no están aquí siguen usando la cápsula. Solo presentación.
    /// Lo crea «Legends Ascend/Historia/Crear reparto del Capítulo 1 (capitán y soldados)».
    /// </summary>
    [CreateAssetMenu(menuName = "Legends Ascend/Historia/Reparto visual")]
    public sealed class StoryCastVisuals : ScriptableObject
    {
        [Serializable]
        public struct Entry
        {
            public string Name;
            public GameObject Prefab;
            [Tooltip("Escala uniforme del modelo (1 = la del prefab).")] public float Scale;
        }
        public List<Entry> Entries = new List<Entry>();

        const string Path = "Story/Reparto_Cap1";
        static StoryCastVisuals cached; static bool loaded;
        public static StoryCastVisuals Current { get { if (!loaded) { loaded = true; cached = Resources.Load<StoryCastVisuals>(Path); } return cached; } }

        public bool TryGet(string name, out Entry entry)
        {
            foreach (var e in Entries)
                if (e.Prefab && string.Equals(e.Name, name, StringComparison.OrdinalIgnoreCase)) { entry = e; return true; }
            entry = default; return false;
        }
    }
}
