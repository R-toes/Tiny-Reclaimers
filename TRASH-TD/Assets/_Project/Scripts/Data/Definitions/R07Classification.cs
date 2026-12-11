using System;
using UnityEngine;

namespace TrashTD.Data
{
    /// <summary>
    /// A record's rating on the NERC R-Ø7 Classification System, shown in Reclaimers' Intel as R-Ø7 / C-3 / B-2 / T-4.
    /// The three scales are independent: high contamination does not mean high threat, and severe mutation does not mean
    /// hostility. Unassessed records read C-? / B-? / T-? (PENDING NERC REVIEW). Set on OperatorData, EnemyData and StageData;
    /// the team edits the values in the Lore &amp; Text Sheet's Classification tab or the Inspector.
    /// </summary>
    [Serializable]
    public class R07Classification
    {
        [Tooltip("Off until NERC has rated this record: the Intel shows C-? / B-? / T-? and PENDING NERC REVIEW.")]
        public bool assessed;

        [Tooltip("Contamination Severity, C-0 Clear to C-5 Terminal: the concentration and activity of R-Ø7 within an environment, object, or organism.")]
        [Range(0, R07Scale.MaxContamination)]
        public int contamination;

        [Tooltip("Biological Response, B-0 Unaltered to B-4 Aberrational: the biological changes caused by R-Ø7 exposure.")]
        [Range(0, R07Scale.MaxBiological)]
        public int biological;

        [Tooltip("Threat Assessment, T-0 Negligible to T-5 Catastrophic: the actual danger to personnel, settlements, and infrastructure.")]
        [Range(0, R07Scale.MaxThreat)]
        public int threat;
    }

    /// <summary>The scales of the R-Ø7 Classification System and how a rating is written.</summary>
    public static class R07Scale
    {
        public const string Designation = "R-Ø7";
        public const int MaxContamination = 5;
        public const int MaxBiological = 4;
        public const int MaxThreat = 5;
        public const string Unknown = "?";

        public static readonly string[] ContaminationNames = { "Clear", "Trace", "Active", "Severe", "Critical", "Terminal" };
        public static readonly string[] BiologicalNames = { "Unaltered", "Adaptive", "Mutative", "Aberrant", "Aberrational" };
        public static readonly string[] ThreatNames = { "Negligible", "Low", "Moderate", "High", "Severe", "Catastrophic" };

        public static bool IsAssessed(R07Classification rating) => rating != null && rating.assessed;

        public static int Contamination(R07Classification rating) => Mathf.Clamp(rating?.contamination ?? 0, 0, MaxContamination);
        public static int Biological(R07Classification rating) => Mathf.Clamp(rating?.biological ?? 0, 0, MaxBiological);
        public static int Threat(R07Classification rating) => Mathf.Clamp(rating?.threat ?? 0, 0, MaxThreat);

        /// <summary>"C-3", or "C-?" when the record is not assessed.</summary>
        public static string ContaminationCode(R07Classification rating) => "C-" + (IsAssessed(rating) ? Contamination(rating).ToString() : Unknown);
        public static string BiologicalCode(R07Classification rating) => "B-" + (IsAssessed(rating) ? Biological(rating).ToString() : Unknown);
        public static string ThreatCode(R07Classification rating) => "T-" + (IsAssessed(rating) ? Threat(rating).ToString() : Unknown);

        /// <summary>The combined classification, e.g. "R-Ø7 / C-3 / B-2 / T-4" (or "R-Ø7 / C-? / B-? / T-?").</summary>
        public static string Format(R07Classification rating)
        {
            return Designation + " / " + ContaminationCode(rating) + " / " + BiologicalCode(rating) + " / " + ThreatCode(rating);
        }

        public static string ContaminationName(R07Classification rating) => IsAssessed(rating) ? ContaminationNames[Contamination(rating)] : Unknown;
        public static string BiologicalName(R07Classification rating) => IsAssessed(rating) ? BiologicalNames[Biological(rating)] : Unknown;
        public static string ThreatName(R07Classification rating) => IsAssessed(rating) ? ThreatNames[Threat(rating)] : Unknown;
    }
}
