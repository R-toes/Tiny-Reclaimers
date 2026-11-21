using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TrashTD.Combat;
using TrashTD.Data;
using TrashTD.Enemies;
using static TrashTD.UI.UiKit;

namespace TrashTD.UI
{
    /// <summary>The title skirmish's enemies, shots and effects.</summary>
    public sealed partial class TitleSkirmish
    {
        // ─────────────────────────────────────────────────────
        //  Enemies
        // ─────────────────────────────────────────────────────

        private void UpdateSpawning(float dt)
        {
            if (kinds.Count == 0) return;

            spawnTimer -= dt;
            if (spawnTimer > 0f) return;

            spawnTimer = Random.Range(1.8f, 3.4f);
            if (phase == SquadPhase.FadingOut) return;

            // Either edge, unless that side is already crowded
            int side = Random.value < 0.5f ? -1 : 1;
            if (CountFoes(side) >= MaxFoesPerSide) side = -side;
            if (CountFoes(side) >= MaxFoesPerSide) return;

            EnemyKind kind = kinds[Random.Range(0, kinds.Count)];
            Vector2 frameSize = kind.frames[0].rect.size;
            float visualHeight = frameSize.y * kind.visualScale;
            float pixelScale = Mathf.Max(1f, Mathf.Floor(Mathf.Min(EnemyPixelScale, MaxEnemyHeight / visualHeight)));
            Vector2 size = frameSize * (pixelScale * kind.visualScale);
            int count = kind.hits >= 7 ? 1 : Random.Range(1, kind.flying ? 3 : 4);
            float spacing = size.x * 1.1f + Random.Range(10f, 40f);

            for (int i = 0; i < count; i++)
            {
                Foe foe = GetFreeFoe();
                if (foe == null) return;

                foe.kind = kind;
                foe.active = true;
                foe.dying = false;
                foe.engaged = false;
                foe.engagedTime = 0f;
                foe.dyingAge = 0f;
                foe.age = 0f;
                foe.phase = Random.Range(0f, 10f);
                foe.flash = 0f;
                foe.knock = 0f;
                foe.hp = kind.hits;
                foe.size = size;
                foe.side = side;
                foe.d = -size.x * 0.5f - i * spacing;
                foe.x = foe.side < 0 ? foe.d : ViewSize().x - foe.d;
                if (side < 0) SpawnedFromLeft++; else SpawnedFromRight++;

                foe.image.sprite = kind.frames[0];
                foe.image.color = Color.white;
                foe.rt.sizeDelta = size;
                // The art faces right; the ones coming in from the right edge are mirrored
                foe.rt.localScale = new Vector3(side > 0 ? -1f : 1f, 1f, 1f);
                foe.shadow.sizeDelta = new Vector2(size.x * (kind.flying ? 0.45f : 0.7f), 6f);
                foe.shadowImage.color = new Color(0f, 0f, 0f, kind.flying ? 0.22f : 0.4f);

                foe.rt.gameObject.SetActive(true);
                foe.shadow.gameObject.SetActive(true);
                foe.rt.anchoredPosition = new Vector2(foe.x, -999f);
            }
        }

        private Foe GetFreeFoe()
        {
            int active = 0;
            foreach (Foe foe in foes)
            {
                if (!foe.active) return foe;
                active++;
            }

            if (active >= MaxFoesPerSide * 2 + 4) return null;

            Image shadow = CreateImage(shadowLayer, "FoeShadow", Color.black);
            shadow.rectTransform.anchorMin = shadow.rectTransform.anchorMax = Vector2.zero;
            shadow.rectTransform.pivot = new Vector2(0.5f, 0.5f);

            Image image = CreateImage(foeLayer, "Foe", Color.white);
            image.rectTransform.anchorMin = image.rectTransform.anchorMax = Vector2.zero;
            image.rectTransform.pivot = new Vector2(0.5f, 0f);

            var created = new Foe { rt = image.rectTransform, image = image, shadow = shadow.rectTransform, shadowImage = shadow };
            foes.Add(created);
            return created;
        }

        private readonly List<Foe> groundOrder = new List<Foe>();

        private static int ByDistanceDescending(Foe a, Foe b) => b.d.CompareTo(a.d);

