using LegendsAscend.Hielo;
using LegendsAscend.Story;
using LegendsAscend.Testing;
using LegendsAscend.Vfx.Locomotion;
using LegendsAscend.World.Water;
using UnityEngine;

namespace LegendsAscend.Mundo
{
    [DefaultExecutionOrder(11500), DisallowMultipleComponent]
    public sealed class MundoAudio : MonoBehaviour
    {
        [Range(0, 1)] public float windVolume = .32f, stepVolume = .75f;
        [Range(0, 1)] public float landingVolume = 1f, rollVolume = .85f;
        [Range(0, 1)] public float asteriaVolume = .27f, jumpVolume = .60f;
        [Min(.1f)] public float fadeSeconds = 1.6f;
        [Min(1)] public float cityRadius = 100f;
        MundoZonas world;
        CharacterController body;
        ProtagonistaTestLocomotion motion;
        Transform leftFoot, rightFoot;
        public bool FeetBound => leftFoot && rightFoot;
        public int Takeoffs { get; private set; }
        public int Landings { get; private set; }
        public string LastContact { get; private set; }
        float stride;
        bool alternate;
        AudioSource wind, ambient, steps, landing, roll, jump, doubleJump;
        AudioClip left, right, grassLeft, grassRight, waterLeft, waterRight;
        int jumps, airJumps, wallJumps, climbs;
        float outsideAsteria;
        enum Surface { Hard, GrassSnow, Water }
        Vector3 city, previous;
        float exposure, nextStep, lastDifference;
        bool tracking, wall;
        public int Contacts { get; private set; }
        public bool HardSurface { get; private set; }

        public void Configure(MundoZonas zones, CharacterController player)
        {
            world = zones;
            Bind(player);
            if (world)
            {
                var config = AsteriaOpeningConfig.Load();
                if (config) city = config.CityCenter;
                wind = Source("VientoHielo");
                wind.clip = Resources.Load<AudioClip>("MenuAudio/VientoMenu");
                wind.loop = true;
                wind.volume = 0;
                ambient = Source("AmbienteAsteria");
                ambient.clip = Resources.Load<AudioClip>("MenuAudio/AmbienteAsteria");
                ambient.loop = true;
                ambient.volume = 0;
            }
            jump = Source("Salto");
            jump.clip = Resources.Load<AudioClip>("MenuAudio/Salto");
            doubleJump = Source("SaltoDoble");
            doubleJump.clip = Resources.Load<AudioClip>("MenuAudio/SaltoDoble");
            steps = Source("PasosSuperficie");
            left = Resources.Load<AudioClip>("MenuAudio/Paso1");
            right = Resources.Load<AudioClip>("MenuAudio/Paso2");
            grassLeft = Resources.Load<AudioClip>("MenuAudio/Pasto1");
            grassRight = Resources.Load<AudioClip>("MenuAudio/Pasto2");
            waterLeft = Resources.Load<AudioClip>("MenuAudio/Agua1");
            waterRight = Resources.Load<AudioClip>("MenuAudio/Agua2");
            landing = Source("ImpactoAterrizaje");
            landing.clip = left;
            Presentation.GananciaAudio.Aplicar(landing);
            roll = Source("VolteretaAterrizaje");
            var theme = Resources.Load<UI.Radial.RadialMenuTheme>("Atlas/TintaMapa");
            if (theme) roll.clip = theme.openingSound;
        }

        AudioSource Source(string label)
        {
            var go = new GameObject(label);
            go.transform.SetParent(transform, false);
            var source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0;
            return source;
        }

