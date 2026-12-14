using UnityEngine;

namespace LegendsAscend.Tower
{
    public enum MissionKind { Purge, ShardHunt, Survive, Altars, Guardian, Elites }
    public enum BiomeKind { Volcanic, Forest, Ice, Arcane }

    /// <summary>«Ecos de la Torre»: modificador aleatorio (con semilla fija) de los pisos 6+. Cambia el ritmo de cada piso.</summary>
    public enum EchoKind { None, Fury, StoneBlood, Bounty, Frenzy, BrokenSky, Mist, GlassBones }

    /// <summary>Datos de diseño de un piso. Balance PROVISIONAL (26-11-2026; pisos 1–5 endurecidos el 28-11-2026), editable aquí.</summary>
    public sealed class FloorDefinition
    {
        public int Number;
        public string Title, Subtitle;
        public MissionKind Mission;
        public BiomeKind Biome;
        public EchoKind Echo;
        public int Seed;
        public int InitialEnemies;      // enemigos al empezar
        public int MaxAlive;            // tope simultáneo durante oleadas/respawn
        public float RespawnEvery;      // s entre refuerzos (0 = sin refuerzos)
        public float EnemyHealth;       // vida de cada enemigo común
        public float DamageMultiplier;  // sobre ForestComboSettings.Damage
        public float SpeedMultiplier;   // sobre la velocidad de persecución
        public float BetweenCombos;     // s entre combos de cada enemigo
        public int PurgeGoal;           // Purge
        public int Shards;              // ShardHunt
        public float SurviveSeconds;    // Survive
        public int AltarCount;          // Altars
        public float AltarSeconds;      // Altars: tiempo dentro para activar
        public int EliteCount;          // Elites
        public float GuardianHealth;    // Guardian
        public string GuardianName;
        public float MeteorEvery;       // peligro del cielo (meteoritos, carámbanos, esporas, rayos). 0 = sin él
        public float DropChance = -1f;  // -1 = el de la progresión
        public float FogMultiplier = 1f;
        public int LavaPools;
        public float ArenaRadius;
        public string[] Echoes;         // frases de los hermanos al empezar el piso (vacío = ninguna)
    }

    public static class FloorCatalog
    {
        public const int LastFloorOfMilestone = 20;

        public static string BiomeName(BiomeKind b) =>
            b == BiomeKind.Forest ? "Bosque de los Ecos" : b == BiomeKind.Ice ? "Glaciar del Silencio" : b == BiomeKind.Arcane ? "Abismo Arcano" : "Corazón Volcánico";

        public static BiomeKind BiomeOf(int floor) =>
            floor <= 5 ? BiomeKind.Volcanic : floor <= 10 ? BiomeKind.Forest : floor <= 15 ? BiomeKind.Ice : BiomeKind.Arcane;

        public static string EchoName(EchoKind e)
        {
            switch (e)
            {
                case EchoKind.Fury: return "Eco de Furia: las criaturas son más rápidas";
                case EchoKind.StoneBlood: return "Eco de Sangre de Piedra: las criaturas aguantan más";
                case EchoKind.Bounty: return "Eco de Botín: más orbes al derrotar criaturas";
                case EchoKind.Frenzy: return "Eco de Frenesí: más criaturas a la vez";
                case EchoKind.BrokenSky: return "Eco de Cielo Roto: el cielo cae más a menudo";
                case EchoKind.Mist: return "Eco de Niebla: apenas se ve el horizonte";
                case EchoKind.GlassBones: return "Eco de Huesos de Cristal: todos golpean más fuerte";
                default: return "";
            }
        }

        public static FloorDefinition Get(int floor)
        {
            floor = Mathf.Clamp(floor, 1, LastFloorOfMilestone);
            var d = floor <= 5 ? Volcanic(floor) : Generated(floor);
            d.Biome = BiomeOf(floor);
            d.Echoes = EchoLinesFor(floor);
            if (floor >= 6) ApplyEcho(d);
            return d;
        }