        private void UpdateFoes(float dt)
        {
            Vector2 view = ViewSize();

            foreach (Foe foe in foes)
            {
                if (!foe.active) continue;

                foe.age += dt;
                foe.flash = Mathf.Max(0f, foe.flash - dt);
                foe.knock = Mathf.Max(0f, foe.knock - 70f * dt);

                if (foe.dying)
                {
                    foe.dyingAge += dt;
                    if (foe.crumble != null)
                    {
                        // Pixel disintegration, like an operator's death: the dots fall away, the shadow fades out
                        crumbling = foe;
                        emitCrumbPixel ??= EmitCrumbPixel;
                        bool running = foe.crumble.Advance(dt, emitCrumbPixel);
                        crumbling = null;
                        foe.image.color = new Color(1f, 1f, 1f, foeAlpha);
                        foe.shadowImage.color = new Color(0f, 0f, 0f, (foe.kind.flying ? 0.22f : 0.4f) * (1f - Mathf.Clamp01(foe.dyingAge / TitleSkirmishCrumble.Seconds)) * foeAlpha);
                        if (!running) Deactivate(foe);
                        continue;
                    }

                    float fade = 1f - Mathf.Clamp01(foe.dyingAge / DefeatFadeSeconds);
                    foe.image.color = new Color(1f, 1f, 1f, fade * foeAlpha);
                    foe.shadowImage.color = new Color(0f, 0f, 0f, 0.4f * fade * foeAlpha);
                    if (foe.dyingAge >= DefeatFadeSeconds) Deactivate(foe);
                    continue;
                }

                // Flyers go over the line to the far edge
                if (foe.kind.flying) MoveFoe(foe, dt, view, float.PositiveInfinity, float.PositiveInfinity);
            }

            // Ground enemies stop at their end of the line, and queue up behind each other
            for (int side = -1; side <= 1; side += 2)
            {
                groundOrder.Clear();
                foreach (Foe foe in foes)
                {
                    if (foe.active && !foe.dying && !foe.kind.flying && foe.side == side) groundOrder.Add(foe);
                }
                if (groundOrder.Count == 0) continue;

                groundOrder.Sort(ByDistanceDescending);
                Fighter end = EndOfLine(side);
                Foe ahead = null;
                foreach (Foe foe in groundOrder)
                {
                    float lineLimit = float.PositiveInfinity;
                    if (end != null)
                    {
                        float stop = end.x + side * end.size.x * 0.3f;
                        float edge = side < 0 ? stop : view.x - stop;
                        lineLimit = edge - foe.size.x * 0.5f;
                    }

                    float limit = lineLimit;
                    if (ahead != null) limit = Mathf.Min(limit, ahead.d - ahead.size.x * 0.5f - foe.size.x * 0.5f - 6f);

                    MoveFoe(foe, dt, view, limit, lineLimit);
                    ahead = foe;
                }
            }
        }

        /// <summary>Walks one enemy, holding it at <paramref name="limit"/>; reaching the line itself starts a stand-off.</summary>
        private void MoveFoe(Foe foe, float dt, Vector2 view, float limit, float lineLimit)
        {
            EnemyKind kind = foe.kind;

            if (foe.d >= limit)
            {
                foe.d = limit;
                if (foe.d >= lineLimit - 0.5f)
                {
                    foe.engaged = true;
                    foe.engagedTime += dt;
                    if (foe.engagedTime >= EngageTimeout)
                    {
                        Defeat(foe);
                        return;
                    }
                }
            }
            else
            {
                foe.d += kind.speed * dt;
                if (foe.d > limit) foe.d = limit;
            }

            foe.x = foe.side < 0 ? foe.d : view.x - foe.d;

            Sprite[] frames = kind.frames;
            foe.image.sprite = frames[Mathf.FloorToInt(foe.age * kind.frameRate + foe.phase) % frames.Length];
            foe.image.color = foe.flash > 0f ? new Color(1f, 0.5f, 0.5f, foeAlpha) : new Color(1f, 1f, 1f, foeAlpha);
            foe.shadowImage.color = new Color(0f, 0f, 0f, (kind.flying ? 0.22f : 0.4f) * foeAlpha);

            float shownX = Mathf.Round(foe.x + foe.side * foe.knock);
            float y = kind.flying ? AirHeight + Mathf.Sin(foe.age * 3f + foe.phase) * 6f : GroundY;
            foe.rt.anchoredPosition = new Vector2(shownX, Mathf.Round(y));
            foe.shadow.anchoredPosition = new Vector2(shownX, floorHeight + 3f);

            if (foe.d - foe.size.x * 0.5f > view.x + 20f) Deactivate(foe);
        }

