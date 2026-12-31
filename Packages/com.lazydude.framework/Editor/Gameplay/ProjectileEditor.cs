using System.Collections.Generic;
using LazyDude.EditorTools;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace LazyDude.Gameplay.EditorTools
{
    /// <summary>The fields, and the flight as a bar on which one drags the moment from which it flies straight.</summary>
    [CustomEditor(typeof(ProjectileAsset)), CanEditMultipleObjects]
    class ProjectileEditor : Editor
    {
        public override VisualElement CreateInspectorGUI()
        {
            var root = new VisualElement();
            EditorUi.Style(root);
            if (targets.Length == 1)
            {
                var asset = (ProjectileAsset)target;
                root.Add(new SummaryBox(serializedObject, () => Describe(asset), () => { var problems = new List<string>(); ((IValidated)asset).Validate(problems); return problems; }));
                root.Add(new FlightBar(serializedObject));
            }
            InspectorElement.FillDefaultInspector(root, serializedObject, this);
            return root;
        }

        internal static string Describe(ProjectileAsset asset)
        {
            string way = asset.gravity > 0f ? "falls on its way" : "flies straight";
            if (asset.turnRate <= 0f) return $"Goes {asset.speed:0.#} m a second, {way} and does not follow." + (asset.aimsAhead > 0f ? " It is aimed ahead of a target that moves." : "");
            return $"Goes {asset.speed:0.#} m a second and follows its target" + (asset.commitsBefore > 0f ? $" until {asset.commitsBefore:0.##} s before it arrives. Whoever dodges then is safe; earlier is too early." : " until it has passed.");
        }
    }

    /// <summary>The time of a flight from left to right: where it follows, and where it flies straight. The border between them can be dragged.</summary>
    class FlightBar : VisualElement
    {
        const string FarKey = "LazyDude.FlightBar.Far";
        const float Height = 26f;
        static readonly Color Follows = new Color(0.98f, 0.75f, 0.14f, 0.75f), Straight = new Color(0.97f, 0.44f, 0.44f, 0.75f), Never = new Color(0.62f, 0.66f, 0.72f, 0.45f);

        readonly SerializedObject shown;
        readonly SerializedProperty speed, turnRate, commits;
        readonly VisualElement bar = new VisualElement();
        readonly Label text = EditorUi.Hint("");
        float far = SessionState.GetFloat(FarKey, 12f);

        public FlightBar(SerializedObject asset)
        {
            shown = asset;
            speed = asset.FindProperty(nameof(ProjectileAsset.speed));
            turnRate = asset.FindProperty(nameof(ProjectileAsset.turnRate));
            commits = asset.FindProperty(nameof(ProjectileAsset.commitsBefore));
            var distance = new Slider("Flight Over (m)", 2f, 30f) { value = far, showInputField = true, tooltip = "Only for this picture: how far away the target is." };
            distance.RegisterValueChangedCallback(e => { SessionState.SetFloat(FarKey, far = Mathf.Max(0.5f, e.newValue)); Refresh(); });
            bar.style.height = Height;
            bar.style.marginTop = bar.style.marginBottom = 4f;
            bar.tooltip = "Yellow: it follows. Red: it flies straight. Drag the border between them.";
            bar.generateVisualContent += Draw;
            bar.RegisterCallback<PointerDownEvent>(e => { if (e.button != 0 || turnRate.floatValue <= 0f) return; bar.CapturePointer(e.pointerId); Drag(e.localPosition.x); });
            bar.RegisterCallback<PointerMoveEvent>(e => { if (bar.HasPointerCapture(e.pointerId)) Drag(e.localPosition.x); });
            bar.RegisterCallback<PointerUpEvent>(e => bar.ReleasePointer(e.pointerId));
            Add(EditorUi.Section("Flight", distance, bar, text));
            this.TrackSerializedObjectValue(asset, _ => Refresh());
            Refresh();
        }

        float Seconds => far / Mathf.Max(0.1f, speed.floatValue);

        void Drag(float x)
        {
            commits.floatValue = CommitsAt(x / Mathf.Max(1f, bar.contentRect.width), Seconds);
            shown.ApplyModifiedProperties();
            Refresh();
        }

        /// <summary>What a border at this share of the bar means, in steps of a hundredth.</summary>
        internal static float CommitsAt(float share, float seconds) => Mathf.Round(Mathf.Clamp01(1f - share) * seconds * 100f) / 100f;

        void Refresh()
        {
            float ends = Mathf.Max(0f, Seconds - commits.floatValue);
            text.text = turnRate.floatValue <= 0f ? $"{Seconds:0.00} s, straight all the way: its Turn Rate is 0."
                : commits.floatValue <= 0f ? $"{Seconds:0.00} s, and it follows until it has passed. Drag the right end to the left to let it fly straight at the end."
                : $"{Seconds:0.00} s: follows for {ends:0.00} s, then straight for {Mathf.Min(commits.floatValue, Seconds):0.00} s.";
            bar.MarkDirtyRepaint();
        }

        void Draw(MeshGenerationContext context)
        {
            var painter = context.painter2D;
            float width = bar.contentRect.width, border = Mathf.Clamp01(1f - commits.floatValue / Seconds) * width;
            void Fill(float from, float to, Color color)
            {
                if (to - from < 0.5f) return;
                painter.fillColor = color;
                painter.BeginPath();
                painter.MoveTo(new Vector2(from, 0f)); painter.LineTo(new Vector2(to, 0f)); painter.LineTo(new Vector2(to, Height)); painter.LineTo(new Vector2(from, Height));
                painter.ClosePath();
                painter.Fill();
            }
            if (turnRate.floatValue <= 0f) { Fill(0f, width, Never); return; }
            Fill(0f, border, Follows);
            Fill(border, width, Straight);
            Fill(Mathf.Max(0f, border - 1.5f), Mathf.Min(width, border + 1.5f), Color.white);
        }
    }
}
