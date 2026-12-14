using System;
using UnityEngine;

namespace LegendsAscend.Story
{
    /// <summary>
    /// World positions of Chapter 1 inside the Asteria copy (Story_Capitulo1). Measured from the layout dump of
    /// Test_Asteria_Matar10 (26-11-2026) and snapped to the NavMesh at runtime. Chosen by the VS Code session:
    /// Haro's house = Casa_Madera_018 (-23, 0, 4.6); training yard = open ground just north-east of it.
    /// All values are provisional and editable in the Inspector.
    /// </summary>
    [Serializable]
    public sealed class ChapterPoints
    {
        [Header("Casa de Haro y patio")]
        public Vector3 HaroHouse = new Vector3(-23f, 0f, 4.6f);
        public Vector3 HaroDoor = new Vector3(-17.8f, 0f, 4.6f);
        public Vector3 TrainingYard = new Vector3(-13f, 0f, 12f);
        [Header("Recorrido de la escena 2")]
        public Vector3 Guild = new Vector3(0.3f, 6.1f, 22f);   // mansion door, used as the guild
        public Vector3 Market = new Vector3(0f, 0.4f, -25f);
        public Vector3 GateInside = new Vector3(-1.4f, 0f, -55f);
        public Vector3 Gate = new Vector3(-1.4f, 0f, -66f);
        public Vector3 WallTop = new Vector3(-1.4f, 9f, -61f);
        [Header("Huida (escena 4)")]
        public Vector3[] Chase = {
            new Vector3(-1.4f, 0f, -48f), new Vector3(-10f, 0.4f, -26f), new Vector3(-14f, 0.4f, -8f), new Vector3(-15f, 0f, 6f)
        };
        [Header("Combate")]
        public Vector3 MarketStreet = new Vector3(-12f, 0.4f, -22f);
        public Vector3 Stairs = new Vector3(0f, 0.4f, -38f);
        public Vector3 BeforePlaza = new Vector3(0f, 0.4f, -27f);
        public Vector3 Fountain = new Vector3(0f, 0.4f, -22f);   // south rim of the monumental fountain
        public Vector3 PlazaCorner = new Vector3(12f, 0.4f, -20f);
        [Header("Final")]
        // 30-11-2026: al borde oeste del terreno (antes -1.4, 0, -190: encima del río y a 124 m de la puerta).
        // La altura y la puerta se recalculan en ChapterDirector.BuildRoadToTower según el terreno y la orientación.
        public Vector3 TowerBase = new Vector3(-300f, 0f, -104f);
        public Vector3 TowerDoor = new Vector3(-286f, 0f, -103f);
        public Vector3 TowerInterior = new Vector3(400f, 0f, 400f); // enclosed dark room built at runtime
    }
}
