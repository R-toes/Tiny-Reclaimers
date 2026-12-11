using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TrashTD.Audio;
using static TrashTD.UI.UiKit;

namespace TrashTD.UI
{
    // The dossier picker as a console in the draft screen's style (team 2026-12-11: small, nothing flashy, "a real machine with
    // it as the interface", "in that same style" as the game's other machine panels, then "only keep whats important"; see
    // CardDraftOverlayUI.Console): a steel plate with an ink outline, bevels and screws, a dark title sign, a CLOSE key, and
    // three monitor bays. Each bay has a steel header plate with the dossier's name and a lamp (amber standby, green selected),
    // a screen in its dossier's colour showing Coalesce, Toxic Rusher or the archive folder, a readout with its count and an
    // OPEN key (ConsoleKey: the cap sinks when pressed). The selected bay gets a green frame and its unit plays its frames.
    // Lights follow the console's rule (green go, amber waiting); nothing blinks. No hints or descriptions: 1 / 2 / 3, the
    // arrows and Enter work without being spelled out.
    public partial class ReclaimersIntelUI
    {
        private const int DossierCount = 3;
        private const float ConsoleWidth = 1320f;
        private const float ConsoleHeight = 560f;
        private const float BayTop = 134f;
        private const float BayWidth = 392f;
        private const float BayHeight = 376f;
        private const float BayGap = 24f;
        private const float MonitorWidth = 340f;
        private const float MonitorHeight = 220f;
        private const float MonitorFloorY = 26f;
        private const float MonitorSpriteMax = 176f;

        // The draft console's steel and lamps (CardDraftOverlayUI); computed, since other partial files' statics have no fixed order
        private static Color Metal => new Color(0.17f, 0.20f, 0.26f, 1f);
        private static Color MetalHi => new Color(0.30f, 0.35f, 0.43f, 1f);
        private static Color MetalLo => new Color(0.07f, 0.085f, 0.115f, 1f);
        private static Color Ink => new Color(0.035f, 0.035f, 0.05f, 1f);
        private static Color SignFace => new Color(0.055f, 0.07f, 0.10f, 1f);
        private static Color PlateValue => new Color(0.95f, 0.95f, 0.98f, 1f);
        private static Color LampGreen => new Color(0.30f, 0.95f, 0.58f, 1f);
        private static Color LampAmber => new Color(0.98f, 0.72f, 0.16f, 1f);
        private static Color ScrewHead => new Color(0.50f, 0.58f, 0.68f, 1f);
        private static Color KeyGrey => new Color(0.40f, 0.43f, 0.50f, 1f);
        private static Color HazardYellow => new Color(0.98f, 0.80f, 0.18f, 1f);

        /// <summary>An indicator light: a lens in a dark socket, with a halo and a shine while lit.</summary>
        private sealed class ConsoleLamp
        {
            public Image Halo;
            public Image Lens;
            public Image Shine;

            public void Set(Color color, bool lit)
            {
                Halo.enabled = lit;
                Halo.color = new Color(color.r, color.g, color.b, 0.55f);
                Shine.enabled = lit;
                Shine.color = Color.Lerp(color, Color.white, 0.75f);
                Lens.color = lit ? color : Color.Lerp(color, Color.black, 0.78f);
            }
        }

        private sealed class DossierBay
        {
            public GameObject Selection; // the green frame round the selected bay
            public ConsoleLamp Lamp;
            public Image Cover;
            public Image ScreenGlow;
            public Text Count;
            public Color Accent;
            public IntelEntry Entry;     // null: the lore folder
            public int FrameIndex;
            public float FrameTimer;
        }

        private readonly DossierBay[] dossierBays = new DossierBay[DossierCount];
        private int choiceFocus = -1;
        private int lastDossier;
        private Sprite loreCoverSprite;

        /// <summary>A dossier's screen: accent, bright (the readout) and the glass.</summary>
        private static (Color accent, Color bright, Color glass) ScreenColors(int index) => index switch
        {
            0 => (Rgb(0x2ED173), Rgb(0x52FFA3), new Color(0.025f, 0.065f, 0.055f, 1f)),
            1 => (Rgb(0xF2545C), Rgb(0xFF8C80), new Color(0.075f, 0.025f, 0.03f, 1f)),
            _ => (AmberColor, LoreBright, new Color(0.07f, 0.05f, 0.02f, 1f))
        };

