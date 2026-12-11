using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TrashTD.Audio;
using TrashTD.Data;
using static TrashTD.UI.UiKit;

namespace TrashTD.UI
{
    // A file's data in the inspection screen: chips, tiers (operator rarity, enemy difficulty), stats, facts, the range
    // preview and the skill text for the picked tier.
    public partial class ReclaimersIntelUI
    {
        private void BuildChips(IntelEntry entry)
        {
            ClearChildren(chipRow);
            float x = 0f;
            if (entry.Operator != null)
            {
                OperatorData op = entry.Operator;
                x = AddChip(x, PositionLabel(op.position), Tinted(Tint.Body));
                x = AddChip(x, DamageLabel(op.damageType), DamageColor(op.damageType));
                int low = (int)op.baseRarity, high = (int)TopRarity(op);
                AddChip(x, low == high ? StarsLabel(low) : low + "-" + StarsLabel(high), NotesAmber);
            }
            else
            {
                EnemyData enemy = entry.Enemy;
                // The badge already reads AIR for flyers, so movement only shows when it adds something
                string movement = enemy.movementType == EnemyMovementType.Air ? "AIR" : "GROUND";
                if (movement != ArchetypeLabel(enemy.archetype)) x = AddChip(x, movement, Tinted(Tint.Body));
                x = AddChip(x, DamageLabel(enemy.damageType), DamageColor(enemy.damageType));
                if (enemy.isUnblockable) x = AddChip(x, "UNBLOCKABLE", NotesAmber);
                bool sighted = GetSightings(enemy).Count > 0;
                AddChip(x, sighted ? "ACTIVE THREAT" : "UNCONFIRMED", sighted ? Tinted(Tint.Bright) : Tinted(Tint.Label));
            }
        }

        private float AddChip(float x, string label, Color color)
        {
            const int fontSize = 9;
            float width = label.Length * fontSize + 24f;
            RectTransform chip = CreateRect(chipRow, "Chip_" + label);
            PlaceTopLeft(chip, x, 0f, width, 28f);
            CreateFrame(chip, new Color(color.r, color.g, color.b, 0.6f));
            Text text = CreateText(chip, label, fontSize, TextAnchor.MiddleCenter, color);
            text.raycastTarget = false;
            SetStretch(text.rectTransform);
            return x + width + 8f;
        }

        private int CurrentRarity(OperatorData op) => Mathf.Min((int)op.baseRarity + tierIndex, (int)OperatorRarity.Star5);

        /// <summary>Operators: BASE / UPG I / UPG II up to their top rarity. Enemies: EASY / NORMAL / HARD, kept while browsing.</summary>
        private void ConfigureTiers(IntelEntry entry)
        {
            if (entry.Operator != null)
            {
                OperatorData op = entry.Operator;
                tierCount = (int)TopRarity(op) - (int)op.baseRarity + 1;
                for (int i = 0; i < tierSlots.Length; i++)
                {
                    tierSlots[i].Button.gameObject.SetActive(i < tierCount);
                    tierSlots[i].Label.text = StarsLabel((int)op.baseRarity + i);
                }
                skillTiers = SplitSkillTiers(op.skillDescription);
                SetTier(0, false);
            }
            else
            {
                tierCount = DifficultyLabels.Length;
                foreach (TierSlot button in difficultyButtons) button.Button.gameObject.SetActive(true);
                SetTier(Mathf.Clamp(enemyDifficulty, 0, tierCount - 1), false);
            }
        }

        private void SetTier(int index) => SetTier(index, false); // clicks: the button already plays its sound

        private void SetTier(int index, bool playSound)
        {
            if (selectedIndex < 0 || selectedIndex >= filtered.Count) return;
            IntelEntry entry = filtered[selectedIndex];
            if (entry.Locked || index < 0 || index >= tierCount) return;

            tierIndex = index;
            if (entry.Enemy != null) enemyDifficulty = index;
            TierSlot[] slots = entry.Operator != null ? tierSlots : difficultyButtons;
            for (int i = 0; i < slots.Length; i++) ShowSlotPicked(slots[i], i == index);
            if (playSound) PlaySfx(SfxId.UiClick);

            RefreshStats(entry);
            UpdateRange(entry);
            ShowSkill(entry);
            ShowBay(entry); // the stars under the unit
        }

