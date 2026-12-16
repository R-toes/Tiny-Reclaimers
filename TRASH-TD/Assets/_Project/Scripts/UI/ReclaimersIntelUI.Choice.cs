using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TrashTD.Audio;
using static TrashTD.UI.UiKit;

namespace TrashTD.UI
{
    // The dossier picker: a rack-mount channel-dial console, a pop-up over the menu (team 2026-12-16: "a real machine", the
    // style of the game's other panels with a hint of pixel art, and only the names: OPERATORS, HOSTILES, LORE). The art is
    // pixel sprites in Resources/UI/IntelConsole, drawn by Tools/intel_console_art.py and shown at 4 canvas pixels per art
    // pixel; the game only writes the text over them. A selector knob with a lamp and a painted name for each file, two
    // arrow keys under it, a CRT that shows the selected file's name in its colour, a meter whose needle follows the knob,
    // an OPEN key with a lamp, and CLOSE on the top plate. Turning: the arrow keys, a click on a file's name or lamp,
    // Left / Right / A / D, or 1 / 2 / 3. Opening: OPEN, a click on the screen, Enter or Space. Nothing blinks: the screen
    // only goes blank for a moment as the channel changes.
    public partial class ReclaimersIntelUI
    {
        private const int DossierCount = 3;
        private const string ConsoleArtPath = "UI/IntelConsole/";
        private const float ArtScale = 4f;           // canvas pixels per art pixel
        private const float ChannelBlankSeconds = 0.08f;

        // The layout, in art pixels from the console sprite's top-left (python Tools/intel_console_art.py --layout)
        private const int ConsoleArtWidth = 360;
        private const int ConsoleArtHeight = 190;
        private static readonly RectInt NameplateBox = Box(44, 15, 174, 29);
        private static readonly RectInt CloseKeyBox = Box(270, 16, 311, 28);
        private static readonly RectInt OpenKeyBox = Box(249, 154, 311, 169);
        private static readonly RectInt LeftKeyBox = Box(54, 122, 83, 135);
        private static readonly RectInt RightKeyBox = Box(93, 122, 122, 135);
        private static readonly Vector2Int KnobAt = new Vector2Int(68, 71);
        private static readonly Vector2Int[] DialLampCentres = { new Vector2Int(61, 69), new Vector2Int(88, 56), new Vector2Int(115, 69) };
        private static readonly Vector2Int OpenLampCentre = new Vector2Int(238, 161);
        private static readonly Vector2Int GlassAt = new Vector2Int(162, 56);
        private const int GlassNameX = 10;           // the name's left edge, from the glass's left
        private const float GlassNameMiddle = 38.5f; // the name's middle, from the glass's top
        private static readonly Vector2Int NeedleAt = new Vector2Int(89, 155);
        private static readonly Vector2Int CableAt = new Vector2Int(269, 184);

        private static readonly string[] DossierKeys = { "operators", "hostiles", "lore" };
        private static readonly string[] DossierNames = { "OPERATORS", "HOSTILES", "LORE" };
        // The name on the screen, and its shadow (the glow's outer step)
        private static readonly Color[] ScreenNameColors = { Art(120, 255, 170), Art(255, 150, 140), Art(255, 224, 150) };
        private static readonly Color[] ScreenShadowColors = { Art(8, 34, 22), Art(36, 10, 13), Art(32, 23, 7) };
        private static readonly Color DialPaint = Art(198, 198, 188);
        private static readonly Color DialPaintDim = Art(112, 116, 114);
        private static readonly Color PlateInk = Art(40, 38, 30);
        private static readonly Color KeyInk = Art(30, 32, 36);

        private sealed class DossierArt
        {
            public Sprite Knob, Needle, Screen, LampOn, LampOff;
        }

        private readonly DossierArt[] dossierArt = new DossierArt[DossierCount];
        private readonly Image[] dialLamps = new Image[DossierCount];
        private readonly Text[] dialLabels = new Text[DossierCount];
        private Image consoleKnob;
        private Image consoleNeedle;
        private Image consoleScreen;
        private Image openLamp;
        private Text screenName;
        private Text screenNameShadow;
        private IntelConsoleKey leftKey;
        private IntelConsoleKey rightKey;
        private IntelConsoleKey openKey;
        private float channelBlank;
        private int hoveredPick = -1;
        private int choiceFocus = -1;
        private int lastDossier;

