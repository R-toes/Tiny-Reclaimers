using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TrashTD.Audio;
using TrashTD.Core.Grid;
using TrashTD.Core.GameLoop;
using TrashTD.Data;
using TrashTD.Enemies;
using TrashTD.Operators;
using TrashTD.Systems;
using static TrashTD.UI.UiKit;

namespace TrashTD.UI
{
    // HUD event handlers and per-frame animation.
    public partial class GameplayHUDUI
    {
        // ============================
        // Event Handlers
        // ============================

        private void HandleWaveStarted(int current, int total)
        {
            HideFramiliarCopyMenu();
            UpdateWaveReadout();
            UpdateHostileReadout();
            if (waveText != null) Punch(waveText);
        }

        private void HandleEnemyCountChanged(EnemyBase enemy)
        {
            RefreshCounters();
        }

        private void HandleLPChanged(int current, int max)
        {
            if (IsSandbox) return;
            UpdateLivesDisplay(current, max);
        }

        private void UpdateLivesDisplay(int current, int max)
        {
            if (livesTubeRect == null) return;

            if (lastLives >= 0 && current < lastLives) OnLifeLost();
            lastLives = current;

            int total = max > 0 ? max : 3;
            livesTarget = Mathf.Clamp01((float)current / total);
            if (lpText != null)
            {
                if (current != shownLivesCurrent || total != shownLivesTotal)
                {
                    shownLivesCurrent = current;
                    shownLivesTotal = total;
                    lpText.text = $"{current}/{total}";
                }
                lpText.color = livesTarget > 0.5f ? Color.white : livesTarget > 0.25f ? DraftColor : LifeColor;
            }
            if (livesDisplayed < 0f)
            {
                livesDisplayed = livesTarget;
                ApplyLivesLiquid(livesDisplayed);
            }
        }

        private void OnLifeLost()
        {
            dangerFlashTime = 0f;
            lifeFlashTime = 0f;
            Punch(livesTubeRect);
            if (livesLiquid != null) livesLiquid.Slosh(gameManager != null && gameManager.CurrentLifePoints <= 0 ? 1.4f : 1f);
            PlaySfx(lifeLostClip, 1f);

            // Screen shake (harder on the last life) and feed interference on the surveillance overlay
            bool lastLife = gameManager != null && gameManager.CurrentLifePoints <= 0;
            GameplayCameraController.Instance?.Shake(lastLife ? 0.45f : 0.2f, lastLife ? 0.6f : 0.35f);
            if (surveillanceOverlay != null) surveillanceOverlay.PlayInterference();
        }

        /// <summary>A red burst where an enemy breaches the exit.</summary>
        private void HandleEnemyBreachFx(EnemyBase enemy)
        {
            if (enemy == null) return;
            Vector2 position = enemy.transform.position;
            var breachRed = new Color(1f, 0.25f, 0.2f, 1f);
            TrashTD.Combat.CombatFx.Flash(position, breachRed, large: true);
            TrashTD.Combat.CombatFx.Sparks(position, breachRed, 14, 3.5f, 0.35f);
            TrashTD.Combat.CombatFx.Pop(position, breachRed);
        }

        private void RefreshCounters()
        {
            UpdateHostileReadout();
            UpdateWaveReadout();

            if (IsSandbox)
            {
                // Sandbox has no wave count, squad cap or life loss; avoid "x/2147483647" style overflow.
                if (lpText != null)
                {
                    shownLivesCurrent = shownLivesTotal = int.MinValue; // the lives text is rebuilt if the sandbox is left
                    lpText.text = "LIVES LOCKED";
                    lpText.color = TextDim;
                }
                if (livesTubeRect != null)
                    livesTubeRect.gameObject.SetActive(false);
                if (squadCountText != null && operatorManager != null)
                {
                    squadCountText.text = $"SQUAD {operatorManager.DeployedCount}";
                    squadCountText.color = Color.white;
                }
                return;
            }

            if (gameManager != null)
            {
                UpdateLivesDisplay(gameManager.CurrentLifePoints, gameManager.MaxLifePoints);
            }

            if (squadCountText != null && operatorManager != null)
            {
                bool isFull = operatorManager.IsAtSquadLimit;
                int squadKey = (operatorManager.DeployedCount * 1000 + operatorManager.SquadLimit) * 2 + (isFull ? 1 : 0);
                if (squadKey != shownSquadKey)
                {
                    shownSquadKey = squadKey;
                    squadCountText.text = isFull
                        ? $"SQUAD FULL {operatorManager.DeployedCount}/{operatorManager.SquadLimit}"
                        : $"SQUAD {operatorManager.DeployedCount}/{operatorManager.SquadLimit}";
                }
                squadCountText.color = isFull ? new Color(1f, 0.28f, 0.24f) : Color.white;

                int deployed = operatorManager.DeployedCount;
                if (deployed != lastSquadCount)
                {
                    if (lastSquadCount >= 0) Punch(squadCountText);
                    lastSquadCount = deployed;
                }
            }
        }

