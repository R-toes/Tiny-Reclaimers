using UnityEngine;
using UnityEngine.UI;
using TrashTD.UI;
using static TrashTD.UI.UiKit;

namespace TrashTD.Audio
{
    // The machine the settings card is mounted in (team 2026-12-11: "add a machine border for the settings as well (not
    // fullscreen this time)"; redrawn 2026-12-17/18 "a bit more similar to the intel selection ... similar not the same"): its
    // own machine in the Intel picker's pixel-art style (the same steel, chamfered body, screws, wear, shading and grime), a
    // service hatch: hinged on the left, latched on the right, the card in a recessed screen, and a lip below with the power
    // lamp, a speaker grille, a DIP switch bank, trim screws, a warning mark and vents. Sprites from Resources/UI/SettingsConsole,
    // drawn by Tools/intel_console_art.py and shown at 4 canvas pixels per art pixel; settings_glass goes over the card's
    // corners so the square card reads as the screen. No text on it. It is added at runtime when the panel is wired, after the
    // layout came from code or from the baked prefab, so SettingsPanel.prefab needs no rebake. The housing, not the card, is
    // what pops in.
    public partial class AudioSettingsUI
    {
        private const string SettingsArtPath = "UI/SettingsConsole/";
        private const float HousingArtScale = 4f;                 // canvas pixels per art pixel
        // The layout in art pixels (python Tools/intel_console_art.py --layout)
        private const float HousingArtWidth = 272f, HousingArtHeight = 204f;
        private static readonly Rect HousingBody = Rect.MinMaxRect(10f, 2f, 259f, 197f);    // centred on screen
        private static readonly Vector2 HousingGlassAt = new Vector2(22f, 14f);              // the card's top-left

        private RectTransform housing;

        /// <summary>The housing when there is one, else the card: what scales in on Show.</summary>
        private RectTransform PopRoot => housing != null ? housing : card;

        /// <summary>Builds the housing round the card and moves the card into its screen.</summary>
        private void BuildMachineHousing()
        {
            if (card == null || housing != null) return;

            housing = UiKit.CreateRect(panel.transform, "SettingsMachine");
            // Pivot on the body's centre (the sprite also holds the hinges, the latch and the shadow), so it sits centred and
            // scales in about its middle
            housing.pivot = new Vector2(HousingBody.center.x / HousingArtWidth, 1f - HousingBody.center.y / HousingArtHeight);
            SetPosition(housing, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero,
                new Vector2(HousingArtWidth, HousingArtHeight) * HousingArtScale);

            PlaceHousingArt("Frame", LoadHousingSprite("settings_frame"), Vector2.zero).raycastTarget = true; // catches clicks

            // Dark glass behind the card (it is see-through), so the menu doesn't show through the screen
            Image glassBack = UiKit.CreateImage(housing, "GlassBack", new Color32(10, 11, 13, 255));
            PlaceTopLeft(glassBack.rectTransform, HousingGlassAt.x * HousingArtScale, HousingGlassAt.y * HousingArtScale, CardWidth, CardHeight);

            // The card goes into the screen; the glass is its edge now, so its own outline and outside brackets go
            RectTransform screen = UiKit.CreateRect(housing, "Screen");
            PlaceTopLeft(screen, HousingGlassAt.x * HousingArtScale, HousingGlassAt.y * HousingArtScale, CardWidth, CardHeight);
            card.SetParent(screen, false);
            card.pivot = new Vector2(0.5f, 0.5f);
            SetPosition(card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(CardWidth, CardHeight));
            Outline outline = card.GetComponent<Outline>();
            if (outline != null) outline.enabled = false;
            foreach (Transform child in card)
                if (child.name == "CornerBracket") child.gameObject.SetActive(false);

            PlaceHousingArt("GlassCorners", LoadHousingSprite("settings_glass"), HousingGlassAt);
        }

        private static Sprite LoadHousingSprite(string name)
        {
            Sprite sprite = Resources.Load<Sprite>(SettingsArtPath + name);
            if (sprite == null) Debug.LogError($"Missing settings housing sprite: Resources/{SettingsArtPath}{name}.png");
            return sprite;
        }

        /// <summary>A sprite at its art size, its top-left at <paramref name="at"/> art pixels from the housing's top-left.</summary>
        private Image PlaceHousingArt(string name, Sprite sprite, Vector2 at)
        {
            Image image = UiKit.CreateImage(housing, name, Color.white);
            image.sprite = sprite;
            Vector2 size = sprite != null ? sprite.rect.size : Vector2.zero;
            PlaceTopLeft(image.rectTransform, at.x * HousingArtScale, at.y * HousingArtScale,
                size.x * HousingArtScale, size.y * HousingArtScale);
            return image;
        }
    }
}
