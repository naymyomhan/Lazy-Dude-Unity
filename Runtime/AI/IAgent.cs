using UnityEngine;

namespace LazyDude.AI
{
    /// <summary>
    /// What the ready-made tasks and conditions need to know of an AI. Implement it in the script that controls the
    /// character.
    /// </summary>
    public interface IAgent
    {
        /// <summary>Whom it deals with; null when there is nobody.</summary>
        Transform Target { get; }
        /// <summary>Walks for it.</summary>
        PathFollower Mover { get; }
        /// <summary>The point it turns to; null while it looks where it walks.</summary>
        Vector3? LookAt { get; set; }
    }

    /// <summary>A body that a <see cref="PathFollower"/> can walk with.</summary>
    public interface IPathMover
    {
        /// <summary>Where its feet stand.</summary>
        Vector3 Feet { get; }
        /// <summary>Half of its width.</summary>
        float Radius { get; }
        /// <summary>Its whole height.</summary>
        float Height { get; }
        /// <summary>Walk this way in this frame, at its own speed. The direction is level and one unit long.</summary>
        void Walk(Vector3 direction);
    }
}
