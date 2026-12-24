using System.Collections.Generic;
using UnityEngine;

namespace LazyDude
{
    /// <summary>
    /// A component that can tell the Gameplay Debugger what it is doing. Implement it on your own components too; they
    /// then show up beside those of the package.
    /// </summary>
    public interface IDebugInfo
    {
        /// <summary>Title of its part.</summary>
        string DebugTitle { get; }
        /// <summary>Place among the parts of a character; lower comes first.</summary>
        int DebugOrder { get; }
        /// <summary>Writes down its state. Called several times a second while somebody looks.</summary>
        void Describe(DebugPage page);
    }

    /// <summary>What the Gameplay Debugger shows about one object: lines of text, bars, and shapes in the world.</summary>
    public class DebugPage
    {
        /// <summary>Kinds of lines.</summary>
        public enum LineKind
        {
            /// <summary>Title of a part.</summary>
            Title,
            /// <summary>Title of a group inside a part.</summary>
            Group,
            /// <summary>A name and a value.</summary>
            Row,
            /// <summary>A name, a value and how full it is.</summary>
            Bar,
        }

        /// <summary>One line.</summary>
        public struct Line
        {
            /// <summary>What it is.</summary>
            public LineKind Kind;
            /// <summary>Name on the left.</summary>
            public string Name;
            /// <summary>Text on the right.</summary>
            public string Value;
            /// <summary>0 to 1, for bars.</summary>
            public float Fill;
            /// <summary>Colour of the value or the bar.</summary>
            public Color Color;
            /// <summary>Game time of something that happened; null for a state.</summary>
            public float? Happened;
        }

        /// <summary>A shape in the world.</summary>
        public struct Shape
        {
            /// <summary>Its corners, joined by lines. One corner is a dot.</summary>
            public Vector3[] Points;
            /// <summary>Text at the first corner.</summary>
            public string Text;
            /// <summary>Colour.</summary>
            public Color Color;
        }

        /// <summary>Colour of ordinary text.</summary>
        public static readonly Color Plain = new Color(0.9f, 0.92f, 0.95f);
        /// <summary>Colour of something that runs or is fine.</summary>
        public static readonly Color Good = new Color(0.45f, 0.85f, 0.5f);
        /// <summary>Colour of something to notice.</summary>
        public static readonly Color Warn = new Color(1f, 0.72f, 0.3f);
        /// <summary>Colour of something that failed.</summary>
        public static readonly Color Bad = new Color(1f, 0.45f, 0.4f);
        /// <summary>Colour of something that rests.</summary>
        public static readonly Color Quiet = new Color(0.62f, 0.66f, 0.72f);

        readonly List<Line> lines = new List<Line>();
        readonly List<Shape> shapes = new List<Shape>();
        string group;

        /// <summary>The lines, in order.</summary>
        public IReadOnlyList<Line> Lines => lines;
        /// <summary>The shapes.</summary>
        public IReadOnlyList<Shape> Shapes => shapes;

        /// <summary>Empties the page.</summary>
        public void Clear() { lines.Clear(); shapes.Clear(); group = null; }

        /// <summary>Lets a component write its part, under its title.</summary>
        public void Add(IDebugInfo info) { Title(info.DebugTitle); info.Describe(this); }

        /// <summary>Begins a part.</summary>
        public void Title(string text) { group = null; lines.Add(new Line { Kind = LineKind.Title, Name = text, Color = Plain }); }
        /// <summary>Begins a group inside a part; one that stays empty is not shown.</summary>
        public void Group(string text) => group = text;
        /// <summary>A name and a value.</summary>
        public void Row(string name, object value, Color? color = null) => Write(new Line { Kind = LineKind.Row, Name = name, Value = Text(value), Color = color ?? Plain });
        /// <summary>Something that happened at a game time.</summary>
        public void Event(float time, string text, Color? color = null)
            => Write(new Line { Kind = LineKind.Row, Name = $"{Time.time - time:0.0} s ago", Value = text, Color = color ?? Plain, Happened = time });
        /// <summary>A value out of a largest one.</summary>
        public void Bar(string name, float value, float max, Color? color = null)
            => Write(new Line { Kind = LineKind.Bar, Name = name, Value = $"{value:0.#} / {max:0.#}", Fill = max > 0f ? Mathf.Clamp01(value / max) : 0f, Color = color ?? Good });
        /// <summary>Something that goes on for a time, with the seconds left.</summary>
        public void Timer(string name, float left, float duration, Color? color = null)
            => Write(new Line { Kind = LineKind.Bar, Name = name, Value = float.IsInfinity(left) ? "∞" : $"{left:0.0} s", Fill = float.IsInfinity(left) || duration <= 0f ? 1f : Mathf.Clamp01(left / duration), Color = color ?? Warn });

        void Write(Line line)
        {
            if (group != null) lines.Add(new Line { Kind = LineKind.Group, Name = group, Color = Quiet });
            group = null;
            lines.Add(line);
        }

        /// <summary>Lines through several points.</summary>
        public void Path(Color color, params Vector3[] points) => shapes.Add(new Shape { Points = points, Color = color });
        /// <summary>A dot, with a text if there is one.</summary>
        public void Point(Vector3 position, Color color, string text = null) => shapes.Add(new Shape { Points = new[] { position }, Text = text, Color = color });
        /// <summary>A level circle.</summary>
        public void Circle(Vector3 center, float radius, Color color) => Arc(center, Vector3.forward, 360f, radius, color);

        /// <summary>A level piece of a circle; less than a full one is closed over its centre, like a view cone.</summary>
        /// <param name="forward">Middle of the piece.</param>
        /// <param name="angle">Whole angle in degrees.</param>
        public void Arc(Vector3 center, Vector3 forward, float angle, float radius, Color color)
        {
            bool full = angle >= 360f;
            int steps = Mathf.Max(3, Mathf.CeilToInt(angle / 10f));
            var points = new List<Vector3>();
            if (!full) points.Add(center);
            for (int i = 0; i <= steps; i++) points.Add(center + Quaternion.Euler(0f, Mathf.Lerp(-angle, angle, (float)i / steps) * 0.5f, 0f) * LazyMath.Flat(forward).normalized * radius);
            if (!full) points.Add(center);
            Path(color, points.ToArray());
        }

        static string Text(object value) => value switch
        {
            null => "none",
            float number => number.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture),
            bool yes => yes ? "yes" : "no",
            Object thing when !thing => "none",
            Object thing => thing.name,
            _ => value.ToString(),
        };
    }

    /// <summary>The last things that happened to something, with their time.</summary>
    public class DebugLog
    {
        readonly Queue<(float time, string text, Color color)> entries = new Queue<(float, string, Color)>();
        readonly int size;

        /// <summary>Remembers so many entries.</summary>
        public DebugLog(int size = 8) => this.size = size;

        /// <summary>Adds an entry; the oldest one goes.</summary>
        public void Add(string text, Color? color = null)
        {
            entries.Enqueue((Time.time, text, color ?? DebugPage.Plain));
            if (entries.Count > size) entries.Dequeue();
        }

        /// <summary>Writes the entries, latest last.</summary>
        public void Describe(DebugPage page) { foreach (var (time, text, color) in entries) page.Event(time, text, color); }
    }
}
