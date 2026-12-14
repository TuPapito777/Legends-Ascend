using UnityEngine;
namespace LegendsAscend.Combat {
[CreateAssetMenu(menuName="Legends Ascend/Combat/Reaction Settings")]
public sealed class CombatReactionSettings : ScriptableObject {
[Tooltip("Fuente compartida de tiempos/desplazamiento del crítico y ajustes de pared. Los clips locales son conversiones del mismo movimiento para este rig. Sin encadenar perfiles.")]
public CombatReactionSettings CriticalSource;
[Header("Valores provisionales")]
public float NormalDuration=.36f, SlamSpeed=18f, BounceHeight=.8f, Gravity=28f, Suspension=.45f, Recovery=.25f, MaximumAirHold=2f;
public AnimationClip[] NormalClips=new AnimationClip[2];
[Header("Orientación e intensidad del golpe normal (provisional)")]
[Tooltip("Rapidez (1/s, suavizado exponencial) con la que la víctima gira para encarar al atacante (las reacciones Mixamo son frontales). 18 = ~90 % del giro en 0,13 s, sin frenazo.")]
public float FaceTurnSharpness=18f;
[Tooltip("Segundos de mezcla de entrada de la animación de reacción (evita el salto de pose en el primer cuadro).")]
public float ReactionBlendIn=.06f;
[Tooltip("Duración visual independiente del bloqueo físico; valores provisionales.")]
public float VisualDuration=.46f;
[Tooltip("Retroceso horizontal (m/s) de un golpe normal cuando la víctima no está atrapada en un combo.")]
public float NormalKnockback=2.6f;
[Tooltip("Duración provisional del retroceso normal: frena suavemente y también se conserva al capturar el combo. Distancia = velocidad de retroceso × duración / 2.")]
[Min(.02f)] public float NormalRecoilDuration=.24f;
[Tooltip("Radio de protección visual del pie/talón contra paredes por metro de altura de cápsula. Compartido por ambos rigs; provisional.")]
[Min(.01f)] public float FootWallClearance=.06f;
[Tooltip("Inclinación hacia atrás (grados) en el pico del golpe.")]
public float NormalTilt=30f;
[Tooltip("Fracción de la reacción hasta el pico: menor = golpe más seco.")]
[Range(.05f,.6f)] public float NormalPeak=.18f;
[Header("Flujo de combo (provisional; solo si ComboFlow está activo)")]
[Tooltip("Línea de tiempo continua para golpes encadenados: impacto seco, aturdimiento sin congelar, encadenado sin pasar por la pose neutra y recuperación natural solo tras el último golpe.")]
public bool ComboFlow=false;
[Tooltip("Tiempo del clip en el pico del impacto (s). Medido: torso y brazos al máximo a 0,20 s.")]
public float ClipPeak=.20f;
[Tooltip("Segundos reales hasta llegar al pico (impacto seco, sincronizado con el contacto).")]
public float ImpactSnap=.08f;
[Tooltip("Tiempo del clip desde el que arranca un golpe encadenado (pose ya 'golpeada', sin pasar por neutro).")]
public float ChainStart=.067f;
[Tooltip("Velocidad del clip tras el pico mientras puede llegar otro golpe (aturdimiento sin congelar).")]
[Range(.1f,1f)] public float StaggerSpeed=.45f;
[Tooltip("Tiempo del clip donde empieza la recuperación final y el fundido a Idle.")]
public float RecoveryStart=.42f;
[Tooltip("Velocidad del clip durante la recuperación final.")]
public float RecoverySpeed=1f;
[Tooltip("Mezcla entre la reacción anterior (que sigue moviéndose) y la nueva (s).")]
public float ChainBlend=.10f;
[Tooltip("Intensidad máxima de la reacción sobre la postura base (1 = clip completo). Menor = sacudidas cortas y secas con las piernas firmes, como la referencia.")]
[Range(.1f,1f)] public float FlowIntensity=1f;
[Tooltip("Golpes de remate (nombre del ataque): reacción algo más fuerte que los golpes intermedios del combo.")]
public string[] FinisherAttacks={"Sword.Basic3","Forest.Claw3","SwordThrow"};
[Tooltip("Retroceso (m/s) de un golpe de remate en el suelo (p. ej. el impacto de la espada lanzada con Z). Provisional.")]
public float FinisherKnockback=2.4f;
[Tooltip("Intensidad de la reacción ante un golpe de remate (se funde desde la intensidad del golpe anterior).")]
[Range(.1f,1f)] public float FinisherIntensity=.75f;
[Header("Crítico: derribo, rebote y juggle (provisional; solo si CriticalFlow está activo)")]
public bool CriticalFlow=false;
[Tooltip("Clip de pose del crítico (Stumble Backwards adaptado). El controlador mueve la cápsula; el clip pone el cuerpo.")]
public AnimationClip CriticalClip;
[Tooltip("Tramos del clip (s): impacto→derribo, pose aérea (suspensión/golpes en el aire) y aterrizaje/recuperación.")]
public float CritImpactStart=0f, CritKnockdown=.25f, CritAirStart=.25f, CritAirEnd=.6f, CritLandStart=.6f, CritLandEnd=.9f;
[Tooltip("Fracción de la recuperación tumbado con los brazos abiertos (aturdido) antes de apoyar las manos y levantarse.")]
[Range(0f,.8f)] public float CritFloorFraction=.35f;
[Tooltip("Fracción de la recuperación desde la que se funde a la postura base.")]
[Range(.2f,.95f)] public float CritFadeStart=.6f;
[Tooltip("Apertura extra de los brazos (0-1) durante rebote, aire y suelo; se retira al levantarse para apoyar las manos.")]
[Range(0f,1f)] public float ArmSpread=0f;
[Tooltip("10-12-2026 (usuario: «al recibir un básico las manos están muy juntas al cuerpo»). Grados que se separan los brazos del torso durante la reacción de golpe normal, sobre la pose del clip y con su mismo peso. Se aplica a todos los personajes (jugador y enemigos); 0 = sin cambio. Provisional.")]
[Range(0f,45f)] public float NormalArmSpreadDegrees=22f;
[Tooltip("En el suelo: segundos de caída visual hasta que la espalda toca el terreno (entonces cuenta el impacto y rebota).")]
public float GroundKnockdownTime=.16f;
[Tooltip("Inclinación hacia atrás del cuerpo tumbado (grados) y altura de la cadera sobre la base de la cápsula al estar tumbado (m).")]
public float LyingTilt=75f, LyingHipHeight=.22f;
[Tooltip("Rapidez (1/s) con la que el cuerpo alcanza la pose de derribo.")]
public float TiltSharpness=16f;
[Tooltip("Gravedad relativa durante la suspensión (0 = congelado; >0 desciende despacio, sin quedar rígido).")]
[Range(0f,1f)] public float HoldGravityScale=.12f;
[Tooltip("Velocidad (m/s) a la que desciende entre golpes aéreos (cae un poco; cada golpe lo devuelve a la altura del rebote).")]
public float HoldSinkSpeed=.45f;
[Tooltip("Golpe recibido en el aire: impulso vertical mínimo (m/s) y altura máxima del juggle sobre el suelo (m).")]
public float AirHitLift=1.6f, JuggleMaxHeight=1.1f;
[Tooltip("Juggle a altura fija: los golpes en el aire (y los críticos con el cuerpo ya en el aire o tumbado) no lo elevan; se mantiene a la cima del rebote (min(BounceHeight, JuggleMaxHeight)) con suavizado. Desactivar = comportamiento anterior por impulsos.")]
public bool HoverJuggle=true;
[Tooltip("Segundos de suavizado con que el cuerpo vuelve a la altura fija del juggle (menor = más firme, mayor = más flotante).")]
public float HoverSmoothTime=.12f;
[Tooltip("Segundos en que la gravedad entra al empezar a caer tras la suspensión (0 = caída seca).")]
public float FallEaseIn=.18f;
[Tooltip("Golpe en el aire (juggle a altura fija): velocidad hacia abajo (m/s) que el impacto da al cuerpo; baja unos cm y vuelve suave.")]
public float AirHitDip=1.2f;
[Tooltip("Segundos de fundido de entrada a la pose del crítico (menor = más seco; muy bajo produce saltos de cadera).")]
public float CritBlendIn=.12f;
[Tooltip("Sacudida visual de cada golpe en el aire (grados extra de inclinación, decae).")]
public float AirHitKick=12f;
[Header("Pulido de golpes tras el crítico (provisional)")]
[Tooltip("Golpe en el aire/suelo: segundos hasta el pico de la sacudida (sincronizado con la pasada de la hoja) y de vuelta a la pose.")]
public float AirHitRise=.045f, AirHitReturn=.12f;
[Tooltip("Retroceso de la pose del clip (s de clip) en el pico de un golpe aéreo; se aplica y se retira con la sacudida (sin saltos).")]
public float AirHitPoseNudge=.10f;
[Tooltip("Suspensión mínima tras un golpe aéreo (s): un golpe que llega al final del juggle no lo deja caer de golpe. Acotado: nunca más allá de MaximumAirHold + este valor.")]
public float AirHitMinHold=.2f;
[Tooltip("Pose aérea viva: tras recorrer el tramo aéreo oscila suavemente en su parte final (fracción del tramo y periodo en s) en lugar de congelarse.")]
[Range(0f,.8f)] public float AirLoopDepth=.3f;
public float AirLoopPeriod=1.4f;
[Tooltip("Mezcla (s) cuando la pose del crítico cambia de tramo (relanzamiento, nuevo crítico): funde desde la pose anterior en lugar de saltar.")]
public float CritJumpBlend=.08f;
[Tooltip("Derribo del crítico: fin del tramo de impacto en el clip (s) y fracción del derribo que ocupa. El impacto entra seco y se frena (breve suspensión); después la caída acelera contra el suelo.")]
public float CritImpactPeak=.37f;
[Range(.1f,.8f)] public float CritImpactShare=.35f;
[Tooltip("Sacudida al chocar contra el suelo en el derribo (fracción de AirHitKick).")]
[Range(0f,1f)] public float GroundHitKick=.6f;
[Header("Juggle en arco (provisional; sustituye la suspensión fija de HoverJuggle)")]
[Tooltip("Tras el crítico el cuerpo describe arcos con gravedad real (nunca flota quieto): cada golpe en el aire da un pequeño salto y lo empuja hacia atrás; pasado ArcMaxAirTime los golpes ya no lo elevan y cae.")]
public bool ArcJuggle=true;
[Tooltip("Gravedad (m/s²) en el aire tras el crítico (menor = arco más largo).")]
public float ArcGravity=22f;
[Tooltip("Altura extra (m) que da un golpe en el aire, con tope JuggleMaxHeight sobre el suelo.")]
public float AirPopHeight=.28f;
[Tooltip("Retroceso (m/s) de cada golpe en el aire y del rebote del derribo.")]
public float AirKnockback=3.2f, CritKnockback=4.2f;
[Tooltip("Frenado horizontal (m/s²) del retroceso mientras está en el aire (en el suelo frena mucho más).")]
public float AirPushDecay=3.5f;
[Tooltip("Segundos máximos en el aire por crítico: después los golpes solo lo sacuden y lo empujan (cae).")]
public float ArcMaxAirTime=1.1f;
[Tooltip("Inclinación extra del cuerpo hacia atrás (grados) subiendo y cayendo: acompaña el arco.")]
public float ArcTiltRise=4f, ArcTiltFall=24f;
[Header("Lanzamiento fuerte (provisional; requiere ArcJuggle)")]
[Tooltip("Ataques que lanzan lejos: el último básico con el enemigo en el aire/tumbado tras un crítico, y el remate crítico de V. Una vez por crítico.")]
public string[] LaunchAttacks={"Sword.Basic3"};
[Tooltip("Críticos que lanzan lejos al rebotar del derribo (remate de V), aunque el enemigo estuviera de pie.")]
public string[] CriticalLaunchAttacks={"SkillV.Final"};
[Tooltip("Altura (m sobre el suelo) que alcanza el lanzamiento: más tiempo en el aire para conectar Z o C.")]
public float LaunchHeight=1.35f;
[Tooltip("Retroceso (m/s) del lanzamiento, alejándose del atacante, y su frenado en el aire (m/s²).")]
public float LaunchKnockback=6.5f, LaunchPushDecay=2.2f;
[Header("Deslizamiento del remate (provisional; anti-abuso del combo de 3 golpes)")]
[Tooltip("El remate del combo (SlideAttacks) sobre una víctima de pie la desliza lejos por el suelo, encarando al atacante: el combo no se puede encadenar sin perseguirla.")]
public bool FinisherSlide=false;
public string[] SlideAttacks={"Sword.Basic3"};
[Tooltip("Pose del deslizamiento (frenada RunStop). Se recorre de SlideClipStart a SlideClipEnd a lo largo del deslizamiento.")]
public AnimationClip SlideClip;
public float SlideClipStart=0f, SlideClipEnd=.7f;
[Tooltip("Distancia total (m) y duración (s) del deslizamiento.")]
public float SlideDistance=10f, SlideDuration=1.1f;
[Tooltip("Fracción del tiempo a velocidad máxima; el resto frena suave hasta 0 (los últimos metros, más lentos).")]
[Range(0f,.9f)] public float SlideHoldFraction=.45f;
[Tooltip("> 1: perfil de golpe intenso (sale a velocidad máxima y frena con curva de potencia; mayor = salida más violenta y final más lento). ≤ 1: perfil anterior (frenada smoothstep).")]
[Range(0f,5f)] public float SlidePower=0f;
[Tooltip("Al impacto el torso se echa hacia atrás (grados) durante SlideImpactTime s y después pasa a la inclinación de frenada.")]
public float SlideImpactRecoil=16f, SlideImpactTime=.08f;
[Tooltip("Inclinación extra del cuerpo hacia delante (grados, hacia el atacante) sobre la pose de frenada, que por sí sola se echa hacia atrás.")]
public float SlideLean=32f;
[Tooltip("Fracción del deslizamiento con la inclinación completa; después se endereza hasta terminar de pie.")]
[Range(0f,.95f)] public float SlideLeanHold=.55f;
[Tooltip("Peso del IK que apoya ambos pies en el suelo durante el deslizamiento (0 = pose del clip tal cual).")]
[Range(0f,1f)] public float SlidePlantFeet=1f;
[Tooltip("Mezcla de entrada/salida de la pose (s) y segundos de pie tras pararse antes de volver a actuar.")]
public float SlideBlendIn=.08f, SlideBlendOut=.22f, SlideRecover=.15f;
[Tooltip("El deslizamiento ocurre aunque la víctima tenga PinnedInPlace (que solo fija los golpes normales).")]
public bool SlideIgnoresPin=true;
[Tooltip("Se detiene en el borde de una plataforma en lugar de caer (sondeo de suelo delante).")]
public bool SlideStopsAtLedges=true;
[Tooltip("03-12 (usuario: fluidez): velocidad máxima (m/s) del deslizamiento y del vuelo; 0 = sin límite. Arranca al 35 % y llega al máximo en SlideEaseIn s, así el recorrido hasta una pared cercana se ve en vez de saltar.")]
[Min(0f)] public float SlideMaxSpeed=0f, SlideEaseIn=.07f;
[Tooltip("Entrada (s) de la pose de apoyo en la pared (antes fija en 0,045 s: las manos saltaban).")]
[Min(.02f)] public float WallPoseIn=.045f;
[Header("Impacto contra pared durante el deslizamiento (provisional)")]
[Tooltip("Si el deslizamiento choca contra una pared con velocidad: efectos de impacto y aturdimiento corto con los brazos abiertos; el siguiente golpe entra (se puede seguir el combo).")]
public bool WallStun=true;
[Tooltip("Velocidad mínima (m/s) del deslizamiento al chocar para que cuente como impacto.")]
public float WallStunMinSpeed=3f;
[Tooltip("Duración visual total de pared, acotada a 0,38–0,8 s, incluida la salida a locomoción.")]
public float WallStunTime=.7f;
[HideInInspector] public float WallStunCooldown=4f; // Serialized compatibility only.
[Tooltip("Rearme de pared: la víctima debe estar libre y llevar estos segundos sin recibir golpes, incluso si el atacante ya inició otro combo.")]
[Min(.1f)] public float WallRearmQuietTime=.8f;
[Header("Pared: impacto de suelo y recuperación corta (04-12; provisional)")]
[Tooltip("Solo en lanzamientos Humanoid con Fly/Recover/Death y pivote visual: reutiliza la pose de suelo en la pared. Desactivado conserva la ruta anterior. Se lee del perfil local, nunca de CriticalSource.")]
public bool WallSlamUsesFloorImpact=false;
[Tooltip("Instante ABSOLUTO (s de FlyClip) de espalda contra el suelo. 0,85 es solo una referencia provisional: medir en el clip importado antes de activar.")]
[Min(0f)] public float WallImpactPoseTime=.85f;
[Tooltip("Dirección cadera→cabeza en la pose de suelo, en ejes locales de la víctima: normalmente -Z. Se proyecta sobre XZ. Ajustar si el clip cae en otra dirección.")]
public Vector3 WallImpactFloorHeadAxis=Vector3.back;
[Tooltip("Entrada del impacto y retención (s). La recuperación ocupa el resto de WallStunTime tras descontar la salida.")]
public float WallSlamImpactTime=.06f, WallSlamHoldTime=.18f;
[Tooltip("Inicio ABSOLUTO del tramo agachado→de pie en RecoverClip (s). Nunca recorre la voltereta inicial; medir en el clip importado.")]
[Min(0f)] public float WallRecoverStart=.45f;
[Tooltip("Mezcla al tramo final de recuperación y tiempo para enderezar el pivote (s). Acotados a la duración disponible de recuperación.")]
public float WallSlamRecoverBlend=.12f, WallSlamDetachTime=.14f;
[Tooltip("Salida a locomoción y retirada visual si llega otro golpe (s). Se usa en ambos rigs e incluye la salida en WallStunTime.")]
public float WallSlamIdleBlend=.18f, WallSlamInterruptBlend=.08f;
[Tooltip("Fracción de gravedad durante impacto/retención. La cápsula desciende mediante CharacterController; después vuelve la gravedad completa. No aplica Root Motion.")]
[Range(0f,1f)] public float WallSlamHoldGravity=.08f;
[Tooltip("Deslizamiento visual hacia abajo y rebote hacia fuera (m), retirados al despegar; no desplazan la raíz física.")]
[Min(0f)] public float WallSlamVisualSlide=.04f, WallSlamRebound=.035f;
[Tooltip("Compresión visual del pecho hacia la cadera (m) y rebote de cabeza (grados). Sin escalar el esqueleto.")]
[Min(0f)] public float WallSlamCompression=.02f, WallSlamHeadKick=9f;
[Tooltip("Separación visual del plano de pared y corrección máxima por pasada (m). Incluye cabeza, manos, piernas y pies; no sustituye la colisión de la cápsula.")]
[Min(.01f)] public float WallSlamClearance=.06f, WallSlamMaxCorrection=.35f;
[Tooltip("Altura sobre el centro de la cápsula, como fracción de su altura, que debe tener pared real para sujetar el torso. Una pared baja conserva la ruta anterior.")]
[Range(.1f,.45f)] public float WallSlamSupportHeight=.3f;
[Tooltip("Inclinación hacia atrás (grados) con la espalda contra la pared y apertura de brazos (0-1).")]
public float WallLean=10f;
[Range(0f,1f)] public float WallArmSpread=1f;
[Tooltip("Críticos en arco: retroceso mínimo (m/s) para chocar. Comparten duración y marca por combo con los demás impactos de pared.")]
public float CritWallMinSpeed=3f;
[HideInInspector] public float CritWallStick=.45f; // Serialized compatibility only.
[Tooltip("El retroceso de los críticos (derribo, rebote, golpes aéreos y lanzamiento) se aplica aunque la víctima tenga PinnedInPlace (necesario para que el crítico pueda llevarla contra una pared).")]
public bool CritIgnoresPin=false;
[Header("Lanzamiento con animación: vuelo → recuperación o muerte (provisional)")]
[Tooltip("Sustituye la pose del deslizamiento por la secuencia de clips: vuelo (FlyClip) y después recuperación (RecoverClip → Idle) o muerte (DeathClip, se queda en la pose final). El desplazamiento lo hace el código (sin Root Motion).")]
public bool UseLaunchClips=false;
public AnimationClip FlyClip, RecoverClip, DeathClip;
[Tooltip("Tramo de cada clip (s de clip) y su duración real (s).")]
public float FlyStart=0f, FlyEnd=1f, FlyDuration=.9f;
public float RecoverStart=0f, RecoverEnd=.73f, RecoverDuration=.7f;
public float DeathStart=0f, DeathEnd=1.2f, DeathDuration=.9f;
[Tooltip("Mezcla (s) entre el vuelo y el segundo clip, y salida a la locomotriz tras recuperarse.")]
public float LinkBlend=.15f, RecoverIdleBlend=.25f;
[Tooltip("Distancia extra (m) que resbala durante la recuperación (el 'backslide'), frenando hasta 0.")]
public float RecoverSlideDistance=.6f;
[Tooltip("03-12 (usuario: el pie no se movía natural al levantarse): el retroceso sigue el ritmo del clip de recuperación (velocidad casi constante, como su RootT) y solo frena en el último tramo, en vez de salir rápido y pararse antes que las piernas. Desactivado = frenada antigua (1-(1-t)^2).")]
public bool RecoverSlideFollowsClip=false;
[Tooltip("Fracción final de la recuperación en la que el retroceso frena hasta 0 (solo con RecoverSlideFollowsClip).")]
[Range(0f,.6f)] public float RecoverSlideStopTail=.2f;
[Tooltip("Foot IK de Unity en los clips Humanoid de recuperación/levantada: los pies vuelven a la posición del clip original tras el retarget (sin efecto en rigs Generic).")]
public bool RecoverFootIK=false;
[Tooltip("03-12: la recuperación termina agachada con un pie atrás; en el fundido a Idle ese pie resbalaba por el suelo. Con esto da un paso: sale de donde estaba y llega a la pose de Idle por un arco corto (sin resbalar ni saltar).")]
public bool RecoverExitStep=false;
[Tooltip("Altura máxima (m) del paso de salida; nunca más del 40 % del recorrido del pie.")]
[Min(0f)] public float ExitStepHeight=.1f;   // 03-12 Play: con Foot IK el pie izquierdo quedaba alto y caía de golpe (48 cm) al terminar el fundido a Idle
[Tooltip("Cualquier golpe letal (también un básico) lanza al enemigo con la secuencia de muerte en lugar de morir en el sitio.")]
public bool LaunchOnLethalHit=true;
[Tooltip("Distancia (m) del lanzamiento por un golpe letal que no tenga fuerza propia en LaunchForces.")]
public float LethalDistance=6f;
[Tooltip("Altura extra de la cápsula (m) por cada metro de distancia: lanzamientos más fuertes, más altos.")]
public float FlyLiftPerMeter=.035f;
[Tooltip("Duración del vuelo según la distancia: x FlyDuration entre (min) a 0 m y (max) a 10 m.")]
public Vector2 FlyDurationScale=new Vector2(.8f,1.15f);
[System.Serializable] public struct LaunchForce { public string Attack; public float Distance; }
[Tooltip("Ataques (habilidades) que lanzan lejos con la secuencia, con su distancia. El remate de SlideAttacks usa SlideDistance.")]
public LaunchForce[] LaunchForces=new LaunchForce[0];
[Header("Crítico: caída y levantada compartidas (provisional)")]
[Tooltip("Crítico no letal: CritFallClip hasta el pre-impacto (CritLinkTime) y StandUpClip hasta de pie → Idle. Crítico letal: CritFallClip completa y se queda en la pose final. Desactivado = flujo crítico anterior.")]
public bool UseCritFall=false;
public AnimationClip CritFallClip, StandUpClip;
[Tooltip("Caída: inicio (s de clip), instante de enlace con la levantada (pre-impacto), final para la muerte (0 = fin del clip) y duración real del tramo inicio→enlace (s).")]
public float CritFallStart=0f, CritLinkTime=1.2f, CritFallFullEnd=0f, CritFallDuration=.55f;
[Tooltip("Levantada: tramo del clip (s) y duración real (s): menor = más explosiva.")]
public float StandStart=0f, StandEnd=.87f, StandDuration=.6f;
[Tooltip("Desplazamiento (m) hacia delante durante la caída (la del clip, sin Root Motion).")]
public float CritFallDistance=.4f;
[Tooltip("Mezclas (s): entrada desde la pose actual, enlace caída→levantada y salida a Idle.")]
public float CritFallBlendIn=.07f, CritLinkBlend=.12f, CritIdleBlend=.22f;
[Tooltip("03-12 (usuario): la levantada del crítico usa la misma recuperación que el lanzamiento (RecoverClip, RecoverStart→RecoverEnd en RecoverDuration, con su retroceso) en vez de StandUpClip. Se lee de los ajustes propios (no de CriticalSource); sin RecoverClip usa StandUpClip.")]
public bool CritStandUsesRecover=false;
[Tooltip("Segundos para fundir desde la pose de caída o levantada al siguiente golpe. Cero conserva la recuperación completa.")]
[Range(0f,.3f)] public float RecoveryHitBlend;
[Header("Crítico: caída corta hacia atrás → levantada (03-12, usuario; provisional)")]
[Tooltip("Crítico no letal: vuelo corto hacia atrás (FlyClip) y recuperación (RecoverClip) sin salir despedido; los golpes siguientes entran sin reiniciar la animación (se puede seguir el combo). Tiene prioridad sobre UseCritFall.")]
public bool CritBack=false;
[Tooltip("Distancia (m) del retroceso, duración del vuelo (s) y de la levantada (s), y resbalón (m) durante la levantada.")]
public float CritBackDistance=1.3f, CritBackFly=.42f, CritBackRecover=.55f, CritBackSlide=.25f;
[Tooltip("Tramo del FlyClip usado (s de clip): el inicio del vuelo hacia atrás, sin la caída completa.")]
public float CritBackFlyStart=0f, CritBackFlyEnd=.7f;
[Header("Transiciones de reacción (04-12-2026, usuario; provisional)")]
[Tooltip("Golpe que llega DELANTE del recorrido de un lanzamiento (el cuerpo viene hacia el atacante, p. ej. tras la Z de puño): corta el vuelo o la recuperación en el mismo cuadro, gira hacia el atacante y reacciona fundiendo desde la pose actual (RecoveryHitBlend). Los golpes de lado o desde detrás siguen sin reiniciar el lanzamiento (antiabuso del remate). Se lee de los ajustes propios.")]
public bool IncomingHitInterrupts=false;
[Tooltip("Coseno mínimo entre la dirección del recorrido y la dirección hacia el atacante para contar como golpe de frente (0,35 ≈ 70°).")]
[Range(0f,1f)] public float IncomingHitMinDot=.35f;
[Tooltip("Giro máximo (°/s) hacia el atacante en las reacciones con RecoveryHitBlend activo (antes fijo: 900).")]
[Min(90f)] public float HitTurnMaxSpeed=900f;
[Tooltip("Segundos antes del final de la recuperación (lanzamiento y levantada del crítico con RecoverClip) en que empieza el fundido a Idle mientras el clip termina: sin parada entre el clip y el fundido. El fundido completo dura RecoverIdleBlend. 0 = fundido al terminar (anterior).")]
[Min(0f)] public float RecoverExitOverlap=0f;
}
}
