using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace LegendsAscend.Story
{
    /// <summary>
    /// Banco de voces del guion (07-12-2026): ID estable → hablante, texto y clip. Lo crea el menú
    /// «Legends Ascend/Historia/Importar voces del Capítulo 1» a partir de ArtSource/Audio/VO_Cap1/GUION_VOCES_CAP1.md.
    /// Las voces se buscan por el texto normalizado de la línea (sin acotaciones entre paréntesis), así el guion
    /// del director no necesita llevar IDs. Solo datos: no guarda estado de partida.
    /// </summary>
    [CreateAssetMenu(menuName = "Legends Ascend/Historia/Banco de voces")]
    public sealed class StoryVoiceBank : ScriptableObject
    {
        [Serializable]
        public struct Line { public string Id, Speaker, Text; public AudioClip Clip; }
        public List<Line> Lines = new List<Line>();

        Dictionary<string, int> index;

        public bool TryFind(string who, string text, out Line line)
        {
            line = default;
            if (index == null)
            {
                index = new Dictionary<string, int>();
                for (int i = 0; i < Lines.Count; i++)
                {
                    string k = Normalize(Lines[i].Text);
                    if (!string.IsNullOrEmpty(k) && !index.ContainsKey(k)) index[k] = i;
                }
            }
            if (!index.TryGetValue(Normalize(text), out int at) || !Lines[at].Clip) return false;
            line = Lines[at];
            return true;
        }

        /// <summary>Texto comparable: sin acotaciones entre paréntesis, comillas ni espacios dobles, «...» como «…», en minúsculas.</summary>
        public static string Normalize(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            var sb = new StringBuilder(text.Length);
            int depth = 0; bool space = false;
            foreach (char raw in text.Replace("...", "…"))
            {
                char c = raw;
                if (c == '(') { depth++; continue; }
                if (c == ')') { if (depth > 0) depth--; continue; }
                if (depth > 0) continue;
                if (c == '"' || c == '«' || c == '»' || c == '“' || c == '”' || c == '*') continue;
                if (char.IsWhiteSpace(c)) { space = sb.Length > 0; continue; }
                if (space) { sb.Append(' '); space = false; }
                sb.Append(char.ToLowerInvariant(c));
            }
            return sb.ToString().Trim();
        }
    }
}
