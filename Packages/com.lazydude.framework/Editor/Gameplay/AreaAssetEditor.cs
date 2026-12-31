using System.Collections.Generic;
using LazyDude.EditorTools;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace LazyDude.Gameplay.EditorTools
{
    /// <summary>Shows the area from above and when it strikes, above the fields.</summary>
    [CustomEditor(typeof(AreaAsset))]
    class AreaAssetEditor : Editor
    {
        static readonly string[] sometimes =
        {
            nameof(AreaAsset.commitsBefore), nameof(AreaAsset.angle), nameof(AreaAsset.inner), nameof(AreaAsset.outer), nameof(AreaAsset.length), nameof(AreaAsset.width),
            nameof(AreaAsset.thick), nameof(AreaAsset.strikesEvery), nameof(AreaAsset.comesEvery), nameof(AreaAsset.larger),
        };

        AreaAsset Asset => (AreaAsset)target;

        public override VisualElement CreateInspectorGUI()
        {
            var root = new VisualElement();
            EditorUi.Style(root);
            root.Add(new SummaryBox(serializedObject, () => Describe(Asset), () => { var problems = new List<string>(); ((IValidated)Asset).Validate(problems); return problems; }));
            var picture = new AreaPicture(Asset);
            root.Add(EditorUi.Section("From Above", picture, EditorUi.Hint("Ahead is up. The line is 1 m. The numbers say when it strikes, or when the wave gets there, in seconds after its start.")));
            InspectorElement.FillDefaultInspector(root, serializedObject, this);
            void Refresh()
            {
                picture.MarkDirtyRepaint();
                foreach (string name in sometimes) if (root.Q<VisualElement>("PropertyField:" + name) is { } field) EditorUi.Show(field, Uses(Asset, name));
            }
            Refresh();
            root.TrackSerializedObjectValue(serializedObject, _ => Refresh());
            return root;
        }

        /// <summary>Whether a value does something with the others as they are.</summary>
        internal static bool Uses(AreaAsset asset, string name) => name switch
        {
            nameof(AreaAsset.commitsBefore) => asset.place == AreaPlace.Target,
            nameof(AreaAsset.angle) or nameof(AreaAsset.inner) or nameof(AreaAsset.outer) => asset.shape == AreaShape.Round,
            nameof(AreaAsset.length) or nameof(AreaAsset.width) => asset.shape == AreaShape.Strip,
            nameof(AreaAsset.thick) => asset.grows > 0f && asset.lasts <= 0f,
            nameof(AreaAsset.strikesEvery) => asset.lasts > 0f,
            nameof(AreaAsset.comesEvery) or nameof(AreaAsset.larger) => asset.times > 1,
            _ => true,
        };

        internal static string Describe(AreaAsset asset)
        {
            string what = asset.shape == AreaShape.Strip ? $"A strip of {asset.length:0.#} x {asset.width:0.#} m" : $"{(asset.inner > 0f ? "A ring" : asset.angle >= 360f ? "A circle" : $"{asset.angle:0} degrees")}, {asset.outer:0.#} m far";
            string where = asset.place switch { AreaPlace.Target => ", at the feet of the target", AreaPlace.Weapon => ", under the weapon", _ => "" };
            string when = asset.grows > 0f ? $"After {asset.warns:0.##} s a wave runs over it with {asset.grows:0.#} m a second, {asset.GrowsFor():0.##} s long." : $"All of it strikes after {asset.warns:0.##} s.";
            string still = asset.lasts > 0f ? $" It stays dangerous for {asset.lasts:0.#} s." : "";
            string again = asset.times > 1 ? $" It comes {asset.times} times, every {asset.comesEvery:0.##} s." : "";
            string safe = asset.low > 0.3f ? $" Whoever is lower than {asset.low:0.##} m is safe." : asset.high < 1f ? $" A jump over {asset.high:0.##} m is safe." : "";
            return $"{what}{where}. {when}{still}{again}{safe}";
        }
    }

    /// <summary>The area from above, with the one who strikes or the target in its middle.</summary>
    class AreaPicture : VisualElement
    {
        static readonly Color Figure = new Color(0.62f, 0.66f, 0.72f, 0.8f), Struck = new Color(0.95f, 0.45f, 0.2f, 0.28f), Edge = new Color(0.98f, 0.6f, 0.3f), Way = new Color(0.98f, 0.75f, 0.14f, 0.45f);

        readonly AreaAsset asset;

        public AreaPicture(AreaAsset asset)
        {
            this.asset = asset;
            style.height = 220f;
            style.overflow = Overflow.Hidden;
            style.backgroundColor = new Color(0f, 0f, 0f, 0.14f);
            generateVisualContent += Draw;
        }

        void Draw(MeshGenerationContext context)
        {
            if (!asset) return;
            // The figure is in the middle of the picture's metres; the area begins so far ahead of it.
            float ahead = asset.ahead, far = 0f;
            for (int i = 0; i < asset.times; i++) far = Mathf.Max(far, asset.Far(i));
            var shown = asset.shape == AreaShape.Strip ? Rect.MinMaxRect(-asset.width * 0.5f - 0.5f, Mathf.Min(-0.5f, ahead), asset.width * 0.5f + 0.5f, Mathf.Max(0.5f, ahead + far))
                : Rect.MinMaxRect(-far, Mathf.Min(-0.5f, ahead - (asset.angle > 180f ? far : 0f)), far, Mathf.Max(0.5f, ahead + far));
            var area = contentRect;
            float scale = Mathf.Max(1f, Mathf.Min((area.width - 40f) / shown.width, (area.height - 30f) / shown.height));
            Vector2 On(Vector2 metres) => new Vector2(area.width * 0.5f + (metres.x - shown.center.x) * scale, area.height * 0.5f - (metres.y - shown.center.y) * scale);
            Vector2 In(float along, float across, float from, float to) => On(new Vector2(0f, ahead) + asset.Inside(along, across, from, to));

            var painter = context.painter2D;
            void Outline(float from, float to)
            {
                const int slices = 64;
                painter.BeginPath();
                painter.MoveTo(In(1f, 0f, from, to));
                for (int i = 1; i <= slices; i++) painter.LineTo(In(1f, (float)i / slices, from, to));
                if (asset.shape == AreaShape.Round && asset.angle >= 360f && from <= 0f) { painter.ClosePath(); return; }
                for (int i = slices; i >= 0; i--) painter.LineTo(In(0f, (float)i / slices, from, to));
                painter.ClosePath();
            }
            painter.lineWidth = 1.5f;
            for (int i = asset.times - 1; i >= 0; i--)
            {
                Outline(asset.Near, asset.Far(i));
                (painter.fillColor, painter.strokeColor) = (Struck, Edge);
                painter.Fill();
                painter.Stroke();
            }
            if (asset.grows > 0f)
            {
                painter.strokeColor = Way;
                for (int i = 1; i < 4; i++) { float at = Mathf.Lerp(asset.Near, asset.Far(), i / 4f); Outline(at, at + 0.001f); painter.Stroke(); }
            }

            // Who strikes, or whom it is for.
            (painter.strokeColor, painter.lineWidth) = (Figure, 2.5f);
            Vector2 middle = On(Vector2.zero);
            painter.BeginPath();
            painter.Arc(middle, Mathf.Max(3f, 0.3f * scale), 0f, 360f);
            painter.Stroke();
            painter.BeginPath();
            painter.MoveTo(middle);
            painter.LineTo(On(new Vector2(0f, 0.6f)));
            painter.Stroke();
            painter.BeginPath();
            painter.MoveTo(new Vector2(10f, area.height - 8f));
            painter.LineTo(new Vector2(10f + scale, area.height - 8f));
            painter.Stroke();

            for (int i = 0; i < asset.times; i++)
            {
                float at = asset.StrikesAt(i) + asset.GrowsFor(i);
                string text = asset.grows > 0f && asset.times == 1 ? $"{asset.StrikesAt():0.##} to {at:0.##} s" : $"{at:0.##} s";
                context.DrawText(text, In(1f, 0.5f, asset.Near, asset.Far(i)) + new Vector2(4f, 2f), 10f, Figure);
            }
        }
    }
}
