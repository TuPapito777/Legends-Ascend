using LegendsAscend.Menu;
using LegendsAscend.Progression;
using UnityEngine;
using UnityEngine.UI;

namespace LegendsAscend.Tower
{
    /// <summary>
    /// Inventario de piedras mágicas (tecla I, pausa y final de piso). 3 Fragmentos de Piedra se forjan en 1 Piedra Mágica;
    /// las piedras se colocan en las habilidades (3 por habilidad) y con 3 se elige la Resonancia. Solo presenta y llama a
    /// la API de PlayerProgression (las bonificaciones de combate las aplica Progression). Provisional: sin arte.
    /// </summary>
    public sealed class StoneFragmentPanel : MonoBehaviour
    {
        // IDs de Progression (AbilityIds). X (ability.charge) no hace daño: no se ofrece hasta que tenga efecto.
        public static readonly string[] Ids = { "ability.combo", "ability.flash", "ability.throw", "ability.skillv" };
        static readonly string[] Names = { "Clic — Combo", "C — Destello", "Z — Lanzamiento", "V — Power Slash" };

        public PlayerProgression Progression;
        GameObject panel; Text header, forgeInfo;
        readonly Text[] slots = new Text[4], res = new Text[4];

        public void Build(Transform canvas, System.Action onClose)
        {
            var p = UiKit.Image(canvas, "Inventario", new Color(0.03f, 0.02f, 0.05f, 0.92f), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            panel = p.gameObject;
            UiKit.Text(p.transform, "Titulo", "INVENTARIO · PIEDRAS MÁGICAS", 58, UiKit.Gold, TextAnchor.MiddleCenter, new Vector2(0, 0.88f), new Vector2(1, 0.97f), Vector2.zero, Vector2.zero, FontStyle.Bold);
            header = UiKit.Text(p.transform, "Cuenta", "", 30, Color.white, TextAnchor.MiddleCenter, new Vector2(0, 0.82f), new Vector2(1, 0.88f), Vector2.zero, Vector2.zero);
            // forja
            var forge = UiKit.Image(p.transform, "Forja", UiKit.Panel, new Vector2(0.25f, 0.71f), new Vector2(0.75f, 0.8f), Vector2.zero, Vector2.zero);
            forgeInfo = UiKit.Text(forge.transform, "Texto", "", 24, UiKit.Ember, TextAnchor.MiddleLeft, new Vector2(0, 0), new Vector2(0.5f, 1), new Vector2(16, 0), Vector2.zero);
            SmallButton(forge.transform, "Forjar 1 piedra", new Vector2(0.52f, 0.15f), new Vector2(0.75f, 0.85f), () => { Progression.ForgeStone(); Refresh(); });
            SmallButton(forge.transform, "Forjar todas", new Vector2(0.77f, 0.15f), new Vector2(0.98f, 0.85f), () => { Progression.ForgeAllStones(); Refresh(); });
            for (int i = 0; i < Ids.Length; i++)
            {
                int k = i;
                float top = 0.67f - i * 0.135f, bottom = top - 0.11f;
                var row = UiKit.Image(p.transform, "Fila_" + Ids[i], UiKit.Panel, new Vector2(0.1f, bottom), new Vector2(0.9f, top), Vector2.zero, Vector2.zero);
                UiKit.Text(row.transform, "Nombre", Names[i], 28, UiKit.Gold, TextAnchor.MiddleLeft, new Vector2(0, 0), new Vector2(0.27f, 1), new Vector2(18, 0), Vector2.zero, FontStyle.Bold);
                slots[i] = UiKit.Text(row.transform, "Ranuras", "", 40, UiKit.Ember, TextAnchor.MiddleCenter, new Vector2(0.27f, 0), new Vector2(0.43f, 1), Vector2.zero, Vector2.zero, FontStyle.Bold);
                SmallButton(row.transform, "−", new Vector2(0.44f, 0.2f), new Vector2(0.49f, 0.8f), () => { Progression.TryUnslotStone(Ids[k]); Refresh(); });
                SmallButton(row.transform, "+", new Vector2(0.5f, 0.2f), new Vector2(0.55f, 0.8f), () => { Progression.TrySlotStone(Ids[k]); Refresh(); });
                res[i] = UiKit.Text(row.transform, "Resonancia", "", 22, Color.white, TextAnchor.MiddleLeft, new Vector2(0.57f, 0.55f), new Vector2(1, 1), new Vector2(6, 0), Vector2.zero);
                SmallButton(row.transform, "Robo de vida", new Vector2(0.57f, 0.08f), new Vector2(0.71f, 0.5f), () => SetRes(k, Resonance.LifeSteal));
                SmallButton(row.transform, "Maldición", new Vector2(0.72f, 0.08f), new Vector2(0.85f, 0.5f), () => SetRes(k, Resonance.IgneousCurse));
                SmallButton(row.transform, "Furia", new Vector2(0.86f, 0.08f), new Vector2(0.99f, 0.5f), () => SetRes(k, Resonance.Fury));
            }
            UiKit.Text(p.transform, "Ayuda",
                "Junta Fragmentos de Piedra (haces de luz en el laberinto). 3 fragmentos = 1 piedra mágica.\nCada piedra en una habilidad: +10 % de daño y +15 % de control. Con 3 piedras elige su Resonancia. Se recolocan gratis.",
                21, new Color(1, 1, 1, 0.75f), TextAnchor.MiddleCenter, new Vector2(0.08f, 0.08f), new Vector2(0.92f, 0.15f), Vector2.zero, Vector2.zero);
            UiKit.Button(p.transform, "Volver (I / Esc)", 0, () => { Show(false); onClose?.Invoke(); }, 360f, 58f, -400f);
            panel.SetActive(false);
        }

        void SetRes(int i, Resonance r)
        {
            if (Progression && Progression.Stones.IsFull(Ids[i])) Progression.TrySetResonance(Ids[i], r);
            Refresh();
        }

        static void SmallButton(Transform parent, string label, Vector2 min, Vector2 max, System.Action click)
        {
            var r = UiKit.Rect(parent, "Boton_" + label, min, max, Vector2.zero, Vector2.zero);
            var img = r.gameObject.AddComponent<Image>(); img.color = new Color(0.16f, 0.07f, 0.06f, 0.95f);
            var b = r.gameObject.AddComponent<Button>(); b.targetGraphic = img;
            UiKit.Text(r, "Texto", label, 22, UiKit.Gold, TextAnchor.MiddleCenter, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, FontStyle.Bold);
            b.onClick.AddListener(() => click());
        }

        public bool Visible => panel && panel.activeSelf;
        public void Show(bool on) { if (!panel) return; panel.SetActive(on); if (on) Refresh(); }

        public void Refresh()
        {
            if (!panel || !Progression || Progression.Stones == null) return;
            var s = Progression.Stones;
            header.text = $"Nivel {Progression.Level?.Level}   ·   Fragmentos: {s.Fragments}   ·   Piedras libres: {s.FreeStones} / {s.Stones}";
            forgeInfo.text = s.CanForge ? $"Puedes forjar {s.Fragments / s.FragmentsPerStone} piedra(s)" : $"Faltan {s.FragmentsPerStone - s.Fragments % s.FragmentsPerStone} fragmento(s) para una piedra";
            for (int i = 0; i < Ids.Length; i++)
            {
                int n = s.StonesIn(Ids[i]), max = s.SlotsPerAbility;
                slots[i].text = new string('●', n) + new string('○', Mathf.Max(0, max - n));
                var r = s.ResonanceOf(Ids[i]);
                res[i].text = s.IsFull(Ids[i]) ? "Resonancia: " + (r == Resonance.None ? "elige una" : r == Resonance.LifeSteal ? "Robo de vida" : r == Resonance.IgneousCurse ? "Maldición ígnea" : "Furia")
                                               : $"Daño +{n * 10} %   ·   Control +{n * 15} %";
            }
        }
    }
}
