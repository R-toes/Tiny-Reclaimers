using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using static TrashTD.UI.UiKit;

namespace TrashTD.UI
{
    // The bay shutters that swap the hand: two armoured halves that meet on a notched seam, sealed by a round lock.
    // The light strips are amber while the doors move, red once sealed and green while releasing.
    public partial class CardDraftOverlayUI
    {
        // The door art is drawn on a small canvas and shown three times as large, to match the game's pixels
        private const int DoorPixelsWide = 132;
        private const int DoorPixelsHigh = 201;
        private const float DoorScale = 3f;
        private const float DoorWidth = DoorPixelsWide * DoorScale;
        private const float DoorHeight = DoorPixelsHigh * DoorScale;
        private const float DoorLeft = 9f;              // in the bay
        private const float DoorTop = 20f;
        private const float DoorTravel = 372f;          // how far each half slides to be out of sight
        private const float LockCentreY = 109f * DoorScale;

        // One timeline per bay, in seconds from its doors starting to close
        private const float ShutterCloseTime = 0.28f;
        private const float ShutterSealStart = ShutterCloseTime + 0.06f;
        private const float ShutterSealTime = 0.16f;
        private const float ShutterUnlockStart = ShutterSealStart + ShutterSealTime + 0.14f;
        private const float ShutterUnlockTime = 0.14f;
        private const float ShutterOpenStart = ShutterUnlockStart + ShutterUnlockTime;
        private const float ShutterOpenTime = 0.36f;
        private const float ShutterEnd = ShutterOpenStart + ShutterOpenTime;
        private const float ShutterStagger = 0.07f;     // each bay starts this long after the one to its left
        private const float ShutterFreshHold = 0.15f;   // a new draft opens on shut doors, then releases them

        private sealed class Shutter
        {
            public GameObject doors;
            public RectTransform upper;
            public RectTransform lower;
            public GameObject surround;
            public readonly List<Image> stateLights = new List<Image>();   // tinted with the state colour
            public readonly List<Image> brightLights = new List<Image>();  // the same, paler
            public readonly List<Image> haloLights = new List<Image>();    // the same, soft
            public GameObject lockRoot;
            public RectTransform lockRing;
            public RectTransform lockCore;
        }

        private static readonly Vector2[] DoorSeam =
        {
            new Vector2(0f, 100f), new Vector2(36f, 100f), new Vector2(52f, 118f), new Vector2(80f, 118f),
            new Vector2(96f, 100f), new Vector2(132f, 100f)
        };

        private Sprite[] doorSprites;       // upper art, upper halo, upper core, lower art, lower halo, lower core
        private Sprite[] lockSprites;       // base, notch edges, notches, core

        // ============================
        // Building
        // ============================

        private void BuildShutter(Bay bay, int index)
        {
            var shutter = new Shutter();
            bay.shutter = shutter;
            CreateDoorSprites();

            shutter.doors = new GameObject("Shutter", typeof(RectTransform), typeof(RectMask2D));
            shutter.doors.transform.SetParent(bay.front, false);
            PlaceTopLeft(shutter.doors.transform, DoorLeft, DoorTop, DoorWidth, DoorHeight - 1f);

            shutter.lower = BuildDoorHalf(shutter, "Lower", 3);
            shutter.upper = BuildDoorHalf(shutter, "Upper", 0);
            Label(shutter.upper, "Bay", "BAY", 20, 0f, 102f, DoorWidth, 24f, STAT_LABEL_COLOR);
            Label(shutter.upper, "Number", $"0{index + 1}", 48, 0f, 130f, DoorWidth, 52f, STAT_VALUE_COLOR);
            BuildShutterLock(shutter);

            // Thin emitters down the doorway's sides and a bar across its head
            shutter.surround = new GameObject("ShutterLights", typeof(RectTransform));
            shutter.surround.transform.SetParent(bay.front, false);
            PlaceTopLeft(shutter.surround.transform, 0f, 0f, BayWidth, BayHeight);
            foreach (float x in new[] { 3f, 405f })
            {
                Box(shutter.surround.transform, "Emitter", x, DoorTop, 6f, 602f, new Color(0.085f, 0.105f, 0.16f, 1f));
                for (float y = 34f; y < 600f; y += 48f)
                {
                    shutter.stateLights.Add(Box(shutter.surround.transform, "Dash", x + 1f, y, 4f, 22f, LAMP_AMBER));
                }
            }
            shutter.stateLights.Add(Box(shutter.surround.transform, "Head", DoorLeft, DoorTop, DoorWidth, 4f, LAMP_AMBER));

            HideShutter(shutter);
        }

