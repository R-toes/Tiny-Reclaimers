using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TrashTD.Core.GameLoop;
using TrashTD.Data;
using static TrashTD.UI.MachineKit;
using static TrashTD.UI.UiKit;

namespace TrashTD.UI
{
    /// <summary>
    /// The act selection screen, shown between the main menu and an act's stage map once there is more than one act (with a
    /// single act PLAY goes straight to its stage map). A full-screen steel console from MachineKit: a large monitor with the
    /// chosen act's map, a key per act on the right with a lamp (green open, amber coming soon, red locked), a readout with the
    /// act's progress, and DEPLOY, which opens its stage map. On the map every stage is a marker: filled green when cleared,
    /// amber in a frame when it is next, dark otherwise. A locked act's map is dimmed behind what unlocks it, and a
    /// placeholder act shows static and COMING SOON. Choosing an act redraws the monitor. Number keys and the arrows choose,
    /// Enter deploys. All sizes are for the 1920 x 1080 reference; the console scales down when the canvas is smaller.
    /// </summary>
    public sealed class ActWorldMapScreen
    {
        private const float DesignWidth = 1920f;
        private const float DesignHeight = 1080f;

        // ---- The monitor, and the part of the act's map it shows. The map art is drawn 1:1; the plain strip down its left
        // edge (under the stage map's side panel) and a little of its top and bottom are outside the screen.
        private const float ScreenX = 80f;
        private const float ScreenY = 156f;
        public const float ScreenWidth = 1264f;
        public const float ScreenHeight = 711f;
        private const float MapWidth = 1440f;
        private const float MapHeight = 810f;
        private const float MapLeft = -176f;
        private const float MapTop = -50f;
        private const float ArtPixel = 4f;  // a marker's pixels
        public const float MarkerSize = 16f * ArtPixel;

        // ---- The column on the right: act keys, readout, DEPLOY
        private const float ColumnX = 1404f;
        private const float ColumnWidth = 456f;
        private const float KeyX = ColumnX + WellMargin;
        private const float KeyWidth = ColumnWidth - WellMargin * 2f;
        private const float KeysTop = 128f;
        public const float KeysHeight = 400f;
        private const float KeyGap = 12f;
        private const float MaxKeyHeight = 100f;
        private const float WellMargin = 8f;   // a ConsoleKey's well reaches this far past its cap...
        private const float WellHeight = 22f;  // ...and is this much taller than it

        private const float StaticStep = 8f;   // a static pixel
        private const float StaticRoom = 256f; // how far the static reaches past the screen, to be shifted about
        private const float EnterDelay = 0.12f; // Enter shows the key going down before the act opens

        private enum ActState { Open, Locked, ComingSoon }

        private sealed class ActKey
        {
            public ActData Act;
            public ConsoleKey Key;
            public ConsoleLamp Lamp;
            public GameObject Selection;
        }

        public GameObject Root { get; private set; }

        /// <summary>The act on the monitor.</summary>
        public ActData SelectedAct => selected >= 0 && selected < keys.Count ? keys[selected].Act : null;

        private readonly List<ActKey> keys = new List<ActKey>();
        private int selected = -1;
        private Sprite defaultArt;
        private RectTransform rootRect;
        private RectTransform mount;
        private RectTransform keyColumn;
        private RectTransform picture;       // what the monitor shows, rebuilt for each act
        private RectTransform staticNoise;   // null unless the monitor shows static
        private MonitorRedraw redraw;
        private ConsoleLamp powerLamp;
        private Text clearedText;
        private Text starsText;
        private Text nextText;
        private Button deployButton;
        private GameObject sandboxKey;
        private float staticTime;
        private float deployTimer;           // above 0: Enter was pressed, the act opens when it runs out
        private int shownFrame;

        private Action<ActData> openAct;
        private Action playHover;
        private Action playClick;
        private Action playDenied;