        // ============================
        // Animation & Feedback
        // ============================

        private void UpdateAnimations(float dt, float time)
        {
            float k = 1f - Mathf.Exp(-8f * dt);

            // Top bar background sprite-sheet animation (~12 fps)
            if (topBarBgAnimImage != null && topBarBgSprites != null && topBarBgSprites.Length > 1)
            {
                const float topBarBgFps = 12f;
                topBarBgAnimTime += dt;
                int newFrame = Mathf.FloorToInt(topBarBgAnimTime * topBarBgFps) % topBarBgSprites.Length;
                if (newFrame != topBarBgAnimFrame)
                {
                    topBarBgAnimFrame = newFrame;
                    if (topBarBgSprites[topBarBgAnimFrame] != null)
                        topBarBgAnimImage.sprite = topBarBgSprites[topBarBgAnimFrame];
                }
            }

            // Deck background sprite-sheet animation (~12 fps)
            if (deckBgAnimImage != null && deckBgSprites != null && deckBgSprites.Length > 1)
            {
                const float deckBgFps = 12f;
                deckBgAnimTime += dt;
                int newFrame = Mathf.FloorToInt(deckBgAnimTime * deckBgFps) % deckBgSprites.Length;
                if (newFrame != deckBgAnimFrame)
                {
                    deckBgAnimFrame = newFrame;
                    if (deckBgSprites[deckBgAnimFrame] != null)
                        deckBgAnimImage.sprite = deckBgSprites[deckBgAnimFrame];
                }
            }

            // Bottom Right Panel animated sprite-sheet and speed crossfade
            if (bottomRightBgToImage != null && HasAnyBottomRightSprites())
            {
                const float bottomRightBgFps = 12f;
                bottomRightBgAnimTime += dt;
                int animIndex = Mathf.FloorToInt(bottomRightBgAnimTime * bottomRightBgFps);
                bottomRightBgAnimFrame = animIndex;

                if (bottomRightBgFade < 1f)
                {
                    const float speedGaugeFadeDuration = 0.2f;
                    bottomRightBgFade = Mathf.Min(1f, bottomRightBgFade + dt / speedGaugeFadeDuration);
                    SetImageAlpha(bottomRightBgToImage, Mathf.SmoothStep(0f, 1f, bottomRightBgFade));
                }

                Sprite toSprite = GetBottomRightSprite(bottomRightBgToSpeed, animIndex);
                if (toSprite != null)
                {
                    bottomRightBgToImage.sprite = toSprite;
                }

                if (bottomRightBgFromImage != null)
                {
                    if (bottomRightBgFade < 1f)
                    {
                        Sprite fromSprite = GetBottomRightSprite(bottomRightBgFromSpeed, animIndex);
                        if (fromSprite != null)
                        {
                            bottomRightBgFromImage.sprite = fromSprite;
                        }
                    }
                    else if (toSprite != null)
                    {
                        bottomRightBgFromImage.sprite = toSprite;
                    }
                }
            }

            // Phase color follows the current phase (the progress bar swaps its fill sprite instead).
            // The screens glow faintly in it, and the status light blinks (faster during a wave).
            if (phaseText != null) phaseText.color = Color.Lerp(phaseText.color, phaseColorTarget, k);
            Color glowTarget = new Color(phaseColorTarget.r, phaseColorTarget.g, phaseColorTarget.b, TopScreenGlowAlpha);
            for (int i = 0; i < topScreenGlows.Count; i++)
            {
                if (topScreenGlows[i] != null) topScreenGlows[i].color = Color.Lerp(topScreenGlows[i].color, glowTarget, k);
            }
            if (phaseLed != null)
            {
                bool waveActive = IsSandbox
                    ? waveManager != null && waveManager.IsWaveInProgress
                    : gameManager != null && gameManager.CurrentPhase == StagePhase.WaveActive;
                float blinkRate = waveActive ? 4f : 1.2f;
                bool on = Mathf.Repeat(time * blinkRate, 1f) < 0.6f;
                phaseLed.color = new Color(phaseColorTarget.r, phaseColorTarget.g, phaseColorTarget.b, on ? 1f : 0.25f);
            }

            // Wave progress
            if (waveProgressFillRect != null)
            {
                float target = 0f;
                if (waveManager != null && waveManager.TotalWaves > 0)
                {
                    target = Mathf.Clamp01((float)waveManager.CurrentWaveNumber / waveManager.TotalWaves);
                }

                waveProgressDisplayed = Mathf.Lerp(waveProgressDisplayed, target, 1f - Mathf.Exp(-6f * dt));
                waveProgressFillRect.anchorMax = new Vector2(Mathf.Clamp01(waveProgressDisplayed), 1f);
            }

            // Start-wave button breathes while a wave can be started
            if (startWaveFeedback != null && startWaveButton != null)
            {
                startWaveFeedback.restScale = startWaveButton.interactable
                    ? 1f + 0.025f * (0.5f + 0.5f * Mathf.Sin(time * 3f))
                    : 1f;
            }

            // Text punches
            for (int i = punches.Count - 1; i >= 0; i--)
            {
                PunchState p = punches[i];
                if (p.target == null)
                {
                    punches.RemoveAt(i);
                    continue;
                }

                p.time += dt;
                if (p.time >= 0.4f)
                {
                    p.target.localScale = Vector3.one;
                    punches.RemoveAt(i);
                    continue;
                }

                float s = 1f + Mathf.Sin(p.time * 30f) * Mathf.Exp(-p.time * 9f) * 0.18f;
                p.target.localScale = new Vector3(s, s, 1f);
            }

            // Lives tube drains toward the new level; its frame flashes red then settles back
            if (livesDisplayed >= 0f && !Mathf.Approximately(livesDisplayed, livesTarget))
            {
                livesDisplayed = Mathf.MoveTowards(livesDisplayed, livesTarget, dt * 1.5f);
                ApplyLivesLiquid(livesDisplayed);
            }

            if (lifeFlashTime >= 0f && livesTubeFrame != null)
            {
                lifeFlashTime += dt;
                float lk = Mathf.Clamp01(lifeFlashTime / 0.6f);
                livesTubeFrame.color = Color.Lerp(LifeColor, Color.white, lk);
                if (lk >= 1f) lifeFlashTime = -1f;
            }

            // Red vignette flash when a life is lost
            if (dangerFlashTime >= 0f && dangerFlashImage != null)
            {
                dangerFlashTime += dt;
                float dk = Mathf.Clamp01(dangerFlashTime / 0.7f);
                Color c = dangerFlashImage.color;
                c.a = (1f - dk) * (1f - dk) * 0.6f;
                dangerFlashImage.color = c;
                if (dk >= 1f) dangerFlashTime = -1f;
            }

            // Selected-operator label pop-in
            if (labelPopTime >= 0f)
            {
                labelPopTime += dt;
                float pk = Mathf.Clamp01(labelPopTime / 0.22f);
                ApplyLabelPop(pk);
                if (pk >= 1f)
                {
                    labelPopTime = -1f;
                    // Rests at the phone size (1 on desktop). Setting Vector3.one here shrank the tab back right after it popped in.
                    if (selectedOperatorLabelRoot != null) selectedOperatorLabelRoot.transform.localScale = Vector3.one * MobileUi.InfoTab;
                    if (retreatFeedback != null) retreatFeedback.introScale = 1f;
                }
            }

            // Smooth health bar
            if (selectedLabelShown)
            {
                selectedHealthDisplayed = Mathf.Lerp(selectedHealthDisplayed, selectedHealthTarget, 1f - Mathf.Exp(-10f * dt));
                ApplyHealthFill();
            }

            // Placement controls pop-in
            if (placementPopTime >= 0f && placementControlsRoot != null)
            {
                placementPopTime += dt;
                float k2 = Mathf.Clamp01(placementPopTime / 0.22f);
                float s = Mathf.LerpUnclamped(0.7f, 1f, EaseOutBack(k2));
                placementControlsRoot.transform.localScale = new Vector3(s, s, 1f);
                if (k2 >= 1f)
                {
                    placementControlsRoot.transform.localScale = Vector3.one;
                    placementPopTime = -1f;
                }
            }
        }

