using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TrashTD.Combat;
using TrashTD.Data;
using TrashTD.Enemies;
using static TrashTD.UI.UiKit;

namespace TrashTD.UI
{
    /// <summary>
    /// The title screen's little skirmish, drawn with plain UI images on the floor the backdrop lays down. A squad of
    /// reclaimers (up to 5 operators, big and bright) stands in the middle of the screen: the left half faces left, the
    /// right half faces right, and a medic or ranged operator in the very middle turns toward whatever it shoots at.
    /// The stages' enemies walk in from both edges. Operators play their real attack animations (the same frames and
    /// timings as in a stage, <see cref="UnitSpriteFrames.TryGetOperatorAttack"/>) and the shot, slash or heal leaves
    /// on the animation's impact frame: ranged operators shoot with the game's own projectile sprites, front-liners
    /// slash whatever reaches their end of the line, a medic sends up heal crosses, and a defeated enemy crumbles into
    /// falling pixels, the way operators die (<see cref="TitleSkirmishCrumble"/>). Every so often the squad fades out and a different one fades in, so the roster
    /// rotates. The rules (who stands where, how often each class acts, how many hits an enemy takes) are
    /// <see cref="TitleSkirmishRules"/>. Unscaled time. It never ends: an enemy that reaches the line is dropped after
    /// a short stand-off, so the loop cannot stall.
    /// </summary>
    public sealed partial class TitleSkirmish : MonoBehaviour
    {
        // Operators are the stars: drawn big. Enemies keep the parade's size, and stay under the menu.
        private const float OperatorTargetHeight = 128f;
        private const float EnemyPixelScale = 3f;
        private const float MaxEnemyHeight = 256f;
        private const float AirHeight = 64f;
        private const int MaxFoesPerSide = 4;

        private const float SquadSeconds = 26f;
        private const float FadeSeconds = 0.6f;
        private const float EngageTimeout = 5f;     // a stand-off at the line ends after this long, so the show never stalls
        private const int MeleeDamage = 2;          // the front-liner hits harder than a shot
        private const float WarmUpSeconds = 7f;     // the fight is already under way when the screen opens
        private const float ShotSpeed = 1500f;
        private const float ShotPixelScale = 5f;
        private const float HitFlashSeconds = 0.1f;
        private const float DefeatFadeSeconds = 0.25f;   // a defeated enemy that cannot crumble just fades
        private const int MaxParticles = 400;
        private const float SlotSpacing = 0.085f;   // between neighbours on the line, as a fraction of the screen width

        private enum SquadPhase { FadingIn, Active, FadingOut }

        private sealed class EnemyKind
        {
            public Sprite[] frames;
            public float frameRate;
            public float speed;
            public float visualScale;
            public bool flying;
            public int hits;
        }

        private sealed class Fighter
        {
            public RectTransform rt;
            public Image image;
            public RectTransform shadow;
            public Image shadowImage;
            public bool active;
            public OperatorClass operatorClass;
            public SkirmishRole role;
            public Color color;
            public Sprite[] frames;
            public float frameDuration;
            public Vector2 size;            // the idle frame, scaled
            public float pixelScale;
            public float groundLift;        // how far the idle pivot sits above the floor
            public int slot;
            public int slotCount;
            public bool facingRight;
            public float x;
            public float cooldown;
            public float age;

            // The real attack animation, when the operator's prefab has one
            public Sprite[] attackFrames;
            public Sprite[] attackOverlay;      // an effect layer over the attack frames (Mlem's tongue)
            public Image overlay;
            public ProjectileLook look;         // how its shot really looks; null: a plain stand-in
            public float[] attackSeconds;
            public int attackImpact;
            public float attackTotal;
            public bool attacking;
            public bool attackFired;
            public float attackTime;
            public Foe attackTarget;

            // The plain recoil / lunge used by operators without attack art
            public float recoil;
            public float lunge;
        }

        private sealed class Foe
        {
            public RectTransform rt;
            public Image image;
            public RectTransform shadow;
            public Image shadowImage;
            public EnemyKind kind;
            public bool active;
            public bool dying;
            public bool engaged;
            public float engagedTime;
            public float dyingAge;
            public int side;        // -1 comes in from the left edge, +1 from the right
            public float d;         // distance walked in from its own edge
            public float x;         // where that puts it on the screen
            public float age;
            public float phase;
            public float flash;
            public float knock;
            public int hp;
            public Vector2 size;
            public TitleSkirmishCrumble crumble;   // the pixel disintegration it dies with
        }

