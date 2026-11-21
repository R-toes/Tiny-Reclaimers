using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using TrashTD.Data;
using TrashTD.UI;

namespace TrashTD.Tests
{
    /// <summary>The title screen's skirmish: the squad and fight rules, and a simulated run of the whole show.</summary>
    public class TitleSkirmishTests
    {
        // ----- Rules -----

        [Test]
        public void Roles_FollowTheClass()
        {
            Assert.AreEqual(SkirmishRole.Front, TitleSkirmishRules.GetRole(OperatorClass.Guard));
            Assert.AreEqual(SkirmishRole.Front, TitleSkirmishRules.GetRole(OperatorClass.Defender));
            Assert.AreEqual(SkirmishRole.Ranged, TitleSkirmishRules.GetRole(OperatorClass.Sniper));
            Assert.AreEqual(SkirmishRole.Ranged, TitleSkirmishRules.GetRole(OperatorClass.Caster));
            Assert.AreEqual(SkirmishRole.Ranged, TitleSkirmishRules.GetRole(OperatorClass.Specialist));
            Assert.AreEqual(SkirmishRole.Support, TitleSkirmishRules.GetRole(OperatorClass.Medic));
        }

        [Test]
        public void EveryClass_HasAnIntervalAndOnlyRangedClassesReachFar()
        {
            foreach (OperatorClass operatorClass in Enum.GetValues(typeof(OperatorClass)))
            {
                Assert.Greater(TitleSkirmishRules.GetActionInterval(operatorClass), 0.3f, operatorClass.ToString());
                bool ranged = TitleSkirmishRules.GetRole(operatorClass) == SkirmishRole.Ranged;
                Assert.AreEqual(ranged, TitleSkirmishRules.GetRange(operatorClass) > 0f, operatorClass + " range");
            }
        }

        [Test]
        public void HitsToDefeat_GrowsWithTheEnemysSize()
        {
            int rusher = TitleSkirmishRules.GetHitsToDefeat(EnemyArchetype.Rusher, false, false);
            int grunt = TitleSkirmishRules.GetHitsToDefeat(EnemyArchetype.Grunt, false, false);
            int tank = TitleSkirmishRules.GetHitsToDefeat(EnemyArchetype.Tank, false, false);
            int large = TitleSkirmishRules.GetHitsToDefeat(EnemyArchetype.Tank, true, false);
            int flyer = TitleSkirmishRules.GetHitsToDefeat(EnemyArchetype.Flyer, false, true);

            Assert.Less(rusher, grunt + 1);
            Assert.Less(grunt, tank);
            Assert.Less(tank, large);
            Assert.AreEqual(2, flyer, "A flyer goes down fast: only ranged operators can reach it.");
        }

        private static readonly OperatorClass[] MixedPool =
        {
            OperatorClass.Guard, OperatorClass.Defender, OperatorClass.Guard,
            OperatorClass.Sniper, OperatorClass.Caster, OperatorClass.Specialist, OperatorClass.Sniper, OperatorClass.Caster,
            OperatorClass.Medic, OperatorClass.Medic
        };

        private static List<int> Pick(OperatorClass[] pool, ICollection<int> avoid, int seed)
        {
            var random = new System.Random(seed);
            return TitleSkirmishRules.PickSquad(pool, avoid, n => random.Next(n));
        }

        [Test]
        public void Squad_IsAFrontLinerAtEachEnd_RangedInsideThem_AndAMedicInTheMiddle_WithNoRepeats()
        {
            for (int seed = 0; seed < 200; seed++)
            {
                List<int> squad = Pick(MixedPool, null, seed);

                Assert.AreEqual(TitleSkirmishRules.MaxSquad, squad.Count, "seed " + seed);
                Assert.AreEqual(SkirmishRole.Front, TitleSkirmishRules.GetRole(MixedPool[squad[0]]));
                Assert.AreEqual(SkirmishRole.Ranged, TitleSkirmishRules.GetRole(MixedPool[squad[1]]));
                Assert.AreEqual(SkirmishRole.Support, TitleSkirmishRules.GetRole(MixedPool[squad[2]]));
                Assert.AreEqual(SkirmishRole.Ranged, TitleSkirmishRules.GetRole(MixedPool[squad[3]]));
                Assert.AreEqual(SkirmishRole.Front, TitleSkirmishRules.GetRole(MixedPool[squad[4]]));
                CollectionAssert.AllItemsAreUnique(squad);
            }
        }

