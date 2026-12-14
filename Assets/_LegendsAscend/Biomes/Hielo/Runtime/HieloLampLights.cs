using UnityEngine;

namespace LegendsAscend.Hielo
{
    /// <summary>
    /// The cave rock has the light of its crystal clusters baked in; this gives the same light to whatever uses real lighting
    /// (the character, the mountain) with a few point lights that move to the clusters nearest to the player. Presentation only.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HieloLampLights : MonoBehaviour
    {
        [SerializeField] private Vector4[] lamps;      // xyz position, w reach
        public float intensity = 3.2f;                  // provisional
        public Color color = new Color(0.18f, 0.55f, 1f);

        private const int Count = 4;
        private readonly Light[] lights = new Light[Count];
        private readonly int[] chosen = new int[Count];
        private Transform player;
        private readonly System.Collections.Generic.List<Vector4> spots = new System.Collections.Generic.List<Vector4>();
        private float next;

        public int LampCount => lamps == null ? 0 : lamps.Length;
        public void Configure(Vector4[] spots) => lamps = spots;

        private void OnDisable() { for (int i = 0; i < Count; i++) if (lights[i]) lights[i].enabled = false; }

        private void Update()
        {
            if (lamps == null || lamps.Length == 0 || Time.time < next) return;
            // the woken clusters of this cave count as one more lamp each, so they light the character too
            spots.Clear(); spots.AddRange(lamps);
            foreach (var cluster in HieloRacimo.Active)
            {
                if (cluster.Charge < 0.05f || !cluster.transform.IsChildOf(transform)) continue;
                Vector3 p = cluster.LightPoint;
                spots.Add(new Vector4(p.x, p.y, p.z, cluster.reach * 0.6f * cluster.Charge));
            }
            next = Time.time + 0.15f;
            if (!player)
            {
                var tagged = GameObject.FindWithTag("Player");
                var body = tagged ? null : FindFirstObjectByType<CharacterController>();
                player = tagged ? tagged.transform : body ? body.transform : null;
                if (!player) return;
            }
            Vector3 at = player.position;
            for (int i = 0; i < Count; i++)
            {
                int best = -1; float bd = 30f * 30f;
                for (int k = 0; k < spots.Count; k++)
                {
                    float d = ((Vector3)spots[k] - at).sqrMagnitude;
                    if (d >= bd) continue;
                    bool taken = false;
                    for (int j = 0; j < i; j++) if (chosen[j] == k) taken = true;
                    if (!taken) { bd = d; best = k; }
                }
                chosen[i] = best;
                var l = lights[i];
                if (best < 0) { if (l) l.enabled = false; continue; }
                if (!l)
                {
                    l = lights[i] = new GameObject("Luz_Cristal_" + i).AddComponent<Light>();
                    l.transform.SetParent(transform, false);
                    l.type = LightType.Point; l.shadows = LightShadows.None;
                }
                l.enabled = true; l.color = color; l.intensity = intensity;
                l.range = spots[best].w; l.transform.position = spots[best];
            }
        }
    }
}
