using LegendsAscend.Combat;
using LegendsAscend.Progression;
using LegendsAscend.Save;
using UnityEngine;

namespace LegendsAscend.Pickups
{
    /// <summary>
    /// Objeto de exploración en el mapa. Flota y gira; al acercarse el jugador vuela hacia él (imán) y se aplica.
    /// Únicos (piedra, fragmento, corazón, esquirla): se recogen una vez por partida con un PickupId estable.
    /// Consumibles (maná, sangre): reaparecen y no se gastan si el recurso ya está lleno.
    /// Valores provisionales, editables en el Inspector.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class WorldPickup : MonoBehaviour
    {
        public PickupKind Kind = PickupKind.StoneFragment;
        [Tooltip("Id estable y único para los objetos únicos, p. ej. \"asteria.ext.stone01\". Vacío en consumibles.")]
        public string PickupId = "";
        [Min(1)] public int Amount = 1;

        [Header("Consumibles")]
        [Range(0f, 1f)] public float RestoreFraction = 0.4f;
        [Min(1f)] public float RespawnSeconds = 75f;

        [Header("Esquirla del portal")]
        [Min(0)] public int Xp = 60;
        [Min(0)] public int Coins = 25;

        [Header("Presentación")]
        public Transform Visual;
        public float MagnetRadius = 3.2f;
        public float CollectRadius = 0.9f;
        public float MagnetSpeed = 14f;
        public float BobAmplitude = 0.18f, BobFrequency = 1.7f, SpinDegrees = 70f;
        public Color GlowColor = new Color(0.4f, 0.8f, 1f);
        [Tooltip("Material aditivo de las chispas del estallido (textura suave).")]
        public Material BurstMaterial;

        Transform player;
        PlayerProgression progression;
        Vector3 home;
        float phase, respawnAt = -1f, nextSearch;
        bool flying, hidden;

        public bool IsUnique => PickupEffects.IsUnique(Kind);

        void Start()
        {
            home = transform.position;
            phase = Random.value * 6.28f;
            if (!Visual && transform.childCount > 0) Visual = transform.GetChild(0);
            if (IsUnique)
            {
                if (!StorySave.IsValidId(PickupId)) Debug.LogWarning($"WorldPickup: PickupId no válido en {name}", this);
                else if (SaveService.Current.World.IsCollected(PickupId)) { gameObject.SetActive(false); return; }
            }
        }

        void Update()
        {
            if (hidden)
            {
                if (respawnAt >= 0f && Time.time >= respawnAt) SetHidden(false);
                return;
            }
            FindPlayer();
            float t = Time.time;
            if (!flying)
            {
                transform.position = home + Vector3.up * (Mathf.Sin(t * BobFrequency + phase) * BobAmplitude);
                if (Visual) Visual.Rotate(0f, SpinDegrees * Time.deltaTime, 0f, Space.World);
            }
            if (!player) return;
            Vector3 target = player.position + Vector3.up * 1.0f;
            float d = Vector3.Distance(transform.position, target);
            if (!flying && d <= MagnetRadius && CanApply()) flying = true;
            if (!flying) return;
            if (d > MagnetRadius * 2.5f) { flying = false; return; } // el jugador se alejó (dash): vuelve a su sitio
            transform.position = Vector3.MoveTowards(transform.position, target, (MagnetSpeed + (MagnetRadius - d) * 4f) * Time.deltaTime);
            if (Visual) Visual.Rotate(0f, SpinDegrees * 6f * Time.deltaTime, 0f, Space.World);
            if (Vector3.Distance(transform.position, target) <= CollectRadius) Collect();
        }

        void FindPlayer()
        {
            if (player || Time.time < nextSearch) return;
            nextSearch = Time.time + 0.5f;
            progression = FindAnyObjectByType<PlayerProgression>();
            player = progression ? progression.transform : null;
        }

        bool CanApply() => PickupEffects.CanApply(Kind, progression);

        void Collect()
        {
            flying = false;
            if (!progression || !CanApply()) { transform.position = home; return; }
            if (IsUnique && StorySave.IsValidId(PickupId) && !SaveService.Current.World.MarkCollected(PickupId)) { gameObject.SetActive(false); return; }

            string label = Apply();
            Vector3 at = transform.position;
            PickupFeedback.Play(at, GlowColor, BurstMaterial, label,Kind == PickupKind.SkillStone || Kind == PickupKind.CrystalHeart || Kind == PickupKind.PortalFragment);
            PickupEvents.Raise(Kind, at, player);

            if (IsUnique) { gameObject.SetActive(false); return; }
            transform.position = home;
            respawnAt = Time.time + RespawnSeconds;
            SetHidden(true);
        }

        string Apply() => PickupEffects.Apply(Kind, progression, Amount, RestoreFraction, Xp, Coins);

        void SetHidden(bool value)
        {
            hidden = value;
            if (!value) respawnAt = -1f;
            foreach (var r in GetComponentsInChildren<Renderer>(true)) r.enabled = !value;
            foreach (var l in GetComponentsInChildren<Light>(true)) l.enabled = !value;
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = GlowColor; Gizmos.DrawWireSphere(Application.isPlaying ? home : transform.position, MagnetRadius);
        }
    }
}
