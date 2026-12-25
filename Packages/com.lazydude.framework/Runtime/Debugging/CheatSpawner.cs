using System;
using System.Collections.Generic;
using UnityEngine;

namespace LazyDude.Debugging
{
    /// <summary>Adds a cheat for each prefab that puts one of it in front of the camera, for example enemies.</summary>
    [AddComponentMenu("LazyDude/Cheat Spawner")]
    public class CheatSpawner : MonoBehaviour
    {
        [SerializeField] GameObject[] prefabs = Array.Empty<GameObject>();
        [Tooltip("Metres in front of the camera.")]
        [SerializeField, Min(1f)] float distance = 6f;
        [Tooltip("What it can stand on.")]
        [SerializeField] LayerMask ground = 1;

        readonly List<CheatCommand> commands = new List<CheatCommand>();

        void OnEnable()
        {
            foreach (var prefab in prefabs)
                if (prefab) commands.Add(Cheats.Add("Spawn", "Spawn " + prefab.name.Replace('_', ' '), () => Spawn(prefab), "In front of the camera."));
        }

        void OnDisable()
        {
            foreach (var command in commands) Cheats.Remove(command);
            commands.Clear();
        }

        void Spawn(GameObject prefab)
        {
            var view = Camera.main ? Camera.main.transform : transform;
            Vector3 ahead = Vector3.ProjectOnPlane(view.forward, Vector3.up).normalized;
            Vector3 place = view.position + ahead * distance;
            if (Physics.Raycast(place + Vector3.up * 2f, Vector3.down, out var hit, 50f, ground, QueryTriggerInteraction.Ignore)) place = hit.point;
            else { Debug.LogWarning($"There is no ground in front of the camera to put {prefab.name} on.", this); return; }
            Instantiate(prefab, place, Quaternion.LookRotation(-ahead));
        }
    }
}