        private sealed class Particle
        {
            public RectTransform rt;
            public Image image;
            public bool active;
            public Vector2 position;
            public Vector2 velocity;
            public float age;
            public float life;
            public float size;
            public float gravity;
            public Color color;
        }

        private sealed class Shot
        {
            public RectTransform rt;
            public Image image;
            public Image halo;
            public bool oriented;   // turns to point where it flies
            public bool active;
            public Foe target;
            public Vector2 aim;
        }

        private sealed class Effect
        {
            public RectTransform rt;
            public Image image;
            public bool active;
            public Sprite[] frames;
            public float age;
            public float duration;
            public Vector2 position;
            public Vector2 velocity;
            public Color color;
            public bool fade;
        }

        private readonly List<EnemyKind> kinds = new List<EnemyKind>();
        private readonly List<OperatorData> pool = new List<OperatorData>();
        private readonly List<OperatorClass> poolClasses = new List<OperatorClass>();
        private readonly List<Sprite[]> poolFrames = new List<Sprite[]>();
        private readonly List<float> poolDurations = new List<float>();
        private readonly List<Sprite[]> poolAttackFrames = new List<Sprite[]>();
        private readonly List<float[]> poolAttackSeconds = new List<float[]>();
        private readonly List<int> poolAttackImpact = new List<int>();
        private readonly List<Sprite[]> poolAttackOverlay = new List<Sprite[]>();
        private readonly List<ProjectileLook> poolLooks = new List<ProjectileLook>();
        private readonly HashSet<int> lastSquad = new HashSet<int>();

        private readonly List<Fighter> fighters = new List<Fighter>();
        private readonly List<Foe> foes = new List<Foe>();
        private readonly List<Shot> shots = new List<Shot>();
        private readonly List<Effect> effects = new List<Effect>();
        private readonly List<Particle> particles = new List<Particle>();

        private RectTransform rect;
        private RectTransform shadowLayer;
        private RectTransform foeLayer;
        private RectTransform fighterLayer;
        private RectTransform shotLayer;
        private RectTransform effectLayer;

        private float floorHeight;
        private float spawnTimer = 0.1f;
        private SquadPhase phase = SquadPhase.FadingIn;
        private float phaseTime;
        private float squadAge;


        /// <summary>Enemies defeated since the screen opened (the tests watch it).</summary>
        internal int DefeatedCount { get; private set; }

        /// <summary>How many squads have taken the line since the screen opened.</summary>
        internal int SquadChanges { get; private set; }

        /// <summary>Attack animations started since the screen opened.</summary>
        internal int AttackAnimationsPlayed { get; private set; }

        /// <summary>Enemies that have crumbled into pixels (rather than just fading) since the screen opened.</summary>
        internal int CrumbledCount { get; private set; }

        /// <summary>Enemies that have walked in from the left / right edge since the screen opened.</summary>
        internal int SpawnedFromLeft { get; private set; }
        internal int SpawnedFromRight { get; private set; }

        internal int ActiveFighterCount
        {
            get
            {
                int count = 0;
                foreach (Fighter fighter in fighters) if (fighter.active) count++;
                return count;
            }
        }

        /// <summary>Active operators on the line that have real attack art.</summary>
        internal int FightersWithAttackArt
        {
            get
            {
                int count = 0;
                foreach (Fighter fighter in fighters) if (fighter.active && fighter.attackFrames != null) count++;
                return count;
            }
        }

        /// <summary>Active operators drawn facing left / right right now (the middle one counts for whichever way it turned).</summary>
        internal int FacingLeftCount
        {
            get
            {
                int count = 0;
                foreach (Fighter fighter in fighters) if (fighter.active && !fighter.facingRight) count++;
                return count;
            }
        }

        internal int FacingRightCount
        {
            get
            {
                int count = 0;
                foreach (Fighter fighter in fighters) if (fighter.active && fighter.facingRight) count++;
                return count;
            }
        }

        /// <summary>Projectiles in the air right now.</summary>
        internal int ActiveShotCount
        {
            get
            {
                int count = 0;
                foreach (Shot shot in shots) if (shot.active) count++;
                return count;
            }
        }

        internal int ActiveFoeCount
        {
            get
            {
                int count = 0;
                foreach (Foe foe in foes) if (foe.active) count++;
                return count;
            }
        }

        private int CountFoes(int side)
        {
            int count = 0;
            foreach (Foe foe in foes) if (foe.active && !foe.dying && foe.side == side) count++;
            return count;
        }

        // ─────────────────────────────────────────────────────
        //  Setup
        // ─────────────────────────────────────────────────────

