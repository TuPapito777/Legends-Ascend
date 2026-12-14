using LegendsAscend.Combat;
using LegendsAscend.Vfx.ReferenceEfectos;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.Experimental.Animations;

namespace LegendsAscend.Enemies.Beasts
{
    /// <summary>
    /// Especial del yeti (11-12-2026, referencia del usuario «especial yeti», clip Standing 2H Magic Attack 01):
    /// carga con aura helada y remolinos en las manos, explosión blanca hacia delante y una línea de picos de hielo de largo
    /// alcance. Si el frente de picos alcanza al jugador lo lanza por los aires (LaunchForces «Yeti.Special» de su reacción).
    /// Usa el combo como árbitro: mientras dura, Combo.ExternalAttack detiene el motor y el cerebro. Valores provisionales.
    /// </summary>
    public sealed class YetiFrostSpecial : MonoBehaviour, IDamageGuard
    {
        public const string AttackName = "Yeti.Special";
        enum Phase { Ready, Cast, Recover }

        public ForestCreatureCombo Combo;
        public Health Health;
        public CombatReaction Reaction;
        public Animator Animator;
        public AnimationClip Clip;
        public Material CrystalMaterial;
        public Color Frost = new Color(.62f, .88f, 1f, 1f), Deep = new Color(.2f, .55f, 1f, 1f);

        [Header("Cuándo (provisional)")]
        public float MinRange = 4f, MaxRange = 16f;
        [Min(1f)] public float Cooldown = 9f;
        [Tooltip("Primera vez que puede usarlo tras ver al jugador.")]
        public float FirstDelay = 4f;
        [Header("Clip")]
        [Min(.1f)] public float PlaybackSpeed = 1f;
        [Tooltip("Segundo del clip (a velocidad 1) en que las manos golpean: explosión y salida de los picos.")]
        public float ImpactTime = 1.1f;
        [Min(.02f)] public float BlendIn = .15f, BlendOut = .25f;
        [Header("Picos")]
        [Tooltip("Alcance del frente de picos (m).")]
        public float Reach = 16f;
        [Tooltip("Velocidad del frente de picos (m/s).")]
        public float WaveSpeed = 26f;
        [Tooltip("Mitad del ancho del frente (m): golpea a quien esté a menos de esto del eje.")]
        public float HalfWidth = 1.8f;
        public float Spacing = 1.1f, SpikeMinHeight = 1.4f, SpikeMaxHeight = 3.4f;
        public float Damage = 28f;

        Phase state;
        float t, cooldownUntil = -1f, front;
        Vector3 origin, dir;
        bool struck, impacted;
        uint swing = 7000;
        int nextSpike;
        PlayableGraph graph; AnimationPlayableOutput output; AnimationClipPlayable play;
        Transform leftHand, rightHand;

        public event System.Action IceReleased;
        public bool IsCasting => state != Phase.Ready;
        public int Uses { get; private set; }
        public int Hits { get; private set; }

        void Awake()
        {
            if (!Animator || !Clip) { enabled = false; return; }
            foreach (var tr in Animator.GetComponentsInChildren<Transform>(true))
            {
                if (tr.name == "Left_Hand") leftHand = tr;
                else if (tr.name == "Right_Hand") rightHand = tr;
            }
            graph = PlayableGraph.Create(name + "_YetiSpecial");
            output = AnimationPlayableOutput.Create(graph, "Special", Animator);
            output.SetSortingOrder(12); output.SetWeight(0f);
            output.SetAnimationStreamSource(AnimationStreamSource.PreviousInputs);
            play = AnimationClipPlayable.Create(graph, Clip); play.SetApplyFootIK(false);
            output.SetSourcePlayable(play); play.Pause();
            graph.Play();
        }

        int basicHits;
        bool counterPending, counterCast;
        float guardUntil;
        public int Counters {get;private set;}
        public void EnableStoryCounter()
        {
            Health.ConfigureGuard(this);
            Health.Damaged-=WatchBasic;
            Health.Damaged+=WatchBasic;
            Damage=27f;
        }
        public bool TryGuard(DamageRequest request) => isActiveAndEnabled && Time.time<guardUntil && LegendsAscend.Combat.Health.IsBasicHit(request.AttackName);
        void WatchBasic(DamageReport report)
        {
            if(!Health.IsAlive || !report.Request.Source || !LegendsAscend.Combat.Health.IsBasicHit(report.Request.AttackName))return;
            if(++basicHits<2)return;
            basicHits=0;counterPending=true;
            guardUntil=Time.time+1.35f;
            if(Reaction)Reaction.CancelCapture();
        }
        void OnDestroy()
        {
            if(Health)Health.Damaged-=WatchBasic;
            if (graph.IsValid()) graph.Destroy();
        }
        void OnDisable() { End(); counterPending=false; basicHits=0; guardUntil=0; }