        private void RefreshStats(IntelEntry entry)
        {
            int[] values;
            int[] max;
            if (entry.Operator != null)
            {
                OperatorData op = entry.Operator;
                var rarity = (OperatorRarity)CurrentRarity(op);
                values = new[] { op.GetScaledHP(rarity), op.GetScaledATK(rarity), op.GetScaledDEF(rarity), op.GetScaledRES(rarity) };
                max = operatorStatMax;
                readoutTier.text = "AT " + StarsLabel((int)rarity);

                LayoutFacts(3);
                SetFact(0, "BLOCK", op.blockCount.ToString());
                SetFact(1, "ATK INTERVAL", FormatSeconds(op.attackInterval));
                SetFact(2, "REDEPLOY", FormatWaves(TrashTD.Systems.OperatorManager.GetRetreatCooldownRounds(op.operatorClass)));
            }
            else
            {
                EnemyData enemy = entry.Enemy;
                int level = tierIndex + 1;
                values = new[] { enemy.GetScaledHP(level), enemy.GetScaledATK(level), enemy.GetScaledDEF(level), enemy.baseRES };
                max = enemyStatMax;

                LayoutFacts(4);
                SetFact(0, "SPEED", enemy.moveSpeed.ToString("0.##"));
                SetFact(1, "ATK INTERVAL", FormatSeconds(enemy.attackInterval));
                SetFact(2, "BLOCK WT", enemy.isUnblockable ? "-" : enemy.blockWeight.ToString());
                SetFact(3, "LIFE COST", enemy.lifePointCost.ToString());
            }

            for (int i = 0; i < statCells.Length; i++)
            {
                float ratio = max[i] > 0 ? Mathf.Clamp01((float)values[i] / max[i]) : 0f;
                ShowStat(i, values[i].ToString(), values[i] > 0 ? Mathf.Max(1, Mathf.RoundToInt(ratio * StatSegments)) : 0);
            }
        }

        /// <summary>A stat's number over its bar, <paramref name="lit"/> of the 20 segments lit.</summary>
        private void ShowStat(int index, string value, int lit)
        {
            StatCell cell = statCells[index];
            cell.Value.text = value;
            cell.Value.color = value == UnknownText ? Tinted(Tint.Label) : Tinted(Tint.Bright);
            for (int s = 0; s < StatSegments; s++)
                cell.Segments[s].color = s < lit ? Tinted(Tint.Accent) : Tinted(Tint.Accent, 0.14f);
        }

        private void SetFact(int index, string label, string value)
        {
            factTiles[index].Label.text = label;
            factTiles[index].Value.text = value;
        }

        private void ShowSkill(IntelEntry entry)
        {
            if (entry.Operator != null)
            {
                skillTitle.text = TierTitle(tierIndex, CurrentRarity(entry.Operator));
                string text = skillTiers[Mathf.Clamp(tierIndex, 0, skillTiers.Length - 1)];
                abilityText.text = !string.IsNullOrEmpty(text) ? text : tierIndex == 0 ? "No skill on record." : "No change at this rank.";
            }
            else
            {
                skillTitle.text = "ABILITY";
                string ability = entry.Enemy.abilityDescription;
                abilityText.text = string.IsNullOrWhiteSpace(ability) ? "No special abilities on record." : ability.Trim();
            }
            skillScroll.verticalNormalizedPosition = 1f;
        }

        // ─────────────────────────────────────────────────────
        //  Range preview
        // ─────────────────────────────────────────────────────

        private static readonly Color RangeDimColor = new Color(1f, 1f, 1f, 0.08f);
        private Vector2 legendCursor;

        /// <summary>The star at which an operator's range grows (0: it doesn't).</summary>
        private static int RangeUpgradeStar(string operatorName) => operatorName switch
        {
            "Mechonk" => 2,
            "Lockburn" => 3,
            "Mossmo" => 5,
            "Progeny" => 3,
            "Oquloct" => 4,
            "Basurocket" => 4,
            "Thornchin" => 3,
            _ => 0
        };

