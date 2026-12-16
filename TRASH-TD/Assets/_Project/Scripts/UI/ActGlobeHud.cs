using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TrashTD.Audio;
using TrashTD.Data;

namespace TrashTD.UI
{
    /// <summary>
    /// The tactical display over the act selection globe (<see cref="ActWorldMapScreen"/>): a target square that closes in on the
    /// chosen act with crosshairs, a range ring and a coordinate callout, a longitude tape along the bottom and a latitude tape on
    /// the left that slide as the globe turns, a few readouts, and dim recon contacts on the ground. Every coordinate is real: it is
    /// read off the globe. Nothing here can be pressed, and nothing moves the globe. When the screen opens
    /// (<see cref="StartIntro"/>) the parts come on one after another, and the square only closes in once they have. It
    /// ticks as the tapes' marks pass, beeps on locking and blips as it types (<see cref="ActGlobeSounds"/>). It also writes
    /// the bearing ring's numbers and the satellites' names beside the sky drawn in the globe's picture (<see cref="ActGlobeSky"/>),
    /// where they are clear of the screen's other parts, and runs the satellites (<see cref="ActGlobeSatellites"/>).
    ///
    /// The lines are one mesh, rebuilt only when something in it has changed. All sizes are canvas units from the middle of the
    /// screen, and the parts at the edges follow the screen's size. <see cref="Tick"/> is called by the screen, after the globe's.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class ActGlobeHud : MaskableGraphic
    {
        private struct Contact
        {
            public Vector2 Site;
            public string Name;
            public Text Label;
            public Vector2 Position;
            public bool Visible;
        }

        // ---- The target
        private const float Cell = ActGlobe.CellSize;
        private const float SquareHalf = 96f;             // the square when it has closed in
        private const float SquareStart = 300f;           // and where it starts from
        private const float SquareCorner = 36f;
        private const float LockTime = 0.4f;
        private const float LettersPerSecond = 60f;       // the callout is typed out once the square has closed
        private const float RingDegrees = 11f;            // the range ring, on the ground
        private const float PingEvery = 4f;
        private const float PingTime = 1f;
        private const float PingSteps = 12f;              // the ping moves in steps, like the rest of the pixel art
        private const float TargetDepth = 0.15f;          // nearer the globe's edge than this, the target is out of view

        // ---- The tapes and readouts
        private const float Line = 2f;
        private const float FrameEdge = 24f;
        private const float FrameCorner = 32f;
        private const float LongitudeHalf = 400f;         // half the length of the bottom tape
        private const float LongitudeScale = 10f;         // canvas units per degree
        private const int LongitudeLabelEvery = 20;
        private const float LatitudeHalf = 220f;
        private const float LatitudeScale = 8f;
        private const int LatitudeLabelEvery = 10;
        private const int TickEvery = 5;
        private const int SmallText = 12;
        private const float RestAltitude = 420f;          // what ALT reads over the whole globe, in kilometres

        private static readonly Color32 Faint = new Color32(0x00, 0x59, 0x1f, 150);
        private static readonly Color32 Low = new Color32(0x06, 0x7b, 0x30, 255);
        private static readonly Color32 ContactColour = new Color32(0x09, 0x99, 0x37, 255);
        private static readonly Color32 Mid = new Color32(0x10, 0xbc, 0x43, 255);
        private static readonly Color Reading = new Color(0.45f, 0.78f, 0.56f, 1f);
        private static readonly Color Plate = new Color(0.010f, 0.030f, 0.020f, 0.72f);

        private ActGlobe globe;
        private readonly Contact[] contacts =
        {
            MakeContact(33f, -10f, "NO SIGNAL"), MakeContact(50f, 25f, "CRATER 07"), MakeContact(-6f, 8f, "RUINS 12"),
            MakeContact(38f, 64f, "DEAD ZONE"), MakeContact(55f, 92f, "RUINS 03"), MakeContact(-31f, 22f, "NO SIGNAL"),
            MakeContact(-43f, 73f, "RUINS 21"), MakeContact(-10f, 173f, "CRATER 15"), MakeContact(-18f, -76f, "RUINS 09"),
            MakeContact(42f, -92f, "DEAD ZONE"), MakeContact(-28f, -135f, "NO SIGNAL"), MakeContact(86f, 60f, "POLAR CAP")
        };

        /// <summary>A region's name written on the ground, like a place name on a map.</summary>
        private sealed class Region
        {
            public Vector2 Site;
            public Text Label;
            public float Width;
            public Vector2 Position;
            public bool Visible;
        }

        private const float RegionGap = 200f;             // a region's name ends this far left of its act's marker
        private const float RegionRise = 22f;             // and sits this far above it, clear of the crosshair

        // ---- Opening: when each part comes on, in seconds (the globe is drawn in meanwhile)
        private const float FrameAt = 0.1f;
        private const float TapesAt = 0.25f;
        private const float ReadoutsAt = 0.4f;
        private const float ContactsAt = 0.5f;
        private const float ContactsEvery = 0.06f;
        private const float TargetAt = 0.6f;
        private const float RegionsAt = 0.7f;
        private const float IntroEnd = 1.5f;
        private const float Flicker = 0.12f;              // a part flickers this long as it comes on
        private const float TickGap = 0.04f;              // the turning ticks are never closer together than this
        /// <summary>The longest step the opening takes in one frame: a slow frame (the screen is built as it opens) must not skip it.</summary>
        public const float LongestOpeningStep = 1f / 30f;
        private const int RegionText = 12;
        private static readonly Color RegionColour = new Color32(0x8f, 0xf5, 0xad, 255);
        private readonly List<Region> regions = new List<Region>();

        // ---- The sky's labels
        private static readonly Vector2 SatelliteLabelOffset = new Vector2(16f, 22f);   // a name's near end, from its satellite
        private const float SatelliteClear = 12f;         // cells: a name this near the globe (in its air), or over it, is not written
        private readonly Text[] ringLabels = new Text[360 / ActGlobeSky.RingLabelEvery];
        private readonly Text[] satelliteLabels = new Text[ActGlobeSky.Orbits.Length];
        private ActGlobeSatellites satellites;

        private ActData target;
        private Color32 targetColour;
        private Vector2 targetPosition;
        private bool targetVisible;
        private float lockTime;
        private float pingTime;
        private int pingStep = -1;

        private Text callout;
        private Image calloutPlate;
        private string calloutFull = string.Empty;
        private Text readout;
        private Text live;
        private readonly List<Text> longitudeLabels = new List<Text>();
        private readonly List<Text> latitudeLabels = new List<Text>();

        private ActGlobe.View drawnView;
        private Vector2 drawnSize;
        private Vector2 centrePlace;
        private string readoutShown;
        private Vector3Int readoutKey;
        private bool dirty = true;
        private float introTime = IntroEnd;
        private Vector2Int tickMark;
        private bool tickMarkKnown;
        private float lastTick;

        private static Contact MakeContact(float latitude, float longitude, string name) => new Contact { Site = new Vector2(latitude, longitude), Name = name };

        public static ActGlobeHud Create(ActGlobe globe)
        {
            var go = new GameObject("Hud", typeof(RectTransform), typeof(CanvasRenderer), typeof(ActGlobeHud));
            go.transform.SetParent(globe.transform, false);
            var hud = go.GetComponent<ActGlobeHud>();
            hud.globe = globe;
            hud.raycastTarget = false;
            RectTransform rect = hud.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = Vector2.zero;
            hud.Build();
            return hud;
        }

        private void Build()
        {
            satellites = ActGlobeSatellites.Create(transform, globe); // first, so every label is written over them
            for (int i = 0; i < contacts.Length; i++)
            {
                contacts[i].Label = AddText("Contact", TextAnchor.MiddleLeft, ContactColour);
                contacts[i].Label.text = contacts[i].Name;
            }
            for (int i = 0; i < Mathf.CeilToInt(2f * LongitudeHalf / LongitudeScale / LongitudeLabelEvery) + 1; i++)
            {
                longitudeLabels.Add(AddText("Longitude", TextAnchor.MiddleCenter, Reading));
            }
            for (int i = 0; i < Mathf.CeilToInt(2f * LatitudeHalf / LatitudeScale / LatitudeLabelEvery) + 1; i++)
            {
                latitudeLabels.Add(AddText("Latitude", TextAnchor.MiddleLeft, Reading));
            }

            for (int i = 0; i < ringLabels.Length; i++)
            {
                ringLabels[i] = AddText("Bearing", TextAnchor.MiddleCenter, ContactColour);
                ringLabels[i].text = (i * ActGlobeSky.RingLabelEvery).ToString("000");
            }
            for (int i = 0; i < satelliteLabels.Length; i++)
            {
                satelliteLabels[i] = AddText("Satellite", TextAnchor.MiddleLeft, ContactColour);
                satelliteLabels[i].text = ActGlobeSky.Orbits[i].Name;
            }

            readout = AddText("Readout", TextAnchor.LowerLeft, Reading);
            readout.lineSpacing = 1.5f;
            live = AddText("Live", TextAnchor.LowerLeft, Mid);
            live.text = "LIVE";

            calloutPlate = UiKit.MakeImage(transform, "CalloutPlate", Plate, null, false);
            calloutPlate.rectTransform.pivot = Vector2.zero;
            calloutPlate.rectTransform.sizeDelta = new Vector2(214f, 92f);
            callout = AddText("Callout", TextAnchor.UpperLeft, Reading);
            callout.lineSpacing = 1.5f;
        }

        private Text AddText(string name, TextAnchor alignment, Color colour)
        {
            Text text = UiKit.MakeText(transform, name, string.Empty, SmallText, alignment, colour, FontStyle.Normal,
                HorizontalWrapMode.Overflow, VerticalWrapMode.Overflow, false);
            RectTransform rect = text.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(
                alignment == TextAnchor.MiddleCenter ? 0.5f : 0f,
                alignment == TextAnchor.UpperLeft ? 1f : alignment == TextAnchor.LowerLeft ? 0f : 0.5f);
            rect.sizeDelta = new Vector2(120f, 20f);
            return text;
        }

        // ─────────────────────────────────────────────────────
        //  What the readouts say (static and pure, so it can be tested)
        // ─────────────────────────────────────────────────────

        /// <summary>"15.2N 020.0W".</summary>
        public static string FormatPlace(Vector2 site) => FormatLatitude(site.x) + " " + FormatLongitude(site.y);

        public static string FormatLatitude(float latitude) => Format(latitude, "00.0", 'N', 'S');

        public static string FormatLongitude(float longitude) => Format(longitude, "000.0", 'E', 'W');

        private static string Format(float value, string format, char positive, char negative)
        {
            return Mathf.Abs(value).ToString(format, System.Globalization.CultureInfo.InvariantCulture) + (value < 0f ? negative : positive);
        }

        /// <summary>The map square a place is in, like "27-P": a zone every 6 degrees east, a letter every 8 degrees north (no I or O).</summary>
        public static string FormatGrid(Vector2 site)
        {
            const string bands = "CDEFGHJKLMNPQRSTUVWX";
            int zone = Mathf.Clamp(Mathf.FloorToInt((site.y + 180f) / 6f), 0, 59) + 1;
            int band = Mathf.Clamp(Mathf.FloorToInt((site.x + 80f) / 8f), 0, bands.Length - 1);
            return zone.ToString("00") + "-" + bands[band];
        }

        // ─────────────────────────────────────────────────────
        //  Running
        // ─────────────────────────────────────────────────────

        /// <summary>Writes the acts' region names on the globe (an act with no <see cref="ActData.regionName"/> has none).</summary>
        public void SetRegions(IReadOnlyList<ActData> acts)
        {
            foreach (Region region in regions) DestroyNow(region.Label.gameObject);
            regions.Clear();
            foreach (ActData act in acts)
            {
                if (act == null || string.IsNullOrWhiteSpace(act.regionName)) continue;
                Text label = AddText("Region", TextAnchor.MiddleCenter, RegionColour);
                label.fontSize = RegionText;
                // Spaced out, as a map writes the name of a region
                label.text = string.Join(" ", act.regionName.ToUpperInvariant().ToCharArray());
                regions.Add(new Region { Site = act.globePosition, Label = label, Width = label.text.Length * RegionText });
            }
            dirty = true;
        }

        private static void DestroyNow(GameObject what)
        {
            what.SetActive(false);
            if (Application.isPlaying) Object.Destroy(what);
            else Object.DestroyImmediate(what);
        }

        /// <summary>The screen has opened: the parts come on one by one, then the square closes in.</summary>
        public void StartIntro()
        {
            introTime = 0f;
            lockTime = 0f;
            tickMarkKnown = false;
            dirty = true;
        }

        private bool Introducing => introTime < IntroEnd;

        /// <summary>Whether a part that comes on at this time shows yet (it flickers for a moment first).</summary>
        private bool Shows(float at)
        {
            if (introTime < at) return false;
            float since = introTime - at;
            return since > Flicker || Mathf.Repeat(since * 25f, 1f) < 0.5f;
        }

        /// <summary>Aims at an act: the square closes in on it again and its callout is typed out.</summary>
        public void SetTarget(ActData act, Color colour)
        {
            target = act;
            targetColour = colour;
            lockTime = 0f;
            pingTime = 0f;
            pingStep = -1;
            targetVisible = false;
            calloutFull = act == null ? string.Empty
                : "TARGET " + act.actNumber.ToString("00") + "\nLAT  " + FormatLatitude(act.globePosition.x)
                  + "\nLON  " + FormatLongitude(act.globePosition.y) + "\nGRID " + FormatGrid(act.globePosition);
            dirty = true;
        }

        public void Tick(float dt)
        {
            ActGlobe.View view = globe.Current;
            Vector2 size = globe.ScreenSize;
            // Its last frame too, so what it hid is put back
            bool introducing = Introducing;
            if (introducing) introTime += Mathf.Min(dt, LongestOpeningStep);
            bool moved = dirty || introducing || size != drawnSize || view.Yaw != drawnView.Yaw || view.Pitch != drawnView.Pitch || view.Radius != drawnView.Radius
                || view.Centre != drawnView.Centre;
            if (moved)
            {
                drawnView = view;
                drawnSize = size;
                if (ActGlobe.TryUnproject(ActGlobe.FocusPoint, view, out Vector2 place)) centrePlace = place;
                PlaceTarget();
                PlaceContacts();
                PlaceRegions();
                PlaceTapeLabels();
                PlaceRingLabels();
                PlaceReadouts();
            }
            satellites.Tick(Shows(ContactsAt));
            PlaceSatelliteLabels(); // they fly on with the globe at rest

            bool animated = RunTarget(dt);
            TickAsItTurns();
            UpdateReadout();
            readout.enabled = Shows(ReadoutsAt);
            live.enabled = Shows(ReadoutsAt) && Mathf.Repeat(Time.unscaledTime, 1.2f) < 0.8f;
            if (moved || animated) SetVerticesDirty();
            dirty = false;
        }

        /// <summary>Closes the square, types the callout and runs the ping. True when the lines have changed.</summary>
        private bool RunTarget(float dt)
        {
            if (!targetVisible || !Shows(TargetAt))
            {
                if (Introducing) lockTime = 0f;
                callout.text = string.Empty;
                calloutPlate.enabled = false;
                return false;
            }

            bool closing = lockTime < LockTime;
            lockTime += dt;
            if (closing && lockTime >= LockTime) ActGlobeSounds.Play(SfxId.UiGlobeLock, 0.6f);
            int letters = Mathf.Clamp(Mathf.FloorToInt((lockTime - LockTime) * LettersPerSecond), 0, calloutFull.Length);
            if (callout.text.Length < letters)
            {
                // A blip for every other new letter that is not a space
                for (int i = callout.text.Length; i < letters; i++)
                {
                    if (i % 2 == 0 && !char.IsWhiteSpace(calloutFull[i])) ActGlobeSounds.Play(SfxId.UiGlobeType, 0.35f, Random.Range(0.94f, 1.06f));
                }
            }
            if (callout.text.Length != letters) callout.text = calloutFull.Substring(0, letters);
            bool showsPlate = !closing;
            bool changed = closing || calloutPlate.enabled != showsPlate;
            calloutPlate.enabled = showsPlate;
            if (closing) return true;

            pingTime += dt;
            float ping = Mathf.Repeat(pingTime, PingEvery);
            int step = ping < PingTime ? Mathf.FloorToInt(ping * PingSteps) : -1;
            changed |= step != pingStep;
            pingStep = step;
            return changed;
        }

        /// <summary>A tick each time a 5 degree mark of either tape passes its pointer, as on a dial.</summary>
        private void TickAsItTurns()
        {
            var mark = new Vector2Int(Mathf.FloorToInt(centrePlace.x / TickEvery), Mathf.FloorToInt(centrePlace.y / TickEvery));
            if (tickMarkKnown && mark != tickMark && !Introducing && Time.unscaledTime - lastTick > TickGap)
            {
                lastTick = Time.unscaledTime;
                ActGlobeSounds.Play(SfxId.UiGlobeTick, 0.3f, Random.Range(0.92f, 1.08f));
            }
            tickMark = mark;
            tickMarkKnown = true;
        }

        private void PlaceTarget()
        {
            bool visible = false;
            if (target != null)
            {
                targetPosition = globe.GetCanvasPosition(target.globePosition, out float depth);
                visible = depth > TargetDepth;
            }
            if (visible && !targetVisible) lockTime = 0f; // it came back into view
            targetVisible = visible;

            Vector2 corner = targetPosition + new Vector2(SquareHalf + 44f, SquareHalf + 44f);
            calloutPlate.rectTransform.anchorMin = calloutPlate.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            calloutPlate.rectTransform.anchoredPosition = corner;
            callout.rectTransform.anchoredPosition = corner + new Vector2(12f, 82f);
        }

        private void PlaceContacts()
        {
            // None under the target's square, name or callout
            Rect taken = new Rect(targetPosition.x - SquareHalf - 130f, targetPosition.y - SquareHalf - 60f, 2f * SquareHalf + 430f, 2f * SquareHalf + 220f);
            // Nor over the tapes, or with a name that runs off the screen
            Vector2 half = drawnSize * 0.5f;
            for (int i = 0; i < contacts.Length; i++)
            {
                Vector2 position = globe.GetCanvasPosition(contacts[i].Site, out float depth);
                bool visible = depth > 0.3f && Shows(ContactsAt + i * ContactsEvery) && !(targetVisible && taken.Contains(position))
                    && position.x > 110f - half.x && position.x + 18f + contacts[i].Name.Length * SmallText < half.x
                    && position.y > 90f - half.y && position.y < half.y - 20f;
                contacts[i].Position = position;
                contacts[i].Visible = visible;
                contacts[i].Label.enabled = visible;
                contacts[i].Label.rectTransform.anchoredPosition = position + new Vector2(18f, 0f);
            }
        }

        private void PlaceRegions()
        {
            // Left of its act and a little above it, like a place name beside a town; not over the tapes or the header
            Vector2 half = drawnSize * 0.5f;
            foreach (Region region in regions)
            {
                Vector2 act = globe.GetCanvasPosition(region.Site, out float depth);
                region.Position = new Vector2(Snap(act.x - RegionGap - region.Width * 0.5f), Snap(act.y + RegionRise));
                float left = region.Position.x - region.Width * 0.5f - 34f, right = region.Position.x + region.Width * 0.5f + 34f;
                bool underHeader = region.Position.y > half.y - 210f && left < 600f - half.x;
                region.Visible = depth > 0.3f && Shows(RegionsAt) && left > 110f - half.x && right < half.x && Mathf.Abs(region.Position.y) < half.y - 90f && !underHeader;
                region.Label.enabled = region.Visible;
                region.Label.rectTransform.anchoredPosition = region.Position;
            }
        }

        // ---- The sky's labels: only where they are clear of everything else, and not while the globe is away

        private void PlaceRingLabels()
        {
            const float width = 3f * SmallText;
            for (int i = 0; i < ringLabels.Length; i++)
            {
                Vector2 at = globe.ToCanvas(ActGlobeSky.RingLabelPlace(drawnView, i * ActGlobeSky.RingLabelEvery));
                ringLabels[i].enabled = !globe.IsAway && Shows(TapesAt) && IsClear(at.x - width * 0.5f, at.y, width);
                ringLabels[i].rectTransform.anchoredPosition = at;
            }
        }

        private void PlaceSatelliteLabels()
        {
            ActGlobe.View view = globe.Current;
            for (int i = 0; i < satelliteLabels.Length; i++)
            {
                ActGlobeSky.Orbit orbit = ActGlobeSky.Orbits[i];
                Vector2 cells = ActGlobeSky.SatellitePlace(orbit, view, globe.SkyTime, out _);
                // On the side away from the globe, so the name never runs over it
                float width = orbit.Name.Length * SmallText;
                bool onLeft = cells.x < view.Centre.x;
                Vector2 at = globe.ToCanvas(cells) + new Vector2(onLeft ? -SatelliteLabelOffset.x - width : SatelliteLabelOffset.x, SatelliteLabelOffset.y);
                Vector2 nearEnd = new Vector2(onLeft ? at.x + width : at.x, at.y) / Cell;
                bool clearOfGlobe = (nearEnd - view.Centre).magnitude > view.Radius + SatelliteClear;
                bool visible = !globe.IsAway && Shows(ContactsAt) && clearOfGlobe && IsClear(at.x, at.y, width);
                Text label = satelliteLabels[i];
                if (label.enabled != visible) label.enabled = visible;
                if (label.rectTransform.anchoredPosition != at) label.rectTransform.anchoredPosition = at;
            }
        }

        /// <summary>
        /// Whether a line of small text (its left end, the middle of its height, and its width) is clear of the tapes, the header,
        /// the buttons and the readouts, and on the screen.
        /// </summary>
        private bool IsClear(float left, float y, float width)
        {
            Vector2 half = drawnSize * 0.5f;
            float right = left + width;
            if (left < 110f - half.x || right > half.x - 16f || y < 90f - half.y || y > half.y - 24f) return false;
            if (left < 620f - half.x && y > half.y - 210f) return false;          // the header
            if (left < 300f - half.x && y < 240f - half.y) return false;          // BACK and the readouts
            if (right > half.x - 400f && y < 380f - half.y) return false;         // the act buttons and DEPLOY
            return !(right > half.x - 380f && y > half.y - 140f);                 // QA SANDBOX
        }

        // ---- The tapes: the place at the globe's focus point is under their pointers

        private float LongitudeTapeY => -drawnSize.y * 0.5f + FrameEdge;

        private float LatitudeTapeX => -drawnSize.x * 0.5f + FrameEdge;

        private static float TapeCentre => ActGlobe.FocusPoint.x * Cell;

        private static float Snap(float value) => Mathf.Round(value / Line) * Line;

        private void PlaceTapeLabels()
        {
            float first = Mathf.Ceil((centrePlace.y - LongitudeHalf / LongitudeScale) / LongitudeLabelEvery) * LongitudeLabelEvery;
            for (int i = 0; i < longitudeLabels.Count; i++)
            {
                float degrees = first + i * LongitudeLabelEvery;
                float along = (degrees - centrePlace.y) * LongitudeScale;
                longitudeLabels[i].enabled = along <= LongitudeHalf && Shows(TapesAt);
                longitudeLabels[i].rectTransform.anchoredPosition = new Vector2(TapeCentre + Snap(along), LongitudeTapeY + 32f);
                int shown = Mathf.RoundToInt(Mathf.Repeat(degrees + 180f, 360f) - 180f);
                longitudeLabels[i].text = Mathf.Abs(shown).ToString("000") + (shown == 0 || shown == -180 ? "" : shown < 0 ? "W" : "E");
            }

            first = Mathf.Ceil((centrePlace.x - LatitudeHalf / LatitudeScale) / LatitudeLabelEvery) * LatitudeLabelEvery;
            for (int i = 0; i < latitudeLabels.Count; i++)
            {
                float degrees = first + i * LatitudeLabelEvery;
                float along = (degrees - centrePlace.x) * LatitudeScale;
                latitudeLabels[i].enabled = along <= LatitudeHalf && Mathf.Abs(degrees) <= 90f && Shows(TapesAt);
                latitudeLabels[i].rectTransform.anchoredPosition = new Vector2(LatitudeTapeX + 26f, Snap(along));
                int shown = Mathf.RoundToInt(degrees);
                latitudeLabels[i].text = Mathf.Abs(shown).ToString("00") + (shown == 0 ? "" : shown < 0 ? "S" : "N");
            }
        }

        // ---- The readouts, above BACK

        private Vector2 ReadoutCorner => new Vector2(-drawnSize.x * 0.5f + 64f, -drawnSize.y * 0.5f + 112f);

        private void PlaceReadouts()
        {
            readout.rectTransform.anchoredPosition = ReadoutCorner;
            live.rectTransform.anchoredPosition = ReadoutCorner + new Vector2(20f, 66f);
        }

        private void UpdateReadout()
        {
            Vector2 pointer = Pointer.current != null ? Pointer.current.position.ReadValue() : new Vector2(-1f, -1f);
            bool onGlobe = globe.TryGetPlace(pointer, out Vector2 place);
            int altitude = Mathf.RoundToInt(RestAltitude * Mathf.Pow(ActGlobe.RestRadius / drawnView.Radius, 2.2f));
            string state = !targetVisible ? "OUT OF VIEW" : lockTime < LockTime ? "ACQUIRING" : "ACQUIRED";

            // Only worded again when a shown digit has changed
            var key = new Vector3Int(onGlobe ? Mathf.RoundToInt(place.x * 10f) : 9999, onGlobe ? Mathf.RoundToInt(place.y * 10f) : 9999, altitude);
            if (key == readoutKey && ReferenceEquals(state, readoutShown)) return;
            readoutKey = key;
            readoutShown = state;
            readout.text = "TGT " + state + "\nALT " + altitude.ToString("000") + " KM\nPTR " + (onGlobe ? FormatPlace(place) : "--.- ---.-");
        }

        // ─────────────────────────────────────────────────────
        //  The lines
        // ─────────────────────────────────────────────────────

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (globe == null || drawnSize.x <= 0f) return;

            if (Shows(FrameAt)) DrawFrame(mesh);
            if (Shows(TapesAt)) DrawTapes(mesh);
            foreach (Contact contact in contacts)
            {
                if (contact.Visible) DrawBox(mesh, contact.Position, 10f, 8f, Line, ContactColour);
            }
            // The lamp beside LIVE
            if (Shows(ReadoutsAt)) AddRect(mesh, ReadoutCorner.x, ReadoutCorner.y + 68f, 10f, 10f, Mid);
            foreach (Region region in regions)
            {
                // A short rule either side of the name
                if (!region.Visible) continue;
                float y = Snap(region.Position.y) - Line * 0.5f, gap = region.Width * 0.5f + 10f;
                AddRect(mesh, region.Position.x - gap - 24f, y, 24f, Line, Mid);
                AddRect(mesh, region.Position.x + gap, y, 24f, Line, Mid);
            }
            if (targetVisible && Shows(TargetAt)) DrawTarget(mesh);
        }

