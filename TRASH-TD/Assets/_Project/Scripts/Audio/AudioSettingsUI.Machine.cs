using UnityEngine;
using UnityEngine.UI;
using TrashTD.UI;
using static TrashTD.UI.MachineKit;
using static TrashTD.UI.UiKit;

namespace TrashTD.Audio
{
    // The machine the settings card is mounted in (team 2026-12-11: "add a machine border for the settings as well (not
    // fullscreen this time)"): a steel housing from MachineKit, the draft console's look, shared with the Intel monitor. It has
    // screws in its corners, the card set in an ink edge inside a recessed bevel, a lip below with a green power lamp, a speaker
    // grille and vents, and a rack ear with a handle slot on each side. No text on it. It is added at runtime when the panel is
    // wired, after the layout came from code or from the baked prefab (generated sprites can't be saved in a prefab), so
    // SettingsPanel.prefab needs no rebake. The housing, not the card, is what pops in.
    public partial class AudioSettingsUI
    {
        private const float HousingBorder = 28f;   // steel left, right and above the card
        private const float HousingLip = 52f;      // steel below it: lamp, grille, vents
        private const float HousingWidth = CardWidth + HousingBorder * 2f;               // 956
        private const float HousingHeight = CardHeight + HousingBorder + HousingLip;     // 700
        private const float EarWidth = 24f;
        private const float EarHeight = 200f;

        private RectTransform housing;

        /// <summary>The housing when there is one, else the card: what scales in on Show.</summary>
        private RectTransform PopRoot => housing != null ? housing : card;

        /// <summary>Builds the housing round the card and moves the card into its screen.</summary>
        private void BuildMachineHousing()
        {
            if (card == null || housing != null) return;

            Image face = SteelPlate(panel.transform, "SettingsMachine", 0f, 0f, HousingWidth, HousingHeight, Metal, MetalHi, MetalLo);
            housing = (RectTransform)face.transform.parent;
            housing.GetComponent<Image>().raycastTarget = true;
            housing.pivot = new Vector2(0.5f, 0.5f); // centred, and it scales in about its middle
            SetPosition(housing, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero,
                new Vector2(HousingWidth + 6f, HousingHeight + 6f));
            Transform plate = face.transform;

            foreach (float x in new[] { 7f, HousingWidth - 22f })
            {
                ConsoleScrew(plate, x, 7f);
                ConsoleScrew(plate, x, HousingHeight - 22f);
            }
            BuildRackEar(plate, -EarWidth - 6f);
            BuildRackEar(plate, HousingWidth + 6f);

            // The recessed bevel (dark above and left, light below and right) round the ink edge
            const float edge = 6f, bevel = 3f;
            float outer = HousingBorder - edge - bevel;
            float outerWidth = CardWidth + (edge + bevel) * 2f, outerHeight = CardHeight + (edge + bevel) * 2f;
            ConsoleBox(plate, "BevelTop", outer, outer, outerWidth, bevel, MetalLo);
            ConsoleBox(plate, "BevelLeft", outer, outer, bevel, outerHeight, MetalLo);
            ConsoleBox(plate, "BevelBottom", outer, outer + outerHeight - bevel, outerWidth, bevel, MetalHi);
            ConsoleBox(plate, "BevelRight", outer + outerWidth - bevel, outer, bevel, outerHeight, MetalHi);
            ConsoleShape(plate, "ScreenEdge", HousingBorder - edge, HousingBorder - edge, CardWidth + edge * 2f, CardHeight + edge * 2f, Ink);

            // The lip: power lamp and speaker grille on the left, vents on the right
            float lipMiddle = HousingBorder + CardHeight + edge + bevel + (HousingLip - edge - bevel) * 0.5f;
            CreateConsoleLamp(plate, 44f, lipMiddle, 12f).Set(LampGreen, true);
            for (int column = 0; column < 12; column++)
                for (int row = 0; row < 3; row++)
                    ConsoleBox(plate, "Hole", 68f + column * 7f, lipMiddle - 9f + row * 7f, 4f, 4f, Ink);
            for (int i = 0; i < 9; i++)
                ConsoleBox(plate, "Vent", HousingWidth - 150f + i * 13f, lipMiddle - 9f, 6f, 18f, Ink);

            // The card goes into the screen; the bezel is its edge now, so its own outline and outside brackets go
            RectTransform screen = UiKit.CreateRect(plate, "Screen");
            PlaceTopLeft(screen, HousingBorder, HousingBorder, CardWidth, CardHeight);
            card.SetParent(screen, false);
            card.pivot = new Vector2(0.5f, 0.5f);
            SetPosition(card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(CardWidth, CardHeight));
            Outline outline = card.GetComponent<Outline>();
            if (outline != null) outline.enabled = false;
            foreach (Transform child in card)
                if (child.name == "CornerBracket") child.gameObject.SetActive(false);
        }

        /// <summary>A steel ear on the housing's side, screwed on, with a handle slot.</summary>
        private static void BuildRackEar(Transform plate, float x)
        {
            Image ear = SteelPlate(plate, "RackEar", x, (HousingHeight - EarHeight) * 0.5f, EarWidth, EarHeight, Metal, MetalHi, MetalLo);
            float screwX = (EarWidth - 15f) * 0.5f;
            ConsoleScrew(ear.transform, screwX, 10f);
            ConsoleScrew(ear.transform, screwX, EarHeight - 25f);
            ConsoleShape(ear.transform, "Handle", (EarWidth - 10f) * 0.5f, 44f, 10f, EarHeight - 88f, Ink);
        }
    }
}