        private static Vector2Int[] UpgradedRange(OperatorData op, OperatorRarity rarity) => op.operatorName switch
        {
            "Mechonk" => TrashTD.Operators.MechonkOperator.GetRangePatternForRarity(op, rarity),
            "Lockburn" => TrashTD.Operators.LockburnOperator.GetRangePatternForRarity(op, rarity),
            "Mossmo" => TrashTD.Operators.MossmoOperator.GetRangePatternForRarity(op, rarity),
            "Progeny" => TrashTD.Operators.ProgenyOperator.GetRangePatternForRarity(op, rarity),
            "Oquloct" => TrashTD.Operators.OquloctOperator.GetRangePatternForRarity(op, rarity),
            "Basurocket" => TrashTD.Operators.BasurocketOperator.GetRangePatternForRarity(op, rarity),
            "Thornchin" => TrashTD.Operators.ThornchinOperator.GetRangePatternForRarity(op, rarity),
            _ => null
        };

        /// <summary>The shape the range has at the current tier, for the readout.</summary>
        private static string RangeShape(string operatorName, bool upgraded, bool upgradedTwice)
        {
            if (upgradedTwice) return "SURROUNDING";
            if (!upgraded) return "FACING RIGHT";
            return operatorName switch
            {
                "Mossmo" => "SURROUNDING",
                "Progeny" => "CROSS",
                "Oquloct" => "CONE",
                "Thornchin" => "ADJACENT",
                _ => "FACING RIGHT"
            };
        }

        private static void AddCells(HashSet<Vector2Int> target, Vector2Int[] cells, params HashSet<Vector2Int>[] taken)
        {
            if (cells == null) return;
            foreach (Vector2Int cell in cells)
            {
                if (cell == Vector2Int.zero) continue;
                bool used = false;
                foreach (HashSet<Vector2Int> set in taken) used |= set.Contains(cell);
                if (!used) target.Add(cell);
            }
        }

