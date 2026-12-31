using UnityEngine;
using UnityEngine.UIElements;

namespace LazyDude.EditorTools
{
    /// <summary>
    /// Where a <see cref="PartPicture"/> is drawn: a small stage seen from the side, 100 wide and 60 high, with the ground at
    /// <see cref="Ground"/>. The one who does it is orange, the one it is done to is blue. X goes to the right, Y down.
    /// </summary>
    public sealed class PartStage
    {
        /// <summary>The height on which they stand.</summary>
        public const float Ground = 52f;
        internal const float Width = 100f, Height = 60f;

        /// <summary>The one who does it.</summary>
        public static readonly Color Actor = new Color(0.93f, 0.57f, 0.31f);
        /// <summary>The one it is done to.</summary>
        public static readonly Color Target = new Color(0.42f, 0.66f, 0.92f);
        /// <summary>What hurts.</summary>
        public static readonly Color Strike = new Color(0.92f, 0.38f, 0.33f);
        /// <summary>What warns or shines.</summary>
        public static readonly Color Shine = new Color(0.95f, 0.8f, 0.4f);
        /// <summary>Ways and other hints.</summary>
        public static readonly Color Faint = new Color(1f, 1f, 1f, 0.3f);

        /// <summary>A person of a few strokes.</summary>
        public struct Figure
        {
            /// <summary>Where it stands.</summary>
            public float x;
            /// <summary>How high above the ground.</summary>
            public float lift;
            /// <summary>Degrees that it leans forward; 90 lies on its face, -90 on its back.</summary>
            public float lean;
            /// <summary>How far through a step it is; whole numbers are one step each. The legs are still at 0.</summary>
            public float stride;
            /// <summary>Degrees of the arm: 0 straight ahead, 90 up, -90 down.</summary>
            public float arm;
            /// <summary>Length of what it holds; 0 for nothing.</summary>
            public float blade;
            /// <summary>Where it looks: 1 to the right, -1 to the left, between them it turns.</summary>
            public float faces;
            /// <summary>1 as large as the others.</summary>
            public float size;
            /// <summary>0 stands, 1 kneels.</summary>
            public float crouch;
            /// <summary>0 to 1: the front leg is stretched out as for a kick.</summary>
            public float kick;
            /// <summary>It holds a shield in front of itself.</summary>
            public bool shield;
            /// <summary>The colour of the blade; clear for the usual one.</summary>
            public Color edge;

            /// <summary>Stands still at a place.</summary>
            public Figure(float x, float faces = 1f)
            {
                this = default;
                (this.x, this.faces, size, arm) = (x, faces, 1f, -60f);
            }
        }

        readonly Painter2D painter;
        readonly Vector2 corner;
        readonly float scale;

        internal PartStage(Painter2D painter, Rect area)
        {
            this.painter = painter;
            scale = Mathf.Max(0.01f, Mathf.Min(area.width / Width, area.height / Height));
            corner = area.center - new Vector2(Width, Height) * scale * 0.5f;
            (painter.lineCap, painter.lineJoin) = (LineCap.Round, LineJoin.Round);
        }

        Vector2 At(Vector2 place) => corner + place * scale;

