using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TrashTD.Audio;
using TrashTD.Core.GameLoop;
using TrashTD.Data;

namespace TrashTD.UI
{
    /// <summary>
    /// The act selection screen: a globe (<see cref="ActGlobe"/>) with a marker for each act, shown between the main menu and
    /// an act's stage map once there is more than one act (with a single act PLAY goes straight to its stage map). Choosing an
    /// act, by its marker, its button or a number key, turns the globe to it and puts its name and zone in the header. DEPLOY
    /// dives into the act, and its stage map fades in at the end of the dive; coming back from the stage map flies up again.
    /// Any act can be chosen, but only an open one deploys: a placeholder act reads SOON, and a locked one what unlocks it.
    /// Where an act sits on the globe is set on its ActData. All sizes are for the 1920 x 1080 reference, and everything keeps to
    /// its own corner of the screen on other shapes. The target square, crosshairs and coordinates over the globe are
    /// <see cref="ActGlobeHud"/>.
    /// </summary>
    public sealed class ActWorldMapScreen
    {
        private enum ActState { Open, Locked, ComingSoon }

        /// <summary>One act: its marker on the globe and its button in the list.</summary>
        private sealed class ActEntry
        {
            public ActData Act;
            public ActState State;
            public Color Colour;
            public GameObject Marker;
            public GameObject MarkerBrackets;
            public Image MarkerDot;
            public Text MarkerLabel;
            public MenuButtonFeedback Tab;
            public Image TabFace;
            public Text TabLabel;
        }

        // ---- Layout
        private const float Edge = 64f;                   // header, BACK and QA SANDBOX, from the screen's edges
        private const float ListEdge = 50f;               // the act buttons and DEPLOY, from the right
        private const float BottomEdge = 42f;
        private const float ListWidth = 280f;
        private const float DeployHeight = 84f;
        private const float TabHeight = 60f;
        private const float TabGap = 12f;
        private const float HeaderWidth = 520f;
        private const float HeaderTextWidth = HeaderWidth - 36f;

        // ---- Behaviour
        private const float OpenAt = 0.7f;                // how far into the dive the stage map opens
        private const float ControlsBackAt = 0.35f;       // how far from the end of the flight back the buttons return
        private const float ControlsFade = 0.18f;
        private const float MarkerDepth = 0.15f;          // a marker nearer the globe's edge than this is hidden

        private static readonly Color Background = new Color32(0x00, 0x0f, 0x08, 255);
        private static readonly Color Plate = new Color(0.010f, 0.030f, 0.020f, 0.82f);       // the stage map's plates
        private static readonly Color AccentBright = new Color(0.32f, 1f, 0.64f, 1f);
        private static readonly Color Title = new Color32(255, 208, 32, 255);
        private static readonly Color Bright = new Color(0.92f, 0.98f, 0.94f, 1f);
        private static readonly Color Dim = new Color(0.45f, 0.78f, 0.56f, 1f);
        private static readonly Color OpenColour = new Color32(0x25, 0xdf, 0x5a, 255);
        private static readonly Color SoonColour = new Color32(0xfa, 0xb8, 0x29, 255);
        private static readonly Color LockedColour = new Color32(0xe8, 0x54, 0x48, 255);
        private static readonly Color TabEdge = new Color32(0x00, 0x59, 0x1f, 255);
        private static readonly Color TabChosen = new Color32(0x01, 0x3d, 0x17, 255);
        private static readonly Color TabText = new Color32(0xb9, 0xd8, 0xc6, 255);

        public GameObject Root { get; private set; }

        public ActGlobe Globe { get; private set; }

        /// <summary>The act the globe is turned to: the one DEPLOY opens.</summary>
        public ActData SelectedAct => Selected != null ? Selected.Act : null;

        /// <summary>The globe is flying to or from an act: nothing can be pressed until it is whole again.</summary>
        public bool IsBusy => Globe.IsAway;

        private ActEntry Selected => selected >= 0 && selected < entries.Count ? entries[selected] : null;

