using LazyDude.EditorTools;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace LazyDude.Animation.EditorTools
{
    /// <summary>List on the left, picture above the timeline, details on the right. All borders can be dragged.</summary>
    class AnimationFrame
    {
        internal const string StylePath = "Packages/com.lazydude.framework/Editor/Animation/AnimationTools.uss";

        public readonly VisualElement list = new VisualElement(), side = new ScrollView(), main;
        public readonly ClipPreview preview = new ClipPreview();
        public readonly TimelineView timeline = new TimelineView();
        public readonly PreviewTransport transport;

        /// <param name="pose">Shows a moment of the timeline; null: that of the clip.</param>
        public AnimationFrame(EditorWindow window, System.Action<float> pose = null)
        {
            window.minSize = new Vector2(820f, 460f);
            var root = window.rootVisualElement;
            EditorUi.Style(root);
            root.styleSheets.Add(AssetDatabase.LoadAssetAtPath<StyleSheet>(StylePath));
            transport = new PreviewTransport(timeline, pose ?? preview.Pose);
            list.AddToClassList("anim__list");
            side.AddToClassList("tool__side");
            side.AddToClassList("anim__side");
            main = EditorUi.Split(1, 230f, TwoPaneSplitViewOrientation.Vertical, "animation-main", preview, EditorUi.Box("anim__bottom", transport, timeline));
            main.AddToClassList("anim__main");
            root.Add(EditorUi.Split(0, 220f, TwoPaneSplitViewOrientation.Horizontal, "animation-list", list,
                EditorUi.Split(1, 330f, TwoPaneSplitViewOrientation.Horizontal, "animation-side", main, side)));

            // Keys belong to the picture and the timeline; in the fields they edit the value.
            main.focusable = true;
            main.RegisterCallback<PointerDownEvent>(_ => main.Focus(), TrickleDown.TrickleDown);
            main.RegisterCallback<KeyDownEvent>(e => { if (transport.HandleKey(e.keyCode)) e.StopPropagation(); });
        }
    }
}