        private void DrawFrame(VertexHelper mesh)
        {
            Vector2 half = drawnSize * 0.5f - new Vector2(FrameEdge, FrameEdge);
            DrawCorners(mesh, Vector2.zero, half, FrameCorner, Line, Low);
        }

        private void DrawTapes(VertexHelper mesh)
        {
            float y = LongitudeTapeY, centre = TapeCentre;
            AddRect(mesh, centre - LongitudeHalf, y, 2f * LongitudeHalf, Line, Low);
            for (float d = Mathf.Ceil((centrePlace.y - LongitudeHalf / LongitudeScale) / TickEvery) * TickEvery; ; d += TickEvery)
            {
                float along = (d - centrePlace.y) * LongitudeScale;
                if (along > LongitudeHalf) break;
                bool labelled = Mathf.RoundToInt(d) % LongitudeLabelEvery == 0;
                AddRect(mesh, centre + Snap(along), y, Line, labelled ? 18f : 8f, labelled ? Mid : Low);
            }
            for (int i = 0; i < 4; i++) AddRect(mesh, centre - i * Line, y - 4f - i * Line, (2 * i + 1) * Line, Line, Mid);

            float x = LatitudeTapeX;
            AddRect(mesh, x, -LatitudeHalf, Line, 2f * LatitudeHalf, Low);
            for (float d = Mathf.Ceil((centrePlace.x - LatitudeHalf / LatitudeScale) / TickEvery) * TickEvery; ; d += TickEvery)
            {
                float along = (d - centrePlace.x) * LatitudeScale;
                if (along > LatitudeHalf) break;
                if (Mathf.Abs(d) > 90f) continue;
                bool labelled = Mathf.RoundToInt(d) % LatitudeLabelEvery == 0;
                AddRect(mesh, x, Snap(along), labelled ? 18f : 8f, Line, labelled ? Mid : Low);
            }
            for (int i = 0; i < 4; i++) AddRect(mesh, x - 4f - i * Line, -i * Line, Line, (2 * i + 1) * Line, Mid);
        }