        private readonly List<ActEntry> entries = new List<ActEntry>();
        private int selected = -1;
        private CanvasGroup controls;
        private RectTransform tabs;
        private RectTransform markers;
        private ActGlobeHud hud;
        private Text titleText;
        private Text zoneText;
        private Text hintText;
        private Image deployFace;
        private Image deployTop;
        private Image deployBottom;
        private Text deployLabel;
        private MenuButtonFeedback deployFeedback;
        private GameObject sandboxButton;
        private float blinkTime;
        private bool opened;                              // this dive has already opened its act
        private int shownFrame;

        private Action<ActData> openAct;
        private Action playHover;
        private Action playClick;
        private Action playDenied;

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
            Image background = UiKit.MakeImage(parent, "ActWorldMapPanel", Background, null, true);
            background.gameObject.AddComponent<CanvasGroup>();
            UiKit.Stretch(background.rectTransform);
            Root = background.gameObject;

            Globe = ActGlobe.Create(Root.transform);
            hud = ActGlobeHud.Create(Globe);
            markers = UiKit.CreateRect(Globe.transform, "Markers");
            Place(markers, new Vector2(0.5f, 0.5f), 0f, 0f, 0f, 0f);

            RectTransform controlsRect = UiKit.CreateRect(Root.transform, "Controls");
            UiKit.Stretch(controlsRect);
            controls = controlsRect.gameObject.AddComponent<CanvasGroup>();

            BuildHeader(controlsRect);
            tabs = UiKit.CreateRect(controlsRect, "Acts");
            UiKit.Stretch(tabs);
            BuildDeploy(controlsRect);

            CreatePlateButton(controlsRect, "BackButton", "BACK", new Vector2(0f, 0f), Edge, BottomEdge, 198f, 48f, () =>
            {
                if (!IsBusy) back();
            }, null);

            // QA SANDBOX, top right, for developers only (shown by Refresh while dev mode is on)
            sandboxButton = CreatePlateButton(controlsRect, "SandboxButton", "QA SANDBOX", new Vector2(1f, 1f), Edge, Edge, 280f, 48f, () =>
            {
                if (!IsBusy) openSandbox();
            }, playClick);
        }

        /// <summary>The chosen act's name and zone, on the same plate as the stage map's header.</summary>
        private void BuildHeader(Transform parent)
        {
            Image plate = UiKit.MakeImage(parent, "Header", Plate, null, false);
            Place(plate.rectTransform, new Vector2(0f, 1f), Edge, 56f, HeaderWidth, 124f);
            AddBrackets(plate.rectTransform, 16f, 2f, AccentBright);

            titleText = AddText(plate.transform, "ActTitle", 38, TextAnchor.MiddleLeft, Title, FontStyle.Bold);
            UiKit.PlaceTopLeft(titleText.rectTransform, 18f, 10f, HeaderTextWidth, 44f);
            zoneText = AddText(plate.transform, "Zone", 22, TextAnchor.MiddleLeft, Bright, FontStyle.Bold);
            UiKit.PlaceTopLeft(zoneText.rectTransform, 20f, 56f, HeaderTextWidth, 30f);
            hintText = AddText(plate.transform, "Hint", 12, TextAnchor.MiddleLeft, Dim, FontStyle.Normal);
            UiKit.PlaceTopLeft(hintText.rectTransform, 20f, 92f, HeaderTextWidth, 20f);
        }

        private void BuildDeploy(Transform parent)
        {
            Button button = CreateButton(parent, "DeployButton", new Vector2(1f, 0f), ListEdge, BottomEdge, ListWidth, DeployHeight);
            deployFace = button.GetComponent<Image>();
            deployTop = AddBar(button.transform, "Light", new Vector2(0f, 1f), 4f);
            deployBottom = AddBar(button.transform, "Shade", new Vector2(0f, 0f), 8f);
            deployLabel = AddText(button.transform, "Label", 30, TextAnchor.MiddleCenter, Background, FontStyle.Bold);
            UiKit.Stretch(deployLabel.rectTransform);
            deployLabel.text = "DEPLOY";
            deployFeedback = UiKit.AttachFeedbackCore(button, AccentBright, 1.04f, playHover, null, false);
            button.onClick.AddListener(Deploy);
        }