        // ─────────────────────────────────────────────────────
        //  Building
        // ─────────────────────────────────────────────────────

        private void BuildChoiceCard()
        {
            Image body = SteelPlate(panel.transform, "IntelChoiceCard", 0f, 0f, ConsoleWidth, ConsoleHeight, Metal, MetalHi, MetalLo);
            choiceCard = (RectTransform)body.transform.parent;
            choiceCard.GetComponent<Image>().raycastTarget = true; // the console catches clicks, so they don't close it
            SetCentered(choiceCard, ConsoleWidth + 6f, ConsoleHeight + 6f);
            Transform face = body.transform;
            foreach (float x in new[] { 10f, ConsoleWidth - 25f })
            {
                ConsoleScrew(face, x, 10f);
                ConsoleScrew(face, x, ConsoleHeight - 25f);
            }

            Image sign = SteelPlate(face, "TitleSign", 44f, 24f, 500f, 60f, SignFace, MetalHi, MetalLo);
            foreach (float x in new[] { 8f, 477f })
            {
                ConsoleScrew(sign.transform, x, 8f);
                ConsoleScrew(sign.transform, x, 37f);
            }
            PlateText(sign.transform, "RECLAIMERS' INTEL", 24, 34f, 0f, 420f, 60f, PlateValue, TextAnchor.MiddleLeft);

            Button close = CreateConsoleKey(face, "CloseButton", "CLOSE", ConsoleWidth - 44f - 150f, 28f, 150f, 44f, KeyGrey, PlateValue, 14);
            close.onClick.AddListener(Close);
            AttachKeyFeedback(close, SfxId.UiBack);

            // A groove under the top row
            ConsoleBox(face, "Groove", 20f, 106f, ConsoleWidth - 40f, 4f, MetalLo);
            ConsoleBox(face, "GrooveLight", 20f, 110f, ConsoleWidth - 40f, 2f, MetalHi);

            string[] titles = { "OPERATORS", "ENEMIES", "LORE" };
            string[] counts = { "SQUAD ON FILE", "HOSTILES IDENTIFIED", "FILES DECLASSIFIED" };
            float left = (ConsoleWidth - DossierCount * BayWidth - (DossierCount - 1) * BayGap) * 0.5f;
            for (int i = 0; i < DossierCount; i++)
                dossierBays[i] = CreateDossierBay(face, i, left + i * (BayWidth + BayGap), titles[i], counts[i]);

            // Hazard stripes along the bottom edge
            ConsoleBox(face, "StripeEdge", 40f, ConsoleHeight - 34f, ConsoleWidth - 80f, 14f, Ink);
            Image stripes = ConsoleBox(face, "HazardStripes", 40f, ConsoleHeight - 32f, ConsoleWidth - 80f, 10f, HazardYellow);
            stripes.sprite = HazardStripeSprite();
            stripes.type = Image.Type.Tiled;
        }

