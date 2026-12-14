using LegendsAscend.Combat;
using UnityEngine;

namespace LegendsAscend.Progression
{
    public enum OrbKind { Health = 0, Mana = 1 }

    /// <summary>
    /// Contact pickup (trigger collider). Restores a fraction of the player's maximum HP or MP, instantly.
    /// Fixed map orbs hide and reappear after the respawn time; dropped orbs are destroyed when taken.
    /// An orb is not consumed if it would restore nothing (resource already full).
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public sealed class ResourceOrb : MonoBehaviour
    {
        static Material healthMat, manaMat;   // compartidos por todos los orbes provisionales
        public OrbKind Kind = OrbKind.Health;
        [Tooltip("Fraction of the maximum restored. Negative = use the ProgressionTuning value for this kind.")]
        public float FractionOverride = -1f;
        [Tooltip("Multiplier on the tuning fraction (drops use ProgressionTuning.DropOrbScale).")]
        [Range(0f, 1f)] public float Scale = 1f;
        [Tooltip("Map orbs reappear; dropped orbs are destroyed.")]
        public bool Respawns = true;
        [Tooltip("Negative = ProgressionTuning.FixedOrbRespawnSeconds.")]
        public float RespawnSecondsOverride = -1f;
        [Tooltip("Visual children hidden while waiting to respawn (defaults to all renderers).")]
        public GameObject Visual;

        Collider trigger;
        float respawnAt = -1f;

        void Awake()
        {
            trigger = GetComponent<Collider>();
            trigger.isTrigger = true;
        }

        void Update()
        {
            if(storyDrop && respawnAt<0 && Time.time>=nextCheck)
            {
                // Un CharacterController puede aparecer dentro del frasco sin emitir OnTriggerEnter.
                nextCheck=Time.time+.1f;
                var hero=Hero;
                if(hero && (hero.position+Vector3.up*.65f-transform.position).sqrMagnitude<=1.21f)
                    CollectHealing(hero);
            }
            if (respawnAt >= 0f && Time.time >= respawnAt) { respawnAt = -1f; SetAvailable(true); }
        }

        internal static bool GivesHealing(bool guaranteed,float roll) => guaranteed || roll < .5f;
        bool storyDrop;
        float nextCheck;
        static Transform Hero => Story.HistoriaDirector.Instance ? Story.HistoriaDirector.Instance.Player : Personajes.PersonajeJugable.TransformActivo;
        void CollectHealing(Transform hero)
        {
            var hp=hero.GetComponentInChildren<Health>();
            if(!hp || !hp.IsAlive || hp.Heal(hp.MaximumHealth*FractionOverride)<=0)return;
            respawnAt=float.PositiveInfinity;
            trigger.enabled=false;
            Destroy(gameObject);
        }
        public static ResourceOrb HealingDrop(Vector3 point)
        {
            var orb=CreatePrimitive(OrbKind.Health,point,false,1f);
            orb.FractionOverride=.30f;
            orb.storyDrop=true;
            Destroy(orb.gameObject,90f);
            return orb;
        }

        void OnTriggerEnter(Collider other)
        {
            if (respawnAt >= 0f) return;
            if(storyDrop)
            {
                var hero=Hero;
                if(hero && other.transform.IsChildOf(hero))CollectHealing(hero);
                return;
            }
            var player = other.GetComponentInParent<PlayerProgression>();
            if (!player) return;
            var tuning = player.Tuning;
            float baseFraction = FractionOverride >= 0f ? FractionOverride
                : Kind == OrbKind.Health ? tuning.HealthOrbFraction : tuning.ManaOrbFraction;
            float fraction = Mathf.Clamp01(baseFraction * Mathf.Clamp01(Scale));
            if (!Consume(player, fraction)) return;

            if (!Respawns) { Destroy(gameObject); return; }
            float wait = RespawnSecondsOverride >= 0f ? RespawnSecondsOverride : tuning.FixedOrbRespawnSeconds;
            respawnAt = Time.time + wait;
            SetAvailable(false);
        }

        bool Consume(PlayerProgression player, float fraction)
        {
            if (Kind == OrbKind.Health)
            {
                var health = PlayerLookup.Find<Health>(player);
                return health && health.IsAlive && health.Heal(health.MaximumHealth * fraction) > 0f;
            }
            var mana = PlayerLookup.Find<PlayerMana>(player);
            return mana && mana.RestoreFraction(fraction) > 0f;
        }

        /// <summary>
        /// Provisional orb built from a primitive (no art assets): red = health, blue = mana. Used by drops when no
        /// prefab is configured. Replace with real art later.
        /// </summary>
        public static ResourceOrb CreatePrimitive(OrbKind kind, Vector3 position, bool respawns, float scale)
        {
            // Modelo Meshy (poción de sangre / frasco de maná) cuando existe (28-11-2026: la esfera emisiva ×2 se leía como una luz).
            var art = new GameObject(kind == OrbKind.Health ? "Orb_Health" : "Orb_Mana");
            art.transform.position = position;
            if (LegendsAscend.Pickups.PickupArt.Spawn(kind == OrbKind.Health ? LegendsAscend.Pickups.PickupKind.BloodPotion : LegendsAscend.Pickups.PickupKind.ManaFlask, art.transform, 0.7f))
            {
                var trig = art.AddComponent<SphereCollider>(); trig.radius = 0.6f;
                var o = art.AddComponent<ResourceOrb>();
                o.Kind = kind; o.Respawns = respawns; o.Scale = Mathf.Clamp01(scale);
                art.AddComponent<OrbBob>();
                return o;
            }
            if (Application.isPlaying) Object.Destroy(art); else Object.DestroyImmediate(art);

            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = kind == OrbKind.Health ? "Orb_Health (provisional)" : "Orb_Mana (provisional)";
            go.transform.position = position;
            go.transform.localScale = Vector3.one * 0.45f;
            var renderer = go.GetComponent<Renderer>();
            var shader = Shader.Find("Universal Render Pipeline/Lit"); if (!shader) shader = Shader.Find("Standard");
            if (renderer && shader)
            {
                // un material compartido por tipo (antes uno nuevo por orbe que nunca se destruía)
                ref Material shared = ref (kind == OrbKind.Health ? ref healthMat : ref manaMat);
                if (!shared)
                {
                    var color = kind == OrbKind.Health ? new Color(1f, 0.15f, 0.15f) : new Color(0.2f, 0.45f, 1f);
                    shared = new Material(shader) { name = "Orb_" + kind };
                    shared.SetColor("_BaseColor", color); shared.color = color;
                    shared.EnableKeyword("_EMISSION"); shared.SetColor("_EmissionColor", color * 2f);
                }
                renderer.sharedMaterial = shared;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            var orb = go.AddComponent<ResourceOrb>();
            orb.Kind = kind; orb.Respawns = respawns; orb.Scale = Mathf.Clamp01(scale);
            go.AddComponent<OrbBob>();
            return orb;
        }

        void SetAvailable(bool value)
        {
            trigger.enabled = value;
            if (Visual && Visual != gameObject) Visual.SetActive(value); // never deactivate the orb itself: Update must keep running
            else foreach (var r in GetComponentsInChildren<Renderer>(true)) r.enabled = value;
        }
    }
}