        // Pisos 1–5: diseñados a mano (primer tramo, volcánico).
        static FloorDefinition Volcanic(int floor)
        {
            switch (floor)
            {
                case 1: return new FloorDefinition {
                    Number = 1, Title = "Piso 1 — Umbral de Ceniza", Subtitle = "Purga a las criaturas que custodian el portal",
                    Mission = MissionKind.Purge, Seed = 1101, InitialEnemies = 6, MaxAlive = 7, RespawnEvery = 8f,
                    EnemyHealth = 120f, DamageMultiplier = 1.05f, SpeedMultiplier = 1.03f, BetweenCombos = 3.8f,
                    PurgeGoal = 12, MeteorEvery = 0f, LavaPools = 3, ArenaRadius = 34f };
                case 2: return new FloorDefinition {
                    Number = 2, Title = "Piso 2 — Grietas de Magma", Subtitle = "Encuentra los 3 fragmentos del portal",
                    Mission = MissionKind.ShardHunt, Seed = 2202, InitialEnemies = 7, MaxAlive = 8, RespawnEvery = 6.5f,
                    EnemyHealth = 140f, DamageMultiplier = 1.2f, SpeedMultiplier = 1.06f, BetweenCombos = 3.4f,
                    Shards = 3, MeteorEvery = 0f, LavaPools = 5, ArenaRadius = 40f };
                case 3: return new FloorDefinition {
                    Number = 3, Title = "Piso 3 — Lluvia de Fuego", Subtitle = "Sobrevive hasta que el portal despierte",
                    Mission = MissionKind.Survive, Seed = 3303, InitialEnemies = 5, MaxAlive = 10, RespawnEvery = 4f,
                    EnemyHealth = 150f, DamageMultiplier = 1.3f, SpeedMultiplier = 1.1f, BetweenCombos = 3.1f,
                    SurviveSeconds = 120f, MeteorEvery = 3.2f, LavaPools = 4, ArenaRadius = 36f };
                case 4: return new FloorDefinition {
                    Number = 4, Title = "Piso 4 — Altares Ardientes", Subtitle = "Activa los 3 altares para abrir el portal",
                    Mission = MissionKind.Altars, Seed = 4404, InitialEnemies = 6, MaxAlive = 9, RespawnEvery = 5f,
                    EnemyHealth = 170f, DamageMultiplier = 1.4f, SpeedMultiplier = 1.12f, BetweenCombos = 2.9f,
                    AltarCount = 3, AltarSeconds = 10f, MeteorEvery = 4.5f, LavaPools = 6, ArenaRadius = 42f };
                default: return new FloorDefinition {
                    Number = 5, Title = "Piso 5 — Trono del Guardián", Subtitle = "Derrota al Guardián de Magma",
                    Mission = MissionKind.Guardian, Seed = 5505, InitialEnemies = 3, MaxAlive = 5, RespawnEvery = 0f,
                    EnemyHealth = 170f, DamageMultiplier = 1.45f, SpeedMultiplier = 1.12f, BetweenCombos = 2.8f,
                    GuardianHealth = 3000f, GuardianName = "Guardián de Magma", MeteorEvery = 6f, LavaPools = 4, ArenaRadius = 30f };
            }
        }

        // Pisos 6–20: bloques de 5 por bioma. Orden dentro del bloque: purga · fragmentos · campeones · supervivencia/altares · guardián.
        static readonly string[][] Names = {
            new[] { "Raíces Hambrientas", "Claro de las Luciérnagas", "Cazadores del Musgo", "Hongos del Crepúsculo", "Corazón del Bosque" },
            new[] { "Ventisca Blanca", "Lago Quebrado", "Colmillos de Escarcha", "Cumbre del Silencio", "Trono Glacial" },
            new[] { "Umbral del Vacío", "Bibliotecas Rotas", "Ojos en la Oscuridad", "Lluvia de Estrellas Muertas", "Puerta del Abismo" } };
        static readonly string[] GuardianNames = { "Treant Ancestral", "Coloso de Hielo", "Heraldo del Vacío" };

        static FloorDefinition Generated(int floor)
        {
            int block = (floor - 6) / 5;          // 0 bosque, 1 hielo, 2 arcano
            int slot = (floor - 6) % 5;           // 0..4
            int step = floor - 5;                 // 1..15 (dificultad creciente)
            var d = new FloorDefinition
            {
                Number = floor, Seed = 7000 + floor * 131,
                EnemyHealth = 170f + 22f * step,
                DamageMultiplier = 1.4f + 0.06f * step,
                SpeedMultiplier = Mathf.Min(1.32f, 1.1f + 0.015f * step),
                BetweenCombos = Mathf.Max(1.8f, 3f - 0.08f * step),
                InitialEnemies = 5 + block, MaxAlive = 7 + block * 2, RespawnEvery = Mathf.Max(3f, 5.5f - 0.15f * step),
                LavaPools = 4 + block, ArenaRadius = 36f + slot * 1.5f,
                MeteorEvery = block == 0 ? 0f : 5.5f - block,
            };
            switch (slot)
            {
                case 0: d.Mission = MissionKind.Purge; d.PurgeGoal = 12 + block * 2; break;
                case 1: d.Mission = MissionKind.ShardHunt; d.Shards = 3 + (block >= 1 ? 1 : 0); break;
                case 2: d.Mission = MissionKind.Elites; d.EliteCount = 3; break;
                case 3:
                    if (block == 1) { d.Mission = MissionKind.Altars; d.AltarCount = 3; d.AltarSeconds = 9f + block; }
                    else { d.Mission = MissionKind.Survive; d.SurviveSeconds = 120f + block * 15f; d.MeteorEvery = Mathf.Max(2.6f, 4f - block * 0.4f); }
                    break;
                default:
                    d.Mission = MissionKind.Guardian; d.InitialEnemies = 2 + block; d.MaxAlive = 4 + block; d.RespawnEvery = 0f;
                    d.GuardianHealth = 2600f * (1.45f + 0.5f * block); d.GuardianName = GuardianNames[block]; d.ArenaRadius = 32f;
                    break;
            }
            d.Title = $"Piso {floor} — {Names[block][slot]}";
            d.Subtitle = MissionSubtitle(d);
            return d;
        }