        private RectTransform BuildDoorHalf(Shutter shutter, string name, int firstSprite)
        {
            var half = new GameObject(name, typeof(RectTransform));
            half.transform.SetParent(shutter.doors.transform, false);
            PlaceTopLeft(half.transform, 0f, 0f, DoorWidth, DoorHeight);

            for (int layer = 0; layer < 3; layer++)
            {
                Image image = Box(half.transform, layer == 0 ? "Plate" : "SeamLight", 0f, 0f, DoorWidth, DoorHeight, Color.white);
                image.sprite = doorSprites[firstSprite + layer];
                if (layer == 1) shutter.haloLights.Add(image);
                if (layer == 2) shutter.brightLights.Add(image);
            }
            return (RectTransform)half.transform;
        }

        private void BuildShutterLock(Shutter shutter)
        {
            var root = new GameObject("Lock", typeof(RectTransform));
            root.transform.SetParent(shutter.doors.transform, false);
            PlaceTopLeft(root.transform, 0f, 0f, 160f, 160f);
            ((RectTransform)root.transform).pivot = new Vector2(0.5f, 0.5f);
            ((RectTransform)root.transform).anchoredPosition = new Vector2(DoorWidth * 0.5f, -LockCentreY);
            shutter.lockRoot = root;

            CreateCentred(root.transform, "Base", lockSprites[0], 159f, Color.white);

            var ring = new GameObject("Ring", typeof(RectTransform));
            ring.transform.SetParent(root.transform, false);
            shutter.lockRing = (RectTransform)ring.transform;
            PositionRT(shutter.lockRing, Vector2.zero, new Vector2(0.5f, 0.5f), new Vector2(159f, 159f));
            CreateCentred(shutter.lockRing, "NotchEdges", lockSprites[1], 159f, Color.white);
            shutter.stateLights.Add(CreateCentred(shutter.lockRing, "Notches", lockSprites[2], 159f, LAMP_AMBER));

            shutter.haloLights.Add(CreateCentred(root.transform, "CoreGlow", GetGlowSprite(), 130f, LAMP_AMBER));
            Image core = CreateCentred(root.transform, "Core", lockSprites[3], 51f, LAMP_AMBER);
            shutter.brightLights.Add(core);
            shutter.lockCore = core.rectTransform;
        }

        private static Image CreateCentred(Transform parent, string name, Sprite sprite, float size, Color color)
        {
            Image image = CreatePlainImage(parent, name, color);
            image.sprite = sprite;
            PositionRT(image, Vector2.zero, new Vector2(0.5f, 0.5f), new Vector2(size, size));
            return image;
        }

        // ============================
        // Poses
        // ============================

        private static void HideShutter(Shutter shutter)
        {
            shutter.doors.SetActive(false);
            shutter.surround.SetActive(false);
        }

        /// <summary>Takes every shutter off the screen and gives the bays their usual status back.</summary>
        private void OpenShutters()
        {
            bool reloading = false;
            foreach (Bay bay in bays)
            {
                if (bay?.shutter == null) continue;
                reloading |= bay.reloading;
                bay.reloading = false;
                HideShutter(bay.shutter);
            }
            if (reloading) RefreshBayStates();
        }

