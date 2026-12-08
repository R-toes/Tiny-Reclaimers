using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TrashTD.Audio;
using TrashTD.Core.GameLoop;
using TrashTD.Data;
using TrashTD.Operators;
using TrashTD.Systems;
using static TrashTD.UI.UiKit;

namespace TrashTD.UI
{
    // The card faces: dealing a new hand (behind the shutters, see Shutters.cs), flip, reveal and rarity effects.
    public partial class CardDraftOverlayUI
    {
        // ============================
        // Card Faces: deal and flip
        // ============================

        private void SetFaceVisual(int index, bool faceUp)
        {
            if (cardFronts[index] != null) cardFronts[index].SetActive(faceUp);
            if (cardBacks[index] != null) cardBacks[index].SetActive(!faceUp);
        }

        private void SetCardsInteractable(bool value)
        {
            for (int i = 0; i < 3; i++)
            {
                if (cardButtonsArr[i] != null) cardButtonsArr[i].interactable = value;
            }
        }

        private void SetCardAtRest(int index)
        {
            cardRects[index].anchoredPosition = cardSlots[index];
            cardRects[index].localRotation = Quaternion.identity;
            cardFeedbacks[index].introScale = 1f;
            cardFeedbacks[index].horizontalScale = 1f;
            cardGroups[index].alpha = 1f;
            cardLifts[index] = 0f;
        }

        /// <summary>Puts every card in use in its slot and returns how many there are.</summary>
        private int RestCards()
        {
            int count = 0;
            for (int i = 0; i < 3; i++)
            {
                if (!cardPanels[i].activeSelf) continue;
                SetCardAtRest(i);
                count++;
            }
            return count;
        }

        /// <summary>Puts every card face-down in its bay behind a shut shutter, ready for the new draft's offer.</summary>
        private void ResetCardsForNewDraft()
        {
            if (dealRoutine != null)
            {
                StopCoroutine(dealRoutine);
                dealRoutine = null;
            }

            StopAllFlips();

            freshDraft = true;
            offerApplied = false;
            isShuffling = true;

            for (int i = 0; i < 3; i++)
            {
                if (cardPanels[i] == null) continue;

                cardPanels[i].SetActive(true);
                cardRevealed[i] = false;
                SetFaceVisual(i, false);
            }

            RecomputeSlots(); // all three bays, until the new hand says otherwise
            RestCards();
            PoseShutters(ShutterSealStart + ShutterSealTime, 0f, "LOADING");
            SetCardsInteractable(false);
        }

        private void StartShuffleDeal()
        {
            StopAllFlips();

            if (dealRoutine != null)
            {
                StopCoroutine(dealRoutine);
                dealRoutine = null;
            }

            bool skipAnimation = SkipCardAnimation;
            if (!isActiveAndEnabled || skipAnimation)
            {
                // Can't (or shouldn't) animate: fill the cards and leave them in their slots,
                // face-up when the player skips card animations, otherwise face-down.
                ApplyOfferToCards();
                offerApplied = true;
                freshDraft = false;
                if (skipAnimation) RevealAllCardsInstantly();
                SettleCards();
                return;
            }

            isShuffling = true;
            offerApplied = false;
            for (int i = 0; i < 3; i++) cardLifts[i] = 0f;
            SetCardsInteractable(false);
            dealRoutine = StartCoroutine(ShutterRoutine());
        }

        /// <summary>Puts every card in its slot at rest, in whichever face (up/down) it should show.</summary>
        private void SettleCards()
        {
            isShuffling = false;

            for (int i = 0; i < 3; i++)
            {
                if (cardRects[i] == null) continue;

                cardRects[i].anchoredPosition = cardSlots[i];
                cardRects[i].localRotation = Quaternion.identity;
                cardFeedbacks[i].introScale = 1f;
                cardFeedbacks[i].horizontalScale = 1f;
                cardGroups[i].alpha = 1f;
                SetFaceVisual(i, cardRevealed[i]);
            }

            OpenShutters();

            SetCardsInteractable(true);
            UpdateRerollButton();
        }

        /// <summary>Turns every dealt card face-up at once, with no flip (Skip card animation).</summary>
        private void RevealAllCardsInstantly()
        {
            for (int i = 0; i < 3; i++)
            {
                if (cardPanels[i] == null || !cardPanels[i].activeSelf) continue;
                cardRevealed[i] = true;
                cardFeedbacks[i].glowColor = RarityGlow(i);
                SetFaceVisual(i, true);
            }
        }

        private void ToggleSkipCardAnimation()
        {
            bool skip = !SkipCardAnimation;
            SkipCardAnimation = skip;
            RefreshSkipAnimationToggle();
            PlayClick();

            // Turning it on mid-draft finishes the current shutters and flips and shows the hand face-up.
            if (!skip || !overlayVisible) return;
            FinishAnimations();
            if (!offerApplied) return;
            RevealAllCardsInstantly();
            SettleCards();
        }

        private void RefreshSkipAnimationToggle()
        {
            skipSwitch?.Set(SkipCardAnimation);
        }