        /// <summary>
        /// Builds the layers on this object (a full-screen rect) and collects who can take part: every enemy that appears
        /// in some stage's waves and has a walk cycle, and every operator in Reclaimers' Intel with art.
        /// </summary>
        public void Initialize(IList<StageData> stageList, float floorHeightUnits)
        {
            rect = (RectTransform)transform;
            floorHeight = floorHeightUnits;

            shadowLayer = CreateRect("Shadows", transform);
            StretchFill(shadowLayer);
            foeLayer = CreateRect("Enemies", transform);
            StretchFill(foeLayer);
            fighterLayer = CreateRect("Reclaimers", transform);
            StretchFill(fighterLayer);
            shotLayer = CreateRect("Shots", transform);
            StretchFill(shotLayer);
            effectLayer = CreateRect("Effects", transform);
            StretchFill(effectLayer);

            var seen = new HashSet<EnemyData>();
            if (stageList != null)
            {
                for (int i = 0; i < stageList.Count; i++)
                {
                    if (stageList[i] != null) CollectEnemies(stageList[i], seen);
                }
            }

            CollectOperators();

            if (pool.Count > 0) StartSquad();

            // Play the opening seconds before the first frame is drawn, so the title screen opens on a fight
            for (float t = 0f; t < WarmUpSeconds; t += 0.05f) Tick(0.05f);
        }

        private void CollectEnemies(StageData stage, HashSet<EnemyData> seen)
        {
            foreach (WaveData[] waves in new[] { stage.wavesEasy, stage.wavesNormal, stage.wavesHard })
            {
                if (waves == null) continue;
                foreach (WaveData wave in waves)
                {
                    if (wave?.entries == null) continue;
                    foreach (WaveEntry entry in wave.entries)
                    {
                        EnemyData data = entry?.enemyData;
                        if (data == null || !seen.Add(data)) continue;
                        if (!UnitSpriteFrames.TryGetEnemyAnimation(data, out Sprite[] frames, out float frameRate)) continue;

                        foreach (Sprite frame in frames) UsePointFilter(frame);
                        float visualScale = GetEnemyVisualScale(data);
                        bool flying = data.movementType == EnemyMovementType.Air;
                        kinds.Add(new EnemyKind
                        {
                            frames = frames,
                            frameRate = frameRate,
                            speed = Mathf.Clamp(50f + data.moveSpeed * 40f, 45f, 170f),
                            visualScale = visualScale,
                            flying = flying,
                            hits = TitleSkirmishRules.GetHitsToDefeat(data.archetype, visualScale >= 1.8f, flying)
                        });
                    }
                }
            }
        }

        private static float GetEnemyVisualScale(EnemyData data)
        {
            float scale = Mathf.Max(0.01f, data.visualScale);
            if (string.Equals(data.enemyName, "Sand Hulk", System.StringComparison.OrdinalIgnoreCase) ||
                string.Equals(data.enemyName, "THE ERADICATOR", System.StringComparison.OrdinalIgnoreCase))
            {
                scale *= 2f;
            }

            return scale;
        }

        private void CollectOperators()
        {
            IReadOnlyList<OperatorData> operators = UnitIntelRegistry.GetOperators();
            for (int i = 0; i < operators.Count; i++)
            {
                OperatorData data = operators[i];
                if (data == null) continue;

                Sprite[] frames = UnitSpriteFrames.GetOperatorFrames(data, out float frameDuration);
                if (frames.Length == 0) continue;

                foreach (Sprite frame in frames) UsePointFilter(frame);
                pool.Add(data);
                poolClasses.Add(data.operatorClass);
                poolFrames.Add(frames);
                poolDurations.Add(Mathf.Max(0.05f, frameDuration));

                // The attack art, when the prefab has it; the rest recoil or lunge instead
                if (UnitSpriteFrames.TryGetOperatorAttack(data, out Sprite[] attackFrames, out float[] attackSeconds, out int impact, out Sprite[] overlayFrames))
                {
                    foreach (Sprite frame in attackFrames) UsePointFilter(frame);
                    if (overlayFrames != null) foreach (Sprite frame in overlayFrames) UsePointFilter(frame);
                    poolAttackFrames.Add(attackFrames);
                    poolAttackSeconds.Add(attackSeconds);
                    poolAttackImpact.Add(impact);
                    poolAttackOverlay.Add(overlayFrames);
                }
                else
                {
                    poolAttackFrames.Add(null);
                    poolAttackSeconds.Add(null);
                    poolAttackImpact.Add(0);
                    poolAttackOverlay.Add(null);
                }

                // The projectile it really shoots (null for melee and beam operators)
                UnitSpriteFrames.TryGetOperatorProjectile(data, out ProjectileLook look);
                poolLooks.Add(look);
            }
        }

