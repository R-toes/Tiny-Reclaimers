using System.Collections.Generic;
using UnityEngine;

namespace TrashTD.UI
{
    /// <summary>
    /// What lies behind the act selection globe (<see cref="ActGlobe"/>): stars and a few wrecks, fixed to the screen; a bearing
    /// ring round the globe, ticked every 5 degrees; and dashed orbit tracks, circles round the globe that turn with it as it
    /// spins, the near half of each passing in front of it. It is painted on the CPU into a small texture, one pixel per cell of
    /// the globe's picture, which ActGlobe.shader reads: red is a colour behind the globe and green one in front of it, each a
    /// step of the globe's ramp (0: nothing). The ring and the orbits are measured in globe radii, so they grow with the globe
    /// as it dives. The globe paints it each time it redraws: as it moves, and at rest each <see cref="ActGlobe.SmogStep"/>,
    /// when a few stars twinkle. The satellites themselves fly along the tracks smoothly in <see cref="ActGlobeSatellites"/>, and the
    /// ring's numbers and the satellites' names are written by <see cref="ActGlobeHud"/>.
    /// </summary>
    public sealed class ActGlobeSky
    {
        /// <summary>
        /// A satellite's orbit: a circle round the globe, fixed to it, so it swings round as the globe is spun. It is laid out as
        /// it looks on the screen with the resting globe turned to <see cref="LaidOutFacing"/> (Act 1): a flattened ring.
        /// </summary>
        public sealed class Orbit
        {
            public string Name;
            public float Size;        // its radius, in globe radii
            public float Axis;        // the direction of its long axis on the screen as laid out, degrees anticlockwise from the right
            public float Open;        // its short axis over its long one; positive: the near half is to the left of the axis
            public float Speed;       // radians per second along it; negative goes the other way
            public float Start;       // where its satellite starts, radians from the end of the long axis
            public int Track;         // the far half's step of the ramp
            public int Near;          // the near half's

            // The two axes of its circle on the globe itself (worked out once, from the lay-out)
            internal bool LaidOut;
            internal Vector3 Along;
            internal Vector3 Across;
        }

        /// <summary>The place the resting globe is turned to when the orbits look as <see cref="Orbit.Axis"/> and <see cref="Orbit.Open"/> say.</summary>
        public static readonly Vector2 LaidOutFacing = new Vector2(15f, -20f);

        public static readonly Orbit[] Orbits =
        {
            // A long, low orbit: out past the left of the screen, its near half sweeping across the bottom of the globe
            // (once round in 50 seconds)
            new Orbit { Name = "SAT-02", Size = 1.45f, Axis = 160.7f, Open = 0.22f, Speed = 2f * Mathf.PI / 50f, Start = 0.48f, Track = 5, Near = 10 },
            // A steeper one, mostly behind the globe, the other way round (60 seconds)
            new Orbit { Name = "SAT-07", Size = 1.3f, Axis = 121f, Open = -0.45f, Speed = -2f * Mathf.PI / 60f, Start = -0.62f, Track = 3, Near = 7 },
        };

        // ---- The bearing ring, just past the air round the globe
        private const float RingGap = 15f / ActGlobe.RestRadius;          // from the globe's edge, in globe radii
        private const float RingLabelGap = 25f / ActGlobe.RestRadius;     // where its numbers are written
        private const int RingColour = 5;
        private const int TickColour = 6;
        private const int LongTickColour = 9;
        public const int RingLabelEvery = 30;                             // degrees: also a long tick

        // ---- The orbit tracks
        private const float DashLength = 10f;                             // cells, round an orbit at rest (two thirds drawn)

        // ---- Stars and wrecks
        private const float StarShare = 0.0018f;                          // of the cells
        private const float TwinkleShare = 0.12f;                         // of the brighter stars, dimmed at each step
        private const int JunkBlock = 40;                                 // cells: at most one wreck in each block
        private const float JunkShare = 0.2f;
        private const float KeepClear = 14f;                              // cells round the globe with no stars, where the air glows
        // Little wrecks: '#' body, '=' panel, '.' debris
        private static readonly string[][] Junk =
        {
            new[] { "==#==", "  .  " }, new[] { "=##", " #. ", "  =" }, new[] { ".##", "##." }, new[] { "==#== .", "  .   ." }, new[] { "#=", ".." },
        };