        // ─────────────────────────────────────────────────────
        //  Layout (static and pure, so it can be tested)
        // ─────────────────────────────────────────────────────

        /// <summary>Height of each act key's cap: full size up to three acts, then smaller so the column still holds them all.</summary>
        public static float GetKeyHeight(int count)
        {
            return Mathf.Min(MaxKeyHeight, Mathf.Floor((KeysHeight + KeyGap) / Mathf.Max(1, count)) - KeyGap - WellHeight);
        }

        /// <summary>Distance from one act key to the next.</summary>
        public static float GetKeyStep(int count) => GetKeyHeight(count) + WellHeight + KeyGap;

        /// <summary>Where a map position (0-1 across the art, origin top-left) is on the monitor, in pixels from its top-left.</summary>
        public static Vector2 GetMarkerPosition(Vector2 mapPosition)
        {
            return new Vector2(MapLeft + mapPosition.x * MapWidth, MapTop + mapPosition.y * MapHeight);
        }

        // ─────────────────────────────────────────────────────
        //  Building
        // ─────────────────────────────────────────────────────

        public static ActWorldMapScreen Create(Transform parent, Action<ActData> openAct, Action back, Action openSandbox,
            Action playHover, Action playClick, Action playDenied)
        {
            var screen = new ActWorldMapScreen
            {
                openAct = openAct,
                playHover = playHover,
                playClick = playClick,
                playDenied = playDenied
            };
            screen.Build(parent, back, openSandbox);
            return screen;
        }

        private void Build(Transform parent, Action back, Action openSandbox)
        {
            // Steel over the whole canvas, so no background shows round the console
            Image housing = CreateImage(parent, "ActWorldMapPanel", Metal);
            housing.raycastTarget = true;
            housing.gameObject.AddComponent<CanvasGroup>();
            Root = housing.gameObject;
            rootRect = housing.rectTransform;
            SetStretch(rootRect);
            AddSteelWear(rootRect);

            mount = CreateRect(rootRect, "Console");
            mount.anchorMin = mount.anchorMax = mount.pivot = new Vector2(0.5f, 0.5f);
            mount.sizeDelta = new Vector2(DesignWidth, DesignHeight);

            BuildTopRow();
            BuildMonitor();
            BuildReadout();
            keyColumn = CreateRect(mount, "ActKeys");
            PlaceTopLeft(keyColumn, 0f, 0f, DesignWidth, DesignHeight);

            deployButton = CreateConsoleKey(mount, "DeployKey", "DEPLOY", KeyX, 863f, KeyWidth, 106f, LampGreen, Ink, 32);
            deployButton.onClick.AddListener(Deploy);
            AddHoverSound(deployButton);

            Button backKey = CreateConsoleKey(mount, "BackKey", "BACK", 68f, 924f, 240f, 48f, KeyGrey, PlateValue, 16);
            backKey.onClick.AddListener(() => back());
            AddHoverSound(backKey);

            // QA SANDBOX, top right over the speaker, for developers only (shown by Refresh while dev mode is on)
            Button sandbox = CreateConsoleKey(mount, "SandboxKey", "QA SANDBOX", 1620f, 46f, 232f, 40f, KeyGrey, PlateValue, 16);
            sandbox.onClick.AddListener(() =>
            {
                playClick?.Invoke();
                openSandbox();
            });
            AddHoverSound(sandbox);
            sandboxKey = sandbox.gameObject;

            BuildBottomRow();
        }