        private static RectInt Box(int x0, int y0, int x1, int y1) => new RectInt(x0, y0, x1 - x0 + 1, y1 - y0 + 1);
        private static Color Art(int r, int g, int b) => new Color32((byte)r, (byte)g, (byte)b, 255);

        private static Sprite LoadConsoleSprite(string name)
        {
            Sprite sprite = Resources.Load<Sprite>(ConsoleArtPath + name);
            if (sprite == null) Debug.LogError($"Missing Intel console sprite: Resources/{ConsoleArtPath}{name}.png");
            return sprite;
        }

        // ─────────────────────────────────────────────────────
        //  Building
        // ─────────────────────────────────────────────────────

        private void BuildChoiceCard()
        {
            for (int i = 0; i < DossierCount; i++)
            {
                string key = DossierKeys[i];
                dossierArt[i] = new DossierArt
                {
                    Knob = LoadConsoleSprite("knob_" + key),
                    Needle = LoadConsoleSprite("needle_" + key),
                    Screen = LoadConsoleSprite("screen_" + key),
                    LampOn = LoadConsoleSprite("lamp_" + key + "_on"),
                    LampOff = LoadConsoleSprite("lamp_" + key + "_off")
                };
            }

            choiceCard = CreateRect(panel.transform, "IntelChoiceCard");
            SetCentered(choiceCard, ConsoleArtWidth * ArtScale, ConsoleArtHeight * ArtScale);
            choiceGroup = choiceCard.gameObject.AddComponent<CanvasGroup>();
            Transform card = choiceCard;

            PlaceArt(card, "Cable", LoadConsoleSprite("console_cable"), CableAt.x, CableAt.y); // hangs out from behind
            PlaceArt(card, "Console", LoadConsoleSprite("console_base"), 0, 0).raycastTarget = true; // catches clicks

            PlaceText(card, "Nameplate", "RECLAIMERS' INTEL", 20, NameplateBox, PlateInk, TextAnchor.MiddleCenter);
            IntelConsoleKey close = CreateDialKey(card, "close", "CLOSE", 16, CloseKeyBox);
            close.Pressed = () => { PlaySfx(SfxId.UiBack); Close(); };

            // The selector: knob, a lamp and a painted name for each file, the arrow keys
            consoleKnob = PlaceArt(card, "Knob", dossierArt[0].Knob, KnobAt.x, KnobAt.y);
            for (int i = 0; i < DossierCount; i++)
            {
                int index = i;
                Vector2Int lamp = DialLampCentres[i];
                dialLamps[i] = PlaceArt(card, "Lamp_" + DossierKeys[i], dossierArt[i].LampOff, lamp.x - 1, lamp.y - 1);
                Text label = CreateText(card, DossierNames[i], 12, TextAnchor.MiddleCenter, DialPaintDim);
                label.name = "Label_" + DossierKeys[i];
                PlaceTopLeft(label.rectTransform, (lamp.x + 0.5f) * ArtScale - 80f, (lamp.y - 5.5f) * ArtScale - 12f, 160f, 24f);
                dialLabels[i] = label;
                // The name and its lamp turn the knob to that file
                Image hit = CreateImage(card, "Pick_" + DossierKeys[i], Color.clear);
                PlaceTopLeft(hit.rectTransform, (lamp.x - 13) * ArtScale, (lamp.y - 9) * ArtScale, 27f * ArtScale, 12f * ArtScale);
                AddClick(hit, () => TurnDialTo(index));
                AddHover(hit, over => HoverPick(index, over));
            }
            leftKey = CreateDialKey(card, "arrow", "<", 20, LeftKeyBox, "LeftKey");
            leftKey.Pressed = () => TurnDial(-1);
            rightKey = CreateDialKey(card, "arrow", ">", 20, RightKeyBox, "RightKey");
            rightKey.Pressed = () => TurnDial(1);

            // The screen: the glass (its glow sits behind the name) and the name with a hard shadow
            consoleScreen = PlaceArt(card, "Screen", dossierArt[0].Screen, GlassAt.x, GlassAt.y);
            AddClick(consoleScreen, PressOpen);
            AddHover(consoleScreen, over => // the screen opens too, so it lights OPEN
            {
                openKey.SetLit(over);
                if (over) PlaySfx(SfxId.UiHover);
            });
            screenNameShadow = CreateScreenName(consoleScreen.transform, "NameShadow", ArtScale);
            screenName = CreateScreenName(consoleScreen.transform, "Name", 0f);

            consoleNeedle = PlaceArt(card, "Needle", dossierArt[0].Needle, NeedleAt.x, NeedleAt.y);
            openLamp = PlaceArt(card, "OpenLamp", dossierArt[0].LampOn, OpenLampCentre.x - 1, OpenLampCentre.y - 1);
            openKey = CreateDialKey(card, "open", "OPEN", 18, OpenKeyBox);
            openKey.Pressed = PressOpen;
        }