        /// <summary>A button on a dark plate with corner brackets, like the stage map's BACK.</summary>
        private GameObject CreatePlateButton(Transform parent, string name, string label, Vector2 corner, float x, float y, float width, float height,
            Action pressed, Action sound)
        {
            Button button = CreateButton(parent, name, corner, x, y, width, height);
            button.GetComponent<Image>().color = Plate;
            AddBrackets((RectTransform)button.transform, 12f, 2f, AccentBright);
            Text text = AddText(button.transform, "Label", 18, TextAnchor.MiddleCenter, Bright, FontStyle.Bold);
            UiKit.Stretch(text.rectTransform);
            text.text = label;
            UiKit.AttachFeedbackCore(button, AccentBright, 1.05f, playHover, sound, false);
            button.onClick.AddListener(() => pressed());
            return button.gameObject;
        }

        // ─────────────────────────────────────────────────────
        //  Showing
        // ─────────────────────────────────────────────────────

        /// <summary>
        /// Run each time the screen is shown: rebuilds the markers and buttons, so new acts and locks are current, and turns the
        /// globe to <paramref name="current"/> (else the first act). With <paramref name="fromStageMap"/> it flies up out of that
        /// act. A screen that was only covered (by the sandbox's dossier) keeps its chosen act and how the globe is turned.
        /// </summary>
        public void Refresh(IReadOnlyList<ActData> acts, ActData current, bool fromStageMap)
        {
            bool covered = !fromStageMap && Root.activeSelf && SelectedAct != null && !IsBusy;
            if (covered) current = SelectedAct;

            shownFrame = Time.frameCount;
            opened = false;
            selected = -1;
            entries.Clear();
            ClearChildren(markers);
            ClearChildren(tabs);

            var shown = new List<ActData>();
            foreach (ActData act in acts)
            {
                if (act != null) shown.Add(act);
            }
            for (int i = 0; i < shown.Count; i++) entries.Add(CreateEntry(shown[i], i, shown.Count));
            hud.SetRegions(shown);

            sandboxButton.SetActive(TrashTD.Development.DevMode.IsEnabled);
            Choose(Mathf.Max(0, shown.IndexOf(current)));
            ClearFocus();
            if (Selected == null) return;

            if (fromStageMap)
            {
                Globe.Rise(Selected.Act.globePosition);
                ActGlobeSounds.Play(SfxId.UiGlobeDive, 0.8f, 1.2f);
            }
            else if (!covered)
            {
                // Opened from the menu: the screen warms up and the display comes on
                Globe.Face(Selected.Act.globePosition, true);
                Globe.Open();
                hud.StartIntro();
                ActGlobeSounds.Play(SfxId.UiGlobeOpen, 0.7f);
            }
            controls.alpha = IsBusy ? 0f : 1f;
            PlaceMarkers();
            hud.Tick(0f);
        }

        private static ActState GetState(ActData act)
        {
            if (ActCatalog.IsActUnlocked(act)) return ActState.Open;
            // An act with no stages at all is as unbuilt as a placeholder
            return act.IsComingSoon || act.FirstStage == null ? ActState.ComingSoon : ActState.Locked;
        }

        private ActEntry CreateEntry(ActData act, int index, int count)
        {
            ActState state = GetState(act);
            var entry = new ActEntry
            {
                Act = act,
                State = state,
                Colour = state == ActState.Open ? OpenColour : state == ActState.ComingSoon ? SoonColour : LockedColour
            };
            BuildMarker(entry, index);
            BuildTab(entry, index, count);
            return entry;
        }

        /// <summary>How wide an act's name plate beside its marker is.</summary>
        public static float GetNameWidth(ActData act) => act.DisplayName.Length * 18f + 24f;