        private void DrawTarget(VertexHelper mesh)
        {
            float k = Mathf.Clamp01(lockTime / LockTime);
            k = 1f - (1f - k) * (1f - k);
            float half = Mathf.Round(Mathf.Lerp(SquareStart, SquareHalf, k) / Cell) * Cell;
            Vector2 at = targetPosition;
            Vector2 edge = drawnSize * 0.5f;

            // Crosshairs, from the square out to the edges of the screen; the one to the right starts past the act's name
            float right = Mathf.Max(half, 50f + ActWorldMapScreen.GetNameWidth(target)) + 12f;
            AddRect(mesh, -edge.x, at.y - Line * 0.5f, at.x - half - 12f + edge.x, Line, Faint);
            AddRect(mesh, at.x + right, at.y - Line * 0.5f, edge.x - at.x - right, Line, Faint);
            AddRect(mesh, at.x - Line * 0.5f, at.y + half + 12f, Line, edge.y - at.y - half - 12f, Faint);
            AddRect(mesh, at.x - Line * 0.5f, -edge.y, Line, at.y - half - 12f + edge.y, Faint);

            DrawCorners(mesh, at, new Vector2(half, half), SquareCorner, Cell, targetColour);
            // Short marks inwards from the middle of the sides (not on the right, where the name is)
            AddRect(mesh, at.x - half, at.y - Cell * 0.5f, 16f, Cell, targetColour);
            AddRect(mesh, at.x - Cell * 0.5f, at.y + half - 16f, Cell, 16f, targetColour);
            AddRect(mesh, at.x - Cell * 0.5f, at.y - half, Cell, 16f, targetColour);
            if (k < 1f) return;

            Color32 soft = targetColour;
            soft.a = 130;
            DrawGroundRing(mesh, RingDegrees, true, soft);
            if (pingStep > 0) DrawGroundRing(mesh, RingDegrees * pingStep / PingSteps, false, soft);

            // The leader to the callout: up from the square's corner, then along under the text
            Vector2 corner = at + new Vector2(SquareHalf, SquareHalf);
            for (float d = 8f; d < 44f; d += Cell) AddRect(mesh, corner.x + d, corner.y + d, Cell, Cell, targetColour);
            AddRect(mesh, corner.x + 44f, corner.y + 44f, calloutPlate.rectTransform.sizeDelta.x, Line, targetColour);
        }

