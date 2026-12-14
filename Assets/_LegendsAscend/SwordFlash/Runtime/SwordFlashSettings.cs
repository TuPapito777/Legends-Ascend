using UnityEngine;
namespace LegendsAscend.SwordFlash {
[CreateAssetMenu(menuName="Legends Ascend/C mejorada")]
public sealed class SwordFlashSettings : ScriptableObject {
 [Header("Valores visuales provisionales; daño conservado en Ability")]
 [Range(1,6)] public float ComboSpeed=3.2f;
 [Range(.65f,1)] public float ChainFraction=.88f;
 public float ComboExitTime=.52f, ShockwaveRadius=2.2f;
 public float BlendIn=.025f, BlendOut=.08f;
 public AnimationClip FinalClip;
 public float FinalStart=.15f, FinalImpact=.65f, FinalEnd=1.0f, FinalSpeed=2.4f, FinalBlend=.06f;
 public float ArcRadius=2.1f, ArcWidth=.45f, ArcLife=.23f, ArcIntensity=1.6f;
 public Color Halo=new Color(1.8f,.15f,4.2f), Core=new Color(4,3,5);
 public float SmokeLife=.65f, SmokeSize=.8f, SmokeOpacity=.38f;
 public float ImpactLight=7f, LightRange=5f, CameraKick=.012f, FinalKick=.028f;
 public float Darkness=.18f, Tail=.8f;
 [Header("Referencia 'c mejorada': ataque en el sitio + cupula de cortes")]
 public bool InPlace=true; public float InPlaceRadius=3.5f;
 [Tooltip("Velocidad del ataque básico de entrada cuando el enemigo ya está en rango (sin dash). Provisional.")]
 [Range(1,6)] public float InPlaceComboSpeed=2.5f;
 [Tooltip("C solo se activa con un enemigo visible a esta distancia (m): fuera de InPlaceRadius hace el dash hasta él. Sin enemigo, C no hace nada. Provisional.")]
 [Min(1)] public float DashRange=10f; [Tooltip("Velocidad del dash de C (multiplicador de carrera; 0 = usar el valor del componente). Provisional.")]
 [Range(0,6)] public float DashSpeedMultiplier=1.5f;
 [Tooltip("El jugador no se desplaza con WASD durante los cortes, la fase invisible y el remate.")]
 public bool LockMovementDuringCuts=true;
 [Tooltip("Cortes: fracción de su vida en la que la hoja recorre el arco (menor = corte más rápido) y afinado final del trazo.")]
 [Range(.05f,.6f)] public float ArcSweepFraction=.22f;
 [Range(0,1)] public float ArcTaper=.7f;
 [Tooltip("Cortes en media luna (gruesos en el centro, finos en las puntas), como la referencia.")]
 public bool CrescentCuts=true;
 [Header("Remate final (provisional)")]
 [Tooltip("Pausa de la pose en el impacto del remate (s).")]
 [Range(0,.2f)] public float FinalHitStop=.08f;
 [Tooltip("Salida del remate (s reales): la pose del remate sigue moviéndose mientras se funde con el Idle (antes cortaba en ~0,07 s).")]
 [Range(.05f,1f)] public float FinalBlendOut=.35f;
 [Tooltip("Ritmo del remate antes del impacto (anticipación) y después (seguimiento), multiplica FinalSpeed.")]
 [Range(.3f,2f)] public float FinalWindupPace=.85f, FinalFollowPace=1.2f;
 [Tooltip("Impact frame oscuro en el remate (s, 0 = sin él) y cortes en media luna que estallan alrededor.")]
 [Range(0,.3f)] public float FinalImpactFrame=.12f;
 [Range(0,12)] public int FinalCuts=7;
 [Range(1,6)] public int ComboLoops=3;            // repeticiones del combo (solo la primera hace dano)
 public float DomeRadius=2.0f, DomeArcsPerSecond=22f, DomeArcWidth=.13f, DomeArcLife=.32f;
 public Vector2 DomeArcSpan=new Vector2(2.0f,3.6f);   // radianes
 public float StarSize=.55f, StarLife=.09f;
 public float GlowMistRate=45f, GlowMistOpacity=.22f, GlitterCount=70f;
 [Header("C = un ataque basico -> desaparece -> cortes -> golpe al suelo (decision 25-11)")]
 public bool Phantom=true;                 // sin dash: si no hay enemigo cerca, C no se activa
 public float PhantomDuration=1.3f;        // duracion de los cortes con el protagonista invisible
 public float PhantomDolly=4f;             // alejamiento de camara (x altura del cuerpo)
 public float PhantomDollySnap=.18f, PhantomDollyReturn=.45f;
 public float VanishImpactSeconds=.16f;    // Easy Impact Frame al desaparecer
 public float StarsPerSecond=9f;
 [Header("Ambiente de los cortes")]
 [Range(0,1)] public float PhantomDarkness=.65f;   // menos oscuro que V
 public float AreaLight=14f, AreaLightRange=8f;     // luz morada que ilumina toda la zona de los cortes
 public float DarkFogRate=30f, DarkFogSize=1.2f, DarkFogOpacity=.32f;  // niebla morada transparente, solo a ras de suelo
 [Range(0,1)] public float DarkFogEdgeGlow=.45f;                        // 1 = nucleo negro, 0 = morado lleno
 [Range(0,2)] public float GroundGlow=.7f, RisingEnergy=.55f;           // suelo brillante y energia ascendente (de V, mas sutiles)

