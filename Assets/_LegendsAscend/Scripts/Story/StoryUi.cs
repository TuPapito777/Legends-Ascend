using System;
using System.Collections;
using LegendsAscend.Menu;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace LegendsAscend.Story
{
    /// <summary>
    /// Provisional story UI built in code (uGUI via UiKit): dialogue box (speaker + typewriter text, advance with
    /// click / Space / E), objective line, centred key prompt, full-screen fade and memory tint, title card.
    /// Presentation only: it never decides story rules.
    /// </summary>
    public sealed class StoryUi : MonoBehaviour
    {
        public float CharsPerSecond = 55f;
        public bool ShowSubtitles = false;

        Canvas canvas;
        GameObject dialogRoot;
        Text speaker, body, hint, objective, prompt, title, subtitle;
        Image fade, memoryTint, vignette;
        static Sprite vignetteSprite;
        int dialogueVersion;
        bool awaitingDialogueInput;
        bool missionList;
        Text missionHeading;

        public bool DialogueOpen => dialogRoot && dialogRoot.activeSelf;

        public static StoryUi Create()
        {
            var ui = new GameObject("StoryUi").AddComponent<StoryUi>();
            ui.Build();
            return ui;
        }

        void Build()
        {
            canvas = UiKit.Canvas("StoryCanvas", 50);
            canvas.transform.SetParent(transform, false);
            var root = canvas.transform;

            memoryTint = UiKit.Image(root, "TintaRecuerdo", new Color(0.55f, 0.38f, 0.2f, 0f), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            memoryTint.raycastTarget = false;
            // 11-12-2026 (usuario): sin franjas negras de cine; en las cinemáticas, viñeteado suave en los bordes.
            vignette = UiKit.Image(root, "Vineteado", new Color(0f, 0f, 0f, 0f), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            vignette.sprite = VignetteSprite();
            vignette.raycastTarget = false;

            objective = UiKit.Text(root, "Objetivo", "", 30, UiKit.Gold, TextAnchor.UpperCenter,
                new Vector2(0.2f, 1f), new Vector2(0.8f, 1f), new Vector2(0, -150), new Vector2(0, -100));
            prompt = UiKit.Text(root, "Indicacion", "", 46, Color.white, TextAnchor.MiddleCenter,
                new Vector2(0.2f, 0.5f), new Vector2(0.8f, 0.5f), new Vector2(0, -160), new Vector2(0, -90), FontStyle.Bold);

            prompt.resizeTextForBestFit=true;prompt.resizeTextMinSize=23;prompt.resizeTextMaxSize=40;
            prompt.gameObject.AddComponent<Outline>().effectColor=new Color(.04f,.02f,.01f,.92f);
            var panel = UiKit.Image(root, "Dialogo", UiKit.Panel, new Vector2(0.12f, 0f), new Vector2(0.88f, 0f), new Vector2(0, 40), new Vector2(0, 250));
            dialogRoot = panel.gameObject;
            speaker = UiKit.Text(panel.transform, "Nombre", "", 32, UiKit.Gold, TextAnchor.UpperLeft,
                Vector2.zero, Vector2.one, new Vector2(30, 0), new Vector2(-30, -14), FontStyle.Bold);
            body = UiKit.Text(panel.transform, "Texto", "", 30, Color.white, TextAnchor.UpperLeft,
                Vector2.zero, Vector2.one, new Vector2(30, 20), new Vector2(-30, -60));
            hint = UiKit.Text(panel.transform, "Avance", "▼ clic / Espacio", 20, new Color(1, 1, 1, 0.6f), TextAnchor.LowerRight,
                Vector2.zero, Vector2.one, new Vector2(30, 10), new Vector2(-24, -10));
            dialogRoot.SetActive(false);

            title = UiKit.Text(root, "Titulo", "", 64, UiKit.Gold, TextAnchor.MiddleCenter,
                new Vector2(0.1f, 0.5f), new Vector2(0.9f, 0.5f), new Vector2(0, -10), new Vector2(0, 90), FontStyle.Bold);
            subtitle = UiKit.Text(root, "Subtitulo", "", 34, Color.white, TextAnchor.MiddleCenter,
                new Vector2(0.1f, 0.5f), new Vector2(0.9f, 0.5f), new Vector2(0, -80), new Vector2(0, -10));

            fade = UiKit.Image(root, "Fundido", new Color(0, 0, 0, 0), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            fade.raycastTarget = false;
            title.transform.SetAsLastSibling(); subtitle.transform.SetAsLastSibling();
        }

        // ------------------------------------------------------------------ dialogue
        /// <summary>QA only: dialogue advances by itself (automated Play Mode runs). Reset on every Play.</summary>
        public static bool AutoAdvance;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            AutoAdvance = false;
        }

        public static bool AdvancePressed()
        {
            if (AutoAdvance) return true;
            var k = Keyboard.current; var m = Mouse.current;
            return (m != null && m.leftButton.wasPressedThisFrame) ||
                   (k != null && (k.spaceKey.wasPressedThisFrame || k.eKey.wasPressedThisFrame || k.enterKey.wasPressedThisFrame));
        }

        /// <summary>Shows one line; first press completes the typewriter, second press continues.</summary>
        public IEnumerator Say(string who, string text)
        {
            text ??= "";
            int version = BeginDialogue(who, "", true);
            float voice = StoryVoice.Play(who, text);
            // Con voz, la máquina de escribir siguen la duración del audio.
            float rate = voice > 0.5f ? Mathf.Clamp(text.Length / (voice * 0.92f), 8f, CharsPerSecond * 1.5f) : CharsPerSecond;
            awaitingDialogueInput = true;
            yield return null; // the press that closed the previous line must not skip this one
            float shown = 0f;
            while (version == dialogueVersion && shown < text.Length)
            {
                if (AdvancePressed())
                {
                    body.text = text;

                    yield return null;
                    break;
                }
                int before = (int)shown;
                shown += rate * Time.unscaledDeltaTime;
                int visible = Mathf.Min(text.Length, (int)shown);
                if (visible > before)
                {
                    body.text = text.Substring(0, visible);
                }
                yield return null;
            }
            if (version != dialogueVersion)
                yield break;

            body.text = text;

            while (version == dialogueVersion && !AdvancePressed()) yield return null;
            yield return null;
            if (version == dialogueVersion)
                awaitingDialogueInput = false;
        }

        public IEnumerator Lines(params string[] whoThenText)
        {
            for (int i = 0; i + 1 < whoThenText.Length; i += 2)
            {
                int expected = dialogueVersion + 1;
                yield return Say(whoThenText[i], whoThenText[i + 1]);
                if (expected != dialogueVersion)
                    yield break;
            }
            HideDialogue();
        }

        int BeginDialogue(string who, string shown, bool showHint)
        {
            dialogueVersion++;

            StoryVoice.Stop();
            dialogRoot.SetActive(true);
            hint.enabled = showHint;
            speaker.text = who ?? "";
            body.text = shown;
            return dialogueVersion;
        }

        public void HideDialogue()
        {
            dialogueVersion++;
            awaitingDialogueInput = false;
            if (!DialogueOpen)
                return;

            StoryVoice.Stop();
            dialogRoot.SetActive(false);
        }

        void OnDisable() => HideDialogue();

        /// <summary>Line that closes itself after a few seconds (barks during gameplay; no input needed).</summary>
        public IEnumerator Bark(string who, string text, float seconds = 3.2f)
        {
            if (awaitingDialogueInput)
                yield break;

            text ??= "";
            int version = BeginDialogue(who, ShowSubtitles ? text : "", false);
            float voice = StoryVoice.Play(who, text);
            if (voice > 0f) seconds = Mathf.Max(seconds, voice + 0.35f);
            float start = Time.time;
            while (version == dialogueVersion && Time.time - start < seconds)
                yield return null;
            if (version != dialogueVersion)
                yield break;
            hint.enabled = true;
            HideDialogue();
        }

        public IEnumerator BarkId(string id, float minimumSeconds = 0.5f)
        {
            if (!StoryVoice.TryGetId(id, out var line)) yield break;
            bool visible = ShowSubtitles || !line.Clip;
            int version = BeginDialogue(visible ? line.Speaker : "", visible ? line.Text : "", false);
            var panel = dialogRoot.GetComponent<Image>();
            panel.color = visible ? UiKit.Panel : Color.clear;
            body.fontSize = 22; speaker.fontSize = 24;
            float duration = StoryVoice.PlayId(id);
            float until = Time.unscaledTime + Mathf.Max(minimumSeconds, duration > 0 ? duration + 0.15f : 2.5f);
            while (version == dialogueVersion && (Time.unscaledTime < until || StoryVoice.Playing)) yield return null;
            if (version == dialogueVersion) HideDialogue();
        }

        // ------------------------------------------------------------------ hud texts
        public void SetObjective(string text)
        {
            objective.text = string.IsNullOrEmpty(text) ? "" : (missionList ? "• " + text.Replace("\n", "\n• ") : "◆ " + text);
            if (missionHeading) missionHeading.gameObject.SetActive(!string.IsNullOrEmpty(text));
        }

        RectTransform rescueTag;
        RawImage rescueArrow;
        Text rescueText;
        Texture2D rescueTexture;
        Camera rescueCamera;
        string lastLabel;
        int lastMetres=-1;

        void BuildRescueTag()
        {
            var center=Vector2.one*.5f;
            var bg=UiKit.Image(canvas.transform,"Guía de rescate",new Color(.018f,.026f,.06f,.82f),
                center,center,new Vector2(-105,-18),new Vector2(105,18));
            bg.raycastTarget=false;
            bg.transform.SetSiblingIndex(fade.transform.GetSiblingIndex());
            rescueTag=bg.rectTransform;
            rescueText=UiKit.Text(rescueTag,"Destino","",19,Color.white,TextAnchor.MiddleCenter,
                Vector2.zero,Vector2.one,Vector2.zero,Vector2.zero,FontStyle.Bold);
            rescueArrow=UiKit.Rect(rescueTag,"Rumbo",center,center,new Vector2(-17,-17),new Vector2(17,17))
                .gameObject.AddComponent<RawImage>();
            rescueTexture=UI.AtlasMundos.Icon(true);
            rescueArrow.texture=rescueTexture;
            rescueArrow.raycastTarget=false;
        }

        void LateUpdate()
        {
            if(!missionList)return;
            var story=HistoriaDirector.Instance;
            if(prompt && !string.IsNullOrEmpty(prompt.text))
                prompt.color=story && (story.Mission==0 || story.Mission==3)
                    ? Color.Lerp(Color.white,new Color(1,.76f,.31f),.5f+.5f*Mathf.Sin(Time.unscaledTime*5f)) : Color.white;
            if(!story || story.RescueCount==0 || Time.timeScale<=0 || UI.RuedaMapas.Abierta || DialogueOpen)
            {
                if(rescueTag && rescueTag.gameObject.activeSelf)rescueTag.gameObject.SetActive(false);
                return;
            }
            if(!rescueCamera || !rescueCamera.isActiveAndEnabled)rescueCamera=Camera.main;
            if(!rescueCamera)return;
            if(!rescueTag)BuildRescueTag();
            if(!rescueTag.gameObject.activeSelf)rescueTag.gameObject.SetActive(true);
            string label=story.RescueLabel;
            var at=story.RescuePoints[0];
            int metres=Mathf.RoundToInt(Vector3.Distance(at,story.Player.position));
            if(lastLabel!=label || lastMetres!=metres)
            {
                lastLabel=label;lastMetres=metres;
                rescueText.text=$"{label}  ·  {metres} m";
                rescueText.color=rescueArrow.color=label=="REN"?new Color(.47f,1,.8f):
                    label=="PORTAL"?new Color(.52f,.88f,1):new Color(1,.77f,.36f);
                rescueTag.sizeDelta=new Vector2(rescueText.preferredWidth+26,36);
            }
            float height=label=="REN"?1.3f:label=="MINOTAURO"?4.5f:3.5f;
            var v=rescueCamera.WorldToViewportPoint(at+Vector3.up*height);
            var size=((RectTransform)canvas.transform).rect.size;
            var point=new Vector2((v.x-.5f)*size.x,(v.y-.5f)*size.y+54);
            var edge=new Vector2(size.x*.5f-rescueTag.sizeDelta.x*.5f-56,size.y*.5f-116);
            var arrow=Vector2.down;
            if(v.z<=0 || Mathf.Abs(point.x)>edge.x || Mathf.Abs(point.y)>edge.y)
            {
                // Detrás de la cámara se usa el rumbo horizontal en vez de invertir la proyección.
                if(v.z<=0)
                {
                    var relative=Quaternion.Euler(0,-rescueCamera.transform.eulerAngles.y,0)*(at-story.Player.position);
                    point=new Vector2(relative.x,relative.z);
                    if(point.sqrMagnitude<.001f)point=Vector2.down;
                }
                arrow=point.normalized;
                point/=Mathf.Max(.001f,Mathf.Max(Mathf.Abs(point.x)/edge.x,Mathf.Abs(point.y)/edge.y));
                if(point.y>size.y*.5f-295 && Mathf.Abs(point.x)>size.x*.5f-335)
                    point.y=size.y*.5f-295;
            }
            rescueTag.anchoredPosition=point;
            float gap=1/Mathf.Max(Mathf.Abs(arrow.x)/(rescueTag.sizeDelta.x*.5f),Mathf.Abs(arrow.y)/18);
            rescueArrow.rectTransform.anchoredPosition=arrow*(gap+13);
            rescueArrow.rectTransform.localRotation=Quaternion.Euler(0,0,Vector2.SignedAngle(Vector2.up,arrow));
        }

        void OnDestroy(){if(rescueTexture)Destroy(rescueTexture);}

        /// <summary>Historia jugable: lista bajo las barras y orientación durante el rescate.</summary>
        public void UseGameplayMissionList()
        {
            if (missionList) return;
            missionList = true;
            var rt = objective.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.offsetMin = new Vector2(38f, -396f);
            rt.offsetMax = new Vector2(600f, -280f);
            objective.alignment = TextAnchor.UpperLeft;
            objective.fontSize = 25;
            objective.color = new Color(0.96f, 0.95f, 0.92f);
            objective.raycastTarget = false;
            missionHeading = UiKit.Text(canvas.transform, "Misiones", "MISIONES", 19,
                UiKit.Gold, TextAnchor.UpperLeft, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(38f, -276f), new Vector2(600f, -248f), FontStyle.Bold);
            missionHeading.raycastTarget = false;
            var aim = UiKit.Rect(canvas.transform, "MiraCentral", new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), new Vector2(-10f, -10f), new Vector2(10f, 10f));
            aim.gameObject.AddComponent<LegendsAscend.UI.HUD.GameplayReticle>();
            var mini = UiKit.Rect(canvas.transform,"Minimapa",Vector2.one,Vector2.one,
                new Vector2(-252,-252),new Vector2(-36,-36));
            mini.gameObject.AddComponent<LegendsAscend.UI.HUD.Minimapa>();
            // Las capas cinematográficas deben cubrir la mira y la lista.
            fade.transform.SetAsLastSibling();
            title.transform.SetAsLastSibling(); subtitle.transform.SetAsLastSibling();
        }
        public void SetPrompt(string text) => prompt.text = text ?? "";

        public IEnumerator Title(string big, string small, float seconds)
        {
            title.text = big; subtitle.text = small ?? "";
            yield return FadeText(0f, 1f, 0.6f);
            yield return new WaitForSeconds(seconds);
            yield return FadeText(1f, 0f, 0.6f);
            title.text = subtitle.text = "";
        }

        IEnumerator FadeText(float from, float to, float t)
        {
            for (float e = 0; e < t; e += Time.unscaledDeltaTime)
            {
                float a = Mathf.Lerp(from, to, e / t);
                title.color = new Color(title.color.r, title.color.g, title.color.b, a);
                subtitle.color = new Color(1, 1, 1, a);
                yield return null;
            }
            title.color = new Color(title.color.r, title.color.g, title.color.b, to); subtitle.color = new Color(1, 1, 1, to);
        }

        // ------------------------------------------------------------------ screen effects
        public IEnumerator Fade(Color color, float to, float seconds)
        {
            float from = fade.color.a;
            for (float e = 0; e < seconds; e += Time.unscaledDeltaTime)
            {
                fade.color = new Color(color.r, color.g, color.b, Mathf.Lerp(from, to, e / seconds));
                yield return null;
            }
            fade.color = new Color(color.r, color.g, color.b, to);
        }

        public void SetFade(Color color, float alpha) => fade.color = new Color(color.r, color.g, color.b, alpha);

        /// <summary>Warm, washed-out overlay for Haro's memories (provisional stand-in for a colour grade).</summary>
        public void SetMemoryTint(float alpha) => memoryTint.color = new Color(0.62f, 0.45f, 0.26f, Mathf.Clamp01(alpha));

        /// <summary>
        /// Efecto de cinemática (0 = nada, 1 = completo). Antes eran franjas negras; desde el 11-12-2026, a petición del
        /// usuario, es un viñeteado suave que oscurece solo los bordes. Se mantiene el nombre para no tocar a los directores.
        /// </summary>
        public void SetLetterbox(float amount) => vignette.color = new Color(0f, 0f, 0f, 0.75f * Mathf.Clamp01(amount));

        // Degradado radial negro generado en código (transparente en el centro, más oscuro en las esquinas).
        static Sprite VignetteSprite()
        {
            if (vignetteSprite) return vignetteSprite;
            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Vineteado" };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size * 2f - 1f, v = (y + 0.5f) / size * 2f - 1f;
                    float r = Mathf.Sqrt(u * u + v * v) / 1.41421356f;          // 0 centro, 1 esquina
                    float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 1f, r));
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            tex.SetPixels32(px); tex.Apply(false, true);
            vignetteSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
            return vignetteSprite;
        }
    }
}
