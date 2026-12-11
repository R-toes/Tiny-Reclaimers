using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TrashTD.Audio;
using TrashTD.Data;
using static TrashTD.UI.UiKit;

namespace TrashTD.UI
{
    /// <summary>
    /// Reclaimers' Intel: an almanac of every operator and enemy, plus the world's lore, opened from the main menu and the
    /// pause menu. A dossier picker (Operators / Enemies / Lore) leads to the inspection screen (ReclaimersIntelUI.Inspection.cs):
    /// a roster rail of portraits grouped by class that folds away, the selected unit on a holo pad in the inspection bay,
    /// and its data beside it (ReclaimersIntelUI.InspectionData.cs): identity, stats, skill and range at a glance, with the
    /// field notes behind a button.
    /// The Lore dossier has its own card (ReclaimersIntelUI.Lore.cs): a list of files and a document view (its picture and the
    /// dossier cover are in ReclaimersIntelUI.LorePicture.cs).
    /// Units come from <see cref="UnitIntelRegistry"/>, which updates itself when unit assets change, and all text
    /// comes from the unit data assets. Built in code in the green terminal style of AudioSettingsUI; runs on
    /// unscaled time so it works while the game is paused. The creating screen styles and places the open button
    /// and forwards Esc to <see cref="HandleBack"/>.
    /// Enemy files stay locked until the player has met that enemy (<see cref="TrashTD.Core.GameLoop.EnemyIntelProgress"/>):
    /// an animated silhouette, a name of cycling random letters, "???" for every field, and grouped as UNIDENTIFIED so
    /// the archetype isn't given away. The sightings list only the stages where the player has met the enemy.
    /// </summary>
    public sealed partial class ReclaimersIntelUI : MonoBehaviour
    {
        // Terminal palette (matches AudioSettingsUI / MainMenuController)
        private static readonly Color AccentColor = new Color(0.18f, 0.82f, 0.45f, 1f);
        private static readonly Color AccentBright = new Color(0.32f, 1.00f, 0.64f, 1f);
        private static readonly Color DimColor = new Color(0f, 0f, 0f, 0.72f);
        private static readonly Color CardColor = new Color(0.016f, 0.042f, 0.028f, 0.98f);
        private static readonly Color HeaderColor = new Color(0.030f, 0.090f, 0.055f, 1f);
        private static readonly Color TerminalButton = new Color(0.035f, 0.090f, 0.060f, 1f);
        private static readonly Color LineColor = new Color(0.22f, 0.91f, 0.50f, 0.45f);
        private static readonly Color LabelColor = new Color(0.45f, 0.78f, 0.56f, 1f);
        private static readonly Color HintColor = new Color(0.45f, 0.78f, 0.56f, 0.7f);
        private static readonly Color BodyColor = new Color(0.78f, 0.92f, 0.82f, 1f);

        // Enemy dossier accent: hazard red / amber
        private static readonly Color HostileColor = new Color(0.95f, 0.33f, 0.36f, 1f);
        private static readonly Color HostileBright = new Color(1f, 0.55f, 0.50f, 1f);
        private static readonly Color HostileButton = new Color(0.10f, 0.035f, 0.035f, 1f);
        private static readonly Color AmberColor = new Color(1f, 0.75f, 0.25f, 1f);

        // Lore dossier accent: archive amber
        private static readonly Color LoreBright = new Color(1f, 0.86f, 0.52f, 1f);
        private static readonly Color LoreStage = new Color(0.028f, 0.020f, 0.008f, 1f);

        // Range tiles (same colours as the draft range preview)
        private static readonly Color RangeSelfColor = new Color(0.15f, 0.85f, 1f, 1f);
        private static readonly Color RangeHitColor = new Color(0.15f, 1f, 0.28f, 1f);
        private static readonly Color RangeUpgradeColor = new Color(1f, 0.85f, 0.2f, 1f);
        private static readonly Color RangeUpgrade2Color = new Color(1f, 0.52f, 0.18f, 1f);
        private static readonly Color RangeTalentColor = new Color(1f, 0.75f, 0.2f, 1f);
        private static readonly Color RangeEmptyColor = new Color(1f, 1f, 1f, 0.22f);
        private static readonly Color EnemySelfColor = new Color(1f, 0.42f, 0.38f, 1f);

        // Layout, in card pixels from the top-left. PressStart2P glyphs are as wide as the font size.
        private const float HeaderHeight = 64f;
        private const float Padding = 36f;
        private const float GalleryWidth = 1760f;
        private const float GalleryHeight = 980f;
        // The lore card's file list (inside its FILE INDEX rail) and document column (inside its reading bay)
        private const float ListX = 46f;
        private const float ListWidth = 632f;
        private const float GridTop = 180f;
        private const float DetailX = 756f;
        private const float DetailWidth = GalleryWidth - DetailX - 64f;   // 940
        private const float ShowDuration = 0.18f;

