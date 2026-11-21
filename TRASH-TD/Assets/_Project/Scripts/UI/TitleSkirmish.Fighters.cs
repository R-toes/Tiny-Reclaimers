using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TrashTD.Combat;
using TrashTD.Data;
using TrashTD.Enemies;
using static TrashTD.UI.UiKit;

namespace TrashTD.UI
{
    /// <summary>The title skirmish's operators: placement, the attack animation, and what happens on its impact frame.</summary>
    public sealed partial class TitleSkirmish
    {
        // ─────────────────────────────────────────────────────
        //  Reclaimers
        // ─────────────────────────────────────────────────────

        private void UpdateFighters(float dt)
        {
            Vector2 view = ViewSize();
            for (int slot = 0; slot < fighters.Count; slot++)
            {
                Fighter f = fighters[slot];
                if (!f.active) continue;

                f.age += dt;
                f.x = Mathf.Round(view.x * (0.5f + (f.slot - (f.slotCount - 1) * 0.5f) * SlotSpacing));
                f.recoil = Mathf.Max(0f, f.recoil - dt);
                f.lunge = Mathf.Max(0f, f.lunge - dt);

                // Pick the animation frame: the attack while one is playing, otherwise the idle loop
                Sprite sprite = null;
                Sprite overlaySprite = null;
                if (f.attacking)
                {
                    f.attackTime += dt;
                    int frame = AttackFrameAt(f, f.attackTime);
                    if (!f.attackFired && frame >= f.attackImpact)
                    {
                        f.attackFired = true;
                        Fire(f);
                    }

                    if (f.attackTime >= f.attackTotal)
                    {
                        f.attacking = false;
                        f.attackTarget = null;
                        f.cooldown = Mathf.Max(0.12f, TitleSkirmishRules.GetActionInterval(f.operatorClass) - f.attackTotal);
                    }
                    else
                    {
                        sprite = f.attackFrames[frame];
                        if (f.attackOverlay != null) overlaySprite = f.attackOverlay[frame];
                    }
                }
                if (sprite == null && f.frames.Length > 0)
                    sprite = f.frames[Mathf.FloorToInt(f.age / f.frameDuration) % f.frames.Length];
                if (sprite != null) ShowSprite(f, sprite);
                ShowOverlay(f, overlaySprite, currentAlpha);

                // The art faces left; the right half of the line is mirrored around the sprite's pivot
                float dir = f.facingRight ? 1f : -1f;
                f.rt.localScale = new Vector3(f.facingRight ? -1f : 1f, 1f, 1f);

                float recoilOffset = f.recoil > 0f ? Mathf.Round(f.recoil / 0.1f * 6f) : 0f;
                float lungeOffset = f.lunge > 0f ? Mathf.Round(Mathf.Sin(f.lunge / 0.18f * Mathf.PI) * 18f) : 0f;
                f.rt.anchoredPosition = new Vector2(f.x - dir * recoilOffset + dir * lungeOffset, Mathf.Round(GroundY + f.groundLift));
                f.shadow.anchoredPosition = new Vector2(f.x, floorHeight + 3f);

                f.image.color = new Color(1f, 1f, 1f, currentAlpha);
                f.shadowImage.color = new Color(0f, 0f, 0f, 0.4f * currentAlpha);

                if (!f.attacking)
                {
                    f.cooldown -= dt;
                    if (f.cooldown <= 0f && phase != SquadPhase.FadingOut) Act(f);
                }
            }
        }

        /// <summary>The attack frame showing <paramref name="time"/> seconds into the animation.</summary>
        private static int AttackFrameAt(Fighter f, float time)
        {
            float elapsed = 0f;
            for (int i = 0; i < f.attackSeconds.Length; i++)
            {
                elapsed += f.attackSeconds[i];
                if (time < elapsed) return i;
            }
            return f.attackSeconds.Length - 1;
        }

        /// <summary>Decides what this operator does next and starts it: the attack animation, or the plain recoil.</summary>
        private void Act(Fighter f)
        {
            float interval = TitleSkirmishRules.GetActionInterval(f.operatorClass);
            Foe target = null;

            switch (f.role)
            {
                case SkirmishRole.Front:
                    target = FindTarget(f, true);
                    if (target == null) { f.cooldown = 0.15f; return; }
                    break;

                case SkirmishRole.Ranged:
                    target = FindTarget(f, false);
                    if (target == null) { f.cooldown = 0.2f; return; }
                    break;
            }

            if (f.attackFrames != null)
            {
                f.attacking = true;
                f.attackFired = false;
                f.attackTime = 0f;
                f.attackTarget = target;
                AttackAnimationsPlayed++;
                return;
            }

            // No attack art: act at once, with a small kick
            f.cooldown = interval;
            if (f.role == SkirmishRole.Front) f.lunge = 0.18f;
            else if (f.role == SkirmishRole.Ranged) f.recoil = 0.1f;
            Fire(f);
        }

        /// <summary>The moment of impact: the slash lands, the shot leaves, the heal rises.</summary>
        private void Fire(Fighter f)
        {
            float dir = f.facingRight ? 1f : -1f;
            switch (f.role)
            {
                case SkirmishRole.Front:
                {
                    Foe engaged = IsLive(f.attackTarget) ? f.attackTarget : FindTarget(f, true);
                    if (engaged == null) return;

                    SpawnEffect(new[] { CombatFxArt.Flash7() }, FoeCenter(engaged), 7f, f.color, 0.14f, Vector2.zero, true);
                    Damage(engaged, MeleeDamage);
                    break;
                }

                case SkirmishRole.Ranged:
                {
                    Foe target = IsLive(f.attackTarget) ? f.attackTarget : FindTarget(f, false);
                    if (target == null) return;

                    Vector2 muzzle = new Vector2(f.x + dir * f.size.x * 0.38f, GroundY + f.size.y * 0.55f);
                    SpawnEffect(new[] { CombatFxArt.Flash5() }, muzzle, 5f, f.look != null ? f.look.Color : f.color, 0.09f, Vector2.zero, true);
                    SpawnShot(f, muzzle, target);
                    break;
                }

                default: // Support: a heal cross rises over one of the line
                {
                    Fighter patient = fighters[Random.Range(0, fighters.Count)];
                    if (patient == null || !patient.active) patient = f;
                    Vector2 above = new Vector2(patient.x + Random.Range(-10f, 10f), GroundY + patient.size.y * 0.7f);
                    SpawnEffect(new[] { CombatFxArt.HealCross(f.color) }, above, 5f, Color.white, 0.9f, new Vector2(0f, 70f), true);
                    break;
                }
            }
        }

        private static bool IsLive(Foe foe)
        {
            return foe != null && foe.active && !foe.dying;
        }

        /// <summary>The left-most / right-most operator on the line: where enemies from that edge stop.</summary>
        private Fighter EndOfLine(int side)
        {
            Fighter end = null;
            foreach (Fighter fighter in fighters)
            {
                if (!fighter.active) continue;
                if (end == null || (side < 0 ? fighter.x < end.x : fighter.x > end.x)) end = fighter;
            }
            return end;
        }
    }
}