        [Test]
        public void Squad_ChangesFromOneToTheNext_WhenThePoolAllowsIt()
        {
            List<int> previous = Pick(MixedPool, null, 1);
            for (int seed = 0; seed < 100; seed++)
            {
                List<int> next = Pick(MixedPool, new HashSet<int>(previous), seed);
                foreach (int index in next)
                    CollectionAssert.DoesNotContain(previous, index, "the pool has enough operators for a different squad");
                previous = next;
            }
        }

        [Test]
        public void Squad_WithNoMedic_GetsAThirdRangedOperatorInTheMiddle()
        {
            var pool = new[] { OperatorClass.Guard, OperatorClass.Sniper, OperatorClass.Caster, OperatorClass.Specialist };
            List<int> squad = Pick(pool, null, 5);

            Assert.AreEqual(4, squad.Count, "Only one front-liner exists, so the second end slot is left empty.");
            Assert.AreEqual(SkirmishRole.Front, TitleSkirmishRules.GetRole(pool[squad[0]]));
            for (int i = 1; i < 4; i++) Assert.AreEqual(SkirmishRole.Ranged, TitleSkirmishRules.GetRole(pool[squad[i]]));
        }

        [Test]
        public void Squad_WithNoFrontLiner_StillHasRangedOperatorsToDoTheShooting()
        {
            var pool = new[] { OperatorClass.Sniper, OperatorClass.Caster, OperatorClass.Medic };
            List<int> squad = Pick(pool, null, 9);

            Assert.GreaterOrEqual(squad.Count, 2);
            Assert.IsTrue(squad.Exists(i => TitleSkirmishRules.GetRole(pool[i]) == SkirmishRole.Ranged));
        }

        [Test]
        public void Squad_ReusesOperatorsWhenTheyAreAllThatExist_AndNeverFailsOnTinyPools()
        {
            Assert.IsEmpty(TitleSkirmishRules.PickSquad(new OperatorClass[0], null, n => 0));
            Assert.IsEmpty(TitleSkirmishRules.PickSquad(null, null, n => 0));

            var one = new[] { OperatorClass.Medic };
            List<int> squad = Pick(one, new HashSet<int> { 0 }, 3);
            CollectionAssert.AreEqual(new[] { 0 }, squad, "Avoided operators still stand when nobody else fits the slot.");

            // The random source may return anything: the pick is clamped into range
            List<int> clamped = TitleSkirmishRules.PickSquad(MixedPool, null, n => 999);
            Assert.AreEqual(TitleSkirmishRules.MaxSquad, clamped.Count);
        }

        // ----- The show -----

