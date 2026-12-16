using UnityEngine;
using UnityEngine.UI;

namespace TrashTD.UI
{
    /// <summary>
    /// The satellites of the act selection screen: a bright blip with a fading trail on each orbit of <see cref="ActGlobeSky"/>,
    /// flying along the tracks painted in the globe's picture. They are drawn over that picture, in its own pixels, so they glide
    /// a pixel at a time while the picture itself is only redrawn twice a second. One on the far half of its orbit is hidden
    /// while it is behind the globe. The mesh is rebuilt only when a blip has moved to another pixel or the globe has moved.
    /// <see cref="Tick"/> is called by <see cref="ActGlobeHud"/>, which also writes their names.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class ActGlobeSatellites : MaskableGraphic
    {
        private const float Cell = ActGlobe.CellSize;
        private const float TrailGap = 0.03f;             // radians between the dots of a trail
        private const int TrailDots = 6;
        private const int BlipColour = 11;                // steps of the globe's ramp
        private const int BlipEdgeColour = 9;
        private const float Rim = 1.3f;                   // cells past the globe's edge that are still its rim

        private ActGlobe globe;
        private bool shown;
        private float time;
        private ActGlobe.View drawnView;
        private readonly Vector2[] drawnBlips = new Vector2[ActGlobeSky.Orbits.Length];

        public static ActGlobeSatellites Create(Transform parent, ActGlobe globe)
        {
            var go = new GameObject("Satellites", typeof(RectTransform), typeof(CanvasRenderer), typeof(ActGlobeSatellites));
            go.transform.SetParent(parent, false);
            var satellites = go.GetComponent<ActGlobeSatellites>();
            satellites.globe = globe;
            satellites.raycastTarget = false;
            RectTransform rect = satellites.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = Vector2.zero;
            return satellites;
        }

        /// <summary>Flies them on to the globe's time; <paramref name="show"/> is off while the display is still coming on.</summary>
        public void Tick(bool show)
        {
            ActGlobe.View view = globe.Current;
            time = globe.SkyTime;
            bool changed = show != shown || view.Yaw != drawnView.Yaw || view.Pitch != drawnView.Pitch || view.Roll != drawnView.Roll
                || view.Radius != drawnView.Radius || view.Centre != drawnView.Centre;
            for (int i = 0; i < drawnBlips.Length; i++)
            {
                Vector2 blip = globe.ToCanvas(ActGlobeSky.SatellitePlace(ActGlobeSky.Orbits[i], view, time, out _));
                changed |= blip != drawnBlips[i];
                drawnBlips[i] = blip;
            }
            if (!changed) return;
            shown = show;
            drawnView = view;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (globe == null || !shown) return;

            foreach (ActGlobeSky.Orbit orbit in ActGlobeSky.Orbits)
            {
                float angle = orbit.Start + orbit.Speed * time;
                float behind = -Mathf.Sign(orbit.Speed);
                for (int dot = TrailDots; dot >= 1; dot--)
                {
                    Vector2 trail = ActGlobeSky.OnOrbit(orbit, drawnView, angle + behind * dot * TrailGap, out bool trailNear);
                    AddCell(mesh, trail, trailNear, Mathf.Max(3, BlipEdgeColour - dot));
                }
                Vector2 blip = ActGlobeSky.OnOrbit(orbit, drawnView, angle, out bool near);
                for (int dx = -1; dx <= 1; dx++)
                {
                    for (int dy = -1; dy <= 1; dy++)
                    {
                        AddCell(mesh, blip + new Vector2(dx, dy), near, dx == 0 && dy == 0 ? BlipColour : BlipEdgeColour);
                    }
                }
            }
        }

        /// <summary>One of the globe's pixels, at a point in cells from the middle of the screen, unless the globe hides it.</summary>
        private void AddCell(VertexHelper mesh, Vector2 cells, bool near, int colour)
        {
            if (!near && (cells - drawnView.Centre).magnitude < drawnView.Radius + Rim) return;
            Vector2 at = globe.ToCanvas(cells);
            ActGlobeHud.AddRect(mesh, at.x - Cell * 0.5f, at.y - Cell * 0.5f, Cell, Cell, ActGlobe.RampColour(colour));
        }
    }
}