        /// <summary>The SELECT ACT sign, vents, a speaker grille and the housing's screws.</summary>
        private void BuildTopRow()
        {
            foreach (float y in new[] { 18f, 1048f })
                foreach (float x in new[] { 18f, 480f, 952f, 1425f, 1887f })
                    ConsoleScrew(mount, x, y);
            foreach (float x in new[] { 18f, 1887f }) ConsoleScrew(mount, x, 532f);

            Image sign = SteelPlate(mount, "TitleSign", 60f, 40f, 480f, 64f, SignFace, MetalHi, MetalLo);
            foreach (float x in new[] { 8f, 457f })
            {
                ConsoleScrew(sign.transform, x, 8f);
                ConsoleScrew(sign.transform, x, 41f);
            }
            PlateText(sign.transform, "SELECT ACT", 32, 30f, 0f, 420f, 64f, HazardYellow, TextAnchor.MiddleCenter);

            for (int i = 0; i < 31; i++)
            {
                ConsoleBox(mount, "Vent", 604f + i * 24f, 52f, 10f, 40f, Ink);
                ConsoleBox(mount, "VentLight", 614f + i * 24f, 52f, 3f, 40f, MetalHi);
            }
            for (int column = 0; column < 24; column++)
                for (int row = 0; row < 3; row++)
                    ConsoleBox(mount, "Hole", ColumnX + 4f + column * 19f, 54f + row * 14f, 8f, 8f, Ink);
        }

        private void BuildMonitor()
        {
            // The recess: dark above and left, light below and right, then the ink edge round the glass
            Image recess = SteelPlate(mount, "MonitorRecess", ScreenX - 20f, ScreenY - 20f, ScreenWidth + 40f, ScreenHeight + 40f,
                Color.Lerp(Metal, Ink, 0.45f), MetalLo, MetalHi);
            foreach (float x in new[] { 4f, ScreenWidth + 21f })
                foreach (float y in new[] { 4f, ScreenHeight + 21f })
                    ConsoleScrew(recess.transform, x, y);
            ConsoleShape(mount, "ScreenEdge", ScreenX - 6f, ScreenY - 6f, ScreenWidth + 12f, ScreenHeight + 12f, Ink);

            RectTransform glass = CreateRect(mount, "Screen");
            PlaceTopLeft(glass, ScreenX, ScreenY, ScreenWidth, ScreenHeight);
            glass.gameObject.AddComponent<RectMask2D>();

            picture = CreateRect(glass, "Picture");
            PlaceTopLeft(picture, 0f, 0f, ScreenWidth, ScreenHeight);
            Image lines = ConsoleBox(glass, "Scanlines", 0f, 0f, ScreenWidth, ScreenHeight, new Color(0f, 0f, 0f, 0.24f));
            lines.sprite = ScreenLineSprite();
            lines.type = Image.Type.Tiled;
            ConsoleBox(glass, "Vignette", 0f, 0f, ScreenWidth, ScreenHeight, new Color(0f, 0f, 0f, 0.55f)).sprite = EdgeShadeSprite();

            redraw = new MonitorRedraw(glass, ScreenWidth, ScreenHeight);
        }

        /// <summary>Stages cleared, stars, and the next stage, on a dark plate under the act keys.</summary>
        private void BuildReadout()
        {
            const float margin = 28f, width = ColumnWidth - 6f, inner = width - margin * 2f;
            Transform plate = SteelPlate(mount, "Readout", ColumnX + 3f, 555f, width, 276f, SignFace, MetalHi, MetalLo).transform;
            Color caption = new Color(0.64f, 0.68f, 0.76f, 1f);

            PlateText(plate, "CLEARED", 16, margin, 28f, inner, 32f, caption, TextAnchor.MiddleLeft);
            clearedText = PlateText(plate, string.Empty, 24, margin, 28f, inner, 32f, PlateValue, TextAnchor.MiddleRight);
            PlateText(plate, "STARS", 16, margin, 84f, inner, 32f, caption, TextAnchor.MiddleLeft);
            starsText = PlateText(plate, string.Empty, 24, margin, 84f, inner, 32f, HazardYellow, TextAnchor.MiddleRight);
            ConsoleBox(plate, "Rule", margin, 142f, inner, 3f, Metal);
            PlateText(plate, "NEXT STAGE", 16, margin, 168f, inner, 24f, caption, TextAnchor.MiddleLeft);
            nextText = PlateText(plate, string.Empty, 24, margin, 208f, inner, 32f, LampAmber, TextAnchor.MiddleLeft);
        }