        // Locked enemy files
        private const string SilhouetteShaderPath = "Shaders/UISilhouette";
        private const float ScrambleInterval = 0.08f;
        private const string ScrambleGlyphs = "ABCDEFGHIJKLMNOPQRSTUVWXYZ";
        private const string UnknownText = "???";
        private static readonly Color SilhouetteColor = new Color(0.42f, 0.13f, 0.15f, 1f);
        // Without the shader, a near-black tint still hides the sprite's details
        private static readonly Color SilhouetteFallbackColor = new Color(0.06f, 0.02f, 0.025f, 1f);

        private static readonly OperatorClass[] ClassOrder =
        {
            OperatorClass.Guard, OperatorClass.Defender, OperatorClass.Sniper,
            OperatorClass.Caster, OperatorClass.Medic, OperatorClass.Specialist
        };

        private static readonly EnemyArchetype[] ArchetypeOrder =
        {
            EnemyArchetype.Grunt, EnemyArchetype.Rusher, EnemyArchetype.Tank,
            EnemyArchetype.Caster, EnemyArchetype.Flyer
        };

        private static readonly string[] DifficultyLabels = { "EASY", "NORMAL", "HARD" };

        private enum Dossier { Operators, Enemies }

        private sealed class IntelEntry
        {
            public OperatorData Operator;
            public EnemyData Enemy;
            public string FileId;
            public Sprite[] Frames;
            public float FrameDuration;
            public bool Locked; // enemy not met yet (refreshed on every Open)
            public string Name => Operator != null ? Operator.operatorName : Enemy != null ? Enemy.enemyName : "UNKNOWN";
        }

        public Button IntelButton { get; private set; }
        public bool IsOpen => panel != null && panel.activeSelf;

        private GameObject panel;
        private CanvasGroup panelGroup;
        private RectTransform choiceCard;
        private RectTransform galleryCard;
        private RectTransform activeCard;
        private float showTime = ShowDuration;

        // Inspection screen (operators and enemies)
        private Dossier dossier;
        private Text galleryTitle;
        private Image galleryHeaderLine;
        private readonly List<Button> tileButtons = new List<Button>();
        private readonly List<IntelEntry> operatorEntries = new List<IntelEntry>();
        private readonly List<IntelEntry> enemyEntries = new List<IntelEntry>();
        private readonly List<IntelEntry> filtered = new List<IntelEntry>();
        // Stage ids whose waves include each enemy (what dev mode shows), and stage id -> display name / order
        private readonly Dictionary<EnemyData, List<string>> plannedSightings = new Dictionary<EnemyData, List<string>>();
        private readonly Dictionary<string, string> stageNames = new Dictionary<string, string>();
        private readonly Dictionary<string, int> stageOrder = new Dictionary<string, int>();
        // Texts showing a locked enemy's name, re-rolled every ScrambleInterval, with the name they stand for
        private readonly List<(Text text, string template)> scrambled = new List<(Text text, string template)>();
        private float scrambleTimer;
        private Material silhouetteMaterial;
        private bool silhouetteShaderMissing;
        private int selectedIndex = -1;
        private bool rosterLoaded;
        private readonly int[] operatorStatMax = new int[4];
        private readonly int[] enemyStatMax = new int[4];

        // The selected unit
        private int tierIndex;
        private Sprite[] playingFrames;
        private float playingFrameDuration = 0.25f;
        private float frameTimer;
        private int frameIndex;

        private static Sprite gridSprite;
        private static Sprite hazardSprite;

        public static ReclaimersIntelUI Create(
            Transform canvasRoot,
            Transform buttonParent,
            Action<Button> styleButton,
            Action<RectTransform> positionButton)
        {
            if (canvasRoot == null || buttonParent == null) return null;

            GameObject root = new GameObject("ReclaimersIntelUI", typeof(RectTransform));
            root.transform.SetParent(canvasRoot, false);
            var intel = root.AddComponent<ReclaimersIntelUI>();
            intel.Build(buttonParent, styleButton, positionButton);
            return intel;
        }

        // ─────────────────────────────────────────────────────
        //  Open / close / back
        // ─────────────────────────────────────────────────────

        public void Open()
        {
            if (panel == null) return;
            LoadRoster();
            RefreshEncounters(); // enemies met since the last Open (the pause menu's intel stays alive all stage)
            RefreshLore();       // stages reached since the last Open
            ShowChoice();
            panel.transform.SetAsLastSibling();
            panel.SetActive(true);
            EventSystem.current?.SetSelectedGameObject(null);
        }

        public void Close()
        {
            if (panel != null) panel.SetActive(false);
            playingFrames = null;
        }

        /// <summary>Esc: open field notes → closed; inspection or lore files → dossier picker → closed. Returns false when the panel was already closed.</summary>
        public bool HandleBack()
        {
            if (!IsOpen) return false;
            PlaySfx(SfxId.UiBack);
            if (galleryCard.gameObject.activeSelf && notesOpen) CloseNotes(false); // the field notes first
            else if (galleryCard.gameObject.activeSelf || loreCard.gameObject.activeSelf) ShowChoice();
            else Close();
            return true;
        }