        public void Bind(CharacterController player)
        {
            if (motion) motion.Landed -= OnLanded;
            body = player;
            motion = player.GetComponent<ProtagonistaTestLocomotion>();
            if (motion && isActiveAndEnabled) motion.Landed += OnLanded;
            var feet = player.GetComponent<LocomotionVfx>();
            leftFoot = feet ? feet.leftFoot : null;
            rightFoot = feet ? feet.rightFoot : null;
            if (!FeetBound)
            {
                // El rig genérico de Zoe no necesita el emisor de polvo de Ren.
                foreach (var bone in player.GetComponentsInChildren<Transform>(true))
                {
                    if (bone.name == "Left_Foot") leftFoot = bone;
                    if (bone.name == "Right_Foot") rightFoot = bone;
                    if (FeetBound) break;
                }
            }
            stride = 0;
            if (steps) { steps.Stop(); landing.Stop(); roll.Stop(); jump.Stop(); doubleJump.Stop(); }
            previous = player.transform.position;
            tracking = false;
            nextStep = 0;
            if (motion) ReadJumps(false);
        }

        void OnEnable()
        {
            if (motion) { motion.Landed += OnLanded; ReadJumps(false); }
        }

        void OnDisable()
        {
            if (motion) motion.Landed -= OnLanded;
        }

        Surface Floor(Vector3 pos)
        {
            if (!world || HieloCaveZone.Current || world.Actual == 2) return Surface.Hard;
            if (world.Actual == 1) return Surface.GrassSnow;
            // Misma franja de contacto que AsteriaWaterRipples. Un puente queda por encima.
            if (AsteriaWaterSurface.Sample(pos,out float level) && pos.y < level+.08f && pos.y > level-2.6f)
                return Surface.Water;
            return ObjectiveArrow.FlatDistance(pos, city) < cityRadius ? Surface.Hard : Surface.GrassSnow;
        }

        AudioClip ContactClip(Surface surface, bool first)
        {
            if (surface == Surface.Water) return first ? waterLeft : waterRight;
            if (surface == Surface.GrassSnow) return first ? grassLeft : grassRight;
            return first ? left : right;
        }

        void ReadJumps(bool audible)
        {
            // El salto aéreo real incrementa AirJumpCount sin emitir Jumped.
            int previousTops = climbs;
            bool fromWall = motion.WallJumpCount > wallJumps;
            int tops = motion.VaultCount + motion.MantleCount;
            bool second = motion.AirJumpCount > airJumps;
            bool takeoff = motion.JumpCount > jumps || motion.WallJumpCount > wallJumps || tops > climbs;
            jumps = motion.JumpCount;
            airJumps = motion.AirJumpCount;
            wallJumps = motion.WallJumpCount;
            climbs = tops;
            if (!audible || (!takeoff && !second)) return;
            var source = second ? doubleJump : jump;
            if (!source.clip) return;
            Takeoffs++;
            if (!second && tops == previousTops)
            {
                var pad = ContactClip(motion.IsWallRunning || fromWall ? Surface.Hard : Floor(previous), true);
                if (pad) steps.PlayOneShot(pad, stepVolume * .42f);
            }
            source.volume = jumpVolume;
            source.Play();
        }

        void OnLanded(float height, bool hard)
        {
            if (!body || (world && world.Viajando) || Time.deltaTime <= 0 ||
                (motion.Flight && motion.Flight.Flying) ||
                (HistoriaDirector.Instance && HistoriaDirector.Instance.Awakening)) return;
            // El motor resuelve la voltereta antes de emitir Landed.
            bool rolling = motion.IsRolling;
            if (!rolling && height < .25f) return;
            tracking = false;
            nextStep = Time.time + .18f;
            landing.clip = ContactClip(Floor(body.transform.position),true);
            if (landing.clip)
            {
                float weight = hard ? 1f : Mathf.InverseLerp(.25f, 3.2f, height);
                landing.pitch = Mathf.Lerp(.91f,.76f,weight);
                landing.volume = landingVolume * Mathf.Lerp(.86f,1f,weight);
                Landings++; LastContact = landing.clip.name;
                landing.Play();
            }
            if (rolling && roll.clip)
            {
                roll.volume = rollVolume;
                roll.Play();
            }
        }