        /// <summary>0 before a moment, 1 after another one, and smooth in between.</summary>
        public static float Ease(float from, float to, float time) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, time));
        /// <summary>From one value to another one while the time goes from one moment to another one.</summary>
        public static float Move(float a, float b, float from, float to, float time) => Mathf.Lerp(a, b, Ease(from, to, time));

        /// <summary>A stroke through some points.</summary>
        public void Line(Color color, float width, params Vector2[] points)
        {
            (painter.strokeColor, painter.lineWidth) = (color, Mathf.Max(1f, width * scale));
            painter.BeginPath();
            painter.MoveTo(At(points[0]));
            for (int i = 1; i < points.Length; i++) painter.LineTo(At(points[i]));
            painter.Stroke();
        }

        /// <summary>A filled circle.</summary>
        public void Dot(Color color, Vector2 at, float radius)
        {
            painter.fillColor = color;
            painter.BeginPath();
            painter.Arc(At(at), radius * scale, 0f, 360f);
            painter.Fill();
        }

        /// <summary>A part of a circle, or of one that lies on the ground and is seen from the side.</summary>
        /// <param name="from">Degrees: 0 to the right, 90 up.</param>
        /// <param name="flat">1 a circle, less one that lies.</param>
        public void Arc(Color color, float width, Vector2 centre, float radius, float from = 0f, float to = 360f, float flat = 1f)
        {
            const int Steps = 24;
            var points = new Vector2[Steps + 1];
            for (int i = 0; i <= Steps; i++) points[i] = centre + Round(Mathf.Lerp(from, to, i / (float)Steps), radius, flat);
            Line(color, width, points);
        }

        static Vector2 Round(float degrees, float radius, float flat = 1f) => new Vector2(Mathf.Cos(degrees * Mathf.Deg2Rad) * radius, -Mathf.Sin(degrees * Mathf.Deg2Rad) * radius * flat);

        /// <summary>A way, with a point at its end.</summary>
        public void Arrow(Color color, params Vector2[] points)
        {
            Line(color, 1.2f, points);
            Vector2 end = points[^1], back = (points[^2] - end).normalized * 4f;
            Line(color, 1.2f, end + (Vector2)(Quaternion.Euler(0f, 0f, 35f) * back), end, end + (Vector2)(Quaternion.Euler(0f, 0f, -35f) * back));
        }

        /// <summary>A way in the shape of a bow.</summary>
        /// <param name="high">How far its middle is above the straight line.</param>
        public void Bow(Color color, Vector2 from, Vector2 to, float high)
        {
            const int Steps = 14;
            var points = new Vector2[Steps + 1];
            for (int i = 0; i <= Steps; i++) points[i] = OnBow(from, to, high, i / (float)Steps);
            Arrow(color, points);
        }

        /// <summary>A place on such a way, from 0 to 1.</summary>
        public static Vector2 OnBow(Vector2 from, Vector2 to, float high, float share) => Vector2.Lerp(from, to, share) + Vector2.down * (4f * high * share * (1f - share));

        /// <summary>Short strokes around a place where something hits.</summary>
        /// <param name="strength">0 to 1; nothing at 0.</param>
        public void Sparks(Color color, Vector2 at, float strength)
        {
            if (strength <= 0f) return;
            for (int i = 0; i < 7; i++) Line(color, 1.3f, at + Round(i * 360f / 7f + 12f, 2.5f + 2f * strength), at + Round(i * 360f / 7f + 12f, 3f + 6f * strength));
        }

        /// <summary>The ground.</summary>
        public void Floor() => Line(new Color(1f, 1f, 1f, 0.18f), 1f, new Vector2(4f, Ground + 1.5f), new Vector2(96f, Ground + 1.5f));

        /// <summary>The bar of a montage below, with the stretch in which something is open, and where the time is.</summary>
        public void Window(Color color, float from, float to, float time)
        {
            const float Left = 12f, Right = 88f, Y = 57.5f;
            float X(float share) => Mathf.Lerp(Left, Right, share);
            Line(new Color(1f, 1f, 1f, 0.22f), 2.6f, new Vector2(Left, Y), new Vector2(Right, Y));
            Line(color, 2.6f, new Vector2(X(from), Y), new Vector2(X(to), Y));
            Line(Color.white, 1f, new Vector2(X(time), Y - 2.4f), new Vector2(X(time), Y + 2.4f));
        }

        /// <summary>A person. Returns the tip of what it holds, or its hand.</summary>
        public Vector2 Person(Color color, Figure who)
        {
            float high = who.size;
            var foot = new Vector2(who.x, Ground - who.lift);
            // Forward and up in its own directions; leaning turns it around its feet.
            Vector2 Of(float ahead, float up)
            {
                float angle = who.lean * Mathf.Deg2Rad, a = ahead * Mathf.Cos(angle) + up * Mathf.Sin(angle), u = up * Mathf.Cos(angle) - ahead * Mathf.Sin(angle);
                return foot + new Vector2(a * who.faces, -u) * high;
            }
            float hip = Mathf.Lerp(12f, 7f, who.crouch), neck = hip + 10f, swing = Mathf.Sin(who.stride * Mathf.PI) * 5f, lifted = Mathf.Abs(Mathf.Cos(who.stride * Mathf.PI)) * (who.stride == 0f ? 0f : 1.5f);
            float wide = 2.6f * high, stand = who.stride == 0f ? 2.5f : 0f, bend = who.crouch * 4f;
            Vector2 front = who.kick > 0f ? Of(Mathf.Lerp(2.5f, 13f, who.kick), Mathf.Lerp(0f, 13f, who.kick)) : Of(stand + swing, swing > 0f ? lifted : 0f), rear = Of(-stand - swing, swing < 0f ? lifted : 0f);
            Line(color, wide, Of(0f, hip), Of(-1f + bend * 0.5f - swing * 0.4f, hip * 0.5f), rear);
            Line(color, wide, Of(0f, hip), who.kick > 0f ? Vector2.Lerp(Of(0f, hip), front, 0.5f) : Of(1f + bend + swing * 0.6f, hip * 0.55f), front);
            Line(color, wide * 1.25f, Of(0f, hip), Of(0f, neck));
            Dot(color, Of(0.5f, neck + 5f), 3.6f * high);
            float arm = who.arm * Mathf.Deg2Rad;
            Vector2 way = new Vector2(Mathf.Cos(arm), Mathf.Sin(arm)), hand = Of(way.x * 8f, neck - 1.5f + way.y * 8f), tip = hand;
            Line(color, wide * 0.8f, Of(0f, neck - 1.5f), hand);
            if (who.blade > 0f)
            {
                tip = Of(way.x * (8f + who.blade), neck - 1.5f + way.y * (8f + who.blade));
                Line(who.edge.a > 0f ? who.edge : new Color(0.86f, 0.88f, 0.92f), 1.6f * high, hand, tip);
            }
            if (who.shield) Line(new Color(0.8f, 0.82f, 0.86f), 3f * high, Of(7.5f, neck + 1f), Of(8.5f, neck - 5f), Of(7.5f, neck - 11f));
            return tip;
        }
    }
}
