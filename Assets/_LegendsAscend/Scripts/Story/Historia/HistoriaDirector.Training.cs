using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using LegendsAscend.FistZ;
using LegendsAscend.FistX;
using LegendsAscend.FistC;
using LegendsAscend.SwordThrow;
using LegendsAscend.SwordCharge;
using LegendsAscend.SwordFlash;
using LegendsAscend.SkillV;

namespace LegendsAscend.Story
{
    public sealed partial class HistoriaDirector
    {
        // Explanada despejada entre los maceteros y la escalera de la mansión.
        public Vector3 Yard = new Vector3(0, .02f, 49);
        Vector3 WatchPoint => Yard + new Vector3(3, 0, 3);
        TrainingDummy dummy;
        World.AsteriaGate mansionDoor;
        PracticeGlow guide;
        readonly RaycastHit[] floorHits=new RaycastHit[16];

        float PracticeFloor(Vector3 point)
        {
            int n=Physics.RaycastNonAlloc(point+Vector3.up*.55f,Vector3.down,floorHits,1.55f,~0,QueryTriggerInteraction.Ignore);
            float y=float.NegativeInfinity;
            for(int i=0;i<n;i++)
            {
                var hit=floorHits[i];
                if(hit.normal.y<.42f || hit.collider is CharacterController || hit.collider.attachedRigidbody ||
                   hit.transform.IsChildOf(transform) || (Player && hit.transform.IsChildOf(Player))) continue;
                y=Mathf.Max(y,hit.point.y);
            }
            return float.IsNegativeInfinity(y)?point.y:y+.015f;
        }

        IEnumerator LeadToYard() => WalkToYard(captain.transform,WatchPoint);
        IEnumerator WalkToYard(Transform actor,Vector3 destination)
        {
            if(mansionDoor)
            {
                mansionDoor.HeldOpen=true;
                while(mansionDoor.IsMoving)yield return null;
                if(!mansionDoor.IsOpen)mansionDoor.Toggle();
                while(mansionDoor.IsMoving)yield return null;
            }
            // Mantener la trayectoria en el eje de la escalera hasta pisar la plaza.
            if(!actor)yield break;
            var door=mansionDoor?mansionDoor.Threshold:Vector3.Lerp(actor.position,Yard,.3f);
            var bottom=Yard+Vector3.forward*7;
            bottom.x=door.x;
            float pace=0;
            foreach(var goal in new[]{door,bottom,destination})
            {
                while(FlatDistance(actor.position,goal)>.015f)
                {
                    float dt=Mathf.Min(Time.deltaTime,.06f);
                    var here=actor.position;
                    var direction=Vector3.ProjectOnPlane(goal-here,Vector3.up);
                    var facing=Quaternion.LookRotation(direction);
                    actor.rotation=Quaternion.RotateTowards(actor.rotation,facing,320*dt);
                    float speed=Mathf.Min(3.65f,Mathf.Sqrt(12*FlatDistance(here,destination)));
                    pace=Mathf.MoveTowards(pace,speed,9*dt);
                    var next=Vector3.MoveTowards(here,here+direction,pace*dt);
                    next.y=Mathf.MoveTowards(here.y,PracticeFloor(next),dt*3.6f);
                    actor.position=next;
                    yield return null;
                }
                if(mansionDoor && goal==bottom)mansionDoor.HeldOpen=false;
            }
            var look=Quaternion.LookRotation(Vector3.ProjectOnPlane(Yard-actor.position,Vector3.up));
            while(Quaternion.Angle(actor.rotation,look)>.5f)
            {
                actor.rotation=Quaternion.RotateTowards(actor.rotation,look,270*Time.deltaTime);
                yield return null;
            }
        }

        void GuideTo(Transform target)
        {
            if(guide){guide.Clear();Destroy(guide);}
            guide=target?target.gameObject.AddComponent<PracticeGlow>():null;
        }
        bool speaking;
        readonly List<Behaviour> held = new List<Behaviour>();
        void TeachSword(StoryKeys skill)
        {
            // No habilitar la variante de puños hasta que Daigo la presente.
            controls.Apply(controls.Current | skill);
        }