        private const int ValueStep = 16;                                 // a step of the ramp, in the texture's bytes

        private struct Speck
        {
            public int X, Y;
            public int Colour;
            public bool Twinkles;
        }

        private readonly List<Speck> specks = new List<Speck>();
        private Color32[] pixels;
        private Vector2Int size;

        public Texture2D Texture { get; private set; }

        // ─────────────────────────────────────────────────────
        //  Where things are (static and pure, so it can be tested)
        // ─────────────────────────────────────────────────────

        /// <summary>A point of an orbit, in cells from the middle of the screen. <paramref name="near"/>: on the half in front of the globe.</summary>
        public static Vector2 OnOrbit(Orbit orbit, ActGlobe.View view, float angle, out bool near)
        {
            LayOut(orbit);
            Vector3 point = ToScreen(orbit.Size * (Mathf.Cos(angle) * orbit.Along + Mathf.Sin(angle) * orbit.Across), view);
            near = point.z > 0f;
            return view.Centre + view.Radius * (Vector2)point;
        }

        /// <summary>
        /// Puts the orbit's circle on the globe: as laid out on the screen, the circle's long axis lies flat on the screen and its
        /// short one leans out towards the viewer, so the half on the <see cref="Orbit.Open"/> side is the near one.
        /// </summary>
        private static void LayOut(Orbit orbit)
        {
            if (orbit.LaidOut) return;
            ActGlobe.View view = ActGlobe.Facing(LaidOutFacing);
            float axis = orbit.Axis * Mathf.Deg2Rad;
            var along = new Vector3(Mathf.Cos(axis), Mathf.Sin(axis), 0f);
            var across = new Vector3(-along.y * orbit.Open, along.x * orbit.Open, Mathf.Sqrt(Mathf.Max(0f, 1f - orbit.Open * orbit.Open)));
            orbit.Along = ToGlobe(along, view);
            orbit.Across = ToGlobe(across, view);
            orbit.LaidOut = true;
        }

        /// <summary>
        /// A direction on the globe (x east at longitude 0, y north, z out at latitude 0, longitude 0) as it is seen on the screen
        /// (x right, y up, z towards the viewer): the same turn as <see cref="ActGlobe.Project"/>.
        /// </summary>
        private static Vector3 ToScreen(Vector3 globe, ActGlobe.View view)
        {
            float sinYaw = Mathf.Sin(view.Yaw), cosYaw = Mathf.Cos(view.Yaw);
            float sinPitch = Mathf.Sin(view.Pitch), cosPitch = Mathf.Cos(view.Pitch);
            float sinRoll = Mathf.Sin(view.Roll), cosRoll = Mathf.Cos(view.Roll);
            float x = globe.x * cosYaw - globe.z * sinYaw;
            float front = globe.z * cosYaw + globe.x * sinYaw;
            float y = globe.y * cosPitch - front * sinPitch;
            float depth = globe.y * sinPitch + front * cosPitch;
            return new Vector3(x * cosRoll - y * sinRoll, x * sinRoll + y * cosRoll, depth);
        }

        /// <summary><see cref="ToScreen"/> backwards.</summary>
        private static Vector3 ToGlobe(Vector3 screen, ActGlobe.View view)
        {
            float sinYaw = Mathf.Sin(view.Yaw), cosYaw = Mathf.Cos(view.Yaw);
            float sinPitch = Mathf.Sin(view.Pitch), cosPitch = Mathf.Cos(view.Pitch);
            float sinRoll = Mathf.Sin(view.Roll), cosRoll = Mathf.Cos(view.Roll);
            float x = screen.x * cosRoll + screen.y * sinRoll;
            float y = screen.y * cosRoll - screen.x * sinRoll;
            float up = y * cosPitch + screen.z * sinPitch;
            float front = screen.z * cosPitch - y * sinPitch;
            return new Vector3(x * cosYaw + front * sinYaw, up, front * cosYaw - x * sinYaw);
        }

