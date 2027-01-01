using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace LazyDude.AI
{
    /// <summary>
    /// Something one can hide in: high grass, a haystack, smoke. It only says how much of it is around somebody. Whether that
    /// hides him, for example only when he crouches, is up to the game (<see cref="PerceptionTarget.Cover"/>).
    /// </summary>
    public interface IHidingPlace
    {
        /// <summary>How much of it is around somebody, from 0 for nothing to 1 for all around him.</summary>
        /// <param name="feet">Where he stands.</param>
        float Around(Vector3 feet);
    }

    /// <summary>
    /// Every place to hide in the world. A <see cref="Concealment"/> is here by itself; a grass system or anything else that
    /// knows where it is, joins with one <see cref="Add"/>.
    /// </summary>
    [NoAutoStaticsCleanup]
    public static class HidingPlaces
    {
        static readonly List<IHidingPlace> all = new List<IHidingPlace>();

        /// <summary>One can hide there from now on. Adding it again changes nothing.</summary>
        public static void Add(IHidingPlace place) { if (!all.Contains(place)) all.Add(place); }

        /// <summary>One cannot hide there any more.</summary>
        public static void Remove(IHidingPlace place) => all.Remove(place);

        /// <summary>How much there is to hide in around somebody, from 0 to 1: that of the best place.</summary>
        /// <param name="feet">Where he stands.</param>
        public static float Around(Vector3 feet)
        {
            float most = 0f;
            for (int i = 0; i < all.Count; i++) most = Mathf.Max(most, all[i].Around(feet));
            return Mathf.Min(most, 1f);
        }
    }
}