        private DossierBay CreateDossierBay(Transform face, int index, float x, string title, string countLabel)
        {
            (Color accent, Color bright, Color glass) = ScreenColors(index);
            var bay = new DossierBay { Accent = accent };

            // The selected bay's frame, outside the bezel
            var selection = new GameObject("Selection_" + title, typeof(RectTransform));
            selection.transform.SetParent(face, false);
            PlaceTopLeft((RectTransform)selection.transform, x - 9f, BayTop - 9f, BayWidth + 18f, BayHeight + 18f);
            Image frame = CreateFrame(selection.transform, LampGreen);
            frame.pixelsPerUnitMultiplier = 1f; // 3 px
            bay.Selection = selection;

            Image bezel = SteelPlate(face, "Bay_" + title, x, BayTop, BayWidth, BayHeight, Metal, MetalHi, MetalLo);
            Transform plate = bezel.transform;
            Image hit = plate.parent.GetComponent<Image>();
            hit.raycastTarget = true;
            Button bayButton = hit.gameObject.AddComponent<Button>();
            bayButton.transition = Selectable.Transition.None;
            bayButton.navigation = new Navigation { mode = Navigation.Mode.None };
            bayButton.onClick.AddListener(() => OpenFromClick(index));
            AddHoverAction(hit.gameObject, () => SetChoiceFocus(index));
            foreach (float sx in new[] { 7f, BayWidth - 22f })
            {
                ConsoleScrew(plate, sx, 7f);
                ConsoleScrew(plate, sx, BayHeight - 22f);
            }

            // Header plate across the top edge: the dossier's name and its lamp
            Image header = SteelPlate(plate, "Header", 40f, -12f, BayWidth - 80f, 30f, Metal, MetalHi, MetalLo);
            PlateText(header.transform, title, 12, 14f, 0f, 200f, 30f, PlateValue, TextAnchor.MiddleLeft);
            bay.Lamp = CreateConsoleLamp(header.transform, BayWidth - 80f - 22f, 15f, 14f);

            // The monitor
            ConsoleShape(plate, "ScreenEdge", 20f, 30f, MonitorWidth + 12f, MonitorHeight + 12f, Ink);
            Image screen = ConsoleShape(plate, "Screen", 26f, 36f, MonitorWidth, MonitorHeight, glass);
            screen.gameObject.AddComponent<RectMask2D>();
            bay.ScreenGlow = ConsoleBox(screen.transform, "ScreenGlow", -40f, -60f, MonitorWidth + 80f, MonitorHeight + 120f, Faded(accent, 0.12f));
            bay.ScreenGlow.sprite = RadialGlowSprite();
            Image floor = ConsoleBox(screen.transform, "FloorLine", (MonitorWidth - 200f) * 0.5f, MonitorHeight - MonitorFloorY, 200f, 2f,
                Faded(accent, 0.35f));
            floor.raycastTarget = false;
            bay.Cover = CreateImage(screen.transform, "Cover", Color.white);
            bay.Cover.raycastTarget = false;
            bay.Cover.preserveAspect = true;
            RectTransform cover = bay.Cover.rectTransform;
            cover.anchorMin = cover.anchorMax = new Vector2(0.5f, 0f);
            cover.pivot = new Vector2(0.5f, 0f);
            cover.anchoredPosition = new Vector2(0f, MonitorFloorY);
            Image lines = ConsoleBox(screen.transform, "Scanlines", 0f, 0f, MonitorWidth, MonitorHeight, new Color(0f, 0f, 0f, 0.28f));
            lines.sprite = ScreenLineSprite();
            lines.type = Image.Type.Tiled;

            // Readout: the count on a small screen
            ConsoleShape(plate, "ReadoutEdge", 20f, 280f, 180f, 72f, Ink);
            Image readout = ConsoleShape(plate, "Readout", 24f, 284f, 172f, 64f, glass);
            bay.Count = PlateText(readout.transform, string.Empty, 16, 12f, 10f, 150f, 22f, bright, TextAnchor.MiddleLeft);
            PlateText(readout.transform, countLabel, 8, 12f, 40f, 150f, 12f, Faded(accent, 0.8f), TextAnchor.MiddleLeft);

            Button open = CreateConsoleKey(plate, "OpenButton", "OPEN", 228f, 288f, 136f, 44f, KeyGrey, PlateValue, 14);
            open.onClick.AddListener(() => OpenFromClick(index));
            AttachKeyFeedback(open, SfxId.UiConfirm).Clicked = null; // OpenFromClick plays the sound
            return bay;
        }

        // ── Console parts (as CardDraftOverlayUI.Console builds them) ──

        private static Image ConsoleBox(Transform parent, string objectName, float x, float y, float width, float height, Color color)
        {
            Image image = CreateImage(parent, objectName, color);
            image.raycastTarget = false;
            PlaceTopLeft(image.rectTransform, x, y, width, height);
            return image;
        }

        /// <summary>A box with stepped, cut-off corners.</summary>
        private static Image ConsoleShape(Transform parent, string objectName, float x, float y, float width, float height, Color color)
        {
            Image image = ConsoleBox(parent, objectName, x, y, width, height, color);
            image.sprite = SteppedPlateSprite();
            image.type = Image.Type.Sliced;
            return image;
        }