        float S => transform.lossyScale.y;
        Vector3 Hands => leftHand && rightHand ? (leftHand.position + rightHand.position) * .5f : transform.position + Vector3.up * 1.4f * S + transform.forward * .5f * S;
        RefFx.TintScope Ice(float k = 1f) => RefFx.Tint(Frost * k, Deep, Color.white);

        void Update()
        {
            if (!Combo || !Health) return;
            if (!Health.IsAlive || !Combo.isActiveAndEnabled) { End(); return; }
            switch (state)
            {
                case Phase.Ready: TryStart(); break;
                case Phase.Cast: TickCast(Time.deltaTime); break;
                case Phase.Recover: TickRecover(Time.deltaTime); break;
            }
        }

        void TryStart()
        {
            var target = Combo.Target;
            if (!target || !target.IsAlive || !target.gameObject.activeInHierarchy) { cooldownUntil = -1f; return; }
            if(counterPending)
            {
                if(Reaction && (Reaction.Locked || (Reaction.Body && !Reaction.Body.isGrounded)))return;
                var offset=Vector3.ProjectOnPlane(target.transform.position-transform.position,Vector3.up);
                if(offset.sqrMagnitude>Reach*Reach)return;
                Combo.Cancel();
                counterPending=false;counterCast=true;Counters++;
                Begin(offset.sqrMagnitude>.001f?offset.normalized:transform.forward);
                guardUntil=Time.time+.52f;
                return;
            }
            if (cooldownUntil < 0f) { cooldownUntil = Time.time + FirstDelay; return; }
            if (Time.time < cooldownUntil || Combo.IsAttacking || (Reaction && Reaction.Locked)) return;
            if (Reaction && Reaction.Body && !Reaction.Body.isGrounded) return;
            Vector3 to = Vector3.ProjectOnPlane(target.transform.position - transform.position, Vector3.up);
            float d = to.magnitude;
            if (d < MinRange || d > MaxRange || Vector3.Angle(transform.forward, to) > 60f) return;
            Begin(to / Mathf.Max(.01f, d));
        }

        void Begin(Vector3 facing)
        {
            state = Phase.Cast; t = 0f; struck = false; impacted = false; nextSpike = 0; front = 0f; swing++; Uses++;
            Combo.ExternalAttack = true;
            dir = facing; transform.rotation = Quaternion.LookRotation(dir);
            play.SetTime(0); play.SetSpeed(CastSpeed); play.Play();
        }

        float CastSpeed=>counterCast?Mathf.Max(PlaybackSpeed,ImpactTime/.5f):PlaybackSpeed;
        void TickCast(float dt)
        {
            t += dt * CastSpeed;
            output.SetWeight(Mathf.Clamp01(t / BlendIn));
            var target = Combo.Target;
            // durante la carga aún sigue al jugador; desde el 70 % de la carga la dirección queda fijada
            if (!impacted && target && t < ImpactTime * .7f)
            {
                Vector3 to = Vector3.ProjectOnPlane(target.transform.position - transform.position, Vector3.up);
                if (to.sqrMagnitude > .01f) { dir = Vector3.RotateTowards(dir, to.normalized, 4f * dt, 0f); transform.rotation = Quaternion.LookRotation(dir); }
            }
            if (!impacted)
            {
                ChargeFx(t / ImpactTime);
                if (t >= ImpactTime) Impact();
            }
            else Wave(dt);
            if (t >= Clip.length) { state = Phase.Recover; t = 0f; }
        }

        float nextFx;
        void ChargeFx(float k)
        {
            if (Time.time < nextFx) return;
            nextFx = Time.time + Mathf.Lerp(.12f, .04f, k);
            float s = S;
            Vector3 h = Hands;
            using (Ice())
            {
                // remolinos de viento helado alrededor de las manos
                var rot = Quaternion.LookRotation(transform.forward) * Quaternion.Euler(Random.Range(-60f, 60f), Random.Range(0f, 360f), Random.Range(0f, 180f));
                RefFx.Slash(h, rot, .4f * s, Mathf.Lerp(.9f, 1.8f, k) * s, .25f, Vector3.zero, .8f + k * .6f);
                RefFx.Glow(h, .3f * s, Mathf.Lerp(.6f, 1.6f, k) * s, .15f, .5f + k * .6f);
                if (Random.value < .5f) RefFx.Converge(h, 1.8f * s, 4, .3f);
            }
            using (Ice(.6f)) RefFx.Smoke(transform.position + Vector3.up * .2f, 2, 1.2f * s, 1f, Vector3.up * .3f, 1.4f * s);
            if (k > .6f) RefFx.Shake(.004f + .01f * k);
        }

