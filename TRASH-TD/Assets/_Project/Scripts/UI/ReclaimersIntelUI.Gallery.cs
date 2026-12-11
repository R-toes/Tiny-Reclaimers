using UnityEngine;
using UnityEngine.UI;
using TrashTD.Data;
using static TrashTD.UI.UiKit;

namespace TrashTD.UI
{
    // Showing a unit in the inspection screen: selecting it from the roster, the locked file of an enemy not met yet, and
    // the empty screen.
    public partial class ReclaimersIntelUI
    {
        private void SelectEntry(int index)
        {
            if (index < 0 || index >= filtered.Count) return;
            selectedIndex = index;
            HighlightTile(index);

            IntelEntry entry = filtered[index];
            playingFrames = entry.Frames;
            playingFrameDuration = Mathf.Max(0.04f, entry.FrameDuration);
            frameIndex = 0;
            frameTimer = 0f;
            SetPixelSprite(stageSprite, playingFrames.Length > 0 ? playingFrames[0] : null, StageSpriteSize(),
                GetIntelSpriteReferenceWidth(entry));
            SetSilhouette(stageSprite, entry.Locked);
            PlaceSpriteGlow();

            ShowIdentity(entry);
            ShowNotes(entry);
            if (entry.Locked) ShowLockedData(entry);
            else ConfigureTiers(entry); // sets the tier, which shows the stats, range, skill and the bay's words
        }

        /// <summary>An enemy the player hasn't met: "???" for every number, no range, no ability, no difficulty to pick.</summary>
        private void ShowLockedData(IntelEntry entry)
        {
            tierCount = 0;
            foreach (TierSlot button in difficultyButtons) button.Button.gameObject.SetActive(false);
            for (int i = 0; i < statCells.Length; i++) ShowStat(i, UnknownText, 0);
            LayoutFacts(4);
            string[] factLabels = { "SPEED", "ATK INTERVAL", "BLOCK WT", "LIFE COST" };
            for (int i = 0; i < factLabels.Length; i++) SetFact(i, factLabels[i], "?");

            ClearChildren(rangeGrid);
            ClearChildren(rangeLegend);
            rangeReadout.text = "NO DATA";
            skillTitle.text = "ABILITY";
            abilityText.text = UnknownText;
            ShowBay(entry);
        }

        private void AnimateScrambledNames(float dt)
        {
            if (scrambled.Count == 0) return;
            scrambleTimer += dt;
            if (scrambleTimer < ScrambleInterval) return;
            scrambleTimer = 0f;

            foreach ((Text text, string template) item in scrambled)
            {
                if (item.text != null) item.text.text = Scramble(item.template);
            }
        }

        /// <summary>Same length and spacing as the name, with every letter or digit replaced by a random letter.</summary>
        private static string Scramble(string template)
        {
            var chars = template.ToCharArray();
            for (int i = 0; i < chars.Length; i++)
            {
                if (char.IsLetterOrDigit(chars[i])) chars[i] = ScrambleGlyphs[UnityEngine.Random.Range(0, ScrambleGlyphs.Length)];
            }
            return new string(chars);
        }

        /// <summary>Draws the sprite as a flat silhouette (only its outline shows), or normally again.</summary>
        private void SetSilhouette(Image image, bool on)
        {
            if (image == null) return;
            Material material = on ? GetSilhouetteMaterial() : null;
            image.material = material;
            image.color = !on ? Color.white : material != null ? SilhouetteColor : SilhouetteFallbackColor;
        }

        private Material GetSilhouetteMaterial()
        {
            if (silhouetteMaterial != null || silhouetteShaderMissing) return silhouetteMaterial;

            Shader shader = Resources.Load<Shader>(SilhouetteShaderPath);
            if (shader == null)
            {
                silhouetteShaderMissing = true;
                Debug.LogWarning($"[Intel] Silhouette shader missing at Resources/{SilhouetteShaderPath}; locked enemies use a dark tint instead.");
                return null;
            }

            silhouetteMaterial = new Material(shader) { name = "Intel Silhouette" };
            return silhouetteMaterial;
        }

        private void ShowEmptyDetail()
        {
            selectedIndex = -1;
            playingFrames = null;
            SetPixelSprite(stageSprite, null, 0f);
            PlaceSpriteGlow();
            ShowIdentity(null);
            ShowNotes(null);
            tierCount = 0;
            foreach (TierSlot slot in tierSlots) slot.Button.gameObject.SetActive(false);
            foreach (TierSlot button in difficultyButtons) button.Button.gameObject.SetActive(false);
            readoutTier.text = string.Empty;
            for (int i = 0; i < statCells.Length; i++) ShowStat(i, "-", 0);
            for (int i = 0; i < factTiles.Length; i++) SetFact(i, string.Empty, "-");
            ClearChildren(rangeGrid);
            ClearChildren(rangeLegend);
            rangeReadout.text = string.Empty;
            skillTitle.text = string.Empty;
            abilityText.text = string.Empty;
            ShowBay(null);
        }

        private void AnimateDetailSprite(float dt)
        {
            if (playingFrames == null || playingFrames.Length < 2 || !galleryCard.gameObject.activeSelf) return;

            frameTimer += dt;
            if (frameTimer < playingFrameDuration) return;
            int elapsed = Mathf.FloorToInt(frameTimer / playingFrameDuration);
            frameTimer %= playingFrameDuration;
            frameIndex = (frameIndex + elapsed) % playingFrames.Length;
            stageSprite.sprite = playingFrames[frameIndex];
        }
    }
}