        private void Punch(Component target)
        {
            if (target == null) return;

            Transform t = target.transform;
            for (int i = 0; i < punches.Count; i++)
            {
                if (punches[i].target == t)
                {
                    punches[i].time = 0f;
                    return;
                }
            }

            punches.Add(new PunchState { target = t, time = 0f });
        }

        private IEnumerator IntroRoutine()
        {
            if (topBarRect == null || deckBarRect == null) yield break;

            Vector2 topTarget = topBarRect.anchoredPosition;
            Vector2 deckTarget = deckBarRect.anchoredPosition;
            topBarRect.anchoredPosition = topTarget + new Vector2(0f, 100f);
            deckBarRect.anchoredPosition = deckTarget + new Vector2(0f, -180f);

            const float duration = 0.55f;
            const float deckDelay = 0.1f;
            float t = 0f;
            while (t < duration + deckDelay)
            {
                t += Time.unscaledDeltaTime;
                float topK = EaseOutCubic(Mathf.Clamp01(t / duration));
                float deckK = EaseOutCubic(Mathf.Clamp01((t - deckDelay) / duration));
                topBarRect.anchoredPosition = topTarget + new Vector2(0f, 100f * (1f - topK));
                deckBarRect.anchoredPosition = deckTarget + new Vector2(0f, -180f * (1f - deckK));
                yield return null;
            }

            topBarRect.anchoredPosition = topTarget;
            deckBarRect.anchoredPosition = deckTarget;
        }
    }
}
