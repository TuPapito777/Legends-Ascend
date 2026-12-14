using System.Collections.Generic;
using LegendsAscend.Enemies;
using LegendsAscend.Presentation.SwordCombo;
using UnityEngine;

namespace LegendsAscend.Combat
{
    // A spent ticket follows the attacker through consecutive combos until the receiver gets a break.
    public sealed class ReactionWallGate
    {
        public sealed class Ticket
        {
            public bool Spent { get; private set; }
            public bool TryConsume() { if (Spent) return false; Spent = true; return true; }
        }
        sealed class Entry
        {
            public GameObject Source;
            public SwordComboAttack Sword;
            public ForestCreatureCombo Claws;
            public Ticket Ticket;
            public long Combo;
            public bool Known;
            public bool Active => (Sword && Sword.IsAttacking) || (Claws && Claws.IsAttacking);
        }
        readonly List<Entry> entries = new List<Entry>();
        Entry unknown;
        float lastHit = float.NegativeInfinity;

        public Ticket Observe(GameObject source, uint swing, string attack, float now)
        {
            lastHit = now;
            Entry e = null;
            if (source)
            {
                for (int i = entries.Count - 1; i >= 0; i--)
                {
                    if (!entries[i].Source) { entries.RemoveAt(i); continue; }
                    if (entries[i].Source == source) e = entries[i];
                }
                if (e == null)
                {
                    e = new Entry { Source = source, Sword = source.GetComponentInParent<SwordComboAttack>(), Claws = source.GetComponentInParent<ForestCreatureCombo>() };
                    entries.Add(e);
                }
            }
            else e = unknown ?? (unknown = new Entry());
            bool sword = e.Sword && e.Sword.IsAttacking && attack != null && attack.StartsWith("Sword.Basic", System.StringComparison.Ordinal);
            bool claws = e.Claws && e.Claws.IsAttacking && e.Claws.CurrentHit > 0 && attack != null && attack.StartsWith("Forest.Claw", System.StringComparison.Ordinal);
            bool known = sword || claws;
            long combo = sword ? e.Sword.AttackCount - e.Sword.CurrentAttack + 1L : (claws ? (long)swing - e.Claws.CurrentHit + 1L : 0L);
            if (e.Ticket == null || (!e.Ticket.Spent && known && (!e.Known || combo != e.Combo)))
            { e.Ticket = new Ticket(); e.Combo = combo; e.Known = known; }
            return e.Ticket;
        }

        public void Tick(bool victimReady, float now, float quietTime)
        {
            bool quiet = victimReady && now - lastHit >= Mathf.Max(.1f, quietTime);
            foreach (var e in entries)
                if (quiet || (e.Ticket != null && !e.Ticket.Spent && e.Known && !e.Active)) { e.Ticket = null; e.Known = false; }
            if (quiet && unknown != null) unknown.Ticket = null;
        }
        public void Clear() { entries.Clear(); unknown = null; lastHit = float.NegativeInfinity; }
    }
}