        /// <summary>A sprite at its art size, its top-left at (x, y) art pixels.</summary>
        private static Image PlaceArt(Transform parent, string name, Sprite sprite, float x, float y)
        {
            Image image = CreateImage(parent, name, Color.white);
            image.sprite = sprite;
            Vector2 size = sprite != null ? sprite.rect.size : Vector2.zero;
            PlaceTopLeft(image.rectTransform, x * ArtScale, y * ArtScale, size.x * ArtScale, size.y * ArtScale);
            return image;
        }

        private static Text PlaceText(Transform parent, string name, string content, int size, RectInt box, Color color, TextAnchor anchor)
        {
            Text text = CreateText(parent, content, size, anchor, color);
            text.name = name;
            PlaceTopLeft(text.rectTransform, box.x * ArtScale, box.y * ArtScale, box.width * ArtScale, box.height * ArtScale);
            return text;
        }

        /// <summary>A key cap over its well; the label sits on the cap's face (all but its bottom two rows).</summary>
        private static IntelConsoleKey CreateDialKey(Transform parent, string art, string caption, int size, RectInt box, string name = null)
        {
            Sprite up = LoadConsoleSprite("key_" + art + "_up");
            Sprite hover = LoadConsoleSprite("key_" + art + "_hover");
            Sprite down = LoadConsoleSprite("key_" + art + "_down");
            Image cap = PlaceArt(parent, name ?? char.ToUpperInvariant(art[0]) + art.Substring(1) + "Key", up, box.x, box.y);
            Text label = CreateText(cap.transform, caption, size, TextAnchor.MiddleCenter, KeyInk);
            PlaceTopLeft(label.rectTransform, 0f, 0f, box.width * ArtScale, (box.height - 2) * ArtScale);
            IntelConsoleKey key = cap.gameObject.AddComponent<IntelConsoleKey>();
            Image ring = PlaceArt(cap.transform, "HoverRing", LoadConsoleSprite("key_" + art + "_ring"), -1, -1);
            key.Init(cap, up, hover, down, ring, label.rectTransform, ArtScale);
            key.Hovered = () => PlaySfx(SfxId.UiHover);
            return key;
        }

        private static Text CreateScreenName(Transform screen, string name, float offset)
        {
            Text text = CreateText(screen, string.Empty, 48, TextAnchor.MiddleLeft, Color.white);
            text.name = name;
            PlaceTopLeft(text.rectTransform, GlassNameX * ArtScale + offset, GlassNameMiddle * ArtScale - 32f + offset, 560f, 64f);
            return text;
        }

        private static void AddClick(Image target, UnityEngine.Events.UnityAction action)
        {
            target.raycastTarget = true;
            Button button = target.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(action);
        }

        private static void AddHover(Image target, Action<bool> over)
        {
            target.raycastTarget = true;
            EventTrigger trigger = target.gameObject.AddComponent<EventTrigger>();
            foreach ((EventTriggerType type, bool entered) in new[] { (EventTriggerType.PointerEnter, true), (EventTriggerType.PointerExit, false) })
            {
                var entry = new EventTrigger.Entry { eventID = type };
                entry.callback.AddListener(_ => over(entered));
                trigger.triggers.Add(entry);
            }
        }

