using System;
using UnityEngine;

namespace LazyDude.Saving
{
    /// <summary>Saves where an object is. A character that is <see cref="ITeleportable"/> is put there by its own way.</summary>
    [AddComponentMenu("LazyDude/Saved Transform")]
    public class SavedTransform : MonoBehaviour, ISaved<SavedTransform.State>
    {
        /// <summary>What is saved.</summary>
        [Serializable] public class State
        {
            /// <summary>Place in the world.</summary>
            public Vector3 position;
            /// <summary>Rotation in the world.</summary>
            public Quaternion rotation = Quaternion.identity;
        }

        /// <inheritdoc/>
        public State Save() => new State { position = transform.position, rotation = transform.rotation };

        /// <inheritdoc/>
        public void Load(State state)
        {
            if (TryGetComponent<ITeleportable>(out var character)) { character.Teleport(state.position, state.rotation.eulerAngles.y); return; }
            // A CharacterController puts itself back to where it was, unless it is off.
            bool walks = TryGetComponent<CharacterController>(out var controller) && controller.enabled;
            if (walks) controller.enabled = false;
            transform.SetPositionAndRotation(state.position, state.rotation);
            if (walks) controller.enabled = true;
        }
    }
}