        void UpdateAmbience()
        {
            bool cave = HieloCaveZone.Current;
            bool outsideIce = world.Actual == 1 && !cave;
            exposure = Mathf.MoveTowards(exposure, outsideIce ? 1 : 0, Time.deltaTime / Mathf.Max(.1f, fadeSeconds));
            wind.volume = windVolume * Mathf.SmoothStep(0, 1, exposure);
            if (exposure > 0 && wind.clip && !wind.isPlaying) wind.Play();
            if (exposure <= 0 && wind.isPlaying) wind.Stop();
            outsideAsteria = Mathf.MoveTowards(outsideAsteria, world.Actual == 0 && !cave ? 1 : 0,
                Time.deltaTime / Mathf.Max(.1f, fadeSeconds));
            ambient.volume = asteriaVolume * Mathf.SmoothStep(0,1,outsideAsteria);
            if (outsideAsteria > 0 && ambient.clip && !ambient.isPlaying) ambient.Play();
            if (outsideAsteria <= 0 && ambient.isPlaying) ambient.Stop();

        }

        void LateUpdate()
        {
            var active = Personajes.PersonajeJugable.TransformActivo;
            if (active && (!body || active != body.transform) && active.TryGetComponent(out CharacterController other)) Bind(other);
            if (!body) return;
            if (world) UpdateAmbience();
            Vector3 pos = body.transform.position;
            Vector3 travel = pos - previous;
            previous = pos;
            bool onWall = motion && motion.IsWallRunning;
            var surface = onWall ? Surface.Hard : Floor(pos);
            HardSurface = surface == Surface.Hard;
            bool playing = motion && motion.isActiveAndEnabled && (!world || !world.Viajando) && Time.deltaTime > 0 &&
                !(motion.Flight && motion.Flight.Flying) &&
                !(HistoriaDirector.Instance && HistoriaDirector.Instance.Awakening);
            if (motion) ReadJumps(playing);
            if (!playing ||
                travel.sqrMagnitude > 4 ||
                (!onWall && (!body.isGrounded || motion.IsAirborne || motion.IsRolling || motion.IsClimbing ||
                             motion.IsMantling || motion.IsVaulting)))
            { tracking = false; stride = 0; return; }

            // El pie que baja pasa a ser el más cercano al suelo o a la pared.
            Vector3 normal = onWall ? motion.WallRunNormal : Vector3.up;
            float speed = Vector3.ProjectOnPlane(travel, normal).magnitude / Time.deltaTime;
            if (speed < .35f) { tracking = false; stride = 0; return; }
            if (!FeetBound)
            {
                stride += speed * Time.deltaTime;
                if (stride >= Mathf.Lerp(.78f, 1.85f, Mathf.InverseLerp(2, 8, speed)) && Time.time >= nextStep)
                {
                    stride = 0;
                    alternate = !alternate;
                    Step(surface, alternate, speed);
                }
                return;
            }
            float difference = Vector3.Dot(leftFoot.position - rightFoot.position, normal);
            if (!tracking || wall != onWall)
            {
                tracking = true; wall = onWall; lastDifference = difference;
                return;
            }
            if (Mathf.Abs(difference) < .012f) return;
            bool crossed = difference * lastDifference < 0;
            lastDifference = difference;
            if (!crossed || Time.time < nextStep) return;
            Step(surface, difference < 0, speed);
        }

        void Step(Surface surface, bool first, float speed)
        {
            var sound = ContactClip(surface, first);
            if (!sound) return;
            float intensity = Mathf.InverseLerp(1, 7, speed);
            steps.pitch = Mathf.Lerp(.94f, 1.06f, intensity);
            steps.PlayOneShot(sound, stepVolume * Mathf.Lerp(.68f, 1, intensity));
            nextStep = Time.time + .115f;
            LastContact = sound.name;
            Contacts++;
        }
    }
}