        // ─────────────────────────────────────────────────────
        //  Frame loop
        // ─────────────────────────────────────────────────────

        private void Update()
        {
            Tick(Time.unscaledDeltaTime);
        }

        /// <summary>One step of the show. Update calls it every frame; the tests call it by hand.</summary>
        internal void Tick(float deltaTime)
        {
            if (rect == null) return;

            float dt = Mathf.Clamp(deltaTime, 0f, 0.1f);
            UpdateSquad(dt);
            UpdateSpawning(dt);
            UpdateFighters(dt);
            UpdateFoes(dt);
            UpdateShots(dt);
            UpdateEffects(dt);
            UpdateParticles(dt);
        }

        private void OnDestroy()
        {
            foreach (Foe foe in foes) DisposeCrumble(foe);
        }

        private Vector2 ViewSize()
        {
            Vector2 size = rect != null ? rect.rect.size : Vector2.zero;
            return size.x < 1f || size.y < 1f ? new Vector2(1920f, 1080f) : size;
        }

        private float GroundY => floorHeight + 2f;

        // ─────────────────────────────────────────────────────
        //  The squad
        // ─────────────────────────────────────────────────────

        private void StartSquad()
        {
            List<int> picks = TitleSkirmishRules.PickSquad(poolClasses, lastSquad, n => Random.Range(0, n));
            lastSquad.Clear();

            for (int slot = 0; slot < picks.Count && slot < TitleSkirmishRules.MaxSquad; slot++)
            {
                int index = picks[slot];
                lastSquad.Add(index);
                Fighter fighter = GetFighter(slot);

                fighter.active = true;
                fighter.operatorClass = poolClasses[index];
                fighter.role = TitleSkirmishRules.GetRole(fighter.operatorClass);
                fighter.color = GetClassColor(fighter.operatorClass);
                fighter.frames = poolFrames[index];
                fighter.frameDuration = poolDurations[index];
                fighter.slot = slot;
                fighter.slotCount = picks.Count;
                fighter.facingRight = SideOfSlot(slot, picks.Count) > 0;
                fighter.age = Random.Range(0f, 2f);
                fighter.cooldown = Random.Range(0.4f, TitleSkirmishRules.GetActionInterval(fighter.operatorClass));
                fighter.recoil = 0f;
                fighter.lunge = 0f;

                fighter.attackFrames = poolAttackFrames[index];
                fighter.attackOverlay = poolAttackOverlay[index];
                fighter.look = poolLooks[index];
                fighter.attackSeconds = poolAttackSeconds[index];
                fighter.attackImpact = poolAttackImpact[index];
                fighter.attackTotal = 0f;
                if (fighter.attackSeconds != null)
                {
                    foreach (float seconds in fighter.attackSeconds) fighter.attackTotal += seconds;
                }
                fighter.attacking = false;
                fighter.attackFired = false;
                fighter.attackTarget = null;

                Sprite idle = fighter.frames[0];
                Vector2 frameSize = idle.rect.size;
                fighter.pixelScale = Mathf.Max(1f, Mathf.Round(OperatorTargetHeight / Mathf.Max(1f, frameSize.y)));
                fighter.size = frameSize * fighter.pixelScale;
                fighter.groundLift = idle.pivot.y * fighter.pixelScale;
                fighter.shadow.sizeDelta = new Vector2(fighter.size.x * 0.7f, 8f);
                ShowSprite(fighter, idle);

                fighter.rt.gameObject.SetActive(true);
                fighter.shadow.gameObject.SetActive(true);
            }

            for (int slot = picks.Count; slot < fighters.Count; slot++) DeactivateFighter(fighters[slot]);

            // The enemies faded out with the last squad: the new one takes an empty field
            ClearField();
            foeAlpha = 1f;

            SquadChanges++;
            squadAge = 0f;
            phase = SquadPhase.FadingIn;
            phaseTime = 0f;
            ApplyFighterAlpha(0f);
        }

        /// <summary>-1 for the left half of the line, +1 for the right half, 0 for the one in the very middle.</summary>
        private static int SideOfSlot(int slot, int count)
        {
            float offset = slot - (count - 1) * 0.5f;
            return offset < -0.01f ? -1 : offset > 0.01f ? 1 : 0;
        }