        /// <summary>A circle on the ground round the target, bent with the globe, in the globe's own pixels.</summary>
        private void DrawGroundRing(VertexHelper mesh, float degrees, bool dashed, Color32 colour)
        {
            float radius = degrees * Mathf.Deg2Rad;
            float latitude = target.globePosition.x * Mathf.Deg2Rad;
            int count = Mathf.Clamp(Mathf.CeilToInt(2f * Mathf.PI * drawnView.Radius * Mathf.Sin(radius) * 1.1f), 24, 1600);
            Vector2 last = new Vector2(float.NaN, 0f);
            for (int i = 0; i < count; i++)
            {
                float angle = 2f * Mathf.PI * i / count;
                if (dashed && Mathf.FloorToInt(i * 48f / count) % 2 == 1) continue;

                float up = Mathf.Asin(Mathf.Clamp(Mathf.Sin(latitude) * Mathf.Cos(radius) + Mathf.Cos(latitude) * Mathf.Sin(radius) * Mathf.Cos(angle), -1f, 1f));
                float across = Mathf.Atan2(Mathf.Sin(angle) * Mathf.Sin(radius) * Mathf.Cos(latitude), Mathf.Cos(radius) - Mathf.Sin(latitude) * Mathf.Sin(up));
                Vector2 at = globe.GetCanvasPosition(new Vector2(up * Mathf.Rad2Deg, target.globePosition.y + across * Mathf.Rad2Deg), out float depth);
                if (depth <= 0f || at == last) continue;
                last = at;
                AddRect(mesh, at.x - Cell * 0.5f, at.y - Cell * 0.5f, Cell, Cell, colour);
            }
        }