 [Header("C revamp 02-12-2026: Juicio del Trueno (referencia 'efectos', valores provisionales)")]
 [Tooltip("C con un enemigo visible a esta distancia (m): el protagonista se disuelve en un rayo, una esfera de tormenta electrocuta la zona y cae con el golpe al suelo. Sin enemigo, C no hace nada.")]
 [Min(1)] public float ThunderRange=12f;
 [Tooltip("Radio de la jaula de rayos y del golpe final alrededor del objetivo (m).")]
 [Min(1)] public float ThunderRadius=4f;
 [Tooltip("Carga antes de desaparecer (s).")]
 [Range(.05f,.8f)] public float ThunderGather=.26f;
 [Tooltip("Duración de la esfera de tormenta con los enemigos electrocutados (s).")]
 [Range(.3f,2.5f)] public float ThunderCage=1.05f;
 [Tooltip("Momentos (fracción de la jaula) de los dos golpes eléctricos; usan Damage[0] y Damage[1].")]
 public Vector2 ThunderTicks=new Vector2(.35f,.75f);
 [Tooltip("Altura de la esfera de tormenta sobre el objetivo (m).")]
 [Min(1)] public float ThunderOrbHeight=3.6f;
 [Tooltip("Distancia al centro donde reaparece para el golpe al suelo (m).")]
 [Min(0)] public float ThunderSlamOffset=1.15f;
 [Tooltip("Alejamiento extra de la cámara durante la jaula (m).")]
 [Min(0)] public float ThunderCameraPullback=6.2f;   // QA C03 Run01: at 4.2 the camera sat inside the storm legs; 03-12 user: show more

 [Header("C 03-12-2026: apariciones en varios puntos alrededor del enemigo lanzado (vídeo 24,2-26,3 s; provisional)")]
 [Tooltip("Velocidad de los clips del combo en el golpe que lanza al enemigo y en los cortes aéreos.")]
 [Range(1,4)] public float ThunderLaunchSpeed=1.45f, ThunderAirSpeed=1.75f;
 [Tooltip("Cortes aéreos tras el lanzamiento: cada uno es una aparición en otro punto alrededor del enemigo.")]
 [Range(1,8)] public int ThunderAirCuts=5;
 [Tooltip("Altura (m) a la que sube el enemigo con el golpe de lanzamiento y tiempo de subida (s).")]
 [Min(0)] public float ThunderLaunchHeight=2.3f;
 [Min(.05f)] public float ThunderLaunchTime=.3f;
 [Tooltip("Distancia (m) del pecho del enemigo a la que aparece el protagonista en cada corte.")]
 [Min(.6f)] public float ThunderBlinkRadius=1.35f;
 [Tooltip("Tiempo (s) que el cuerpo viaja oculto como un trazo de luz entre dos puntos.")]
 [Range(0,.2f)] public float ThunderBlinkTravel=.06f;
 [Tooltip("Ángulo (grados desde la derecha de la cámara; positivo = alejándose de ella) y altura (m sobre el pecho del enemigo) de cada aparición aérea; se repiten en bucle.")]
 public float[] ThunderCutAngles={25,155,70,205,115,-20};
 public float[] ThunderCutHeights={.5f,-.2f,.8f,.15f,1f,.35f};
 [Tooltip("Empuje (m) y subida (m) que recibe el enemigo con cada corte aéreo, repartidos en ThunderNudgeTime (s).")]
 [Min(0)] public float ThunderNudge=.45f, ThunderPop=.18f;
 [Min(.02f)] public float ThunderNudgeTime=.16f;
 [Tooltip("Inclinación máxima (grados) del protagonista hacia el enemigo en el aire.")]
 [Range(0,60)] public float ThunderAirTilt=28f;
 [Tooltip("Pose aérea (solo visual): grados que se recogen el muslo y la rodilla sobre el golpe del combo de suelo mientras flota; la otra pierna recoge ThunderTuckOther. 0 = piernas del clip.")]
 [Range(0,90)] public float ThunderTuckThigh=38f, ThunderTuckKnee=62f;
 [Range(0,1)] public float ThunderTuckOther=.55f;
 [Tooltip("Pausa (s) tras el último corte antes de atravesar al enemigo y caer en picado.")]
 [Min(0)] public float ThunderPassDelay=.08f;
 [Tooltip("Altura (m) sobre el pecho del enemigo desde la que cae en picado con el golpe al suelo.")]
 [Min(0)] public float ThunderDiveHeight=1.5f;
 [Tooltip("Daño provisional de cada corte (índice 0 = lanzamiento, después los aéreos; el último valor se repite y lo usa también el paso a través).")]
 public float[] ThunderCutDamage={8,4,4,4,4,4,4};
 [Tooltip("Daño provisional del golpe al suelo, de cada descarga de la tormenta y de la explosión final.")]
 [Min(0)] public float ThunderSlamDamage=18f, ThunderTickDamage=5f, ThunderFinalDamage=20f;
 [Tooltip("Recuperación (s) tras la explosión final antes de devolver el control.")]
 [Min(0)] public float ThunderRecover=.3f;
 [Tooltip("03-12 user (\"quita el cc\"): electrocute every enemy around (true) or only hold the launched target (false).")]
 public bool ThunderAreaHold=false;
 [Tooltip("Show the CC look (purple mist / arcs) on the held target. 03-12 user: off.")]
 public bool ThunderShowCC=false;
 [Tooltip("Cámara: alejamiento (m) durante los cortes aéreos (la jaula usa ThunderCameraPullback) y suavizado del encuadre (s).")]
 [Min(0)] public float ThunderCameraJuggle=4.2f;   // 03-12 user: "que se aleje la camara" (was 3)
 [Tooltip("Cámara: inclinación extra (grados, picado como en el vídeo) durante los cortes aéreos y durante la tormenta. Provisional.")]
 [Range(0,40)] public float ThunderCameraPitch=14f;
 [Range(0,40)] public float ThunderStormPitch=20f;
 [Range(.02f,.6f)] public float ThunderCameraSmooth=.14f;
}
}