        /// <summary>A ring with a dot on the globe, the act's name beside it, and brackets round it while it is chosen.</summary>
        private void BuildMarker(ActEntry entry, int index)
        {
            const float cell = ActGlobe.CellSize;
            Button button = CreateButton(markers, "Marker_" + entry.Act.actNumber, new Vector2(0.5f, 0.5f), 0f, 0f, 76f, 76f);
            button.GetComponent<Image>().color = Color.clear; // only there to be pressed
            entry.Marker = button.gameObject;

            AddCentred(button.transform, "Backing", StageMapNode.GetDiscSprite(13), 13f * cell, Background);
            AddCentred(button.transform, "Ring", StageMapNode.GetRingSprite(11, 1, 0), 11f * cell, entry.Colour);
            entry.MarkerDot = AddCentred(button.transform, "Dot", StageMapNode.GetDiscSprite(5), 5f * cell, entry.Colour);

            RectTransform brackets = UiKit.CreateRect(button.transform, "Brackets");
            UiKit.Stretch(brackets);
            AddBrackets(brackets, 20f, cell, entry.Colour);
            entry.MarkerBrackets = brackets.gameObject;

            // The name is part of what can be pressed
            Image plate = UiKit.MakeImage(button.transform, "NamePlate", Plate, null, true);
            entry.MarkerLabel = AddText(plate.transform, "Name", 18, TextAnchor.MiddleCenter, TabText, FontStyle.Normal);
            UiKit.Stretch(entry.MarkerLabel.rectTransform);
            entry.MarkerLabel.text = entry.Act.DisplayName;
            RectTransform plateRect = plate.rectTransform;
            plateRect.anchorMin = plateRect.anchorMax = new Vector2(1f, 0.5f);
            plateRect.pivot = new Vector2(0f, 0.5f);
            plateRect.anchoredPosition = new Vector2(12f, 0f);
            plateRect.sizeDelta = new Vector2(GetNameWidth(entry.Act), 36f);

            var feedback = button.gameObject.AddComponent<MenuButtonFeedback>();
            button.transition = Selectable.Transition.None;
            feedback.hoverScale = 1.08f;
            feedback.hoverBrighten = 0f;
            feedback.pressDarken = 0f;
            feedback.respondToFocus = false;
            feedback.Hovered = playHover;
            feedback.Clicked = playClick;
            button.onClick.AddListener(() => Pick(index));
        }

        /// <summary>The act's button in the list above DEPLOY, which grows upwards.</summary>
        private void BuildTab(ActEntry entry, int index, int count)
        {
            float fromBottom = BottomEdge + DeployHeight + 2f * TabGap + (count - 1 - index) * (TabHeight + TabGap);
            Button button = CreateButton(tabs, "Act_" + entry.Act.actNumber, new Vector2(1f, 0f), ListEdge, fromBottom, ListWidth, TabHeight);
            button.GetComponent<Image>().color = TabEdge;

            entry.TabFace = UiKit.MakeImage(button.transform, "Face", Background, null, false);
            UiKit.Stretch(entry.TabFace.rectTransform);
            entry.TabFace.rectTransform.offsetMin = new Vector2(3f, 3f);
            entry.TabFace.rectTransform.offsetMax = new Vector2(-3f, -3f);

            Image lamp = UiKit.MakeImage(button.transform, "Lamp", entry.Colour, null, false);
            UiKit.PlaceTopLeft(lamp.rectTransform, 20f, (TabHeight - 18f) * 0.5f, 18f, 18f);

            entry.TabLabel = AddText(button.transform, "Label", 22, TextAnchor.MiddleLeft, TabText, FontStyle.Normal);
            UiKit.PlaceTopLeft(entry.TabLabel.rectTransform, 56f, 0f, 140f, TabHeight);
            entry.TabLabel.text = entry.Act.DisplayName;

            if (entry.State != ActState.Open)
            {
                Text tag = AddText(button.transform, "Tag", 14, TextAnchor.MiddleRight, entry.Colour, FontStyle.Normal);
                UiKit.PlaceTopLeft(tag.rectTransform, ListWidth - 140f, 0f, 120f, TabHeight);
                tag.text = entry.State == ActState.ComingSoon ? "SOON" : "LOCKED";
            }

            entry.Tab = UiKit.AttachFeedbackCore(button, AccentBright, 1.03f, playHover, playClick, false);
            button.onClick.AddListener(() => Pick(index));
        }

        // ─────────────────────────────────────────────────────
        //  Choosing and deploying
        // ─────────────────────────────────────────────────────