        /// <summary>Four L-shaped corners round a point.</summary>
        private static void DrawCorners(VertexHelper mesh, Vector2 at, Vector2 half, float length, float width, Color32 colour)
        {
            for (int i = 0; i < 4; i++)
            {
                bool right = i % 2 == 1, top = i / 2 == 1;
                float x = at.x + (right ? half.x : -half.x), y = at.y + (top ? half.y : -half.y);
                AddRect(mesh, right ? x - length : x, top ? y - width : y, length, width, colour);
                // The upright stops short of the corner, which is drawn already (it would show on a see-through colour)
                AddRect(mesh, right ? x - width : x, top ? y - length : y + width, width, length - width, colour);
            }
        }

        /// <summary>A small square outline with a gap in the middle of each side.</summary>
        private static void DrawBox(VertexHelper mesh, Vector2 at, float half, float corner, float width, Color32 colour)
        {
            DrawCorners(mesh, at, new Vector2(half, half), corner, width, colour);
            AddRect(mesh, at.x - width, at.y - width, 2f * width, 2f * width, colour);
        }

        internal static void AddRect(VertexHelper mesh, float x, float y, float width, float height, Color32 colour)
        {
            if (width <= 0f || height <= 0f) return;
            int first = mesh.currentVertCount;
            mesh.AddVert(new Vector3(x, y), colour, Vector2.zero);
            mesh.AddVert(new Vector3(x, y + height), colour, Vector2.zero);
            mesh.AddVert(new Vector3(x + width, y + height), colour, Vector2.zero);
            mesh.AddVert(new Vector3(x + width, y), colour, Vector2.zero);
            mesh.AddTriangle(first, first + 1, first + 2);
            mesh.AddTriangle(first + 2, first + 3, first);
        }
    }
}