        /// <summary>The strip beside BACK (power lamp, speaker, data slot, vents) and the hazard stripes along the bottom.</summary>
        private void BuildBottomRow()
        {
            const float width = 1008f, height = 61f, middle = height * 0.5f;
            Transform strip = SteelPlate(mount, "Strip", 353f, 919f, width, height, Metal, MetalHi, MetalLo).transform;
            powerLamp = CreateConsoleLamp(strip, 36f, middle, 16f);
            for (int column = 0; column < 16; column++)
                for (int row = 0; row < 3; row++)
                    ConsoleBox(strip, "Hole", 76f + column * 10f, middle - 13f + row * 10f, 6f, 6f, Ink);
            ConsoleBox(strip, "Slot", 290f, middle - 6f, 440f, 12f, Ink);
            ConsoleBox(strip, "SlotLip", 298f, middle - 1f, 424f, 3f, Metal);
            for (int i = 0; i < 14; i++) ConsoleBox(strip, "Vent", 786f + i * 14f, middle - 14f, 7f, 28f, Ink);

            ConsoleBox(mount, "StripeEdge", 60f, 1008f, 1800f, 26f, Ink);
            Image stripes = ConsoleBox(mount, "HazardStripes", 60f, 1011f, 1800f, 20f, HazardYellow);
            stripes.sprite = HazardStripeSprite();
            stripes.type = Image.Type.Tiled;
        }

        /// <summary>The hover sound only: the key's cap does the rest.</summary>
        private void AddHoverSound(Button button)
        {
            var entry = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            entry.callback.AddListener(_ =>
            {
                if (button.interactable) playHover?.Invoke();
            });
            button.gameObject.AddComponent<EventTrigger>().triggers.Add(entry);
        }

        // ─────────────────────────────────────────────────────
        //  Showing
        // ─────────────────────────────────────────────────────

        /// <summary>
        /// Run each time the screen is shown: rebuilds the act keys, so progress and locks are current, and puts
        /// <paramref name="current"/> (else the first act) on the monitor. <paramref name="defaultMapArt"/> is Act 1's stage
        /// selector map, used by an act that has no art of its own.
        /// </summary>
        public void Refresh(IReadOnlyList<ActData> acts, Sprite defaultMapArt, ActData current)
        {
            defaultArt = defaultMapArt;
            shownFrame = Time.frameCount;
            selected = -1;
            keys.Clear();
            ClearChildren(keyColumn);

            var shown = new List<ActData>();
            foreach (ActData act in acts)
            {
                if (act != null) shown.Add(act);
            }
            for (int i = 0; i < shown.Count; i++) keys.Add(CreateActKey(shown[i], i, shown.Count));

            sandboxKey.SetActive(TrashTD.Development.DevMode.IsEnabled);
            Fit();
            Select(Mathf.Max(0, shown.IndexOf(current)));
        }

        private ActKey CreateActKey(ActData act, int index, int count)
        {
            float height = GetKeyHeight(count);
            float wellTop = KeysTop + index * GetKeyStep(count);

            // The green frame behind the chosen act's key
            Image selection = ConsoleShape(keyColumn, "Selection", ColumnX - 5f, wellTop - 5f, ColumnWidth + 10f, height + WellHeight + 10f, LampGreen);

            Button button = CreateConsoleKey(keyColumn, "Act_" + act.actNumber, act.DisplayName, KeyX, wellTop + WellMargin,
                KeyWidth, height, KeyGrey, PlateValue, 24);
            button.onClick.AddListener(() =>
            {
                if (index == selected) return;
                playClick?.Invoke();
                Select(index);
            });
            AddHoverSound(button);

            // The key's caption beside its lamp, and a word for the lamp when the act is shut
            Text caption = button.GetComponentInChildren<Text>(true);
            PlaceTopLeft(caption.rectTransform, 76f, 0f, 220f, height);
            caption.alignment = TextAnchor.MiddleLeft;
            ActState state = GetState(act);
            Transform face = caption.transform.parent;
            if (state != ActState.Open)
            {
                PlateText(face, state == ActState.ComingSoon ? "SOON" : "LOCKED", 16, KeyWidth - 148f, 0f, 120f, height,
                    PlateValue, TextAnchor.MiddleRight);
            }

            return new ActKey
            {
                Act = act,
                Key = button.GetComponent<ConsoleKey>(),
                Lamp = CreateConsoleLamp(face, 40f, height * 0.5f, 18f),
                Selection = selection.gameObject
            };
        }