        private static void Deactivate(Foe foe)
        {
            DisposeCrumble(foe);
            foe.active = false;
            foe.rt.gameObject.SetActive(false);
            foe.shadow.gameObject.SetActive(false);
        }

        private Vector2 FoeCenter(Foe foe)
        {
            float y = foe.kind.flying ? AirHeight + foe.size.y * 0.4f : GroundY + foe.size.y * 0.5f;
            return new Vector2(foe.x + foe.side * foe.knock, y);
        }

        /// <summary>
        /// The enemy this operator would hit now: the nearest one in front of it (the way it faces) that it can reach.
        /// A front-liner only takes one that has reached the line; a ranged operator reaches as far as its class does.
        /// The operator in the very middle faces whichever way the nearest enemy is, and turns that way.
        /// </summary>
        private Foe FindTarget(Fighter f, bool contactOnly)
        {
            float range = TitleSkirmishRules.GetRange(f.operatorClass);
            Vector2 view = ViewSize();
            int fixedSide = SideOfSlot(f.slot, f.slotCount);

            Foe best = null;
            float bestDistance = float.MaxValue;
            foreach (Foe foe in foes)
            {
                if (!foe.active || foe.dying) continue;
                if (foe.x < -foe.size.x * 0.25f || foe.x > view.x + foe.size.x * 0.25f) continue;
                if (contactOnly && !foe.engaged) continue;

                float offset = foe.x - f.x;
                if (fixedSide != 0 && offset * fixedSide <= 0f) continue;   // behind this operator
                float distance = Mathf.Abs(offset);
                if (!contactOnly && distance > range) continue;

                if (distance < bestDistance)
                {
                    best = foe;
                    bestDistance = distance;
                }
            }

            if (best != null && fixedSide == 0 && !f.attacking) f.facingRight = best.x > f.x;
            return best;
        }

        private void Damage(Foe foe, int amount)
        {
            if (foe == null || foe.dying) return;

            foe.hp -= amount;
            foe.flash = HitFlashSeconds;
            foe.knock = 7f;
            SpawnEffect(new[] { CombatFxArt.Flash5() }, FoeCenter(foe), 5f, Color.white, 0.15f, Vector2.zero, true);
            if (foe.hp <= 0) Defeat(foe);
        }

        private void Defeat(Foe foe)
        {
            if (foe.dying) return;

            foe.dying = true;
            foe.dyingAge = 0f;
            DefeatedCount++;

            // It crumbles into pixels, the way operators die; a frame that cannot be read just fades out
            foe.crumble = TitleSkirmishCrumble.Create(foe.image.sprite);
            if (foe.crumble != null)
            {
                foe.image.sprite = foe.crumble.Sprite;
                foe.image.color = Color.white;
                CrumbledCount++;
            }
        }

        /// <summary>Removes every enemy and shot at once (the squad changes over an empty field).</summary>
        private void ClearField()
        {
            foreach (Foe foe in foes)
            {
                if (foe.active) Deactivate(foe);
            }

            foreach (Shot shot in shots)
            {
                if (!shot.active) continue;
                shot.active = false;
                shot.target = null;
                shot.rt.gameObject.SetActive(false);
            }
        }

        private static void DisposeCrumble(Foe foe)
        {
            if (foe.crumble == null) return;

            foe.crumble.Dispose();
            foe.crumble = null;
        }

        // ─────────────────────────────────────────────────────
        //  The pixels an enemy crumbles into
        // ─────────────────────────────────────────────────────

        private Foe crumbling;
        private System.Action<Vector2, Color32> emitCrumbPixel;