        static string MissionSubtitle(FloorDefinition d)
        {
            switch (d.Mission)
            {
                case MissionKind.Purge: return $"Derrota a {d.PurgeGoal} criaturas";
                case MissionKind.ShardHunt: return $"Encuentra los {d.Shards} fragmentos del portal";
                case MissionKind.Elites: return $"Caza a los {d.EliteCount} campeones marcados";
                case MissionKind.Survive: return "Sobrevive hasta que el portal despierte";
                case MissionKind.Altars: return $"Activa los {d.AltarCount} altares";
                default: return "Derrota al " + d.GuardianName;
            }
        }

        static void ApplyEcho(FloorDefinition d)
        {
            var values = (EchoKind[])System.Enum.GetValues(typeof(EchoKind));
            var rng = new System.Random(d.Seed * 7 + 3);
            d.Echo = values[1 + rng.Next(values.Length - 1)];
            switch (d.Echo)
            {
                case EchoKind.Fury: d.SpeedMultiplier *= 1.12f; d.BetweenCombos *= 0.85f; break;
                case EchoKind.StoneBlood: d.EnemyHealth *= 1.3f; d.GuardianHealth *= 1.15f; break;
                case EchoKind.Bounty: d.DropChance = 0.6f; break;
                case EchoKind.Frenzy: d.MaxAlive += 3; d.RespawnEvery = Mathf.Max(2.5f, d.RespawnEvery * 0.8f); break;
                case EchoKind.BrokenSky: d.MeteorEvery = d.MeteorEvery > 0f ? d.MeteorEvery * 0.6f : 4.5f; break;
                case EchoKind.Mist: d.FogMultiplier = 2.6f; break;
                case EchoKind.GlassBones: d.DamageMultiplier *= 1.25f; break;
            }
            if (d.Mission != MissionKind.Guardian || d.Echo == EchoKind.Bounty || d.Echo == EchoKind.Mist)
                d.Subtitle += "\n" + EchoName(d.Echo);
        }

        // Los hermanos se dejan oír en algunos pisos (Docs/HISTORIA_SAGA.md §4: Vael en el 5, el segundo hermano en el 10).
        static string[] EchoLinesFor(int floor)
        {
            switch (floor)
            {
                case 1: return new[] { "La torre se cierra a tu espalda…", "Vael: «¿Ya has entrado, hermanito? Sube. Te estaré esperando.»" };
                case 5: return new[] { "Vael: «El Guardián de Magma… a mí me duró tres segundos.»", "Vael: «Si caes aquí, nunca sabrás quién eres.»" };
                case 6: return new[] { "Un bosque dentro de la torre. Los árboles susurran tu nombre." };
                case 10: return new[] { "Una voz grave, distinta a la de Vael, retumba entre los árboles:", "???: «Así que tú eres el que se llevaron. Padre tenía razón: tienes sus ojos.»", "Draven: «Llega hasta arriba, si puedes. Allí hablaremos.»" };
                case 11: return new[] { "El frío corta la piel. Aquí arriba nada parece vivo." };
                case 15: return new[] { "Vael: «¿Todavía sigues? Draven dice que te deje crecer. Yo digo que te rompa ya.»" };
                case 16: return new[] { "La luz se dobla. El suelo flota sobre el vacío.", "Algo enorme respira bajo la torre, encadenado." };
                case 20: return new[] { "Draven: «Detrás de esa puerta empieza lo de verdad.»", "Vael: «Gana, hermanito. Quiero que llegues entero.»" };
                default: return new string[0];
            }
        }
    }

    /// <summary>Estado de la sesión entre escenas (no se guarda en disco: el guardado lo lleva SaveService).</summary>
    public static class FloorSession
    {
        public const string MenuScene = "MainMenu";
        public const string FloorScene = "TowerFloor";
        public static int Floor = 1;
        public static int Deaths;
    }
}