        /// <summary>
        /// The range at the current tier: the unit's tile, its attack tiles, the tiles an upgrade adds (lit from that
        /// upgrade's star, dim before it, so the growth shows) and talent tiles; a readout and a legend under it.
        /// </summary>
        private void UpdateRange(IntelEntry entry)
        {
            ClearChildren(rangeGrid);
            ClearChildren(rangeLegend);
            legendCursor = Vector2.zero;

            var hitCells = new HashSet<Vector2Int>();
            var upgradeCells = new HashSet<Vector2Int>();
            var upgrade2Cells = new HashSet<Vector2Int>();
            var talentCells = new HashSet<Vector2Int>();
            bool upgraded = false, upgradedTwice = false;
            Color selfColor;
            Color hitColor;
            Sprite selfIcon = null;

            if (entry.Operator != null)
            {
                OperatorData op = entry.Operator;
                int rarity = CurrentRarity(op);
                AddCells(hitCells, op.rangePattern);
                int upgradeStar = RangeUpgradeStar(op.operatorName);
                if (upgradeStar > 0) AddCells(upgradeCells, UpgradedRange(op, (OperatorRarity)upgradeStar), hitCells);
                int upgrade2Star = op.operatorName == "Thornchin" ? 4 : 0; // 2nd upgrade: the 4 diagonal corners
                if (upgrade2Star > 0) AddCells(upgrade2Cells, UpgradedRange(op, (OperatorRarity)upgrade2Star), hitCells, upgradeCells);
                AddCells(talentCells, op.GetTalentRangePattern(), hitCells, upgradeCells, upgrade2Cells);
                upgraded = upgradeStar > 0 && rarity >= upgradeStar;
                upgradedTwice = upgrade2Star > 0 && rarity >= upgrade2Star;

                selfColor = RangeSelfColor;
                hitColor = RangeHitColor;
                selfIcon = GameplayHUDUI.GetClassIconSprite(op.operatorClass);
                bool hitsSelf = op.rangePattern != null && Array.IndexOf(op.rangePattern, Vector2Int.zero) >= 0;
                int lit = hitCells.Count + (upgraded ? upgradeCells.Count : 0) + (upgradedTwice ? upgrade2Cells.Count : 0);
                rangeReadout.text = lit == 0 ? (hitsSelf ? "OWN TILE" : "NO ATTACK")
                    : lit + (lit == 1 ? " TILE, " : " TILES, ") + RangeShape(op.operatorName, upgraded, upgradedTwice);

                AddLegend(selfColor, "SELF");
                if (hitCells.Count > 0) AddLegend(hitColor, op.operatorClass == OperatorClass.Medic ? "HEAL" : "HIT");
                if (upgradeCells.Count > 0) AddLegend(RangeUpgradeColor, UpgradeLegend(op, upgradeStar));
                if (upgrade2Cells.Count > 0) AddLegend(RangeUpgrade2Color, UpgradeLegend(op, upgrade2Star));
                if (talentCells.Count > 0) AddLegend(RangeTalentColor, "TALENT");
            }
            else
            {
                EnemyData enemy = entry.Enemy;
                // Casters and plain flyers (Acid Flyer) shoot with EnemyBase's default ranged reach.
                bool plainFlyer = enemy.enemyPrefab != null &&
                    enemy.enemyPrefab.GetComponent<TrashTD.Enemies.FlyerEnemy>() is TrashTD.Enemies.FlyerEnemy flyer &&
                    !(flyer is TrashTD.Enemies.AirCombatEnemy);
                float reach = enemy.attackRange > 0 ? enemy.attackRange
                    : enemy.archetype == EnemyArchetype.Caster || plainFlyer ? 2.5f : 0f;
                if (reach > 0f)
                {
                    int r = Mathf.CeilToInt(reach);
                    for (int x = -r; x <= r; x++)
                        for (int y = -r; y <= r; y++)
                            if ((x != 0 || y != 0) && x * x + y * y <= reach * reach) hitCells.Add(new Vector2Int(x, y));
                    rangeReadout.text = "RANGED, " + reach.ToString("0.#") + " TILES";
                }
                else if (enemy.rangePattern != null && enemy.rangePattern.Length > 0)
                {
                    foreach (Vector2Int cell in enemy.rangePattern) hitCells.Add(cell);
                    rangeReadout.text = "LEAP, 3 TILES AHEAD";
                }
                else if (enemy.frontAreaAttackTiles > 0)
                {
                    for (int x = 1; x <= enemy.frontAreaAttackTiles; x++) hitCells.Add(new Vector2Int(x, 0));
                    rangeReadout.text = enemy.frontAreaAttackTiles + " TILES AHEAD";
                }
                else
                {
                    rangeReadout.text = enemy.movementType == EnemyMovementType.Air ? "MELEE, FROM THE AIR" : "MELEE, HITS ITS BLOCKER";
                }

                selfColor = EnemySelfColor;
                hitColor = AmberColor;
                AddLegend(selfColor, "SELF");
                AddLegend(hitColor, "ATTACK");
            }

            int minX = 0, maxX = 0, minY = 0, maxY = 0;
            foreach (HashSet<Vector2Int> set in new[] { hitCells, upgradeCells, upgrade2Cells, talentCells })
                foreach (Vector2Int cell in set) Expand(cell, ref minX, ref maxX, ref minY, ref maxY);

            // Pad small patterns to at least 3x3 so the unit's own tile has context around it.
            while (maxX - minX + 1 < 3) { if (-minX <= maxX) minX--; else maxX++; }
            while (maxY - minY + 1 < 3) { if (-minY <= maxY) minY--; else maxY++; }

            int cols = maxX - minX + 1;
            int rows = maxY - minY + 1;
            Vector2 area = rangeGrid.sizeDelta;
            const float gap = 4f;
            float tileSize = Mathf.Floor(Mathf.Min(36f, (area.x - gap * (cols - 1)) / cols, (area.y - gap * (rows - 1)) / rows));
            float step = tileSize + gap;
            Color dimUpgrade = new Color(RangeUpgradeColor.r, RangeUpgradeColor.g, RangeUpgradeColor.b, 0.16f);
            Color dimUpgrade2 = new Color(RangeUpgrade2Color.r, RangeUpgrade2Color.g, RangeUpgrade2Color.b, 0.16f);

            for (int gy = minY; gy <= maxY; gy++)
            {
                for (int gx = minX; gx <= maxX; gx++)
                {
                    var cell = new Vector2Int(gx, gy);
                    bool isSelf = cell == Vector2Int.zero;
                    Color color = isSelf ? selfColor
                        : upgradeCells.Contains(cell) ? (upgraded ? RangeUpgradeColor : dimUpgrade)
                        : upgrade2Cells.Contains(cell) ? (upgradedTwice ? RangeUpgrade2Color : dimUpgrade2)
                        : hitCells.Contains(cell) ? hitColor
                        : talentCells.Contains(cell) ? RangeTalentColor
                        : RangeDimColor;
                    var position = new Vector2(
                        Mathf.Round((gx - minX - (cols - 1) * 0.5f) * step),
                        Mathf.Round((gy - minY - (rows - 1) * 0.5f) * step));
                    CreateRangeTile(position, tileSize, color, isSelf ? selfIcon : null);
                }
            }
        }