        /// <summary>Turns one released chunk of a crumbling enemy into a small falling dot.</summary>
        private void EmitCrumbPixel(Vector2 pixel, Color32 color)
        {
            Foe foe = crumbling;
            if (foe == null || foe.crumble == null) return;

            // The enemy's image is its sprite rect stretched over foe.size, bottom-centred on its spot, mirrored on the right
            float scale = foe.size.x / Mathf.Max(1, foe.crumble.Width);
            float mirror = foe.side > 0 ? -1f : 1f;
            Vector2 origin = foe.rt.anchoredPosition;
            Vector2 position = new Vector2(origin.x + (pixel.x - foe.crumble.Width * 0.5f) * scale * mirror, origin.y + pixel.y * scale);

            // The game's dots drift about a third of a unit a second and fall; one unit is 32 art pixels
            float unit = 32f * scale;
            Particle particle = null;
            foreach (Particle candidate in particles)
            {
                if (!candidate.active) { particle = candidate; break; }
            }
            if (particle == null)
            {
                if (particles.Count >= MaxParticles) return;

                Image image = CreateImage(effectLayer, "Crumb", Color.white);
                image.rectTransform.anchorMin = image.rectTransform.anchorMax = Vector2.zero;
                image.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                image.sprite = CombatFxArt.Dot1();
                particle = new Particle { rt = image.rectTransform, image = image };
                particles.Add(particle);
            }

            particle.active = true;
            particle.age = 0f;
            particle.life = Random.Range(0.4f, 0.75f);
            particle.position = position;
            particle.velocity = new Vector2(Random.Range(-0.35f, 0.35f), Random.Range(0.05f, 0.4f)) * unit;
            particle.size = foe.crumble.ChunkSize * scale;
            particle.gravity = 1.1f * unit;
            particle.color = color;
            particle.rt.sizeDelta = new Vector2(particle.size, particle.size);
            particle.rt.anchoredPosition = position;
            particle.image.color = color;
            particle.rt.gameObject.SetActive(true);
        }

        private void UpdateParticles(float dt)
        {
            foreach (Particle particle in particles)
            {
                if (!particle.active) continue;

                particle.age += dt;
                if (particle.age >= particle.life)
                {
                    particle.active = false;
                    particle.rt.gameObject.SetActive(false);
                    continue;
                }

                float t = particle.age / particle.life;
                Vector2 velocity = particle.velocity * Mathf.Max(0f, 1f - 1.5f * dt);
                velocity.y -= particle.gravity * dt;
                particle.velocity = velocity;
                particle.position += velocity * dt;

                float size = particle.size * Mathf.Lerp(1f, 0.5f, t);
                particle.rt.sizeDelta = new Vector2(size, size);
                particle.rt.anchoredPosition = new Vector2(Mathf.Round(particle.position.x), Mathf.Round(particle.position.y));
                particle.image.color = new Color(particle.color.r, particle.color.g, particle.color.b, particle.color.a * (1f - t));
            }
        }

        // ─────────────────────────────────────────────────────
        //  Shots and effects
        // ─────────────────────────────────────────────────────

        private void SpawnShot(Fighter from, Vector2 muzzle, Foe target)
        {
            Shot shot = null;
            foreach (Shot candidate in shots)
            {
                if (!candidate.active) { shot = candidate; break; }
            }
            if (shot == null)
            {
                // A container on the shot's spot, with the glow behind the body; it turns as one
                RectTransform root = CreateRect("Shot", shotLayer);
                root.anchorMin = root.anchorMax = Vector2.zero;
                root.pivot = new Vector2(0.5f, 0.5f);
                root.sizeDelta = Vector2.zero;

                Image halo = CreateImage(root, "Glow", Color.white);
                halo.rectTransform.anchorMin = halo.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                halo.rectTransform.anchoredPosition = Vector2.zero;

                Image image = CreateImage(root, "Body", Color.white);
                image.rectTransform.anchorMin = image.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                image.rectTransform.anchoredPosition = Vector2.zero;

                shot = new Shot { rt = root, image = image, halo = halo };
                shots.Add(shot);
            }

            // The operator's own projectile (its style, colour and glow, as in a stage); a plain stand-in without one
            Sprite sprite;
            Sprite glow = null;
            Color glowColor = Color.white;
            shot.oriented = true;
            ProjectileLook look = from.look;
            if (look != null)
            {
                sprite = look.CustomSprite != null ? look.CustomSprite : CombatProjectileVisual.GetBodySprite(look.Style, look.Color);
                shot.oriented = look.CustomSprite != null || CombatProjectileVisual.IsOriented(look.Style);
                if (look.CustomSprite != null)
                {
                    glow = CombatFxArt.GlowDisc(8);
                    glowColor = look.CustomGlow;
                }
                else if (look.Style == ProjectileStyle.ArtsOrb || look.Style == ProjectileStyle.FireOrb ||
                         look.Style == ProjectileStyle.HeavyRocket || look.Style == ProjectileStyle.Plasma)
                {
                    glow = CombatFxArt.PopRingFrames()[3];
                    glowColor = new Color(look.Color.r, look.Color.g, look.Color.b, 0.45f);
                }
            }
            else
            {
                switch (from.operatorClass)
                {
                    case OperatorClass.Caster: sprite = CombatFxArt.Orb(from.color); break;
                    case OperatorClass.Specialist: sprite = CombatFxArt.Diamond(from.color); break;
                    default: sprite = CombatFxArt.PlasmaBolt(from.color); break;
                }
            }

            shot.active = true;
            shot.target = target;
            shot.aim = FoeCenter(target);
            shot.image.sprite = sprite;
            shot.image.color = Color.white;
            shot.image.rectTransform.sizeDelta = sprite.rect.size * ShotPixelScale;
            shot.halo.gameObject.SetActive(glow != null);
            if (glow != null)
            {
                shot.halo.sprite = glow;
                shot.halo.color = glowColor;
                shot.halo.rectTransform.sizeDelta = glow.rect.size * ShotPixelScale;
            }
            shot.rt.localRotation = Quaternion.identity;
            shot.rt.anchoredPosition = muzzle;
            shot.rt.gameObject.SetActive(true);
        }