        void CompletePractice(string id)
        {
            if (Flag(id)) return;
            var pool = Player.GetComponent<Progression.HeroResources>();
            if (pool && !pool.Level.IsMaxLevel) pool.Reward(pool.Level.XpToNextLevel - pool.Level.XpIntoLevel);
            // La recompensa y su bandera se escriben en el mismo punto de guardado.
            Mark(id);
        }

        void EndPractice()
        {
            if (controls && controls.Locomotion) controls.Locomotion.EndConversation();
            foreach (var b in held) if (b) b.enabled = true;
            held.Clear();
            GuideTo(null);
            if(mansionDoor)mansionDoor.HeldOpen=false;
            if (dummy) Destroy(dummy.gameObject);
            dummy = null;
        }

        void WatchPractice()
        {
            var spot=WatchPoint;
            spot.y=PracticeFloor(spot);
            captain.PlaceExact(spot);
            captain.Face(Yard);
        }

        IEnumerator FinishSpeech()
        {
            while (voices.Count > 0 || speaking) yield return null;
        }

        IEnumerator Tutorial()
        {
            dummy = TrainingDummy.Create(transform, Player, Yard);
            if(!Flag("practice.sword"))GuideTo(dummy.transform);
            if (!Flag("practice.arrived"))
            {
                Say("TRAIN_REN_CAMINO");
                float start = Time.time;
                bool joked = false;
                bool inTown = false;
                string previous = null;
                bool needsMap=!Flag("map.city");
                while (needsMap || !Near(Yard, 57))
                {
                    float t = Time.time - start;
                    if (!joked && t > 5) { Say("TRAIN_REN_DIA"); joked = true; }
                    if(needsMap && (t>=8 || Near(Yard,57)))
                    {
                        var keys=controls.Current;
                        controls.Apply(StoryKeys.None);
                        Objective("Marca la entrada de Asteria en el mapa");
                        ui.SetPrompt("» Presiona la tecla I, elige Asteria y haz clic en la A del mapa «");
                        while(!UI.RuedaMapas.Guided(0,true) || UI.RuedaMapas.Abierta) yield return null;
                        Mark("map.city");
                        needsMap=false;
                        controls.Apply(keys);
                        Objective("Sigue la ruta hasta Asteria",opening.CityGate);
                        start=Time.time-8;
                        previous=null;
                        continue;
                    }
                    string hint = t < 4 ? "Usa W, A, S y D para moverte y el ratón para mirar" :
                        t < 8 ? "Presiona Ctrl para alternar entre caminar y correr" : t < 13 ? "Presiona Espacio para saltar y otra vez en el aire para el segundo salto" :
                        t < 18 ? "Presiona la tecla Q para impulsarte" :
                        FlatDistance(Player.position, opening.CityGate) < 20 ? "Presiona la tecla E para abrir la puerta de Asteria" : "";
                    if (hint != previous) { previous = hint; ui.SetPrompt(hint); }
                    if (!inTown && Near(opening.TownCenter, 88))
                    {
                        inTown = true;
                        Objective("Completa el entrenamiento\nVe al patio frente a la mansión", Yard);
                    }
                    yield return null;
                }
                SafeAt(0, Yard + Vector3.back * 3);
                Mark("practice.arrived");
            }
            ui.SetPrompt("");
            if (!Flag("practice.sword"))
            {
                Phase = "patio";
                Objective("Completa el entrenamiento\nAcércate al muñeco de paja frente a la mansión", Yard);
                while (!Near(Yard, 5)) yield return null;
                GuideTo(null);
                yield return SwordPractice();
                CompletePractice("practice.sword");
            }
            if (!Flag("practice.lesson"))
            {
                Phase = "capitan";
                Objective("Habla con el capitán en la mansión", captainSpot);
                while (!Near(captainSpot, 4)) yield return null;
                GuideTo(null);
                captain.Face(Player.position);
                Phase = "salida";
                Say("TRAIN_CAP_ESTILO", "TRAIN_REN_DULCE");
                Objective("Sigue al capitán al patio", WatchPoint);
                yield return new WaitForSeconds(1.2f);
                yield return LeadToYard();
                Mark("practice.lesson");
            }
            else WatchPractice();
            if (!Flag("practice.lightning"))
            {
                Phase = "rayo";
                Objective("Aprende el estilo del rayo\nVuelve al muñeco de paja", Yard);
                GuideTo(dummy.transform);
                while (!Near(Yard, 6)) yield return null;
                GuideTo(null);
                yield return FinishSpeech();
                Say("TRAIN_CAP_INICIO");
                yield return LightningPractice();
                CompletePractice("practice.lightning");
            }
            Phase = "informe";
            Objective("Vuelve con el capitán en el patio", WatchPoint);
            yield return FinishSpeech();
            var body = Player.GetComponent<CharacterController>();
            while (!Near(WatchPoint, 4) || (body && !body.isGrounded) || !controls.Locomotion.enabled ||
                   controls.Locomotion.IsAirborne || controls.Locomotion.IsRolling) yield return null;
            yield return Briefing();
            CompleteMission();
        }