        /// <summary>The tier an upgrade's star falls on (UPG I / UPG II), or the star itself when it's outside the tiers.</summary>
        private static string UpgradeLegend(OperatorData op, int star)
        {
            int offset = star - (int)op.baseRarity;
            return offset == 1 ? "UPG I" : offset == 2 ? "UPG II" : StarsLabel(star);
        }

        private static void Expand(Vector2Int cell, ref int minX, ref int maxX, ref int minY, ref int maxY)
        {
            minX = Mathf.Min(minX, cell.x);
            maxX = Mathf.Max(maxX, cell.x);
            minY = Mathf.Min(minY, cell.y);
            maxY = Mathf.Max(maxY, cell.y);
        }

        private void CreateRangeTile(Vector2 position, float size, Color color, Sprite icon)
        {
            Image tile = CreateImage(rangeGrid, "RangeTile", color);
            tile.raycastTarget = false;
            RectTransform rect = tile.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(size, size);
            rect.anchoredPosition = position;
            if (icon == null) return;

            Image iconImage = CreateImage(rect, "Icon", Color.white);
            iconImage.sprite = icon;
            iconImage.preserveAspect = true;
            iconImage.raycastTarget = false;
            SetStretch(iconImage.rectTransform);
            float inset = Mathf.Min(4f, size * 0.15f);
            iconImage.rectTransform.offsetMin = new Vector2(inset, inset);
            iconImage.rectTransform.offsetMax = new Vector2(-inset, -inset);
        }

        /// <summary>A swatch and its name, wrapping onto a new row when the range box's width runs out.</summary>
        private void AddLegend(Color color, string label)
        {
            const float fontSize = 7f;
            float width = 10f + 6f + label.Length * fontSize;
            if (legendCursor.x > 0f && legendCursor.x + width > RangeBoxWidth) legendCursor = new Vector2(0f, legendCursor.y + 18f);

            Image swatch = CreateImage(rangeLegend, "Swatch", color);
            swatch.raycastTarget = false;
            PlaceTopLeft(swatch.rectTransform, legendCursor.x, legendCursor.y + 2f, 10f, 10f);
            Text text = CreateText(rangeLegend, label, (int)fontSize, TextAnchor.MiddleLeft, Tinted(Tint.Label));
            text.raycastTarget = false;
            PlaceTopLeft(text.rectTransform, legendCursor.x + 16f, legendCursor.y, label.Length * fontSize + 4f, 14f);
            legendCursor.x += width + 12f;
        }

        // ─────────────────────────────────────────────────────
        //  Labels
        // ─────────────────────────────────────────────────────

        private static string ArchetypeLabel(EnemyArchetype archetype) =>
            archetype == EnemyArchetype.Flyer ? "AIR" : archetype.ToString().ToUpperInvariant();

