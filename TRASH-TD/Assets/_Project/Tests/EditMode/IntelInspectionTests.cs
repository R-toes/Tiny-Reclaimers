using NUnit.Framework;
using UnityEditor;
using TrashTD.Data;
using TrashTD.UI;

namespace TrashTD.Tests
{
    /// <summary>
    /// The Intel inspection screen's loadout: a skill description is split into its BASE / UPG I / UPG II text, so each
    /// tier slot shows only what that tier does.
    /// </summary>
    public class IntelInspectionTests
    {
        [Test]
        public void SkillDescription_IsSplitIntoTiers_WithoutMarkersOrColourTags()
        {
            string[] tiers = ReclaimersIntelUI.SplitSkillTiers(
                "<color=#FFD700>Base (2★):</color> Locks onto one target.\n" +
                "<color=#FFD700>1st upgrade (3★):</color> Ticks faster.\nRamps faster too.\r\n" +
                "<color=#FFD700>2nd upgrade (4★):</color> Fires a second laser.");

            CollectionAssert.AreEqual(new[] { "Locks onto one target.", "Ticks faster.\nRamps faster too.", "Fires a second laser." }, tiers,
                "a line with no marker stays with the tier above it");
        }

        [Test]
        public void SkillDescription_WithoutMarkers_IsAllBase()
        {
            CollectionAssert.AreEqual(new[] { "Heals the weakest ally.", string.Empty, string.Empty },
                ReclaimersIntelUI.SplitSkillTiers("Heals the weakest ally."));
            CollectionAssert.AreEqual(new[] { string.Empty, string.Empty, string.Empty }, ReclaimersIntelUI.SplitSkillTiers("  "));
        }

        [Test]
        public void EveryOperatorsSkill_HasBaseText()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:OperatorData"))
            {
                var op = AssetDatabase.LoadAssetAtPath<OperatorData>(AssetDatabase.GUIDToAssetPath(guid));
                if (op == null || string.IsNullOrWhiteSpace(op.skillDescription)) continue;
                Assert.IsNotEmpty(ReclaimersIntelUI.SplitSkillTiers(op.skillDescription)[0],
                    op.operatorName + ": the BASE slot would be empty");
            }
        }
    }
}