        /// <summary>Where an orbit's satellite is after this many seconds.</summary>
        public static Vector2 SatellitePlace(Orbit orbit, ActGlobe.View view, float time, out bool near)
        {
            return OnOrbit(orbit, view, orbit.Start + orbit.Speed * time, out near);
        }

        /// <summary>Where the ring's number for a bearing (degrees clockwise from up) is written, in cells from the middle of the screen.</summary>
        public static Vector2 RingLabelPlace(ActGlobe.View view, float degrees)
        {
            return view.Centre + view.Radius * (1f + RingLabelGap) * Bearing(degrees);
        }

        private static Vector2 Bearing(float degrees)
        {
            float angle = degrees * Mathf.Deg2Rad;
            return new Vector2(Mathf.Sin(angle), Mathf.Cos(angle));
        }

        // ─────────────────────────────────────────────────────
        //  Painting
        // ─────────────────────────────────────────────────────

        /// <summary>Paints the sky for the globe as it is now, <paramref name="step"/> steps of <see cref="ActGlobe.SmogStep"/> after it was made (which stars twinkle).</summary>
        public void Paint(ActGlobe.View view, Vector2Int cells, int step)
        {
            if (cells != size || Texture == null) Resize(cells);
            System.Array.Clear(pixels, 0, pixels.Length);

            PaintSpecks(view, step);
            PaintRing(view);
            foreach (Orbit orbit in Orbits) PaintOrbit(orbit, view);

            Texture.SetPixels32(pixels);
            Texture.Apply(false);
        }

        /// <summary>The step of the ramp painted at a point (in cells from the middle of the screen), behind the globe or in front of it.</summary>
        public int ColourAt(Vector2 cells, bool front)
        {
            int index = IndexOf(cells);
            if (index < 0) return 0;
            return (front ? pixels[index].g : pixels[index].r) / ValueStep;
        }

        public void Dispose()
        {
            if (Texture == null) return;
            if (Application.isPlaying) Object.Destroy(Texture);
            else Object.DestroyImmediate(Texture);
            Texture = null;
        }

        private void Resize(Vector2Int cells)
        {
            Dispose();
            size = cells;
            pixels = new Color32[cells.x * cells.y];
            Texture = new Texture2D(cells.x, cells.y, TextureFormat.RGBA32, false, true)
            {
                name = "ActGlobeSky",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave
            };
            PlaceSpecks();
        }

        /// <summary>The stars and wrecks, placed from the middle of the screen, so a wider screen only adds more at its sides.</summary>
        private void PlaceSpecks()
        {
            specks.Clear();
            int middleX = size.x / 2, middleY = size.y / 2;
            for (int y = 0; y < size.y; y++)
            {
                for (int x = 0; x < size.x; x++)
                {
                    int fromX = x - middleX, fromY = y - middleY;
                    if (Hash(fromX, fromY, 1) >= StarShare) continue;
                    float brightness = Hash(fromX, fromY, 2);
                    if (brightness > 0.985f)
                    {
                        // A bright star with four short rays
                        AddSpeck(x, y, 10, false);
                        AddSpeck(x + 1, y, 4, false);
                        AddSpeck(x - 1, y, 4, false);
                        AddSpeck(x, y + 1, 4, false);
                        AddSpeck(x, y - 1, 4, false);
                        continue;
                    }
                    AddSpeck(x, y, brightness > 0.93f ? 9 : brightness > 0.6f ? 6 : 3, brightness > 0.6f);
                }
            }

            for (int blockY = -middleY / JunkBlock - 1; blockY <= (size.y - middleY) / JunkBlock; blockY++)
            {
                for (int blockX = -middleX / JunkBlock - 1; blockX <= (size.x - middleX) / JunkBlock; blockX++)
                {
                    if (Hash(blockX, blockY, 3) >= JunkShare) continue;
                    string[] shape = Junk[Mathf.Min(Junk.Length - 1, (int)(Hash(blockX, blockY, 4) * Junk.Length))];
                    int left = middleX + blockX * JunkBlock + (int)(Hash(blockX, blockY, 5) * (JunkBlock - 8));
                    int top = middleY + blockY * JunkBlock + (int)(Hash(blockX, blockY, 6) * (JunkBlock - 4));
                    for (int row = 0; row < shape.Length; row++)
                    {
                        for (int column = 0; column < shape[row].Length; column++)
                        {
                            char part = shape[row][column];
                            if (part != ' ') AddSpeck(left + column, top - row, part == '#' ? 8 : part == '=' ? 6 : 4, false);
                        }
                    }
                }
            }
        }

