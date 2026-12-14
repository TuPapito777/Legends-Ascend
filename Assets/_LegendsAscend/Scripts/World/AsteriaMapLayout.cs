using System;
using UnityEngine;

namespace LegendsAscend.World
{
    public sealed class AsteriaMapLayout : ScriptableObject
    {
        [Serializable] public struct Lake { public string id; public Vector2 center, axes; }
        [Serializable] public struct Cave { public string id, prefab; public Vector2 center; public float yaw, scale; }
        [Serializable] public struct Plant { public string guid; public int originalCount; }
        public int seed, trees;
        [Range(0,1)] public float coniferFraction, mapleFraction;
        public float spacing, extent, edge, groveRadius, cityRadius, retain, fallY, cloudY, wallHeight;
        public Vector2[] groves, river, road, towerRoad;
        public Lake[] lakes;
        public Cave[] caves;
        public Plant[] plants;
        public string[] oldTrees, treePrefabs;
        public string cavePrefab, waterfallPrefab;
        // Mouth relative to the pivot in metres for the 50 m import, before instance yaw.
        public Vector3 mouth;
        public float ridgeWidth, ridgeRise;
        public float horizonRadius;
    }
}