        private void RevealCard(int index)
        {
            if (cardRevealed[index]) return;
            cardRevealed[index] = true;

            if (!isActiveAndEnabled)
            {
                SetFaceVisual(index, true);
                cardFeedbacks[index].glowColor = RarityGlow(index);
                return;
            }

            if (flipRoutines[index] != null) StopCoroutine(flipRoutines[index]);
            flipRoutines[index] = StartCoroutine(FlipRoutine(index));
        }

        private IEnumerator FlipRoutine(int index)
        {
            MenuButtonFeedback feedback = cardFeedbacks[index];
            RectTransform rect = cardRects[index];
            float tilt = (index == 0 ? -1f : index == 2 ? 1f : (UnityEngine.Random.value < 0.5f ? -1f : 1f)) * FlipTilt;
            // The 1.3 pitch turns the hover blip fallback into a flick; a real flip sound plays as recorded.
            PlaySfx(flipClip, flipClip == hoverClip ? 1.3f : UnityEngine.Random.Range(0.97f, 1.03f));

            // Half 1: the card lifts and tilts while the back squeezes away
            float t = 0f;
            while (t < FlipHalfOut)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / FlipHalfOut);
                feedback.horizontalScale = Mathf.Max(0.001f, 1f - EaseInCubic(k));
                feedback.introScale = 1f + FlipLift * EaseOutCubic(k);
                rect.localRotation = Quaternion.Euler(0f, 0f, tilt * k);
                yield return null;
            }

            // Swap to the front: rarity glow and flash, sparks, a shine sweep and the stars filling in
            feedback.horizontalScale = 0.001f;
            SetFaceVisual(index, true);
            feedback.glowColor = RarityGlow(index);
            Color rarityColor = cardRarityColors[index];
            StartCoroutine(BurstRoutine(index));
            StartShine(index);
            if (starPopRoutines[index] != null) StopCoroutine(starPopRoutines[index]);
            starPopRoutines[index] = StartCoroutine(StarPopRoutine(index));