        private void UpdateSquad(float dt)
        {
            if (pool.Count == 0) return;

            phaseTime += dt;
            switch (phase)
            {
                case SquadPhase.FadingIn:
                    ApplyFighterAlpha(Mathf.Clamp01(phaseTime / FadeSeconds));
                    if (phaseTime >= FadeSeconds)
                    {
                        phase = SquadPhase.Active;
                        phaseTime = 0f;
                        ApplyFighterAlpha(1f);
                    }
                    break;

                case SquadPhase.Active:
                    squadAge += dt;
                    if (squadAge >= SquadSeconds)
                    {
                        phase = SquadPhase.FadingOut;
                        phaseTime = 0f;
                    }
                    break;

                case SquadPhase.FadingOut:
                    ApplyFighterAlpha(1f - Mathf.Clamp01(phaseTime / FadeSeconds));
                    foeAlpha = currentAlpha;   // the enemies on screen fade away with the squad
                    if (phaseTime >= FadeSeconds) StartSquad();
                    break;
            }
        }

        private float currentAlpha = 1f;
        private float foeAlpha = 1f;

        private void ApplyFighterAlpha(float alpha)
        {
            currentAlpha = alpha;
        }

        private Fighter GetFighter(int slot)
        {
            while (fighters.Count <= slot)
            {
                Image shadow = CreateImage(shadowLayer, "FighterShadow", Color.black);
                shadow.rectTransform.anchorMin = shadow.rectTransform.anchorMax = Vector2.zero;
                shadow.rectTransform.pivot = new Vector2(0.5f, 0.5f);

                Image image = CreateImage(fighterLayer, "Reclaimer", Color.white);
                image.rectTransform.anchorMin = image.rectTransform.anchorMax = Vector2.zero;
                image.rectTransform.pivot = new Vector2(0.5f, 0.5f);

                // An effect layer over the attack frames sits on the same pivot as the body, so it mirrors with it
                Image overlay = CreateImage(image.rectTransform, "AttackEffect", Color.white);
                overlay.rectTransform.anchorMin = overlay.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                overlay.rectTransform.anchoredPosition = Vector2.zero;
                overlay.gameObject.SetActive(false);

                fighters.Add(new Fighter
                {
                    rt = image.rectTransform,
                    image = image,
                    overlay = overlay,
                    shadow = shadow.rectTransform,
                    shadowImage = shadow
                });
            }

            return fighters[slot];
        }

        private static void DeactivateFighter(Fighter fighter)
        {
            fighter.active = false;
            fighter.attacking = false;
            fighter.overlay.gameObject.SetActive(false);
            fighter.rt.gameObject.SetActive(false);
            fighter.shadow.gameObject.SetActive(false);
        }

        /// <summary>
        /// Shows one frame the way the game's sprite renderer does: the sprite's own pivot sits on the operator's spot, so
        /// the wider attack sheets (their pivots are off-centre) keep the body where the idle loop has it.
        /// </summary>
        private static void ShowSprite(Fighter f, Sprite sprite)
        {
            Vector2 size = sprite.rect.size;
            f.image.sprite = sprite;
            f.rt.sizeDelta = size * f.pixelScale;
            f.rt.pivot = new Vector2(sprite.pivot.x / size.x, sprite.pivot.y / size.y);
        }

        /// <summary>Shows the effect layer's frame over the body (or hides it), on the body's pivot.</summary>
        private static void ShowOverlay(Fighter f, Sprite sprite, float alpha)
        {
            bool visible = sprite != null;
            if (f.overlay.gameObject.activeSelf != visible) f.overlay.gameObject.SetActive(visible);
            if (!visible) return;

            Vector2 size = sprite.rect.size;
            f.overlay.sprite = sprite;
            f.overlay.rectTransform.anchorMin = f.overlay.rectTransform.anchorMax = f.rt.pivot;
            f.overlay.rectTransform.anchoredPosition = Vector2.zero;
            f.overlay.rectTransform.sizeDelta = size * f.pixelScale;
            f.overlay.rectTransform.pivot = new Vector2(sprite.pivot.x / size.x, sprite.pivot.y / size.y);
            f.overlay.color = new Color(1f, 1f, 1f, alpha);
        }

        private static Color GetClassColor(OperatorClass operatorClass)
        {
            switch (operatorClass)
            {
                case OperatorClass.Guard: return new Color(1f, 0.55f, 0.24f);
                case OperatorClass.Defender: return new Color(0.35f, 0.62f, 1f);
                case OperatorClass.Sniper: return new Color(1f, 0.86f, 0.3f);
                case OperatorClass.Caster: return new Color(0.75f, 0.45f, 1f);
                case OperatorClass.Medic: return new Color(0.36f, 0.92f, 0.55f);
                default: return new Color(0.32f, 0.9f, 0.86f); // Specialist
            }
        }

        private static void UsePointFilter(Sprite sprite)
        {
            if (sprite != null && sprite.texture != null) sprite.texture.filterMode = FilterMode.Point;
        }
    }
}