        /// <summary>A file's name under the pointer lights in its file's colour (the selected one stays painted white).</summary>
        private void HoverPick(int index, bool over)
        {
            if (over) hoveredPick = index;
            else if (hoveredPick == index) hoveredPick = -1;
            if (over && index != choiceFocus) PlaySfx(SfxId.UiHover);
            for (int i = 0; i < DossierCount; i++) dialLabels[i].color = DialLabelColor(i);
        }

        private Color DialLabelColor(int index) =>
            index == choiceFocus ? DialPaint : index == hoveredPick ? ScreenNameColors[index] : DialPaintDim;

        // ─────────────────────────────────────────────────────
        //  Turning and opening
        // ─────────────────────────────────────────────────────

        /// <summary>One step left (-1) or right (+1); the knob stops at the ends.</summary>
        private void TurnDial(int step) => TurnDialTo(Mathf.Clamp(choiceFocus + step, 0, DossierCount - 1), true);

        private void TurnDialTo(int index) => TurnDialTo(index, false);

        private void TurnDialTo(int index, bool deniedAtEnd)
        {
            if (index == choiceFocus)
            {
                if (deniedAtEnd) PlaySfx(SfxId.UiDenied);
                return;
            }
            SetChoiceFocus(index);
        }

        /// <summary>The knob, needle, lamps, painted names and screen show file <paramref name="index"/>.</summary>
        private void SetChoiceFocus(int index, bool playSound = true)
        {
            index = Mathf.Clamp(index, 0, DossierCount - 1);
            bool changed = index != choiceFocus;
            choiceFocus = index;
            if (changed && playSound) PlaySfx(SfxId.UiClick);

            DossierArt art = dossierArt[index];
            consoleKnob.sprite = art.Knob;
            consoleNeedle.sprite = art.Needle;
            consoleScreen.sprite = art.Screen;
            openLamp.sprite = art.LampOn;
            for (int i = 0; i < DossierCount; i++)
            {
                dialLamps[i].sprite = i == index ? dossierArt[i].LampOn : dossierArt[i].LampOff;
                dialLabels[i].color = DialLabelColor(i);
            }
            screenName.text = screenNameShadow.text = DossierNames[index];
            screenName.color = ScreenNameColors[index];
            screenNameShadow.color = ScreenShadowColors[index];

            // A channel change blanks the name for a moment; showing the picker does not
            channelBlank = changed && playSound ? ChannelBlankSeconds : 0f;
            ShowScreenName(channelBlank <= 0f);
        }

        private void ShowScreenName(bool visible)
        {
            screenName.enabled = visible;
            screenNameShadow.enabled = visible;
        }

        private void PressOpen()
        {
            if (choiceFocus < 0 || IsZooming) return;
            PlaySfx(SfxId.UiConfirm);
            StartZoomIn(choiceFocus); // ReclaimersIntelUI.Zoom: into the screen, then the file
        }

        /// <summary>Opens dossier 0 (Operators), 1 (Hostiles: the Enemies files) or 2 (Lore); the picker shows it again on the way back.</summary>
        private void OpenDossier(int index)
        {
            lastDossier = index;
            if (index == 2) ShowLore();
            else ShowGallery(index == 0 ? Dossier.Operators : Dossier.Enemies);
        }

        /// <summary>The keyboard on the picker: the arrows and A / D press the arrow keys, 1 / 2 / 3 turn the knob, Enter and Space press OPEN.</summary>
        private void HandleChoiceKeyboard(Keyboard keyboard)
        {
            Key[] dossierKeys = { Key.Digit1, Key.Digit2, Key.Digit3 };
            for (int i = 0; i < dossierKeys.Length; i++)
            {
                if (!keyboard[dossierKeys[i]].wasPressedThisFrame) continue;
                TurnDialTo(i);
                return;
            }
            if (keyboard.leftArrowKey.wasPressedThisFrame || keyboard.aKey.wasPressedThisFrame) leftKey.Tap();
            else if (keyboard.rightArrowKey.wasPressedThisFrame || keyboard.dKey.wasPressedThisFrame) rightKey.Tap();
            else if (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame)
                openKey.Tap();
        }

        /// <summary>Brings the name back after a channel change.</summary>
        private void AnimateChoice(float dt)
        {
            if (channelBlank <= 0f) return;
            channelBlank -= dt;
            if (channelBlank <= 0f) ShowScreenName(true);
        }
    }
}