        /// <summary>Chooses an act and turns the globe to it (also when it was already chosen: the globe may have been spun away).</summary>
        private void Pick(int index)
        {
            ClearFocus();
            if (IsBusy || index < 0 || index >= entries.Count) return;
            Choose(index);
            Globe.Face(entries[index].Act.globePosition, false);
        }

        private void Choose(int index)
        {
            selected = index;
            for (int i = 0; i < entries.Count; i++)
            {
                ActEntry entry = entries[i];
                bool on = i == index;
                entry.MarkerBrackets.SetActive(on);
                entry.MarkerDot.enabled = on;
                entry.MarkerLabel.color = on ? Bright : TabText;
                entry.TabFace.color = on ? TabChosen : Background;
                entry.TabLabel.color = on ? Bright : TabText;
                Color edge = on ? OpenColour : TabEdge;
                entry.Tab.GetComponent<Image>().color = edge;
                entry.Tab.SetBaseColor(edge);
            }

            hud.SetTarget(Selected != null ? Selected.Act : null, Selected != null ? Selected.Colour : OpenColour);
            if (Selected == null) return;
            ActData act = Selected.Act;
            bool open = Selected.State == ActState.Open;
            titleText.text = act.DisplayName;
            string zone = open ? act.zoneName : Selected.State == ActState.ComingSoon ? "Coming soon" : ActCatalog.GetActUnlockRequirement(act);
            zoneText.text = zone ?? string.Empty;
            zoneText.color = open ? Bright : Selected.Colour;
            // The pixel font's letters are as wide as they are tall, so the size that fits follows from the letter count
            zoneText.fontSize = Mathf.Min(22, Mathf.FloorToInt(HeaderTextWidth / Mathf.Max(1, zoneText.text.Length)));

            Color face = open ? OpenColour : (Color)new Color32(0x00, 0x29, 0x10, 255);
            deployFace.color = face;
            deployFeedback.SetBaseColor(face);
            deployTop.color = open ? new Color32(0x8f, 0xf5, 0xad, 255) : new Color32(0x01, 0x3d, 0x17, 255);
            deployBottom.color = open ? new Color32(0x09, 0x99, 0x37, 255) : new Color32(0x01, 0x18, 0x0c, 255);
            deployLabel.color = open ? new Color32(0x07, 0x12, 0x0c, 255) : new Color32(0x93, 0xa9, 0x9c, 255);
        }

        private void Deploy()
        {
            ClearFocus();
            if (IsBusy || Selected == null) return;
            if (Selected.State != ActState.Open)
            {
                deployFeedback.Wobble();
                playDenied?.Invoke();
                return;
            }

            playClick?.Invoke();
            ActGlobeSounds.Play(SfxId.UiGlobeDive, 0.8f);
            opened = false;
            Globe.Dive(Selected.Act.globePosition);
        }

        // ─────────────────────────────────────────────────────
        //  Running
        // ─────────────────────────────────────────────────────

        /// <summary>Called every frame while the screen can be seen. <paramref name="acceptKeys"/> is off while something is open over it.</summary>
        public void Tick(float dt, bool acceptKeys)
        {
            if (Globe.Tick(dt)) PlaceMarkers();
            hud.Tick(dt);

            bool showControls = !Globe.IsDivingIn && Globe.DiveProgress < ControlsBackAt;
            controls.alpha = Mathf.MoveTowards(controls.alpha, showControls ? 1f : 0f, dt / ControlsFade);
            controls.interactable = !IsBusy;

            blinkTime += dt;
            hintText.text = Mathf.Repeat(blinkTime, 1f) < 0.5f ? "Choose act_" : "Choose act ";

            if (Globe.IsDivingIn && Globe.DiveProgress >= OpenAt && !opened)
            {
                opened = true;
                openAct(SelectedAct);
                return;
            }

            // Not on the frame it opened: the Enter that pressed PLAY would deploy as well
            if (acceptKeys && !IsBusy && Time.frameCount != shownFrame) ReadKeys();
        }

        private void PlaceMarkers()
        {
            foreach (ActEntry entry in entries)
            {
                Vector2 position = Globe.GetCanvasPosition(entry.Act.globePosition, out float depth);
                bool visible = depth > MarkerDepth && !IsBusy;
                if (entry.Marker.activeSelf != visible) entry.Marker.SetActive(visible);
                if (visible) ((RectTransform)entry.Marker.transform).anchoredPosition = position;
            }
        }

