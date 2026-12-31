using System.Collections.Generic;
using System.Runtime.CompilerServices;
using LazyDude.EditorTools;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

[assembly: InternalsVisibleTo("LazyDude.Tests")]

namespace LazyDude.Gameplay.EditorTools
{
    /// <summary>Shows where they hover around a figure and in which order they go, above the fields.</summary>
    [CustomEditor(typeof(HoverAsset))]
    class HoverAssetEditor : Editor
    {
        HoverAsset Asset => (HoverAsset)target;

        public override VisualElement CreateInspectorGUI()
        {
            var root = new VisualElement();
            EditorUi.Style(root);
            root.Add(new SummaryBox(serializedObject, () => Describe(Asset), () => { var problems = new List<string>(); ((IValidated)Asset).Validate(problems); return problems; }));
            var pictures = EditorUi.Row(new HoverPicture(Asset, false), new HoverPicture(Asset, true));
            root.Add(EditorUi.Section("Places", pictures, EditorUi.Hint("The number says which one goes first. Left: seen from behind the owner. Right: from above, ahead is up.")));
            InspectorElement.FillDefaultInspector(root, serializedObject, this);
            foreach (string name in new[] { nameof(HoverAsset.bend), nameof(HoverAsset.width), nameof(HoverAsset.count), nameof(HoverAsset.places) }) ShowOnlyWhenUsed(root, name);
            root.TrackSerializedObjectValue(serializedObject, _ =>
            {
                foreach (var picture in pictures.Children()) picture.MarkDirtyRepaint();
                foreach (string name in new[] { nameof(HoverAsset.bend), nameof(HoverAsset.width), nameof(HoverAsset.count), nameof(HoverAsset.places) }) ShowOnlyWhenUsed(root, name);
            });
            return root;
        }

        void ShowOnlyWhenUsed(VisualElement root, string name)
        {
            var field = root.Q<VisualElement>("PropertyField:" + name);
            if (field != null) EditorUi.Show(field, Uses(Asset.shape, name));
        }

        /// <summary>Whether a value does something for this shape.</summary>
        internal static bool Uses(HoverShape shape, string name) => name switch
        {
            nameof(HoverAsset.bend) => shape is HoverShape.Arc or HoverShape.Bowl,
            nameof(HoverAsset.places) => shape == HoverShape.Custom,
            _ => shape != HoverShape.Custom,
        };

        internal static string Describe(HoverAsset asset)
        {
            if (!asset.projectile || asset.Count == 0) return "Projectiles that hover around somebody and go one after the other.";
            float first = asset.GoesAt(0), last = asset.GoesAt(asset.Count - 1);
            return $"{asset.Count} x {asset.projectile.name}. The first one goes {first:0.0} s after they begin to appear, the last one after {last:0.0} s"
                + (asset.goesEvery > 0f ? $", {asset.goesEvery:0.##} s apart." : ": all at once.");
        }
    }

    /// <summary>The places around a figure, from behind or from above.</summary>
    class HoverPicture : VisualElement
    {
        const float Tall = 170f;
        static readonly Color Figure = new Color(0.62f, 0.66f, 0.72f, 0.7f), Blade = new Color(0.45f, 0.72f, 1f), First = new Color(0.98f, 0.75f, 0.14f);

        readonly HoverAsset asset;
        readonly bool above;

        public HoverPicture(HoverAsset asset, bool above)
        {
            (this.asset, this.above) = (asset, above);
            style.height = Tall;
            style.flexGrow = style.flexShrink = 1f;
            style.flexBasis = 0f;
            style.overflow = Overflow.Hidden;
            style.backgroundColor = new Color(0f, 0f, 0f, 0.14f);
            style.marginRight = above ? 0f : 4f;
            generateVisualContent += Draw;
        }

        void Draw(MeshGenerationContext context)
        {
            if (!asset || asset.Count == 0) return;
            // What the picture has to show: the figure and all places, in metres.
            var shown = above ? new Rect(-0.6f, -0.6f, 1.2f, 1.2f) : new Rect(-0.5f, 0f, 1f, 1.9f);
            var places = new Vector2[asset.Count];
            for (int i = 0; i < places.Length; i++)
            {
                Vector3 at = asset.Place(i);
                places[i] = above ? new Vector2(at.x, at.z) : new Vector2(at.x, at.y);
                shown = Rect.MinMaxRect(Mathf.Min(shown.xMin, places[i].x), Mathf.Min(shown.yMin, places[i].y), Mathf.Max(shown.xMax, places[i].x), Mathf.Max(shown.yMax, places[i].y));
            }
            var area = contentRect;
            float scale = Mathf.Max(1f, Mathf.Min((area.width - 36f) / shown.width, (area.height - 36f) / shown.height));
            Vector2 On(Vector2 metres) => new Vector2(area.width * 0.5f + (metres.x - shown.center.x) * scale, area.height * 0.5f - (metres.y - shown.center.y) * scale);

            var painter = context.painter2D;
            (painter.strokeColor, painter.lineWidth, painter.lineCap) = (Figure, 3f, LineCap.Round);
            void Line(params Vector2[] points)
            {
                painter.BeginPath();
                painter.MoveTo(On(points[0]));
                for (int i = 1; i < points.Length; i++) painter.LineTo(On(points[i]));
                painter.Stroke();
            }
            void Ring(Vector2 at, float metres) { painter.BeginPath(); painter.Arc(On(at), metres * scale, 0f, 360f); painter.Stroke(); }
            if (above)
            {
                Ring(Vector2.zero, 0.14f);
                Line(new Vector2(-0.24f, 0f), new Vector2(0.24f, 0f));
                Line(new Vector2(-0.08f, 0.24f), new Vector2(0f, 0.34f), new Vector2(0.08f, 0.24f));
            }
            else
            {
                Ring(new Vector2(0f, 1.66f), 0.12f);
                Line(new Vector2(0f, 1.52f), new Vector2(0f, 0.9f));
                Line(new Vector2(-0.32f, 0.95f), new Vector2(-0.2f, 1.42f), new Vector2(0.2f, 1.42f), new Vector2(0.32f, 0.95f));
                Line(new Vector2(-0.18f, 0f), new Vector2(0f, 0.9f), new Vector2(0.18f, 0f));
            }

            bool luck = asset.order == HoverOrder.Random;
            var turns = asset.Turns();
            for (int turn = 0; turn < turns.Length; turn++)
            {
                Vector2 at = On(places[turns[turn]]);
                painter.fillColor = turn == 0 && !luck ? First : Blade;
                painter.BeginPath();
                painter.Arc(at, 8f, 0f, 360f);
                painter.Fill();
                string number = luck ? "?" : (turn + 1).ToString();
                context.DrawText(number, at - new Vector2(number.Length * 3f, 7f), 10f, Color.black);
            }
        }
    }
}
