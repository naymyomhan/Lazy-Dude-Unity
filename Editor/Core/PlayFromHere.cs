using System.Linq;
using UnityEditor;
using UnityEditor.Overlays;
using UnityEditor.Toolbars;
using UnityEngine;

namespace LazyDude.EditorTools
{
    /// <summary>
    /// Starts Play Mode with the player where the Scene view looks: a button in the Scene view, and Alt+Shift+P. The player is the
    /// object with Unity's tag "Player"; implement <see cref="ITeleportable"/> on it so that its camera comes along.
    /// </summary>
    static class PlayFromHere
    {
        const string PlaceKey = "LazyDude.PlayFromHere", Tag = "Player";
        const float LookDistance = 500f, WallSlope = 0.5f;

        /// <summary>The button. A button of the main toolbar would be hidden until the user turns it on there.</summary>
        [EditorToolbarElement(Id, typeof(SceneView))]
        class PlayButton : EditorToolbarButton
        {
            public const string Id = "LazyDude/PlayFromHere";

            public PlayButton() : base("Play From Here", EditorGUIUtility.IconContent("PlayButton").image as Texture2D, Start)
                => tooltip = "Starts Play Mode with the player where you look (Alt+Shift+P).";
        }

        [Overlay(typeof(SceneView), "Play From Here", defaultDisplay = true, defaultDockZone = DockZone.TopToolbar, defaultDockPosition = DockPosition.Bottom, defaultLayout = Layout.HorizontalToolbar)]
        class PlayOverlay : ToolbarOverlay
        {
            PlayOverlay() : base(PlayButton.Id) { }
        }

        [MenuItem(EditorUi.Menu + "Play From Here &#p", true)]
        static bool CanStart() => !EditorApplication.isPlayingOrWillChangePlaymode;

        [MenuItem(EditorUi.Menu + "Play From Here &#p")]
        static void Start()
        {
            var view = SceneView.lastActiveSceneView;
            if (!view) { Debug.LogWarning("Play From Here needs an open Scene view: it starts where that looks."); return; }
            if (EditorApplication.isPlaying) { if (FindPlace(view.camera.transform, out var there)) Put(there, view.camera.transform.eulerAngles.y); return; }
            if (!FindPlace(view.camera.transform, out var place)) { view.ShowNotification(new GUIContent("There is no ground where you look"), 2.0); return; }
            SessionState.SetVector3(PlaceKey, place);
            SessionState.SetFloat(PlaceKey, view.camera.transform.eulerAngles.y);
            SessionState.SetBool(PlaceKey, true);
            EditorApplication.isPlaying = true;
        }

        /// <summary>The ground in the middle of the view; in front of a wall when it looks at one, below the camera when it looks at the sky.</summary>
        internal static bool FindPlace(Transform camera, out Vector3 place)
        {
            Vector3 above = camera.position;
            if (Physics.Raycast(camera.position, camera.forward, out var hit, LookDistance, ~0, QueryTriggerInteraction.Ignore))
            {
                place = hit.point;
                if (hit.normal.y > WallSlope) return true;
                above = hit.point + hit.normal * 0.6f;
            }
            bool ground = Physics.Raycast(above, Vector3.down, out hit, LookDistance, ~0, QueryTriggerInteraction.Ignore);
            place = hit.point;
            return ground;
        }

        // The scene is loaded and awake, but no object had its first frame yet.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Arrive()
        {
            if (!SessionState.GetBool(PlaceKey, false)) return;
            SessionState.EraseBool(PlaceKey);
            Put(SessionState.GetVector3(PlaceKey, Vector3.zero), SessionState.GetFloat(PlaceKey, 0f));
        }

        static void Put(Vector3 place, float yaw)
        {
            var player = GameObject.FindGameObjectsWithTag(Tag).OrderByDescending(p => p.GetComponent<ITeleportable>() != null).FirstOrDefault();
            if (!player) { Debug.LogWarning($"Play From Here found no player. Give your character the tag '{Tag}' at the top of its Inspector."); return; }
            if (player.TryGetComponent(out ITeleportable character)) { character.Teleport(place, yaw); return; }
            // A CharacterController keeps its own position and would jump back.
            var controller = player.GetComponent<CharacterController>();
            if (controller) controller.enabled = false;
            player.transform.SetPositionAndRotation(place, Quaternion.Euler(0f, yaw, 0f));
            if (controller) controller.enabled = true;
            Physics.SyncTransforms();
        }
    }
}
