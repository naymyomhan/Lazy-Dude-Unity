using UnityEngine;

namespace LazyDude
{
    /// <summary>A character that can be put somewhere else at once, with its camera and everything that follows it.</summary>
    public interface ITeleportable
    {
        /// <summary>Puts it there.</summary>
        /// <param name="feet">Where it stands.</param>
        /// <param name="yaw">Where it looks, in degrees around the vertical.</param>
        void Teleport(Vector3 feet, float yaw);
    }
}