        private void UpdateShots(float dt)
        {
            foreach (Shot shot in shots)
            {
                if (!shot.active) continue;

                if (shot.target != null && shot.target.active && !shot.target.dying) shot.aim = FoeCenter(shot.target);

                Vector2 position = shot.rt.anchoredPosition;
                Vector2 toAim = shot.aim - position;
                float step = ShotSpeed * dt;
                if (toAim.magnitude <= step)
                {
                    if (shot.target != null && shot.target.active && !shot.target.dying) Damage(shot.target, 1);
                    shot.active = false;
                    shot.target = null;
                    shot.rt.gameObject.SetActive(false);
                    continue;
                }

                Vector2 direction = toAim.normalized;
                shot.rt.anchoredPosition = position + direction * step;
                // Bolts, bullets and rockets point where they fly; orbs and peas stay as drawn
                if (shot.oriented) shot.rt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
            }
        }

        private void SpawnEffect(Sprite[] frames, Vector2 position, float scale, Color color, float duration, Vector2 velocity, bool fade)
        {
            Effect effect = null;
            foreach (Effect candidate in effects)
            {
                if (!candidate.active) { effect = candidate; break; }
            }
            if (effect == null)
            {
                Image image = CreateImage(effectLayer, "Effect", Color.white);
                image.rectTransform.anchorMin = image.rectTransform.anchorMax = Vector2.zero;
                image.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                effect = new Effect { rt = image.rectTransform, image = image };
                effects.Add(effect);
            }

            effect.active = true;
            effect.frames = frames;
            effect.age = 0f;
            effect.duration = Mathf.Max(0.01f, duration);
            effect.position = position;
            effect.velocity = velocity;
            effect.color = color;
            effect.fade = fade;

            effect.image.sprite = frames[0];
            effect.rt.sizeDelta = frames[0].rect.size * scale;
            effect.rt.localRotation = Quaternion.identity;
            effect.rt.anchoredPosition = position;
            effect.image.color = color;
            effect.rt.gameObject.SetActive(true);
        }

        private void UpdateEffects(float dt)
        {
            foreach (Effect effect in effects)
            {
                if (!effect.active) continue;

                effect.age += dt;
                if (effect.age >= effect.duration)
                {
                    effect.active = false;
                    effect.rt.gameObject.SetActive(false);
                    continue;
                }

                float t = effect.age / effect.duration;
                effect.position += effect.velocity * dt;
                effect.rt.anchoredPosition = effect.position;
                effect.image.sprite = effect.frames[Mathf.Min(effect.frames.Length - 1, Mathf.FloorToInt(t * effect.frames.Length))];
                effect.image.color = new Color(effect.color.r, effect.color.g, effect.color.b, effect.color.a * (effect.fade ? 1f - t : 1f));
            }
        }
    }
}