        void Impact()
        {
            impacted = true;
            IceReleased?.Invoke();
            float s = S;
            origin = new Vector3(transform.position.x, transform.position.y, transform.position.z) + dir * (counterCast ? .15f : 1.2f*s);
            Vector3 h = Hands;
            using (Ice())
            {
                RefFx.Flash(h, 8f, 14f, .25f);
                RefFx.Flare(h, 5f, .3f, 1.4f);
                RefFx.ForceWave(h, Quaternion.LookRotation(dir), .6f * s, 3.5f * s, .45f, dir * 12f, 1.3f, true);
                RefFx.Ring(transform.position + Vector3.up * .05f, Vector3.up, .5f, 6f * s, .5f, true, 1.2f, false);
                RefFx.Smoke(transform.position + dir * 2f * s + Vector3.up * .5f, 22, 2f * s, 1.8f, dir * 4f + Vector3.up * .6f, 2f * s);
                RefFx.Sparks(h, 30, 6f, 16f, .5f, dir, .8f, .06f);
            }
            IceCrystals.Burst(transform.position, 8, 1.6f * s, .8f * s, 1.8f * s, CrystalMaterial, 30f, 1.4f);
            RefFx.ScreenFlash(.8f, .35f);
            RefFx.Shake(.08f);
        }

        // frente de picos que avanza: cada pico nace al pasar el frente; el que alcanza al jugador lo lanza
        void Wave(float dt)
        {
            if (front >= Reach) return;
            float s = S;
            front = Mathf.Min(Reach, front + WaveSpeed * dt);
            var side = Vector3.Cross(Vector3.up, dir);
            while (nextSpike * Spacing <= front)
            {
                float d = nextSpike * Spacing;
                Vector3 p = origin + dir * d;
                p = Ground(p);
                float grow = Mathf.Lerp(1f, 1.25f, d / Reach);
                // eje + dos flancos alternos (abanico) que dan anchura al frente
                IceCrystals.Spawn(p, (Vector3.up + dir * .25f).normalized, Random.Range(SpikeMinHeight, SpikeMaxHeight) * grow * s, .55f * s, CrystalMaterial, .07f, 1.3f, .5f);
                for (int k = -1; k <= 1; k += 2)
                {
                    Vector3 q = Ground(p + side * k * HalfWidth * Random.Range(.5f, .9f) * s);
                    IceCrystals.Spawn(q, (Vector3.up + side * k * .45f + dir * .2f).normalized, Random.Range(SpikeMinHeight * .6f, SpikeMaxHeight * .8f) * grow * s, .42f * s, CrystalMaterial, .07f, 1.2f, .5f);
                }
                using (Ice(.7f)) RefFx.Smoke(p + Vector3.up * .3f, 3, 1.1f * s, 1.1f, Vector3.up * .5f, .8f * s);
                nextSpike++;
            }
            var target = Combo.Target;
            if (struck || !target || !target.IsAlive) return;
            Vector3 rel = target.transform.position - origin;
            float along = Vector3.Dot(rel, dir), lateral = Mathf.Abs(Vector3.Dot(rel, side));
            if (along >= -1f && along <= front && along <= Reach && lateral <= HalfWidth * s && Mathf.Abs(rel.y) < 3f)
            {
                struck = true;
                var p = target.transform.position + Vector3.up;
                var r = target.TakeDamage(new DamageRequest(gameObject, swing, AttackName, Damage, p));
                if (r.Applied)
                {
                    Hits++;
                    IceCrystals.Burst(new Vector3(p.x, target.transform.position.y, p.z), 10, 1.4f, 1f, 2.4f, CrystalMaterial, 35f, 1f);
                    using (Ice()) RefFx.Flash(p, 4f, 6f, .2f);
                }
            }
        }

        static readonly RaycastHit[] hits = new RaycastHit[8];
        Vector3 Ground(Vector3 p)
        {
            int n = Physics.RaycastNonAlloc(p + Vector3.up * 3f, Vector3.down, hits, 8f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MinValue; bool found = false;
            for (int i = 0; i < n; i++)
            {
                if (hits[i].collider.transform.IsChildOf(transform) || hits[i].collider.GetComponentInParent<Health>()) continue;
                if (hits[i].point.y > best) { best = hits[i].point.y; found = true; }
            }
            return found ? new Vector3(p.x, best, p.z) : p;
        }

        void TickRecover(float dt)
        {
            if (front < Reach) Wave(dt);
            t += dt;
            output.SetWeight(1f - Mathf.Clamp01(t / BlendOut));
            if (t >= BlendOut) End();
        }

        void End()
        {
            if (state == Phase.Ready) return;
            state = Phase.Ready;counterCast=false;
            if (output.IsOutputValid()) output.SetWeight(0f);
            if (play.IsValid()) play.Pause();
            if (Combo) Combo.ExternalAttack = false;
            cooldownUntil = Time.time + Cooldown;
        }
    }
}
