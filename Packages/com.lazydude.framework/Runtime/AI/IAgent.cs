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

    /// <summary>
    /// A body that can also go where the ground does not: down a ledge, over a gap, up a ladder. Implement it beside
    /// <see cref="IPathMover"/>, and a <see cref="PathFollower"/> stops at every NavMesh link on its path and hands the
    /// way over the link to the body. A body without it walks straight on, as if there were ground.
    /// </summary>
    public interface ILinkCrosser
    {
        /// <summary>
        /// It stands at the start of a link: go over to its end. Asked again every frame until it answers true, for
        /// example when it is busy now.
        /// </summary>
        /// <returns>It is on its way.</returns>
        bool Cross(Vector3 from, Vector3 to);
        /// <summary>It is on its way over a link, and walks on when this turns false.</summary>
        bool IsCrossing { get; }
    }
}