        IEnumerator Exercise(string id, string label, string hint, bool sword, Func<bool> done, string praise = null)
        {
            if (Flag("practice." + id)) yield break;
            Phase = "practica." + id;
            string heading = sword ? "Entrenamiento de espada" : "Estilo del rayo";
            Objective(heading + "  ·  " + label, Yard);
            string old = null;
            while (true)
            {
                bool close = Near(Yard, 9);
                bool equipped = controls.SwordEquipped == sword;
                string next = !close ? "Vuelve al muñeco de paja" : !equipped ?
                    (sword ? "Presiona la tecla 2 · Invoca la espada" : "Presiona la tecla 1 · Guarda la espada y usa los puños") : hint;
                if (old != next) { ui.SetPrompt(next); old = next; }
                if (close && equipped && done()) break;
                yield return null;
            }
            ui.SetPrompt("");
            Mark("practice." + id);
            if (praise == null) yield break;
            Say("TRAIN_" + praise);
            if (!sword)
            {
                Phase = "comentario." + id;
                Objective(heading + "  ·  " + label + "  ✓", Yard);
                yield return FinishSpeech();
            }
        }

        IEnumerator SwordPractice()
        {
            var z = Player.GetComponentInChildren<SwordThrowAbility>(true);
            var x = Player.GetComponentInChildren<SwordChargeState>(true);
            var c = Player.GetComponentInChildren<SwordFlashAbility>(true);
            var v = Player.GetComponentInChildren<SkillVAbility>(true);
            int hits = dummy.SwordHits;
            yield return Exercise("basic", "1/5  Golpe básico", "Haz clic izquierdo y golpea el muñeco de cerca", true,
                () => dummy.SwordHits > hits, "REN_TOQUE");
            TeachSword(StoryKeys.Throw);
            int throws = z.ThrowCount;
            yield return Exercise("z", "2/5  Lanzamiento", "Presiona la tecla Z · Lanza la espada al muñeco. Presiona la tecla Z otra vez para ir hacia ella", true,
                () => z.ThrowCount > throws);
            if (z.State != SwordThrowAbility.ZState.Equipped)
            {
                Phase = "recuperar";
                ui.SetPrompt("Presiona la tecla Z otra vez para ir hacia la espada o mantén Z para recuperarla");
                while (z.State != SwordThrowAbility.ZState.Equipped) yield return null;
                ui.SetPrompt("");
            }
            TeachSword(StoryKeys.Charge);
            int charges = x.ChargeCount;
            yield return Exercise("x", "3/5  Carga", "Presiona la tecla X · Carga la espada cuando vuelva a tu mano", true,
                () => x.ChargeCount > charges || x.IsXCharged);
            TeachSword(StoryKeys.Flash);
            int cuts = c.HitsLanded;
            yield return Exercise("c", "4/5  Cortes", "Presiona la tecla C · Encadena cortes cerca del muñeco", true,
                () => c.HitsLanded > cuts && c.State == SwordFlashAbility.Phase.Ready);
            TeachSword(StoryKeys.PowerSlash);
            yield return Exercise("v", "5/5  Corte final", "Presiona la tecla V · Ejecuta el corte final frente al muñeco", true,
                () => v.State == SkillVAbility.Phase.Recover);
            while (v.IsActive) yield return null;
            Say("TRAIN_REN_FUERTE");
        }