        /// <summary>Draws one bay's shutter at <paramref name="time"/> on its timeline.</summary>
        private void PoseShutter(Bay bay, float time, string status)
        {
            Shutter shutter = bay.shutter;
            if (time >= ShutterEnd)
            {
                HideShutter(shutter);
                if (bay.reloading)
                {
                    bay.reloading = false;
                    SetBayState(Array.IndexOf(bays, bay), false, false);
                }
                return;
            }

            float closed = time < ShutterOpenStart
                ? Mathf.Pow(Mathf.Clamp01(time / ShutterCloseTime), 2f)
                : 1f - Mathf.SmoothStep(0f, 1f, (time - ShutterOpenStart) / ShutterOpenTime);

            Color color = time >= ShutterUnlockStart ? ACCENT_BRIGHT
                : time >= ShutterSealStart + ShutterSealTime * 0.8f ? LAMP_RED
                : LAMP_AMBER;

            bool moving = time > 0f;
            shutter.doors.SetActive(moving);
            shutter.surround.SetActive(moving);

            float gap = (1f - closed) * DoorTravel;
            shutter.upper.anchoredPosition = new Vector2(0f, gap);
            shutter.lower.anchoredPosition = new Vector2(0f, -gap);

            // The lock only shows on shut doors: it turns to seal and turns back to release
            bool shut = closed >= 0.999f;
            shutter.lockRoot.SetActive(shut);
            if (shut)
            {
                float turn = Mathf.SmoothStep(0f, 1f, (time - ShutterSealStart) / ShutterSealTime)
                    - Mathf.SmoothStep(0f, 1f, (time - ShutterUnlockStart) / ShutterUnlockTime);
                shutter.lockRing.localRotation = Quaternion.Euler(0f, 0f, -120f * turn);
                shutter.lockCore.localRotation = Quaternion.Euler(0f, 0f, -60f * turn);
                float pop = 1f - Mathf.Clamp01((time - ShutterCloseTime) / 0.09f);
                shutter.lockRoot.transform.localScale = Vector3.one * (1f + 0.2f * pop);
            }

            foreach (Image light in shutter.stateLights) light.color = color;
            foreach (Image light in shutter.brightLights) light.color = Color.Lerp(color, Color.white, 0.45f);
            foreach (Image light in shutter.haloLights) light.color = new Color(color.r, color.g, color.b, 0.8f);

            bay.reloading = true;
            bay.status.text = status;
            bay.status.color = LAMP_AMBER;
            bay.lamp.Set(color, true);
        }

        /// <summary>Poses the shutters of the bays in use, each a little behind the one to its left.</summary>
        private void PoseShutters(float time, float earliest, string status)
        {
            int rank = 0;
            for (int i = 0; i < 3; i++)
            {
                if (!cardPanels[i].activeSelf || bays[i]?.shutter == null) continue;
                PoseShutter(bays[i], Mathf.Max(earliest, time - rank * ShutterStagger), status);
                rank++;
            }
        }

        /// <summary>
        /// Swaps the hand behind the shutters. A reroll shuts the doors on the old cards, writes the new ones while
        /// they are hidden and opens on them face-down; a new draft starts with the doors already sealed.
        /// </summary>
        private IEnumerator ShutterRoutine()
        {
            bool fresh = freshDraft;
            float time = fresh ? ShutterUnlockStart - ShutterFreshHold : 0f;
            float earliest = fresh ? ShutterSealStart + ShutterSealTime : 0f;
            string status = fresh ? "LOADING" : "RELOADING";

            int inUse = RestCards();

            if (fresh)
            {
                ApplyOfferToCards();
                offerApplied = true;
                RestCards();
                PoseShutters(time, earliest, status);
                // A new draft's offer arrives twice in one frame; only call it dealt once that frame is over
                yield return null;
                freshDraft = false;
            }
            else
            {
                float allShut = ShutterCloseTime + ShutterStagger * Mathf.Max(0, inUse - 1);
                int landed = 0;
                while (time < allShut)
                {
                    PoseShutters(time, earliest, status);
                    while (landed < inUse && time >= ShutterCloseTime + landed * ShutterStagger)
                    {
                        PlayShutterSound(shutterCloseClip, 0.55f + 0.04f * landed++);
                    }
                    yield return null;
                    time += Time.unscaledDeltaTime;
                }

                // Every door is shut: now it is safe to write the new offer onto the cards
                ApplyOfferToCards();
                offerApplied = true;
                RestCards();
                for (; landed < inUse; landed++) PlayShutterSound(shutterCloseClip, 0.55f + 0.04f * landed);
            }

            int count = RestCards();
            int released = 0;
            float end = ShutterEnd + ShutterStagger * Mathf.Max(0, count - 1);
            while (time < end)
            {
                PoseShutters(time, earliest, status);
                while (released < count && time >= ShutterOpenStart + released * ShutterStagger)
                {
                    PlayShutterSound(shutterOpenClip, 1.15f + 0.05f * released++);
                }
                yield return null;
                time += Time.unscaledDeltaTime;
            }

            dealRoutine = null;
            SettleCards();
        }