        /// <summary>A bevelled steel plate in a 3 px ink outline. Returns its face, for children placed from its corner.</summary>
        private static Image SteelPlate(Transform parent, string objectName, float x, float y, float width, float height,
            Color face, Color highlight, Color shadow)
        {
            Image edge = ConsoleShape(parent, objectName, x - 3f, y - 3f, width + 6f, height + 6f, Ink);
            Image plate = ConsoleShape(edge.transform, "Face", 3f, 3f, width, height, face);
            ConsoleBox(plate.transform, "Top", 8f, 0f, width - 16f, 3f, highlight);
            ConsoleBox(plate.transform, "Left", 0f, 8f, 3f, height - 16f, highlight);
            ConsoleBox(plate.transform, "Bottom", 8f, height - 3f, width - 16f, 3f, shadow);
            ConsoleBox(plate.transform, "Right", width - 3f, 8f, 3f, height - 16f, shadow);
            return plate;
        }

        private static void ConsoleScrew(Transform parent, float x, float y)
        {
            Image head = ConsoleBox(parent, "Screw", x, y, 15f, 15f, ScrewHead);
            head.sprite = ScrewHeadSprite();
            ConsoleBox(head.transform, "Slot", 0f, 0f, 15f, 15f, Ink).sprite = ScrewSlotSprite();
        }

        private static ConsoleLamp CreateConsoleLamp(Transform parent, float centreX, float centreY, float size)
        {
            var lamp = new ConsoleLamp();
            lamp.Halo = ConsoleBox(parent, "Halo", centreX - size * 2f, centreY - size * 2f, size * 4f, size * 4f, Color.clear);
            lamp.Halo.sprite = RadialGlowSprite();
            float half = size * 0.5f;
            ConsoleShape(parent, "Socket", centreX - half - 3f, centreY - half - 3f, size + 6f, size + 6f, Ink);
            lamp.Lens = ConsoleBox(parent, "Lens", centreX - half, centreY - half, size, size, Color.black);
            lamp.Shine = ConsoleBox(parent, "Shine", centreX - half + 3f, centreY - half + 2f, size * 0.3f, size * 0.22f, Color.white);
            return lamp;
        }

        private static Text PlateText(Transform parent, string content, int size, float x, float y, float width, float height,
            Color color, TextAnchor anchor)
        {
            Text text = CreateText(parent, content, size, anchor, color);
            text.raycastTarget = false;
            PlaceTopLeft(text.rectTransform, x, y, width, height);
            return text;
        }

        /// <summary>A push button: a dark well, the cap's side wall and its face, which <see cref="ConsoleKey"/> sinks when pressed.</summary>
        private static Button CreateConsoleKey(Transform parent, string objectName, string caption, float x, float y,
            float width, float height, Color color, Color ink, int fontSize)
        {
            Image well = ConsoleShape(parent, objectName, x - 8f, y - 8f, width + 16f, height + 22f, Ink);
            well.raycastTarget = true;
            Button button = well.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };

            RectTransform cap = CreateRect(well.transform, "Cap");
            PlaceTopLeft(cap, 8f, 8f, width, height);
            Image side = ConsoleShape(cap, "Side", 0f, 10f, width, height, color);
            Image face = ConsoleShape(cap, "Face", 0f, 0f, width, height, color);
            Image topLight = ConsoleBox(face.transform, "TopLight", 10f, 4f, width - 20f, 4f, color);
            ConsoleBox(face.transform, "BottomShade", 10f, height - 8f, width - 20f, 4f, new Color(0f, 0f, 0f, 0.2f));
            Text label = PlateText(face.transform, caption, fontSize, 10f, 8f, width - 20f, height - 16f, ink, TextAnchor.MiddleCenter);

            well.gameObject.AddComponent<ConsoleKey>().Bind(button, face.rectTransform, face, side, topLight, label, color, ink);
            return button;
        }

        /// <summary>Hover glow and sounds only: the cap does the moving, so the well neither grows nor darkens.</summary>
        private static MenuButtonFeedback AttachKeyFeedback(Button button, SfxId sound)
        {
            MenuButtonFeedback feedback = AttachFeedback(button, sound, Color.white);
            feedback.hoverScale = 1f;
            feedback.pressScale = 1f;
            feedback.hoverBrighten = 0f;
            feedback.pressDarken = 0f;
            return feedback;
        }

        private static void AddHoverAction(GameObject target, Action action)
        {
            EventTrigger trigger = target.AddComponent<EventTrigger>();
            var entry = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            entry.callback.AddListener(_ => action());
            trigger.triggers.Add(entry);
        }