        IEnumerator LightningPractice()
        {
            // Esperar el final de un golpe previo si se llegó al patio atacando.
            while (!EquipFists(true)) yield return null;
            var mode=Player.GetComponent<Combat.Styles.CombatModeSwitch>();
            if(mode && controls.SwordEquipped)mode.Request(1);
            var z = Player.GetComponentInChildren<FistZAbility>(true);
            var x = Player.GetComponentInChildren<FistXAbility>(true);
            var c = Player.GetComponentInChildren<FistCAbility>(true);
            int hits = dummy.FistHits;
            ui.SetPrompt("Presiona la tecla 1 · Estilo del rayo desbloqueado");
            yield return FinishSpeech();
            yield return Exercise("fist", "1/4  Puños", "Haz clic izquierdo y golpea el muñeco con los puños", false,
                () => dummy.FistHits > hits, "CAP_BIEN");
            controls.SetLightning(StoryKeys.Throw);
            int strikes = z.HitCount;
            yield return Exercise("bolt", "2/4  Z desbloqueada · Relámpago", "Presiona la tecla Z · Mira al muñeco y lánzate hacia él", false,
                () => z.HitCount > strikes && z.State == FistZAbility.Phase.Ready, "CAP_RAPIDO");
            controls.SetLightning(StoryKeys.Throw | StoryKeys.Charge);
            int usesX = x.Uses;
            yield return Exercise("storm", "3/4  X desbloqueada · Descarga", "Mantén presionada la tecla X, apunta y suéltala para lanzar el rayo", false,
                () => x.Uses > usesX && x.State == FistXAbility.Phase.Ready, "CAP_CONTROL");
            controls.SetLightning(AllLightning);
            int usesC = c.Uses;
            yield return Exercise("dodge", "4/4  C desbloqueada · Esquiva", "Elige una dirección con WASD y presiona la tecla C para esquivar", false,
                () => c.Uses > usesC && !c.Active, "CAP_LISTO");
            Say("TRAIN_REN_NACI");
        }

        IEnumerator Briefing()
        {
            Phase = "acercamiento";
            Objective("");
            captain.Face(Player.position);
            var motor = controls.Locomotion;
            Vector3 front = captain.transform.position + captain.transform.forward * 1.65f;
            controls.Apply(StoryKeys.None);
            foreach (var b in Player.GetComponentsInChildren<MonoBehaviour>(true))
                if (b && b.enabled && b != controls && b != health && b != respawn && b != motor &&
                    !(b is Presentation.WalkPresentation) &&
                    !(b is LegendsAscend.Personajes.PersonajeJugable) &&
                    b.GetType().Namespace != "LegendsAscend.Save" && b.GetType().Namespace != "LegendsAscend.Progression")
                { held.Add(b); b.enabled = false; }
            foreach (var b in FindObjectsByType<LegendsAscend.UI.RuedaMapas>())
                if (b.enabled) { held.Add(b); b.enabled = false; }
            motor.BeginConversation(front, captain.transform.position);
            while (!motor.AtConversationPoint) yield return null;
            captain.Face(Player.position);
            yield return new WaitForSeconds(.2f);
            Phase = "encargo";
            Say("TRAIN_CAP_MISION", "TRAIN_REN_SERIO", "CAP_20", "REN_21", "TRAIN_CAP_PISTA",
                "REN_22", "CAP_24", "TRAIN_REN_PROMESA");
            yield return FinishSpeech();
        }
    }
}