        /// <summary>The pitch only shapes the stand-in button click; a real shutter file plays as recorded.</summary>
        private void PlayShutterSound(AudioClip clip, float standInPitch)
        {
            PlaySfx(clip, clip == clickClip ? standInPitch : 1f);
        }

        // ============================
        // Door art
        // ============================

        private void CreateDoorSprites()
        {
            if (doorSprites != null) return;

            doorSprites = new[]
            {
                CreateDoorPlate(true), CreateSeamLight(true, false), CreateSeamLight(true, true),
                CreateDoorPlate(false), CreateSeamLight(false, false), CreateSeamLight(false, true)
            };
            lockSprites = new[] { CreateLockBase(), CreateLockNotches(16f, 23f, CARD_INK), CreateLockNotches(11f, 22f, Color.white), CreateLockCore() };
        }

        /// <summary>One half of the doors. Coordinates below are from the door's top-left corner.</summary>
        private Sprite CreateDoorPlate(bool upper)
        {
            var hull = new Color(0.150f, 0.190f, 0.275f, 1f);
            var plate = new Color(0.195f, 0.245f, 0.345f, 1f);
            var light = new Color(0.330f, 0.410f, 0.540f, 1f);
            var dark = new Color(0.085f, 0.105f, 0.160f, 1f);

            var outline = new List<Vector2>();
            if (upper)
            {
                outline.Add(new Vector2(0f, 0f));
                outline.Add(new Vector2(DoorPixelsWide, 0f));
                for (int i = DoorSeam.Length - 1; i >= 0; i--) outline.Add(DoorSeam[i]);
            }
            else
            {
                outline.AddRange(DoorSeam);
                outline.Add(new Vector2(DoorPixelsWide, DoorPixelsHigh));
                outline.Add(new Vector2(0f, DoorPixelsHigh));
            }
            Vector2[] shape = outline.ToArray();

            Vector2[] panel = upper
                ? new[] { new Vector2(10, 8), new Vector2(122, 8), new Vector2(122, 70), new Vector2(104, 88), new Vector2(28, 88), new Vector2(10, 70) }
                : new[] { new Vector2(28, 128), new Vector2(104, 128), new Vector2(122, 146), new Vector2(122, 193), new Vector2(10, 193), new Vector2(10, 146) };
            Vector2[] panelLight = upper
                ? new[] { new Vector2(122, 8), new Vector2(10, 8), new Vector2(10, 70), new Vector2(28, 88) }
                : new[] { new Vector2(10, 146), new Vector2(28, 128), new Vector2(104, 128) };

            float groove = upper ? -5f : 5f;
            float lip = upper ? -1f : 1f;

            return CreateGeneratedSprite("Shutter Door", DoorPixelsWide, DoorPixelsHigh, FilterMode.Point, (x, y) =>
            {
                int row = DoorPixelsHigh - 1 - y; // from the top
                var at = new Vector2(x + 0.5f, row + 0.5f);
                if (!InPolygon(shape, at)) return Color.clear;

                if (Mathf.Abs(DistanceToSeam(at, lip)) < 0.6f) return light;
                if (DistanceToSeam(at, groove) < 1.6f) return dark;
                if (!InPolygon(shape, at + Vector2.left) || !InPolygon(shape, at + Vector2.right) ||
                    !InPolygon(shape, at + Vector2.up) || !InPolygon(shape, at + Vector2.down)) return CARD_INK;

                // Dashes down both edges
                if (x >= 3 && x <= 5 || x >= DoorPixelsWide - 6 && x <= DoorPixelsWide - 4)
                {
                    int first = upper ? 10 : 128;
                    int last = upper ? 88 : 196;
                    if (row >= first && row < last && (row - first) % 12 < 6) return light;
                }

                if (upper && x >= 44 && x < 94 && (x - 44) % 10 < 6) // vents
                {
                    if (row >= 14 && row <= 28) return CARD_INK;
                    if (row == 29) return light;
                }
                if (!upper && x >= 36 && x <= 96 && row >= 169 && row <= 186 && (row - 169) % 7 < 3) return CARD_INK;

                if (DistanceToLine(panelLight, at) < 0.7f) return light;
                if (DistanceToLine(panel, at) < 0.7f || DistanceToLine(new[] { panel[panel.Length - 1], panel[0] }, at) < 0.7f)
                    return dark;
                return InPolygon(panel, at) ? plate : hull;
            });
        }

