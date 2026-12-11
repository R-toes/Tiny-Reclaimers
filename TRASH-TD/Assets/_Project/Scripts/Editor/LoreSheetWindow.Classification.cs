using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using TrashTD.Data;

namespace TrashTD.Editor
{
    // The Classification tab: every operator, enemy and real stage with its NERC R-Ø7 rating (Contamination Severity,
    // Biological Response, Threat Assessment), edited with dropdowns. These rows have no text cells, so find and replace, the
    // CSV and the text checks pass them by. Edits go through SerializedObject like the text (Undo, then Save).
    public sealed partial class LoreSheetWindow
    {
        private const string ClassificationPath = "classification";

        private static readonly string[] ContaminationOptions = ScaleOptions("C", R07Scale.ContaminationNames);
        private static readonly string[] BiologicalOptions = ScaleOptions("B", R07Scale.BiologicalNames);
        private static readonly string[] ThreatOptions = ScaleOptions("T", R07Scale.ThreatNames);

        private static string[] ScaleOptions(string letter, string[] names)
        {
            var options = new string[names.Length];
            for (int i = 0; i < names.Length; i++) options[i] = letter + "-" + i + "  " + names[i];
            return options;
        }

        private static void BuildClassificationRows(List<Row> result)
        {
            foreach (OperatorData op in UnitIntelRegistry.FindProjectAssets<OperatorData>())
                result.Add(MakeRow(Tab.Classification, op, op.operatorName, "Operator, " + op.operatorClass));
            foreach (EnemyData enemy in UnitIntelRegistry.FindProjectAssets<EnemyData>())
                result.Add(MakeRow(Tab.Classification, enemy, enemy.enemyName, "Enemy, " + enemy.archetype));
            foreach (StageData stage in LoadAll<StageData>())
            {
                if (TrashTD.Core.GameLoop.LoreCatalog.IsSite(stage))
                    result.Add(MakeRow(Tab.Classification, stage, stage.stageId, "Site, " + stage.mapName));
            }
        }

        /// <summary>
        /// A reference sheet's text (LoreEntryData.guideRows / guideNotes, e.g. the R-Ø7 scale files): a row per grade (its name and
        /// description) and one for the callout notes, under the file's own row.
        /// </summary>
        private static void AddLoreGuideRows(List<Row> result, LoreEntryData entry)
        {
            if (entry.guideStyle == LoreGuideStyle.None) return;
            string id = string.IsNullOrEmpty(entry.fileId) ? entry.name : entry.fileId;
            int count = entry.guideRows != null ? entry.guideRows.Length : 0;
            for (int i = 0; i < count; i++)
            {
                string path = "guideRows.Array.data[" + i + "].";
                result.Add(MakeRow(Tab.Lore, entry, id + " / " + entry.guideRows[i].code, "reference sheet grade",
                    MakeCell(path + "name", "Classification", 0.25f, 16, true),
                    MakeCell(path + "description", "Description", 0.75f, 160, true)));
            }
            result.Add(MakeRow(Tab.Lore, entry, id + ": notes", "reference sheet callouts ('## HEADING' starts a box, '- ' a bullet)",
                MakeCell("guideNotes", "Notes", 1f, 800, false)));
        }

        private void DrawClassification(Row row)
        {
            SerializedProperty rating = row.so.FindProperty(ClassificationPath);
            if (rating == null)
            {
                EditorGUILayout.HelpBox("This asset has no classification field.", MessageType.Warning);
                return;
            }

            SerializedProperty assessed = rating.FindPropertyRelative("assessed");
            SerializedProperty contamination = rating.FindPropertyRelative("contamination");
            SerializedProperty biological = rating.FindPropertyRelative("biological");
            SerializedProperty threat = rating.FindPropertyRelative("threat");

            EditorGUI.BeginChangeCheck();
            EditorGUILayout.BeginHorizontal();
            assessed.boolValue = EditorGUILayout.ToggleLeft(new GUIContent("Assessed", "Off: the Intel shows C-? / B-? / T-? and PENDING NERC REVIEW."),
                assessed.boolValue, GUILayout.Width(80f));
            using (new EditorGUI.DisabledScope(!assessed.boolValue))
            {
                contamination.intValue = Popup("Contamination", contamination.intValue, ContaminationOptions);
                biological.intValue = Popup("Biological", biological.intValue, BiologicalOptions);
                threat.intValue = Popup("Threat", threat.intValue, ThreatOptions);
            }
            GUILayout.FlexibleSpace();
            var preview = new R07Classification
            {
                assessed = assessed.boolValue, contamination = contamination.intValue, biological = biological.intValue, threat = threat.intValue
            };
            GUILayout.Label(R07Scale.Format(preview), EditorStyles.boldLabel);
            EditorGUILayout.EndHorizontal();
            if (EditorGUI.EndChangeCheck()) row.so.ApplyModifiedProperties();
        }

        private static int Popup(string label, int value, string[] options)
        {
            GUILayout.Label(label, EditorStyles.miniLabel, GUILayout.Width(78f));
            return EditorGUILayout.Popup(Mathf.Clamp(value, 0, options.Length - 1), options, GUILayout.Width(140f));
        }
    }
}