        /// <summary>Puts an act on the monitor and the readout, and latches its key.</summary>
        private void Select(int index)
        {
            if (index < 0 || index >= keys.Count || index == selected) return;

            selected = index;
            deployTimer = 0f;
            for (int i = 0; i < keys.Count; i++)
            {
                bool on = i == index;
                keys[i].Selection.SetActive(on);
                keys[i].Key.SetLatched(on);
                // Every lamp shows its act's colour; only the chosen one glows
                Color lamp = LampColor(GetState(keys[i].Act));
                keys[i].Lamp.Set(lamp, on);
                if (!on) keys[i].Lamp.Lens.color = Color.Lerp(lamp, Color.black, 0.35f);
            }

            ActData act = keys[index].Act;
            ActState state = GetState(act);
            bool open = state == ActState.Open;
            deployButton.interactable = open;
            powerLamp.Set(LampColor(state), true);

            clearedText.text = open ? ActCatalog.GetClearedCount(act) + " / " + act.StageCount : "--";
            starsText.text = open ? ActCatalog.GetStarCount(act) + " / " + ActCatalog.GetMaxStars(act) : "--";
            StageData next = open ? ActCatalog.GetNextStage(act) : null;
            string nextName = !open ? "--" : next != null ? next.mapName.ToUpperInvariant() : "ALL CLEAR";
            nextText.text = nextName;
            nextText.color = open && next == null ? LampGreen : LampAmber;
            nextText.fontSize = FitFont(nextName, 24, nextText.rectTransform.sizeDelta.x);

            DrawPicture(act, state, next);
            redraw.Start(LampColor(state));
        }

        private static ActState GetState(ActData act)
        {
            if (ActCatalog.IsActUnlocked(act)) return ActState.Open;
            // An act with no stages at all is as unbuilt as a placeholder
            return act.IsComingSoon || act.FirstStage == null ? ActState.ComingSoon : ActState.Locked;
        }

        private static Color LampColor(ActState state)
        {
            return state == ActState.Open ? LampGreen : state == ActState.ComingSoon ? LampAmber : LampRed;
        }

        /// <summary>The pixel font's letters are as wide as they are tall, so the size that fits follows from the letter count.</summary>
        private static int FitFont(string text, int size, float width)
        {
            return text.Length == 0 ? size : Mathf.Min(size, Mathf.FloorToInt(width / text.Length));
        }

        // ─────────────────────────────────────────────────────
        //  The monitor's picture
        // ─────────────────────────────────────────────────────