        private static string PositionLabel(OperatorPosition position) => position switch
        {
            OperatorPosition.Melee => "MELEE",
            OperatorPosition.Ranged => "RANGED",
            _ => "ANY TILE"
        };

        private static string DamageLabel(DamageType type) => type switch
        {
            DamageType.Arts => "ARTS",
            DamageType.True => "TRUE DMG",
            _ => "PHYSICAL"
        };

        private static Color DamageColor(DamageType type) => type switch
        {
            DamageType.Arts => new Color(0.72f, 0.48f, 1f, 1f),
            DamageType.True => new Color(1f, 0.95f, 0.6f, 1f),
            _ => new Color(1f, 0.72f, 0.45f, 1f)
        };

        private static string FormatSeconds(float seconds) => seconds.ToString("0.##") + "S";

        private static string FormatWaves(int waves) => waves <= 0 ? "NONE" : waves == 1 ? "1 WAVE" : waves + " WAVES";

        // ─────────────────────────────────────────────────────
        //  Widgets
        // ─────────────────────────────────────────────────────

        /// <summary>A dark square with a faint pixel grid, a floor line and corner brackets, holding a pixel-scaled sprite.</summary>
        private static void CreateSpriteStage(RectTransform parent, float x, float y, float size, Color accent, bool hostile,
            out Image background, out Image sprite, out Image floor)
        {
            background = CreateImage(parent, "SpriteStage", hostile ? new Color(0.03f, 0.012f, 0.014f, 1f) : StageColor);
            PlaceTopLeft(background.rectTransform, x, y, size, size);

            Image grid = CreateImage(background.rectTransform, "Grid", new Color(accent.r, accent.g, accent.b, 0.08f));
            grid.sprite = GetGridSprite();
            grid.type = Image.Type.Tiled;
            grid.pixelsPerUnitMultiplier = 0.25f;
            SetStretch(grid.rectTransform);

            floor = CreateImage(background.rectTransform, "Floor", new Color(accent.r, accent.g, accent.b, 0.8f));
            PlaceTopLeft(floor.rectTransform, 0f, size - 4f, size, 4f);
            Image glow = CreateImage(background.rectTransform, "FloorGlow", new Color(accent.r, accent.g, accent.b, 0.08f));
            PlaceTopLeft(glow.rectTransform, 0f, size * 0.62f, size, size * 0.38f - 4f);

            AddCornerBrackets(background.rectTransform, 18f, 3f, new Color(accent.r, accent.g, accent.b, 0.9f), 4f);

            sprite = CreateImage(background.rectTransform, "Sprite", Color.white);
            sprite.rectTransform.anchorMin = sprite.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            sprite.rectTransform.anchoredPosition = Vector2.zero;
            sprite.preserveAspect = true;
        }

        /// <summary>Shows a sprite at the largest whole-number scale that fits <paramref name="maxSize"/> (pixel art stays crisp).</summary>
        private static float GetIntelSpriteReferenceWidth(IntelEntry entry)
        {
            return entry.Operator != null && entry.Operator.operatorName == "Echosquire" ? 32f : 0f;
        }

        private static void SetPixelSprite(Image image, Sprite sprite, float maxSize, float referenceWidth = 0f)
        {
            if (image == null) return;
            image.sprite = sprite;
            image.enabled = sprite != null;
            if (sprite == null) return;

            Vector2 pixels = sprite.rect.size;
            float sizingWidth = referenceWidth > 0f ? referenceWidth : pixels.x;
            float sizingDimension = Mathf.Max(sizingWidth, pixels.y);
            float scale = Mathf.Max(1f, Mathf.Floor(maxSize / sizingDimension));
            if (sizingDimension > maxSize) scale = maxSize / sizingDimension;
            image.rectTransform.sizeDelta = pixels * scale;
        }

        private static void UsePointFilter(Sprite[] frames)
        {
            if (frames == null) return;
            foreach (Sprite frame in frames)
            {
                if (frame != null && frame.texture != null) frame.texture.filterMode = FilterMode.Point;
            }
        }
    }
}
