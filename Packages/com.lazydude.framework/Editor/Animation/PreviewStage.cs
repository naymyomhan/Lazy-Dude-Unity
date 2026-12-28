using System;
using LazyDude.EditorTools;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace LazyDude.Animation.EditorTools
{
    /// <summary>
    /// A small world of its own with a camera, light and ground, to show things outside the scene. Drag to orbit,
    /// middle-drag to pan, scroll to zoom.
    /// </summary>
    public class PreviewStage : VisualElement, IDisposable
    {
        static readonly Color GroundColor = new Color(1f, 1f, 1f, 0.12f);
        readonly Vector2 startOrbit;
        readonly float startDistance, nearest;
        readonly IMGUIContainer view;

        PreviewRenderUtility scene;
        Vector2 orbit;
        Vector3 pan;
        float distance;
        bool dragsThing;

        /// <summary>What the camera looks at.</summary>
        public Func<Vector3> LooksAt = () => Vector3.up * 0.95f;
        /// <summary>Draws lines on top, with Handles.</summary>
        public Action Overlay;
        /// <summary>Asks whether something under the mouse can be dragged.</summary>
        public Func<Vector2, bool> CanGrab;
        /// <summary>The left button went down on something that can be dragged.</summary>
        public Action<Vector2> Grab;
        /// <summary>It is dragged.</summary>
        public Action<Vector2> Drag;

        /// <summary>The bar over the picture, for toggles.</summary>
        public VisualElement Bar { get; } = new VisualElement { pickingMode = PickingMode.Ignore };
        /// <summary>There is something to show.</summary>
        public bool IsOpen => scene != null;

        /// <summary>An empty stage.</summary>
        public PreviewStage(float yaw = 145f, float distance = 4f)
        {
            startOrbit = orbit = new Vector2(yaw, 12f);
            startDistance = this.distance = distance;
            nearest = Mathf.Min(1.2f, distance * 0.3f);
            AddToClassList("clip-preview");
            view = new IMGUIContainer(Draw);
            view.AddToClassList("clip-preview__view");
            Add(view);
            Bar.AddToClassList("clip-preview__bar");
            Bar.Add(new Button(ResetView) { text = "Reset View", tooltip = "Drag: orbit. Middle-drag: pan. Wheel: zoom.", focusable = false });
            Add(Bar);
        }

        void ResetView()
        {
            (orbit, pan, distance) = (startOrbit, Vector3.zero, startDistance);
            Refresh();
        }

        /// <summary>Draws the picture again.</summary>
        public void Refresh() => view.MarkDirtyRepaint();

        /// <summary>Puts a copy of a prefab on the stage.</summary>
        public GameObject Add(GameObject prefab)
        {
            Open();
            return scene.InstantiatePrefabInScene(prefab);
        }

        void Open()
        {
            if (scene != null) return;
            scene = new PreviewRenderUtility();
            scene.camera.fieldOfView = 35f;
            scene.camera.nearClipPlane = Mathf.Min(0.05f, nearest * 0.2f);
            scene.camera.farClipPlane = 100f;
            scene.camera.clearFlags = CameraClearFlags.SolidColor;
            scene.camera.backgroundColor = new Color(0.16f, 0.17f, 0.19f);
            scene.lights[0].intensity = 1.1f;
            scene.lights[0].transform.rotation = Quaternion.Euler(45f, 160f, 0f);
            scene.ambientColor = new Color(0.35f, 0.36f, 0.4f);
        }

        /// <summary>The place under the mouse at a height.</summary>
        public bool OnPlane(Vector2 mouse, float height, out Vector3 point)
        {
            var ray = scene.camera.ViewportPointToRay(new Vector3(mouse.x / resolvedStyle.width, 1f - mouse.y / resolvedStyle.height, 0f));
            bool hit = new Plane(Vector3.up, Vector3.up * height).Raycast(ray, out float far);
            point = ray.GetPoint(far);
            return hit;
        }

        void Draw()
        {
            var rect = new Rect(0f, 0f, resolvedStyle.width, resolvedStyle.height);
            if (scene == null || rect.width < 2f || rect.height < 2f) return;
            HandleMouse(rect);
            if (CanGrab != null) EditorGUIUtility.AddCursorRect(rect, CanGrab(Event.current.mousePosition) ? MouseCursor.MoveArrow : MouseCursor.Arrow);
            if (Event.current.type != EventType.Repaint) return;

            var rotation = Quaternion.Euler(orbit.y, orbit.x, 0f);
            scene.camera.transform.SetPositionAndRotation(LooksAt() + pan - rotation * Vector3.forward * distance, rotation);
            scene.BeginPreview(rect, GUIStyle.none);
            scene.Render(true);
            using (new Handles.DrawingScope(Matrix4x4.identity))
            {
                Handles.SetCamera(scene.camera);
                Handles.color = GroundColor;
                for (int i = -6; i <= 6; i++)
                {
                    Handles.DrawLine(new Vector3(i, 0f, -6f), new Vector3(i, 0f, 6f));
                    Handles.DrawLine(new Vector3(-6f, 0f, i), new Vector3(6f, 0f, i));
                }
                Overlay?.Invoke();
            }
            GUI.DrawTexture(rect, scene.EndPreview(), ScaleMode.StretchToFill, false);
        }

        void HandleMouse(Rect rect)
        {
            var e = Event.current;
            int id = GUIUtility.GetControlID(FocusType.Passive);
            switch (e.GetTypeForControl(id))
            {
                case EventType.MouseDown when rect.Contains(e.mousePosition):
                    GUIUtility.hotControl = id;
                    dragsThing = e.button == 0 && CanGrab != null && CanGrab(e.mousePosition);
                    if (dragsThing) Grab?.Invoke(e.mousePosition);
                    e.Use();
                    break;
                case EventType.MouseDrag when GUIUtility.hotControl == id && dragsThing:
                    Drag?.Invoke(e.mousePosition);
                    e.Use();
                    break;
                case EventType.MouseDrag when GUIUtility.hotControl == id && e.button == 2:
                    var turned = Quaternion.Euler(orbit.y, orbit.x, 0f);
                    pan += turned * new Vector3(-e.delta.x, e.delta.y, 0f) * (distance * 2f * Mathf.Tan(scene.camera.fieldOfView * 0.5f * Mathf.Deg2Rad) / rect.height);
                    e.Use();
                    break;
                case EventType.MouseDrag when GUIUtility.hotControl == id:
                    orbit += e.delta * 0.5f;
                    orbit.y = Mathf.Clamp(orbit.y, -10f, 89f);
                    e.Use();
                    break;
                case EventType.MouseUp when GUIUtility.hotControl == id:
                    GUIUtility.hotControl = 0;
                    e.Use();
                    break;
                case EventType.ScrollWheel when rect.Contains(e.mousePosition):
                    distance = Mathf.Clamp(distance * (1f + e.delta.y * 0.04f), nearest, 15f);
                    e.Use();
                    break;
            }
        }

        /// <summary>Frees the stage. What was put on it has to be destroyed before.</summary>
        public virtual void Dispose()
        {
            scene?.Cleanup();
            scene = null;
        }
    }
}