        private void DrawPicture(ActData act, ActState state, StageData next)
        {
            ClearChildren(picture);
            staticNoise = null;
            ConsoleBox(picture, "Glass", 0f, 0f, ScreenWidth, ScreenHeight, new Color(0.02f, 0.05f, 0.03f, 1f));

            if (state == ActState.ComingSoon)
            {
                Image noise = ConsoleBox(picture, "Static", 0f, 0f, ScreenWidth + StaticRoom, ScreenHeight + StaticRoom, new Color(0.45f, 1f, 0.65f, 0.4f));
                noise.sprite = StaticNoiseSprite();
                noise.type = Image.Type.Tiled;
                noise.pixelsPerUnitMultiplier = 1f / StaticStep;
                staticNoise = noise.rectTransform;
                DrawNotice(act.DisplayName, "COMING SOON", PlateValue);
                return;
            }

            bool open = state == ActState.Open;
            Sprite art = act.stageMapSprite != null ? act.stageMapSprite : defaultArt;
            if (art != null)
            {
                if (art.texture != null) art.texture.filterMode = FilterMode.Point;
                ConsoleBox(picture, "Map", MapLeft, MapTop, MapWidth, MapHeight, open ? Color.white : new Color(0.32f, 0.34f, 0.33f, 1f)).sprite = art;
            }

            if (!open)
            {
                DrawNotice(act.DisplayName, ActCatalog.GetActUnlockRequirement(act), LampRed);
                return;
            }

            for (int i = 0; i < act.StageCount; i++)
            {
                ActStageEntry entry = act.stages[i];
                if (entry != null && entry.stage != null) DrawMarker(entry, i + 1, entry.stage == next && !entry.stage.comingSoon);
            }

            // The act and its zone, top left, as on the stage map
            string zone = string.IsNullOrEmpty(act.zoneName) ? string.Empty : act.zoneName.ToUpperInvariant();
            float width = Mathf.Max(act.DisplayName.Length * 32f, zone.Length * 16f);
            Transform plate = ConsoleShape(picture, "Zone", 24f, 24f, width + 40f, zone.Length > 0 ? 96f : 64f, new Color(Ink.r, Ink.g, Ink.b, 0.86f)).transform;
            PlateText(plate, act.DisplayName, 32, 20f, 16f, width, 34f, HazardYellow, TextAnchor.MiddleLeft);
            PlateText(plate, zone, 16, 20f, 62f, width, 18f, PlateValue, TextAnchor.MiddleLeft);
        }

        /// <summary>A stage on the map: filled green when cleared, amber in a frame when it is next, dark otherwise.</summary>
        private void DrawMarker(ActStageEntry entry, int number, bool isNext)
        {
            bool cleared = ActCatalog.IsStageCleared(entry.stage);
            Color color = cleared ? LampGreen : isNext ? LampAmber : new Color(0.36f, 0.48f, 0.41f, 1f);
            Vector2 centre = GetMarkerPosition(entry.mapPosition);
            RectTransform marker = CreateRect(picture, "Stage_" + number);
            PlaceTopLeft(marker, centre.x - MarkerSize * 0.5f, centre.y - MarkerSize * 0.5f, MarkerSize, MarkerSize);

            DrawDisc(marker, 16, Ink);
            DrawDisc(marker, 14, color);
            DrawDisc(marker, 12, Ink);
            if (cleared) DrawDisc(marker, 10, color);
            PlateText(marker, number.ToString(), 16, 2f, 0f, MarkerSize, MarkerSize, cleared ? Ink : color, TextAnchor.MiddleCenter);
            if (!isNext) return;

            // Corner brackets round the next stage
            const float reach = 12f, arm = 16f;
            float far = MarkerSize + reach;
            foreach (float y in new[] { -reach, far - ArtPixel })
            {
                ConsoleBox(marker, "Bracket", -reach, y, arm, ArtPixel, color);
                ConsoleBox(marker, "Bracket", far - arm, y, arm, ArtPixel, color);
            }
            foreach (float x in new[] { -reach, far - ArtPixel })
            {
                ConsoleBox(marker, "Bracket", x, -reach, ArtPixel, arm, color);
                ConsoleBox(marker, "Bracket", x, far - arm, ArtPixel, arm, color);
            }
        }

        private static void DrawDisc(Transform marker, int artPixels, Color color)
        {
            float size = artPixels * ArtPixel, inset = (MarkerSize - size) * 0.5f;
            ConsoleBox(marker, "Disc", inset, inset, size, size, color).sprite = PixelDiscSprite(artPixels);
        }