            // Half 2: the front springs open and settles back down
            t = 0f;
            while (t < FlipHalfIn)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / FlipHalfIn);
                feedback.horizontalScale = Mathf.Max(0.001f, Mathf.LerpUnclamped(0.001f, 1f, EaseOutBack(k)));
                feedback.introScale = 1f + FlipLift * (1f - EaseOutCubic(k));
                rect.localRotation = Quaternion.Euler(0f, 0f, tilt * (1f - EaseOutCubic(k)));
                cardFlashes[index].color = new Color(rarityColor.r, rarityColor.g, rarityColor.b, (1f - k) * 0.55f);
                yield return null;
            }

            feedback.horizontalScale = 1f;
            feedback.introScale = 1f;
            rect.localRotation = Quaternion.identity;
            cardFlashes[index].color = new Color(1f, 1f, 1f, 0f);
            flipRoutines[index] = null;
        }

        private void StopAllFlips()
        {
            for (int i = 0; i < 3; i++)
            {
                if (flipRoutines[i] != null)
                {
                    StopCoroutine(flipRoutines[i]);
                    flipRoutines[i] = null;
                }

                if (cardFeedbacks[i] != null)
                {
                    cardFeedbacks[i].horizontalScale = 1f;
                    cardFeedbacks[i].introScale = 1f;
                }

                if (cardFlashes[i] != null) cardFlashes[i].color = new Color(1f, 1f, 1f, 0f);
                if (cardRects[i] != null && !isShuffling) cardRects[i].localRotation = Quaternion.identity;
                if (cardRevealed[i]) SetFaceVisual(i, true);

                if (starPopRoutines[i] != null)
                {
                    StopCoroutine(starPopRoutines[i]);
                    starPopRoutines[i] = null;
                    rarityTexts[i].text = BuildCardStars(cardStarCounts[i], cardStarCounts[i]);
                    rarityTexts[i].rectTransform.localScale = Vector3.one;
                }
            }
        }

        /// <summary>
        /// Idle motion once the hand is dealt: face-down cards float out of step, the selected card lifts,
        /// revealed portraits bob a pixel at a time their signals scroll and holograms shift colour, 3★+ cards catch a shine now and then, and the backs'
        /// emblem glows pulse.
        /// </summary>
        private void AnimateCards()
        {
            float time = Time.unscaledTime;
            float dt = Time.unscaledDeltaTime;

            for (int i = 0; i < 3; i++)
            {
                if (cardPanels[i] == null || !cardPanels[i].activeSelf) continue;

                if (!isShuffling)
                {
                    float lift = i == selectedCardIndex ? SelectedLift : 0f;
                    cardLifts[i] = Mathf.Lerp(cardLifts[i], lift, 1f - Mathf.Exp(-12f * dt));
                    float bob = cardRevealed[i] ? 0f : Mathf.Sin(time * 1.8f + i * 2.1f) * FaceDownBob;
                    cardRects[i].anchoredPosition = cardSlots[i] + new Vector2(0f, cardLifts[i] + bob);
                }

                if (cardRevealed[i])
                {
                    float speed = i == selectedCardIndex ? 4f : 2.4f;
                    portraitImages[i].rectTransform.anchoredPosition = new Vector2(0f, PortraitRaise + Mathf.Round(Mathf.Sin(time * speed + i) * 3f));
                    if (cardStarCounts[i] >= 3 && time >= nextShineTimes[i]) StartShine(i);
                    signalImages[i].uvRect = new Rect(Mathf.Repeat(time * 0.22f + i * 0.37f, 1f), 0f, 1f, 1f);
                    hologramImages[i].color = Color.HSVToRGB(Mathf.Repeat(time * 0.12f + i * 0.31f, 1f), 0.45f, 1f);
                }
                else
                {
                    if (backEmblems[i] != null)
                    {
                        Color emblem = backEmblems[i].color;
                        emblem.a = 0.14f + 0.22f * (0.5f + 0.5f * Mathf.Sin(time * 2.2f + i));
                        backEmblems[i].color = emblem;
                    }

                }

                UpdateShine(i, time);
            }
        }

        /// <summary>Starts a shine sweep now and schedules the next one (rarer cards shine more often).</summary>
        private void StartShine(int index)
        {
            float now = Time.unscaledTime;
            shineStarts[index] = now;
            float rarity = Mathf.Clamp01((cardStarCounts[index] - 3) / 2f);
            nextShineTimes[index] = now + Mathf.Lerp(4.5f, 2.2f, rarity) + UnityEngine.Random.Range(0f, 0.8f);
        }

        private void UpdateShine(int index, float time)
        {
            RectTransform shine = shineRects[index];
            if (shine == null) return;

            float k = (time - shineStarts[index]) / ShineDuration;
            bool active = cardRevealed[index] && k >= 0f && k <= 1f;
            if (shine.gameObject.activeSelf != active) shine.gameObject.SetActive(active);
            if (active) shine.anchoredPosition = new Vector2(Mathf.Lerp(-CardWidth, CardWidth, EaseInOutCubic(k)), 0f);
        }

        /// <summary>The rarity stars fill in one at a time after a flip, each with a small pop.</summary>
        private IEnumerator StarPopRoutine(int index)
        {
            int stars = cardStarCounts[index];
            Text text = rarityTexts[index];
            RectTransform rect = text.rectTransform;

            text.text = BuildCardStars(0, stars);
            yield return new WaitForSecondsRealtime(0.08f);

            for (int s = 1; s <= stars; s++)
            {
                text.text = BuildCardStars(s, stars);
                float t = 0f;
                while (t < StarPopInterval)
                {
                    t += Time.unscaledDeltaTime;
                    rect.localScale = Vector3.one * (1f + 0.2f * (1f - Mathf.Clamp01(t / StarPopInterval)));
                    yield return null;
                }
            }

            rect.localScale = Vector3.one;
            starPopRoutines[index] = null;
        }

        /// <summary>Pixel sparks in the rarity colour burst out of a card as it turns over; rarer cards throw more.</summary>
        private IEnumerator BurstRoutine(int index)
        {
            int count = 6 + cardStarCounts[index] * 4;
            Color color = cardRarityColors[index];
            Transform parent = cardRects[index].parent; // the container, so the flip's squeeze doesn't squash them
            Vector2 origin = cardRects[index].anchoredPosition;

            var sparks = new RectTransform[count];
            var images = new Image[count];
            var velocities = new Vector2[count];
            for (int s = 0; s < count; s++)
            {
                images[s] = CreatePlainImage(parent, "Spark", color);
                sparks[s] = images[s].rectTransform;
                float size = Mathf.Round(UnityEngine.Random.Range(6f, 12f));
                sparks[s].sizeDelta = new Vector2(size, size);
                sparks[s].anchoredPosition = origin + new Vector2(
                    UnityEngine.Random.Range(-CardWidth * 0.3f, CardWidth * 0.3f),
                    UnityEngine.Random.Range(-CardHeight * 0.2f, CardHeight * 0.25f));
                float angle = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                velocities[s] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * UnityEngine.Random.Range(260f, 620f) + new Vector2(0f, 140f);
            }

            float t = 0f;
            while (t < BurstLifetime)
            {
                float dt = Time.unscaledDeltaTime;
                t += dt;
                float k = Mathf.Clamp01(t / BurstLifetime);
                for (int s = 0; s < count; s++)
                {
                    if (sparks[s] == null) continue;
                    velocities[s] *= 1f - Mathf.Min(1f, 2.5f * dt);
                    velocities[s].y -= 900f * dt;
                    sparks[s].anchoredPosition += velocities[s] * dt;
                    images[s].color = new Color(color.r, color.g, color.b, 1f - k * k);
                }
                yield return null;
            }

            for (int s = 0; s < count; s++)
            {
                if (sparks[s] != null) Destroy(sparks[s].gameObject);
            }
        }

        private Color RarityGlow(int index)
        {
            Color c = cardRarityColors[index];
            return new Color(c.r, c.g, c.b, 0.95f);
        }
    }
}