        private void AddSpeck(int x, int y, int colour, bool twinkles)
        {
            if (x < 0 || y < 0 || x >= size.x || y >= size.y) return;
            specks.Add(new Speck { X = x, Y = y, Colour = colour, Twinkles = twinkles });
        }

        private void PaintSpecks(ActGlobe.View view, int step)
        {
            Vector2 globe = view.Centre + (Vector2)size * 0.5f;
            float clear = view.Radius + KeepClear;
            foreach (Speck speck in specks)
            {
                if ((new Vector2(speck.X + 0.5f, speck.Y + 0.5f) - globe).sqrMagnitude < clear * clear) continue;
                bool dimmed = speck.Twinkles && Hash(speck.X, speck.Y, 100 + step) < TwinkleShare;
                pixels[speck.Y * size.x + speck.X].r = (byte)((dimmed ? 3 : speck.Colour) * ValueStep);
            }
        }

        private void PaintRing(ActGlobe.View view)
        {
            float radius = view.Radius * (1f + RingGap);
            int count = Mathf.Clamp(Mathf.CeilToInt(2f * Mathf.PI * radius * 1.5f), 64, 40000);
            for (int i = 0; i < count; i++) Put(view.Centre + radius * Bearing(360f * i / count), RingColour, false);

            for (int degrees = 0; degrees < 360; degrees += 5)
            {
                bool labelled = degrees % RingLabelEvery == 0;
                Vector2 outward = Bearing(degrees);
                for (int length = 1; length <= (labelled ? 5 : 2); length++)
                {
                    Put(view.Centre + (radius + length) * outward, labelled ? LongTickColour : TickColour, false);
                }
            }
        }

        private void PaintOrbit(Orbit orbit, ActGlobe.View view)
        {
            float reach = orbit.Size * view.Radius;
            int count = Mathf.Clamp(Mathf.CeilToInt(2f * Mathf.PI * reach * 1.3f), 64, 40000);
            float dashes = Mathf.Max(24f, Mathf.Round(2f * Mathf.PI * orbit.Size * ActGlobe.RestRadius / DashLength));
            for (int i = 0; i < count; i++)
            {
                float turn = (float)i / count;
                if (Mathf.Repeat(turn * dashes, 1f) >= 2f / 3f) continue;
                Vector2 at = OnOrbit(orbit, view, turn * 2f * Mathf.PI, out bool near);
                Put(at, near ? orbit.Near : orbit.Track, near);
            }
        }

        /// <summary>Paints a cell (a point in cells from the middle of the screen) behind the globe or in front of it.</summary>
        private void Put(Vector2 cells, int colour, bool front)
        {
            int index = IndexOf(cells);
            if (index < 0) return;
            if (front) pixels[index].g = (byte)(colour * ValueStep);
            else pixels[index].r = (byte)(colour * ValueStep);
        }

        private int IndexOf(Vector2 cells)
        {
            if (pixels == null) return -1;
            int x = Mathf.FloorToInt(cells.x + size.x * 0.5f), y = Mathf.FloorToInt(cells.y + size.y * 0.5f);
            if (x < 0 || y < 0 || x >= size.x || y >= size.y) return -1;
            return y * size.x + x;
        }

        /// <summary>A number from 0 to 1 that only depends on its inputs, so the stars are the same each time.</summary>
        private static float Hash(int x, int y, int salt)
        {
            unchecked
            {
                uint h = (uint)x * 0x8da6b343u ^ (uint)y * 0xd8163841u ^ (uint)salt * 0xcb1ab31fu;
                h ^= h >> 15;
                h *= 0x2c1b3c6du;
                h ^= h >> 12;
                h *= 0x297a2d39u;
                h ^= h >> 15;
                return (h >> 8) / 16777216f;
            }
        }
    }
}
