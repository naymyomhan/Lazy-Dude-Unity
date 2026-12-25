using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using LazyDude.EditorTools;
using UnityEngine;

namespace LazyDude.Debugging.EditorTools
{
    /// <summary>One line of the recording's timeline.</summary>
    public class RecordingRow
    {
        /// <summary>Name on the left.</summary>
        public string Name;
        /// <summary>Title of a part.</summary>
        public bool IsHeading;
        /// <summary>When it was so.</summary>
        public readonly List<TimelineItem> Items = new List<TimelineItem>();
    }

    /// <summary>
    /// Reads from the recorded pages when something began and ended. A line of a page that comes and goes, or whose words
    /// change, becomes bars; numbers alone do not count, and what never changed is left out. So every component that
    /// describes itself gets its rows, without knowing about the recorder.
    /// </summary>
    public static class RecordingRows
    {
        const int MostItems = 150;   // more is a measurement and no state
        static readonly Regex Word = new Regex(@"[\p{L}\d_]*\p{L}{2}[\p{L}\d_-]*");   // so "1.2 s" has none, and "Attack_1" is one

        class Part { public string title; public readonly List<Track> tracks = new List<Track>(); public readonly RecordingRow events = new RecordingRow { Name = "Events" }; }
        class Track { public string name; public readonly List<Span> spans = new List<Span>(); }
        class Span { public string words; public int first, last; public Color color; }

        /// <summary>The rows of one character; the times count from the first moment.</summary>
        public static List<RecordingRow> Of(IReadOnlyList<Moment> moments, RecordedCharacter who)
        {
            var parts = new List<Part>();
            var seen = new HashSet<(string, float, string)>();
            int first = -1, last = -1;
            for (int i = 0; i < moments.Count; i++)
            {
                if (moments[i].Of(who) is not { } snapshot) continue;
                if (first < 0) first = i;
                last = i;
                Part part = null;
                foreach (var line in snapshot.Page.Lines)
                {
                    if (line.Kind == DebugPage.LineKind.Title)
                    {
                        part = parts.Find(p => p.title == line.Name);
                        if (part == null) parts.Add(part = new Part { title = line.Name });
                    }
                    else if (part != null && line.Kind != DebugPage.LineKind.Group) Add(part, line, i);
                }
            }

            void Add(Part part, DebugPage.Line line, int i)
            {
                if (line.Happened is { } when)
                {
                    if (seen.Add((part.title, when, line.Value)))
                        part.events.Items.Add(new TimelineItem { label = "", tooltip = line.Value, color = line.Color, start = TimeOf(i) });
                    return;
                }
                if (line.Color == DebugPage.Quiet) return;
                string name = line.Name.Trim('└', ' '), words = line.Kind == DebugPage.LineKind.Bar ? "" : Words(line.Value);
                var track = part.tracks.Find(t => t.name == name);
                if (track == null) part.tracks.Add(track = new Track { name = name });
                var span = track.spans.Count > 0 ? track.spans[^1] : null;
                if (span != null && span.last >= i - 1 && span.words == words) span.last = i;
                else if (span == null || span.last < i) track.spans.Add(new Span { words = words, first = i, last = i, color = line.Color });
            }

            var rows = new List<RecordingRow>();
            foreach (var part in parts)
            {
                var found = new List<RecordingRow>();
                if (part.events.Items.Count > 0) found.Add(part.events);
                foreach (var track in part.tracks)
                {
                    if (track.spans.Count > MostItems || (track.spans.Count == 1 && track.spans[0].first == first && track.spans[0].last == last)) continue;
                    var row = new RecordingRow { Name = track.name };
                    foreach (var span in track.spans)
                    {
                        float start = TimeOf(span.first), end = TimeOf(Mathf.Min(span.last + 1, moments.Count - 1));
                        row.Items.Add(new TimelineItem { label = span.words, tooltip = $"{track.name}{(span.words == "" ? "" : ": " + span.words)}\n{end - start:0.00} s", color = Color.Lerp(span.color, Color.black, 0.45f), start = start, duration = end - start, window = true });
                    }
                    found.Add(row);
                }
                if (found.Count == 0) continue;
                rows.Add(new RecordingRow { Name = part.title, IsHeading = true });
                rows.AddRange(found);
            }
            return rows;

            float TimeOf(int i) => moments[i].Time - moments[0].Time;
        }

        /// <summary>A text without its numbers, signs and units.</summary>
        internal static string Words(string text) => string.Join(" ", Word.Matches(text ?? "").Select(m => m.Value));
    }
}
