using System;
using System.Collections.Generic;
using TrashTD.Data;

namespace TrashTD.UI
{
    /// <summary>What an operator does in the title screen's skirmish line (the line is centred, so enemies arrive from both ends).</summary>
    internal enum SkirmishRole
    {
        Front,   // Guard, Defender: holds one end of the line and slashes whatever reaches it
        Ranged,  // Sniper, Caster, Specialist: shoots past the front-liner on its own side
        Support  // Medic: stands in the middle and heals the line
    }

    /// <summary>
    /// The rules of the title screen's little skirmish (TitleSkirmish), kept free of Unity objects so they can be tested:
    /// who stands where, how often each class acts, how far it reaches and how many hits an enemy takes.
    /// </summary>
    internal static class TitleSkirmishRules
    {
        /// <summary>Operators on the line at once.</summary>
        public const int MaxSquad = 5;

        public static SkirmishRole GetRole(OperatorClass operatorClass)
        {
            switch (operatorClass)
            {
                case OperatorClass.Guard:
                case OperatorClass.Defender:
                    return SkirmishRole.Front;
                case OperatorClass.Medic:
                    return SkirmishRole.Support;
                default:
                    return SkirmishRole.Ranged;
            }
        }

        /// <summary>Seconds between a class's actions (a shot, a swing, a heal pulse).</summary>
        public static float GetActionInterval(OperatorClass operatorClass)
        {
            switch (operatorClass)
            {
                case OperatorClass.Guard: return 0.75f;
                case OperatorClass.Defender: return 0.95f;
                case OperatorClass.Sniper: return 1.3f;
                case OperatorClass.Caster: return 1.6f;
                case OperatorClass.Specialist: return 1.2f;
                default: return 2.4f; // Medic
            }
        }

        /// <summary>How far ahead (canvas units) a class can hit. 0 = it only acts on what has reached its end of the line.</summary>
        public static float GetRange(OperatorClass operatorClass)
        {
            switch (operatorClass)
            {
                case OperatorClass.Sniper: return 760f;
                case OperatorClass.Caster: return 620f;
                case OperatorClass.Specialist: return 520f;
                default: return 0f; // Guard and Defender swing at contact, a Medic does not attack
            }
        }

        /// <summary>Hits a shot or swing has to land before the enemy goes down.</summary>
        public static int GetHitsToDefeat(EnemyArchetype archetype, bool large, bool flying)
        {
            if (large) return 12;
            if (flying) return 2;
            switch (archetype)
            {
                case EnemyArchetype.Rusher: return 2;
                case EnemyArchetype.Tank: return 7;
                default: return 3; // Grunt, Caster
            }
        }

        /// <summary>
        /// Picks the squad from a pool, given each pool member's class, as pool indices from the left of the line to the
        /// right: a front-liner at each end, a ranged operator inside each of them, and a medic in the middle (a third
        /// ranged one when no medic exists). The line is centred, so the left half faces left and the right half right.
        /// Operators in <paramref name="avoid"/> (the last squad) are passed over while any other fits the slot, so the
        /// line changes from squad to squad; nobody stands twice. <paramref name="randomBelow"/> returns 0 to n - 1.
        /// </summary>
        public static List<int> PickSquad(IReadOnlyList<OperatorClass> classes, ICollection<int> avoid, Func<int, int> randomBelow)
        {
            var squad = new List<int>();
            if (classes == null || classes.Count == 0) return squad;

            bool hasSupport = false;
            for (int i = 0; i < classes.Count; i++)
            {
                if (GetRole(classes[i]) == SkirmishRole.Support) hasSupport = true;
            }

            SkirmishRole[] slots =
            {
                SkirmishRole.Front,
                SkirmishRole.Ranged,
                hasSupport ? SkirmishRole.Support : SkirmishRole.Ranged,
                SkirmishRole.Ranged,
                SkirmishRole.Front
            };

            foreach (SkirmishRole role in slots)
            {
                int pick = PickOne(classes, role, squad, avoid, randomBelow);
                if (pick >= 0) squad.Add(pick);
            }

            return squad;
        }

        private static int PickOne(IReadOnlyList<OperatorClass> classes, SkirmishRole role, List<int> chosen,
            ICollection<int> avoid, Func<int, int> randomBelow)
        {
            var fresh = new List<int>();
            var any = new List<int>();
            for (int i = 0; i < classes.Count; i++)
            {
                if (GetRole(classes[i]) != role || chosen.Contains(i)) continue;
                any.Add(i);
                if (avoid == null || !avoid.Contains(i)) fresh.Add(i);
            }

            List<int> candidates = fresh.Count > 0 ? fresh : any;
            if (candidates.Count == 0) return -1;
            return candidates[Math.Max(0, Math.Min(candidates.Count - 1, randomBelow(candidates.Count)))];
        }
    }
}