        [Test]
        public void TheShow_DefeatsEnemies_RotatesTheSquad_AndKeepsItsPopulationInBounds()
        {
            var stages = new List<StageData>();
            for (int i = 1; i <= 6; i++) stages.Add(Resources.Load<StageData>("Stages/STAGE_0" + i));

            var root = new GameObject("SkirmishTest", typeof(RectTransform));
            try
            {
                ((RectTransform)root.transform).sizeDelta = new Vector2(1920f, 1080f);
                var skirmish = root.AddComponent<TitleSkirmish>();
                skirmish.Initialize(stages, 16f);

                Assert.GreaterOrEqual(skirmish.ActiveFighterCount, 2, "The first squad takes the line straight away.");
                Assert.LessOrEqual(skirmish.ActiveFighterCount, TitleSkirmishRules.MaxSquad);
                Assert.AreEqual(1, skirmish.SquadChanges);
                Assert.GreaterOrEqual(skirmish.FacingLeftCount, 1, "The left half of the line faces left.");
                Assert.GreaterOrEqual(skirmish.FacingRightCount, 1, "The right half of the line faces right.");

                int mostFoes = 0;
                int mostFighters = 0;
                const float step = 1f / 30f;
                for (int i = 0; i < 70 * 30; i++)
                {
                    skirmish.Tick(step);
                    mostFoes = Mathf.Max(mostFoes, skirmish.ActiveFoeCount);
                    mostFighters = Mathf.Max(mostFighters, skirmish.ActiveFighterCount);
                }

                Assert.Greater(skirmish.DefeatedCount, 5, "Enemies are defeated, not just walked past.");
                Assert.GreaterOrEqual(skirmish.SquadChanges, 3, "The squad rotates every half minute or so.");
                Assert.Greater(skirmish.SpawnedFromLeft, 2, "Enemies come in from the left edge.");
                Assert.Greater(skirmish.SpawnedFromRight, 2, "Enemies come in from the right edge.");
                Assert.Greater(skirmish.AttackAnimationsPlayed, 0, "Operators play their real attack animations.");
                if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null)
                    Assert.Greater(skirmish.CrumbledCount, 0, "Defeated enemies crumble into pixels, like operators do.");
                Assert.LessOrEqual(mostFighters, TitleSkirmishRules.MaxSquad);
                Assert.LessOrEqual(mostFoes, 12, "Enemies do not pile up.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void OperatorAttackArt_IsWellFormed_AndExistsForMostOfTheRoster()
        {
            int withArt = 0;
            foreach (OperatorData data in UnitIntelRegistry.GetOperators())
            {
                if (data == null || !UnitSpriteFrames.TryGetOperatorAttack(data, out Sprite[] frames, out float[] seconds, out int impact, out _)) continue;

                withArt++;
                Assert.GreaterOrEqual(frames.Length, 3, data.operatorName);
                Assert.AreEqual(frames.Length, seconds.Length, data.operatorName);
                Assert.That(impact, Is.InRange(0, frames.Length - 1), data.operatorName + " impact frame");
                foreach (float duration in seconds) Assert.Greater(duration, 0f, data.operatorName + " frame time");
            }

            Assert.GreaterOrEqual(withArt, 8, "Most operators have attack art the skirmish can play.");
        }

        [Test]
        public void Mlem_PlaysItsTongueAttack_WithItsEffectLayer()
        {
            OperatorData mlem = null;
            foreach (OperatorData data in UnitIntelRegistry.GetOperators())
            {
                if (data != null && data.operatorName != null && data.operatorName.ToUpperInvariant().Contains("MLEM")) mlem = data;
            }

            Assert.IsNotNull(mlem, "Mlem is in Reclaimers' Intel.");
            Assert.IsTrue(UnitSpriteFrames.TryGetOperatorAttack(mlem, out Sprite[] frames, out float[] seconds, out int impact, out Sprite[] overlay));
            Assert.AreEqual(12, frames.Length);
            Assert.IsNotNull(overlay, "The tongue is an effect layer drawn over the frames.");
            Assert.AreEqual(frames.Length, overlay.Length);
            Assert.AreEqual(7, impact, "The catch lands on the chomp frame.");
            Assert.AreEqual(0.09f, seconds[0], 0.001f);
        }

        [Test]
        public void RangedOperators_ReportTheirRealProjectile()
        {
            int withLook = 0;
            foreach (OperatorData data in UnitIntelRegistry.GetOperators())
            {
                if (data == null || !UnitSpriteFrames.TryGetOperatorProjectile(data, out TrashTD.Combat.ProjectileLook look)) continue;

                withLook++;
                bool shoots = data.operatorClass == OperatorClass.Sniper || data.operatorClass == OperatorClass.Caster ||
                              data.operatorClass == OperatorClass.Specialist;
                Assert.IsTrue(shoots, data.operatorName + " reports a projectile but is not a shooter.");
                Assert.IsNotNull(look.CustomSprite != null ? look.CustomSprite : TrashTD.Combat.CombatProjectileVisual.GetBodySprite(look.Style, look.Color), data.operatorName + " body sprite");
            }

            Assert.GreaterOrEqual(withLook, 5, "Snipers and casters shoot the projectiles they shoot in a stage.");
        }

        [Test]
        public void TheShow_WithoutAnyStages_StillBuildsAndRuns()
        {
            var root = new GameObject("SkirmishEmptyTest", typeof(RectTransform));
            try
            {
                var skirmish = root.AddComponent<TitleSkirmish>();
                skirmish.Initialize(new List<StageData>(), 16f);
                for (int i = 0; i < 300; i++) skirmish.Tick(1f / 30f);

                Assert.AreEqual(0, skirmish.ActiveFoeCount, "No stages, so no enemies to fight.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }
    }
}
