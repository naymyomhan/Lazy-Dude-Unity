using System;
using System.Collections.Generic;

namespace LazyDude.Tags
{
    /// <summary>
    /// Tags that several sources can give at the same time: a tag stays until every source took it back. Parents are
    /// counted too, so asking is one lookup.
    /// </summary>
    public class GameplayTagCounter : IGameplayTagged
    {
        readonly Dictionary<GameplayTag, int> given = new Dictionary<GameplayTag, int>();
        readonly Dictionary<GameplayTag, int> total = new Dictionary<GameplayTag, int>();

        /// <summary>A tag, or a parent of one, appeared (true) or is gone (false).</summary>
        public event Action<GameplayTag, bool> Changed;

        /// <summary>The tags that were given, without their parents.</summary>
        public IReadOnlyCollection<GameplayTag> Tags => given.Keys;

        /// <inheritdoc/>
        public bool HasTag(GameplayTag tag) => total.ContainsKey(tag);
        /// <summary>How many sources give the tag or one below it.</summary>
        public int CountOf(GameplayTag tag) => total.TryGetValue(tag, out int count) ? count : 0;

        /// <summary>Gives a tag once more.</summary>
        public void Add(GameplayTag tag) => Change(tag, 1);
        /// <summary>Gives every tag of a set once more.</summary>
        public void Add(GameplayTagContainer tags) { foreach (var tag in tags) Change(tag, 1); }
        /// <summary>Takes a tag back once.</summary>
        public void Remove(GameplayTag tag) => Change(tag, -1);
        /// <summary>Takes every tag of a set back once.</summary>
        public void Remove(GameplayTagContainer tags) { foreach (var tag in tags) Change(tag, -1); }

        void Change(GameplayTag tag, int amount)
        {
            if (!tag.IsValid) return;
            if (amount < 0 && !given.ContainsKey(tag)) throw new InvalidOperationException($"Tag '{tag}' was taken back more often than it was given.");
            Step(given, tag, amount);
            // Count everything first: a listener may ask for any tag of the family.
            var family = tag.Family;
            foreach (var member in family) Step(total, member, amount);
            foreach (var member in family)
            {
                int count = CountOf(member);
                if (count == (amount > 0 ? 1 : 0)) Changed?.Invoke(member, amount > 0);
            }
        }

        static void Step(Dictionary<GameplayTag, int> counts, GameplayTag tag, int amount)
        {
            counts.TryGetValue(tag, out int count);
            if (count + amount > 0) counts[tag] = count + amount;
            else counts.Remove(tag);
        }
    }
}