        /// <summary>A dark plate in the middle of the screen: the act, and why it can't be opened.</summary>
        private void DrawNotice(string title, string message, Color messageColor)
        {
            float width = Mathf.Max(title.Length * 48f, message.Length * 24f) + 96f;
            Transform plate = ConsoleShape(picture, "Notice", (ScreenWidth - width) * 0.5f, (ScreenHeight - 176f) * 0.5f, width, 176f, Ink).transform;
            PlateText(plate, title, 48, 0f, 36f, width, 50f, HazardYellow, TextAnchor.MiddleCenter);
            PlateText(plate, message, 24, 0f, 112f, width, 28f, messageColor, TextAnchor.MiddleCenter);
        }

        private static void ClearChildren(Transform parent)
        {
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                GameObject child = parent.GetChild(i).gameObject;
                child.SetActive(false); // Destroy waits for the end of the frame
                if (Application.isPlaying) UnityEngine.Object.Destroy(child);
                else UnityEngine.Object.DestroyImmediate(child);
            }
        }

        // ─────────────────────────────────────────────────────
        //  Running
        // ─────────────────────────────────────────────────────

        /// <summary>Called every frame while the screen is open. <paramref name="acceptKeys"/> is off while something is open over it.</summary>
        public void Tick(float dt, bool acceptKeys)
        {
            Fit();
            redraw.Tick(dt);

            if (staticNoise != null)
            {
                staticTime += dt;
                if (staticTime >= 0.08f)
                {
                    staticTime = 0f;
                    int steps = (int)(StaticRoom / StaticStep) + 1;
                    staticNoise.anchoredPosition = new Vector2(-UnityEngine.Random.Range(0, steps), UnityEngine.Random.Range(0, steps)) * StaticStep;
                }
            }

            if (!acceptKeys)
            {
                deployTimer = 0f;
                return;
            }

            if (deployTimer > 0f)
            {
                deployTimer -= dt;
                if (deployTimer <= 0f) Deploy();
                return;
            }

            // Not on the frame it opened: the Enter that pressed PLAY would deploy as well
            if (Time.frameCount != shownFrame) ReadKeys();
        }

        private void ReadKeys()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null || keys.Count == 0) return;

            int target = selected;
            for (int i = 0; i < Mathf.Min(keys.Count, 9); i++)
            {
                if (keyboard[Key.Digit1 + i].wasPressedThisFrame || keyboard[Key.Numpad1 + i].wasPressedThisFrame) target = i;
            }
            if (keyboard.upArrowKey.wasPressedThisFrame || keyboard.leftArrowKey.wasPressedThisFrame) target = Mathf.Max(0, selected - 1);
            if (keyboard.downArrowKey.wasPressedThisFrame || keyboard.rightArrowKey.wasPressedThisFrame) target = Mathf.Min(keys.Count - 1, selected + 1);
            if (target != selected)
            {
                playClick?.Invoke();
                Select(target);
                return;
            }

            if (!keyboard.enterKey.wasPressedThisFrame && !keyboard.numpadEnterKey.wasPressedThisFrame) return;
            if (!deployButton.interactable)
            {
                playDenied?.Invoke();
                return;
            }
            deployButton.GetComponent<ConsoleKey>().Tap();
            deployTimer = EnterDelay;
        }

        private void Deploy()
        {
            deployTimer = 0f;
            ActData act = SelectedAct;
            if (act == null || !deployButton.interactable) return;
            playClick?.Invoke();
            openAct(act);
        }

        /// <summary>The console keeps its shape on every screen: it scales to fit the canvas, and the steel fills the rest.</summary>
        private void Fit()
        {
            Vector2 canvas = rootRect.rect.size;
            if (canvas.x < 1f || canvas.y < 1f) return;
            mount.localScale = Vector3.one * Mathf.Min(canvas.x / DesignWidth, canvas.y / DesignHeight, 1f);
        }
    }
}