        // ─────────────────────────────────────────────────────
        //  Showing
        // ─────────────────────────────────────────────────────

        /// <summary>The counts and the screens, from the files as they stand now (run on every ShowChoice).</summary>
        private void RefreshChoiceCards()
        {
            int identified = 0;
            foreach (IntelEntry entry in enemyEntries) if (!entry.Locked) identified++;
            int declassified = 0;
            foreach (LoreItem item in loreItems) if (!item.Locked) declassified++;

            dossierBays[0].Count.text = operatorEntries.Count + " / " + operatorEntries.Count;
            dossierBays[1].Count.text = identified + " / " + enemyEntries.Count;
            dossierBays[2].Count.text = declassified + " / " + loreItems.Count;

            SetBayCover(dossierBays[0], FindCoverEntry(operatorEntries, "Coalesce"));
            // Toxic Rusher is the dossier's artwork, not a file: shown in full, met or not
            SetBayCover(dossierBays[1], FindCoverEntry(enemyEntries, "Toxic Rusher"));
            SetPixelSprite(dossierBays[2].Cover, loreCoverSprite, MonitorSpriteMax);
        }

        private static IntelEntry FindCoverEntry(List<IntelEntry> entries, string unitName)
        {
            IntelEntry named = entries.Find(entry => entry.Frames.Length > 0 &&
                string.Equals(entry.Name, unitName, StringComparison.OrdinalIgnoreCase));
            return named ?? entries.Find(entry => entry.Frames.Length > 0);
        }

        private static void SetBayCover(DossierBay bay, IntelEntry entry)
        {
            bay.Entry = entry;
            bay.FrameIndex = 0;
            bay.FrameTimer = 0f;
            ShowBayFrame(bay);
        }

        private static void ShowBayFrame(DossierBay bay)
        {
            if (bay.Entry == null) return;
            SetPixelSprite(bay.Cover, bay.Entry.Frames[bay.FrameIndex % bay.Entry.Frames.Length], MonitorSpriteMax,
                GetIntelSpriteReferenceWidth(bay.Entry));
        }

        private void SetChoiceFocus(int index, bool playSound = true)
        {
            bool changed = index != choiceFocus;
            choiceFocus = index;
            if (changed && playSound && index >= 0) PlaySfx(SfxId.UiHover);
            for (int i = 0; i < DossierCount; i++) ShowBayState(dossierBays[i], i == index);
        }

        /// <summary>Selected (green lamp, frame, screen up, unit playing) or standby (amber lamp, screen down on its first frame).</summary>
        private static void ShowBayState(DossierBay bay, bool selected)
        {
            Color lamp = selected ? LampGreen : LampAmber;
            bay.Lamp.Set(lamp, true);
            bay.Selection.SetActive(selected);
            bay.ScreenGlow.color = Faded(bay.Accent, selected ? 0.2f : 0.08f);
            bay.Cover.color = selected ? Color.white : new Color(0.6f, 0.6f, 0.6f, 1f);
            if (selected || bay.FrameIndex == 0) return;
            bay.FrameIndex = 0;
            ShowBayFrame(bay);
        }

        private void OpenFromClick(int index)
        {
            PlaySfx(SfxId.UiConfirm);
            OpenDossier(index);
        }

        /// <summary>Opens dossier 0 (Operators), 1 (Enemies) or 2 (Lore); the picker selects it again on the way back.</summary>
        private void OpenDossier(int index)
        {
            lastDossier = index;
            if (index == 2) ShowLore();
            else ShowGallery(index == 0 ? Dossier.Operators : Dossier.Enemies);
        }

        /// <summary>The selected bay's unit playing its frames.</summary>
        private void AnimateChoice(float dt)
        {
            if (choiceCard == null || !choiceCard.gameObject.activeSelf || choiceFocus < 0) return;
            DossierBay bay = dossierBays[choiceFocus];
            if (bay.Entry == null || bay.Entry.Frames.Length < 2) return;
            float duration = Mathf.Max(0.04f, bay.Entry.FrameDuration);
            bay.FrameTimer += dt;
            if (bay.FrameTimer < duration) return;
            bay.FrameTimer %= duration;
            bay.FrameIndex = (bay.FrameIndex + 1) % bay.Entry.Frames.Length;
            ShowBayFrame(bay);
        }
    }
}