        private void ShowChoice()
        {
            galleryCard.gameObject.SetActive(false);
            loreCard.gameObject.SetActive(false);
            ShowMonitor(false);
            choiceCard.gameObject.SetActive(true);
            playingFrames = null;
            RefreshChoiceCards(); // ReclaimersIntelUI.Choice
            SetChoiceFocus(lastDossier, false);
            PopIn(choiceCard);
        }

        private void ShowGallery(Dossier which)
        {
            dossier = which;
            choiceCard.gameObject.SetActive(false);
            loreCard.gameObject.SetActive(false);
            ShowMonitor(true);
            galleryCard.gameObject.SetActive(true);
            CloseNotes(false);
            ApplyDossierTheme();
            BuildRoster();
            selectedIndex = -1;
            if (filtered.Count > 0) SelectEntry(0);
            else ShowEmptyDetail();
            PopIn(galleryCard);
        }

        /// <summary>
        /// The picker pops in (fade and a slight grow). The inspection and lore screens are on the monitor, so only its screen
        /// redraws (ReclaimersIntelUI.Monitor); the steel round it never fades or moves.
        /// </summary>
        private void PopIn(RectTransform card)
        {
            if (card == galleryCard || card == loreCard)
            {
                activeCard = null;
                showTime = ShowDuration;
                panelGroup.alpha = 1f;
                card.localScale = Vector3.one;
                RedrawMonitor(card == loreCard ? LoreBright : Tinted(Tint.Bright));
                return;
            }
            activeCard = card;
            showTime = 0f;
            panelGroup.alpha = 0f;
            card.localScale = Vector3.one * 0.94f;
        }

        private void Update()
        {
            if (!IsOpen) return;
            float dt = Time.unscaledDeltaTime;

            if (activeCard != null && showTime < ShowDuration)
            {
                showTime += dt;
                float k = Mathf.Clamp01(showTime / ShowDuration);
                float eased = 1f - (1f - k) * (1f - k) * (1f - k);
                panelGroup.alpha = eased;
                activeCard.localScale = Vector3.one * Mathf.Lerp(0.94f, 1f, eased);
            }

            AnimateChoice(dt);
            AnimateMonitor(dt);
            AnimateDetailSprite(dt);
            AnimateInspection(dt);
            AnimateScrambledNames(dt);
            AnimateLorePicture(dt);
            AnimateLoreFrame(dt);
            HandleKeyboard();
        }

        private void OnDestroy()
        {
            if (silhouetteMaterial != null) Destroy(silhouetteMaterial);
            DestroyLoreObjects();
        }

        private void HandleKeyboard()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null) return;

            if (choiceCard.gameObject.activeSelf)
            {
                Key[] dossierKeys = { Key.Digit1, Key.Digit2, Key.Digit3 };
                for (int i = 0; i < dossierKeys.Length; i++)
                {
                    if (!keyboard[dossierKeys[i]].wasPressedThisFrame) continue;
                    PlaySfx(SfxId.UiConfirm);
                    OpenDossier(i);
                    return;
                }
                if (keyboard.leftArrowKey.wasPressedThisFrame || keyboard.aKey.wasPressedThisFrame) SetChoiceFocus(Mathf.Max(0, choiceFocus - 1));
                else if (keyboard.rightArrowKey.wasPressedThisFrame || keyboard.dKey.wasPressedThisFrame) SetChoiceFocus(Mathf.Min(DossierCount - 1, choiceFocus + 1));
                else if (choiceFocus >= 0 && (keyboard.enterKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame))
                {
                    PlaySfx(SfxId.UiConfirm);
                    OpenDossier(choiceFocus);
                }
                return;
            }

            if (loreCard.gameObject.activeSelf)
            {
                HandleLoreKeyboard(keyboard);
                return;
            }

            if (keyboard.tabKey.wasPressedThisFrame)
            {
                PlaySfx(SfxId.UiClick);
                ToggleRoster();
                return;
            }
            if (keyboard.fKey.wasPressedThisFrame && selectedIndex >= 0)
            {
                ToggleNotes();
                return;
            }
            Key[] tierKeys = { Key.Digit1, Key.Digit2, Key.Digit3 };
            for (int i = 0; i < tierKeys.Length; i++)
            {
                if (keyboard[tierKeys[i]].wasPressedThisFrame && i < tierCount && i != tierIndex)
                {
                    SetTier(i, true);
                    return;
                }
            }

            if (filtered.Count == 0) return;
            int step = 0;
            if (keyboard.leftArrowKey.wasPressedThisFrame || keyboard.upArrowKey.wasPressedThisFrame || keyboard.aKey.wasPressedThisFrame) step = -1;
            else if (keyboard.rightArrowKey.wasPressedThisFrame || keyboard.downArrowKey.wasPressedThisFrame || keyboard.dKey.wasPressedThisFrame) step = 1;
            if (step == 0) return;

            PlaySfx(SfxId.UiHover);
            StepEntry(step);
        }
    }
}
