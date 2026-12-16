using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TrashTD.UI
{
    /// <summary>
    /// The globe of the act selection screen (<see cref="ActWorldMapScreen"/>): where it is turned to, how it moves, and its
    /// picture. It is drawn by one shader (ActGlobe.shader) into a small texture, one pixel per cell of
    /// <see cref="CellSize"/> canvas units, from a flat world map (Resources/UI/globe/ActGlobeWorld.png: longitude -180 to 180
    /// across, latitude 90 at the top; repaint it freely in the stage map's greens), with smog drifting over it
    /// (Resources/UI/globe/ActGlobeSmog.png, a grey picture of the same layout: lighter is thicker), and space behind it
    /// (<see cref="ActGlobeSky"/>: stars, a bearing ring and orbit tracks; the satellites fly over the picture in
    /// <see cref="ActGlobeSatellites"/>). The picture is only redrawn when the globe has moved, and at each step of the smog
    /// (twice a second), so a globe at rest costs almost nothing. <see cref="Open"/> draws it in from the top, like a screen
    /// warming up.
    ///
    /// Dragging spins it in any direction and lets it coast; it cannot be tipped over a pole. <see cref="Face"/> turns a place
    /// on it to the front, <see cref="Dive"/> flies down to the place and <see cref="Rise"/> is the same flight backwards.
    /// Places are (latitude, longitude) in degrees. Everything is measured from the middle of the screen, so the globe sits
    /// the same on any screen shape. <see cref="Tick"/> is called by the screen.
    /// </summary>
    [RequireComponent(typeof(RawImage))]
    public sealed class ActGlobe : MonoBehaviour, IInitializePotentialDragHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        /// <summary>How the globe is turned (radians) and where it is, in cells from the middle of the screen (y up).</summary>
        public struct View
        {
            public float Yaw;
            public float Pitch;
            public float Roll;
            public float Radius;
            public Vector2 Centre;
        }

        // ---- The picture
        public const float CellSize = 4f;                 // canvas units per pixel of the globe
        private const string ShaderPath = "Shaders/ActGlobe";
        private const string WorldPath = "UI/globe/ActGlobeWorld";
        private const string SmogPath = "UI/globe/ActGlobeSmog";
        /// <summary>How often the smog drifts on (and a few stars twinkle), in seconds: the only redraw of a globe at rest.</summary>
        public const float SmogStep = 0.5f;
        private const float SmogDrift = 1f / 360f;        // how far a layer of smog drifts each step, in texture widths
        private const float OpenTime = 0.55f;             // drawing the picture in, from the top
        // The stage map's own greens, dark to bright; the shaded side of the globe moves down this ramp
        private static readonly Color32[] Ramp =
        {
            new Color32(0x00, 0x0f, 0x08, 255), new Color32(0x01, 0x18, 0x0c, 255), new Color32(0x00, 0x29, 0x10, 255),
            new Color32(0x00, 0x32, 0x13, 255), new Color32(0x01, 0x3d, 0x17, 255), new Color32(0x00, 0x4a, 0x1b, 255),
            new Color32(0x00, 0x59, 0x1f, 255), new Color32(0x02, 0x63, 0x28, 255), new Color32(0x06, 0x7b, 0x30, 255),
            new Color32(0x09, 0x99, 0x37, 255), new Color32(0x10, 0xbc, 0x43, 255), new Color32(0x25, 0xdf, 0x5a, 255),
        };
        private static readonly int CellsId = Shader.PropertyToID("_Cells");
        private static readonly int GlobeId = Shader.PropertyToID("_Globe");
        private static readonly int TurnId = Shader.PropertyToID("_Turn");
        private static readonly int RampId = Shader.PropertyToID("_Ramp");
        private static readonly int SmogTexId = Shader.PropertyToID("_SmogTex");
        private static readonly int SmogId = Shader.PropertyToID("_Smog");
        private static readonly int RevealId = Shader.PropertyToID("_Reveal");
        private static readonly int SkyTexId = Shader.PropertyToID("_SkyTex");

        // ---- The globe at rest, in cells: low and to the right, its axis tilted, running off two edges of the screen
        public const float RestRadius = 220f;
        private const float RestRoll = -0.38f;
        private static readonly Vector2 RestCentre = new Vector2(72f, -91f);
        /// <summary>Where a place that is turned to the front ends up, in cells from the middle of the screen.</summary>
        public static readonly Vector2 FocusPoint = new Vector2(-5f, 0f);

        // ---- Movement
        private const float MaxPitch = 1.2f;              // how far it tips towards a pole: any act from 40 degrees south to 60 north can face the player
        private const float MaxSpin = 6f;                 // radians per second
        private const float SpinFade = 3f;                // how fast a thrown globe slows down
        private const float TurnSpeed = 7f;
        private const float DiveTime = 0.75f;
        private const float DiveGrowth = 5f;
        private const float HoldTime = 0.08f;             // held still this long before letting go: no throw

        private View view;
        private Vector2 spin;                             // yaw and pitch per second
        private bool turning;
        private View turnTarget;

        private Vector2 diveSite;
        private View diveStart;
        private float dive;                               // 0: the whole globe, 1: down at the place
        private int diveDirection;

        private bool dragging;
        private int dragPointer;
        private Vector2 lastDragPoint;
        private float lastDragTime;

        private RawImage image;
        private RectTransform area;
        private Texture2D world;
        private Texture2D smog;
        private ActGlobeSky sky;
        private float smogTime;
        private int smogStep;
        private float reveal = 1f;                        // how much of the picture is drawn, from the top
        private Material material;
        private RenderTexture picture;
        private Vector2Int pictureCells;
        private bool moved = true;

        public View Current => view;

        /// <summary>The screen's size in canvas units (the picture itself can be a little larger).</summary>
        public Vector2 ScreenSize => area.rect.size;

        /// <summary>0 for the whole globe, 1 when it has dived all the way down to a place.</summary>
        public float DiveProgress => dive;

        /// <summary>Diving in (and, at the end of the dive, down there).</summary>
        public bool IsDivingIn => diveDirection > 0;

        /// <summary>The picture is still being drawn in (<see cref="Open"/>).</summary>
        public bool IsOpening => reveal < 1f;

        /// <summary>True from the start of a dive until the globe is whole again.</summary>
        public bool IsAway => dive > 0f || diveDirection != 0;

        /// <summary>How long the satellites have flown, in seconds (<see cref="ActGlobeSky.SatellitePlace"/>).</summary>
        public float SkyTime => smogTime;

        /// <summary>A step of the globe's ramp of greens, 0 (darkest) to 11.</summary>
        public static Color32 RampColour(int step) => Ramp[Mathf.Clamp(step, 0, Ramp.Length - 1)];

        /// <summary>The sky behind the globe as painted, once the picture has been drawn.</summary>
        public ActGlobeSky Sky => sky;

        public static ActGlobe Create(Transform parent)
        {
            var go = new GameObject("Globe", typeof(RectTransform), typeof(RawImage), typeof(ActGlobe));
            go.transform.SetParent(parent, false);
            var globe = go.GetComponent<ActGlobe>();
            globe.image = go.GetComponent<RawImage>();
            globe.image.color = Ramp[0]; // until the first picture is drawn
            globe.area = (RectTransform)parent;
            UiKit.Stretch((RectTransform)go.transform);
            globe.view = Facing(Vector2.zero);
            return globe;
        }

        // ─────────────────────────────────────────────────────
        //  Where things are (static and pure, so it can be tested)
        // ─────────────────────────────────────────────────────

        /// <summary>
        /// Where a place (latitude, longitude) appears, in cells from the middle of the screen. <paramref name="depth"/> is 1
        /// at the front of the globe, 0 at its edge and negative behind it.
        /// </summary>
        public static Vector2 Project(Vector2 site, View from, out float depth)
        {
            float latitude = site.x * Mathf.Deg2Rad;
            float longitude = site.y * Mathf.Deg2Rad - from.Yaw;
            float up = Mathf.Sin(latitude);
            float front = Mathf.Cos(latitude) * Mathf.Cos(longitude);
            float sinPitch = Mathf.Sin(from.Pitch), cosPitch = Mathf.Cos(from.Pitch);
            float sinRoll = Mathf.Sin(from.Roll), cosRoll = Mathf.Cos(from.Roll);

            float x = Mathf.Cos(latitude) * Mathf.Sin(longitude);
            float y = up * cosPitch - front * sinPitch;
            depth = up * sinPitch + front * cosPitch;
            return from.Centre + from.Radius * new Vector2(x * cosRoll - y * sinRoll, x * sinRoll + y * cosRoll);
        }

        /// <summary>The place seen at a point (in cells from the middle of the screen): <see cref="Project"/> backwards. False beside the globe.</summary>
        public static bool TryUnproject(Vector2 cells, View from, out Vector2 site)
        {
            Vector2 p = (cells - from.Centre) / from.Radius;
            float front = 1f - p.sqrMagnitude;
            site = Vector2.zero;
            if (front < 0f) return false;

            float sinPitch = Mathf.Sin(from.Pitch), cosPitch = Mathf.Cos(from.Pitch);
            float sinRoll = Mathf.Sin(from.Roll), cosRoll = Mathf.Cos(from.Roll);
            float x = p.x * cosRoll + p.y * sinRoll;
            float y = p.y * cosRoll - p.x * sinRoll;
            float z = Mathf.Sqrt(front);
            float longitude = (from.Yaw + Mathf.Atan2(x, z * cosPitch - y * sinPitch)) * Mathf.Rad2Deg;
            site = new Vector2(Mathf.Asin(Mathf.Clamp(y * cosPitch + z * sinPitch, -1f, 1f)) * Mathf.Rad2Deg, Mathf.Repeat(longitude + 180f, 360f) - 180f);
            return true;
        }

        /// <summary>The resting globe turned so that this place sits at <see cref="FocusPoint"/>.</summary>
        public static View Facing(Vector2 site)
        {
            Vector2 offset = (FocusPoint - RestCentre) / RestRadius;
            float sinRoll = Mathf.Sin(RestRoll), cosRoll = Mathf.Cos(RestRoll);
            float x = offset.x * cosRoll + offset.y * sinRoll;
            float y = offset.y * cosRoll - offset.x * sinRoll;
            float z = Mathf.Sqrt(1f - x * x - y * y);

            float latitude = site.x * Mathf.Deg2Rad;
            float across = Mathf.Asin(Mathf.Clamp(x / Mathf.Max(0.001f, Mathf.Cos(latitude)), -1f, 1f));
            float pitch = Mathf.Atan2(Mathf.Sin(latitude), Mathf.Cos(latitude) * Mathf.Cos(across)) - Mathf.Atan2(y, z);
            return new View
            {
                Yaw = site.y * Mathf.Deg2Rad - across,
                Pitch = Mathf.Clamp(pitch, -MaxPitch, MaxPitch), // a place near a pole comes as close as the globe can tip
                Roll = RestRoll,
                Radius = RestRadius,
                Centre = RestCentre
            };
        }

        /// <summary>The way from one angle to another round the shorter side.</summary>
        private static float ShortestTurn(float from, float to) => Mathf.Atan2(Mathf.Sin(to - from), Mathf.Cos(to - from));

        // ─────────────────────────────────────────────────────
        //  Moving
        // ─────────────────────────────────────────────────────

        /// <summary>Turns a place to the front: smoothly, or at once (which also ends a dive).</summary>
        public void Face(Vector2 site, bool instant)
        {
            spin = Vector2.zero;
            if (!instant)
            {
                if (IsAway) return;
                turnTarget = Facing(site);
                turning = true;
                dragging = false;
                return;
            }

            turning = false;
            dive = 0f;
            diveDirection = 0;
            view = Facing(site);
            moved = true;
        }

        /// <summary>Draws the picture in from the top over a moment, behind a bright scan line.</summary>
        public void Open()
        {
            reveal = 0f;
            moved = true;
        }

        /// <summary>Flies down to a place from wherever the globe is turned now.</summary>
        public void Dive(Vector2 site)
        {
            if (IsAway) return;
            StartFlight(site, view, 1);
        }

        /// <summary>Flies back up from a place to the whole globe, or turns round in mid-air when it was still diving there.</summary>
        public void Rise(Vector2 site)
        {
            if (dive > 0f && dive < 1f && diveSite == site)
            {
                diveDirection = -1;
                return;
            }

            dive = 1f;
            StartFlight(site, Facing(site), -1);
        }

        private void StartFlight(Vector2 site, View start, int direction)
        {
            diveSite = site;
            diveStart = start;
            diveDirection = direction;
            turning = false;
            dragging = false;
            spin = Vector2.zero;
            ApplyDive();
        }

        private void ApplyDive()
        {
            float k = dive * dive * (3f - 2f * dive);
            view.Yaw = diveStart.Yaw + ShortestTurn(diveStart.Yaw, diveSite.y * Mathf.Deg2Rad) * k;
            view.Pitch = Mathf.Lerp(diveStart.Pitch, diveSite.x * Mathf.Deg2Rad, k);
            view.Roll = Mathf.Lerp(diveStart.Roll, 0f, k);
            view.Radius = diveStart.Radius * Mathf.Pow(DiveGrowth, k);

            // The place itself goes straight to the middle of the screen; the globe is put wherever that needs it to be
            Vector2 from = Project(diveSite, diveStart, out _);
            view.Centre = Vector2.zero;
            view.Centre = Vector2.Lerp(from, Vector2.zero, k) - Project(diveSite, view, out _);
            moved = true;
        }

        /// <summary>Moves the globe on and redraws it if it needs it. Returns true when it was redrawn.</summary>
        public bool Tick(float dt)
        {
            if (reveal < 1f)
            {
                reveal = Mathf.Min(1f, reveal + Mathf.Min(dt, ActGlobeHud.LongestOpeningStep) / OpenTime);
                moved = true;
            }
            smogTime += dt;
            int step = Mathf.FloorToInt(smogTime / SmogStep);
            if (step != smogStep)
            {
                smogStep = step;
                moved = true; // the smog drifts, and a few stars twinkle
            }

            if (diveDirection != 0)
            {
                dive = Mathf.Clamp01(dive + diveDirection * dt / DiveTime);
                ApplyDive();
                if (dive <= 0f) diveDirection = 0;
            }
            else if (turning)
            {
                float k = 1f - Mathf.Exp(-TurnSpeed * dt);
                float yaw = ShortestTurn(view.Yaw, turnTarget.Yaw);
                float pitch = turnTarget.Pitch - view.Pitch;
                turning = Mathf.Abs(yaw) + Mathf.Abs(pitch) > 0.002f;
                Turn(new Vector2(yaw, pitch) * (turning ? k : 1f));
            }
            else if (!dragging && spin != Vector2.zero)
            {
                Turn(spin * dt);
                spin *= Mathf.Exp(-SpinFade * dt);
                if (Mathf.Abs(spin.x) + Mathf.Abs(spin.y) < 0.03f) spin = Vector2.zero;
            }

            return Draw();
        }

        private void Turn(Vector2 by)
        {
            view.Yaw += by.x;
            view.Pitch = Mathf.Clamp(view.Pitch + by.y, -MaxPitch, MaxPitch);
            moved = true;
        }

        // ─────────────────────────────────────────────────────
        //  Dragging (drags that start on a marker bubble up to here too)
        // ─────────────────────────────────────────────────────

        /// <summary>A finger or the mouse is put down: a spinning globe stops under it.</summary>
        public void OnInitializePotentialDrag(PointerEventData eventData) => spin = Vector2.zero;

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (dragging || IsAway || !TryGetPoint(eventData, out lastDragPoint)) return;
            dragging = true;
            dragPointer = eventData.pointerId;
            lastDragTime = Time.unscaledTime;
            turning = false;
            spin = Vector2.zero;
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (!dragging || eventData.pointerId != dragPointer || !TryGetPoint(eventData, out Vector2 point)) return;

            Vector2 by = DragToTurn(point - lastDragPoint);
            lastDragPoint = point;
            Turn(by);

            // Remember the speed for the throw
            Vector2 speed = by / Mathf.Max(Time.unscaledDeltaTime, 0.001f);
            spin = Vector2.Lerp(spin, speed, 0.5f);
            spin = new Vector2(Mathf.Clamp(spin.x, -MaxSpin, MaxSpin), Mathf.Clamp(spin.y, -MaxSpin, MaxSpin));
            lastDragTime = Time.unscaledTime;
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (!dragging || eventData.pointerId != dragPointer) return;
            dragging = false;
            if (Time.unscaledTime - lastDragTime > HoldTime) spin = Vector2.zero;
        }

        /// <summary>The turn that moves the front of the globe by this much on the canvas.</summary>
        public static Vector2 DragToTurn(Vector2 canvasDelta)
        {
            Vector2 by = canvasDelta / (CellSize * RestRadius);
            float sinRoll = Mathf.Sin(RestRoll), cosRoll = Mathf.Cos(RestRoll);
            return new Vector2(-(by.x * cosRoll + by.y * sinRoll), by.x * sinRoll - by.y * cosRoll);
        }

        /// <summary>The place under a point of the screen (the mouse). False when it is beside the globe.</summary>
        public bool TryGetPlace(Vector2 screenPoint, out Vector2 site)
        {
            site = Vector2.zero;
            return TryGetPoint(screenPoint, out Vector2 point) && TryUnproject(point / CellSize, view, out site);
        }

        private bool TryGetPoint(PointerEventData eventData, out Vector2 point) => TryGetPoint(eventData.position, out point);

        private bool TryGetPoint(Vector2 screenPoint, out Vector2 point)
        {
            Canvas root = image.canvas != null ? image.canvas.rootCanvas : null;
            Camera eventCamera = root == null || root.renderMode == RenderMode.ScreenSpaceOverlay ? null : root.worldCamera;
            return RectTransformUtility.ScreenPointToLocalPointInRectangle(area, CrtDisplay.ScreenToPicture(screenPoint), eventCamera, out point);
        }

        private void OnDisable()
        {
            dragging = false;
            spin = Vector2.zero;
        }

        // ─────────────────────────────────────────────────────
        //  The picture
        // ─────────────────────────────────────────────────────

        /// <summary>Where a place appears on the canvas, from the middle of the screen, snapped to the globe's pixels.</summary>
        public Vector2 GetCanvasPosition(Vector2 site, out float depth) => ToCanvas(Project(site, view, out depth));

        /// <summary>A point in cells from the middle of the screen, on the canvas, snapped to the middle of its pixel.</summary>
        public Vector2 ToCanvas(Vector2 cells)
        {
            Vector2 half = (Vector2)GetCells() * 0.5f;
            return new Vector2(Mathf.Floor(cells.x + half.x) + 0.5f - half.x, Mathf.Floor(cells.y + half.y) + 0.5f - half.y) * CellSize;
        }

        private Vector2Int GetCells()
        {
            Vector2 size = area.rect.size;
            // The canvas is a hair over its size at times (1920.0001), which is no reason for another cell
            return new Vector2Int(Mathf.Max(1, Mathf.CeilToInt(size.x / CellSize - 0.01f)), Mathf.Max(1, Mathf.CeilToInt(size.y / CellSize - 0.01f)));
        }

        private bool Draw()
        {
            Vector2Int cells = GetCells();
            // The texture's contents can be lost (the app was in the background, the screen was resized)
            bool lost = picture == null || !picture.IsCreated();
            if (!moved && !lost && cells == pictureCells) return false;
            if (!Prepare()) return false;

            if (picture == null || cells != pictureCells)
            {
                ReleasePicture();
                picture = new RenderTexture(cells.x, cells.y, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default)
                {
                    name = "ActGlobe",
                    filterMode = FilterMode.Point,
                    wrapMode = TextureWrapMode.Clamp,
                    useMipMap = false,
                    antiAliasing = 1
                };
                pictureCells = cells;
                image.texture = picture;
                image.color = Color.white;
                // Whole cells, so the picture can be a little larger than the screen
                RectTransform rect = image.rectTransform;
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
                rect.anchoredPosition = Vector2.zero;
                rect.sizeDelta = (Vector2)cells * CellSize;
            }

            material.SetVector(CellsId, new Vector4(cells.x, cells.y));
            material.SetVector(GlobeId, new Vector4(view.Centre.x, view.Centre.y, view.Radius));
            material.SetVector(TurnId, new Vector4(view.Yaw, view.Pitch, view.Roll));
            // The two layers drift apart at different speeds, so the smog changes shape as it goes
            material.SetVector(SmogId, new Vector4(Mathf.Repeat(smogStep * SmogDrift, 1f), Mathf.Repeat(smogStep * SmogDrift * 0.6f, 1f), smog != null ? 1f : 0f));
            material.SetVector(RevealId, new Vector4(reveal, 0f));
            sky.Paint(view, cells, smogStep);
            material.SetTexture(SkyTexId, sky.Texture);

            RenderTexture before = RenderTexture.active;
            Graphics.Blit(world, picture, material);
            RenderTexture.active = before;
            moved = false;
            return true;
        }

        /// <summary>Loads the shader and the world map the first time. False when one is missing (the globe stays a dark screen).</summary>
        private bool Prepare()
        {
            if (material != null) return true;

            Shader shader = Resources.Load<Shader>(ShaderPath);
            world = Resources.Load<Texture2D>(WorldPath);
            if (shader == null || !shader.isSupported || world == null) return false;

            material = new Material(shader) { name = "ActGlobe" };
            smog = Resources.Load<Texture2D>(SmogPath);
            if (smog != null) material.SetTexture(SmogTexId, smog);
            sky = new ActGlobeSky();
            var ramp = new Vector4[Ramp.Length];
            for (int i = 0; i < ramp.Length; i++)
            {
                Color colour = Ramp[i];
                ramp[i] = QualitySettings.activeColorSpace == ColorSpace.Linear ? colour.linear : colour;
            }
            material.SetVectorArray(RampId, ramp);
            return true;
        }

        private void ReleasePicture()
        {
            if (picture == null) return;
            image.texture = null;
            picture.Release();
            Dispose(picture);
            picture = null;
        }

        private void OnDestroy()
        {
            ReleasePicture();
            sky?.Dispose();
            if (material != null) Dispose(material);
        }

        private static void Dispose(Object what)
        {
            if (Application.isPlaying) Destroy(what);
            else DestroyImmediate(what);
        }
    }
}