        /// <summary>The strip of light beside a half's seam: a soft halo, or the thin bright line inside it.</summary>
        private Sprite CreateSeamLight(bool upper, bool core)
        {
            float offset = upper ? -5f : 5f;
            return CreateGeneratedSprite("Shutter Seam Light", DoorPixelsWide, DoorPixelsHigh, FilterMode.Point, (x, y) =>
            {
                var at = new Vector2(x + 0.5f, DoorPixelsHigh - 0.5f - y);
                float distance = DistanceToSeam(at, offset);
                if (core) return distance < 0.6f ? Color.white : Color.clear;
                return new Color(1f, 1f, 1f, 0.75f * Mathf.Exp(-distance * distance / 8f));
            });
        }

        private Sprite CreateLockBase()
        {
            var rim = new Color(0.330f, 0.410f, 0.540f, 1f);
            var bed = new Color(0.085f, 0.105f, 0.160f, 1f);
            return CreateGeneratedSprite("Shutter Lock", 53, 53, FilterMode.Point, (x, y) =>
            {
                float radius = Vector2.Distance(new Vector2(x, y), new Vector2(26f, 26f));
                if (radius > 25.4f) return Color.clear;
                if (radius > 23.4f) return CARD_INK;
                if (radius > 19.4f) return rim;
                return radius > 15.4f ? bed : CARD_INK;
            });
        }

        /// <summary>Three notches around the lock's ring, one at the top.</summary>
        private Sprite CreateLockNotches(float halfAngle, float reach, Color color)
        {
            return CreateGeneratedSprite("Shutter Lock Notches", 53, 53, FilterMode.Point, (x, y) =>
            {
                var from = new Vector2(x - 26f, y - 26f);
                float radius = from.magnitude;
                if (radius <= 15.4f || radius > reach + 0.4f) return Color.clear;
                float fromTop = Mathf.Repeat(Mathf.Atan2(from.y, from.x) * Mathf.Rad2Deg - 90f + 60f, 120f) - 60f;
                return Mathf.Abs(fromTop) <= halfAngle ? color : Color.clear;
            });
        }

        private Sprite CreateLockCore()
        {
            var hexagon = new Vector2[6];
            for (int i = 0; i < 6; i++)
            {
                float angle = i * 60f * Mathf.Deg2Rad;
                hexagon[i] = new Vector2(8.5f + 8.4f * Mathf.Cos(angle), 8.5f + 8.4f * Mathf.Sin(angle));
            }
            return CreateGeneratedSprite("Shutter Lock Core", 17, 17, FilterMode.Point,
                (x, y) => InPolygon(hexagon, new Vector2(x + 0.5f, y + 0.5f)) ? Color.white : Color.clear);
        }

        private static bool InPolygon(Vector2[] points, Vector2 at)
        {
            bool inside = false;
            for (int i = 0, j = points.Length - 1; i < points.Length; j = i++)
            {
                if (points[i].y > at.y != points[j].y > at.y &&
                    at.x < (points[j].x - points[i].x) * (at.y - points[i].y) / (points[j].y - points[i].y) + points[i].x)
                {
                    inside = !inside;
                }
            }
            return inside;
        }

        private static float DistanceToLine(Vector2[] points, Vector2 at)
        {
            float best = float.MaxValue;
            for (int i = 1; i < points.Length; i++)
            {
                Vector2 along = points[i] - points[i - 1];
                float k = Mathf.Clamp01(Vector2.Dot(at - points[i - 1], along) / along.sqrMagnitude);
                best = Mathf.Min(best, Vector2.Distance(at, points[i - 1] + along * k));
            }
            return best;
        }

        /// <summary>Distance to the seam moved down by <paramref name="offset"/> door pixels.</summary>
        private static float DistanceToSeam(Vector2 at, float offset)
        {
            return DistanceToLine(DoorSeam, at - new Vector2(0f, offset));
        }

        private void DestroyShutterSprites()
        {
            if (doorSprites != null) foreach (Sprite sprite in doorSprites) DestroyGeneratedSprite(sprite);
            if (lockSprites != null) foreach (Sprite sprite in lockSprites) DestroyGeneratedSprite(sprite);
        }
    }
}