        private void ReadKeys()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null || entries.Count == 0) return;

            int target = -1;
            for (int i = 0; i < Mathf.Min(entries.Count, 9); i++)
            {
                if (keyboard[Key.Digit1 + i].wasPressedThisFrame || keyboard[Key.Numpad1 + i].wasPressedThisFrame) target = i;
            }
            if (keyboard.upArrowKey.wasPressedThisFrame || keyboard.leftArrowKey.wasPressedThisFrame) target = Mathf.Max(0, selected - 1);
            if (keyboard.downArrowKey.wasPressedThisFrame || keyboard.rightArrowKey.wasPressedThisFrame) target = Mathf.Min(entries.Count - 1, selected + 1);
            if (target >= 0)
            {
                if (target != selected) playClick?.Invoke();
                Pick(target);
            }
            else if (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame)
            {
                Deploy();
            }
        }

        /// <summary>No button keeps the keyboard focus here, or Enter would press it as well as DEPLOY.</summary>
        private static void ClearFocus()
        {
            if (EventSystem.current != null && !EventSystem.current.alreadySelecting) EventSystem.current.SetSelectedGameObject(null);
        }

        // ─────────────────────────────────────────────────────
        //  Small builders
        // ─────────────────────────────────────────────────────

        /// <summary>
        /// Places a rect by its distance from a corner of its parent (or the middle), with its pivot in its own middle so it
        /// grows evenly when hovered.
        /// </summary>
        private static void Place(RectTransform rect, Vector2 corner, float x, float y, float width, float height)
        {
            var inward = new Vector2(1f - 2f * corner.x, 1f - 2f * corner.y);
            rect.anchorMin = rect.anchorMax = corner;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(width, height);
            rect.anchoredPosition = new Vector2(inward.x * (x + width * 0.5f), inward.y * (y + height * 0.5f));
        }

        private static Button CreateButton(Transform parent, string name, Vector2 corner, float x, float y, float width, float height)
        {
            Image image = UiKit.MakeImage(parent, name, null, null, true);
            Place(image.rectTransform, corner, x, y, width, height);
            Button button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            return button;
        }

        private static Text AddText(Transform parent, string name, int size, TextAnchor alignment, Color colour, FontStyle style)
        {
            return UiKit.MakeText(parent, name, string.Empty, size, alignment, colour, style,
                HorizontalWrapMode.Overflow, VerticalWrapMode.Overflow, false);
        }

        private static Image AddCentred(Transform parent, string name, Sprite sprite, float size, Color colour)
        {
            Image image = UiKit.MakeImage(parent, name, colour, sprite, false);
            Place(image.rectTransform, new Vector2(0.5f, 0.5f), 0f, 0f, size, size);
            return image;
        }

        /// <summary>A bar along the top or bottom edge of a button.</summary>
        private static Image AddBar(Transform parent, string name, Vector2 corner, float height)
        {
            Image bar = UiKit.MakeImage(parent, name, null, null, false);
            RectTransform rect = bar.rectTransform;
            rect.anchorMin = corner;
            rect.anchorMax = new Vector2(1f, corner.y);
            rect.pivot = new Vector2(0.5f, corner.y);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(0f, height);
            return bar;
        }

        /// <summary>Four L-shaped corner brackets.</summary>
        private static void AddBrackets(RectTransform target, float length, float thickness, Color colour)
        {
            for (int i = 0; i < 4; i++)
            {
                var corner = new Vector2(i % 2, i / 2);
                AddBracketBar(target, corner, new Vector2(length, thickness), colour);
                AddBracketBar(target, corner, new Vector2(thickness, length), colour);
            }
        }

        private static void AddBracketBar(RectTransform parent, Vector2 corner, Vector2 size, Color colour)
        {
            RectTransform rect = UiKit.MakeImage(parent, "Bracket", colour, null, false).rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = corner;
            rect.sizeDelta = size;
            rect.anchoredPosition = Vector2.zero;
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
    }
}
