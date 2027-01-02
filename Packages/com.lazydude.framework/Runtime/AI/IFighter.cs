namespace LazyDude.AI
{
    /// <summary>What a <see cref="Moveset"/> and its footwork need to know of a character, beside <see cref="IAgent"/>.</summary>
    public interface IFighter : IAgent
    {
        /// <summary>What it can do in a fight. Another one may be given at any time, for example in the next phase of a boss.</summary>
        Moveset Moveset { get; }
        /// <summary>Metres between its body and that of its target, over the ground; endless without a target.</summary>
        float TargetGap { get; }
        /// <summary>It cannot do what it wants now: it attacks, reels or lies on the ground.</summary>
        bool IsBusy { get; }
        /// <summary>Metres per second it walks at; null for its usual speed.</summary>
        float? WalkSpeed { get; set; }
    }

    /// <summary>What a move does, in one word. It decides when a move may be cut short, and its colour in the Moveset window.</summary>
    public enum MoveKind
    {
        /// <summary>It strikes. The target coming close does not cut it short.</summary>
        Attack,
        /// <summary>It comes closer.</summary>
        Approach,
        /// <summary>It keeps its distance and waits.</summary>
        Circle,
        /// <summary>It gets away.</summary>
        Retreat,
        /// <summary>Anything else, such as turning around or a shout.</summary>
        Other,
        /// <summary>It defends itself, for example behind a shield. Neither a target that comes close nor a rest that was long enough cuts it short; an event does.</summary>
        Defend,
    }

    /// <summary>
    /// Implement it on a <see cref="StateTask"/> that is made to be a move of a <see cref="Moveset"/>. A task without it can
    /// be a move too: it counts as <see cref="MoveKind.Other"/>, can always be chosen and can always be cut short.
    /// </summary>
    public interface IMoveTask
    {
        /// <summary>What it does, in one word.</summary>
        MoveKind Kind { get; }
        /// <summary>It is past the point where it could be cut short, for example once the blade swings.</summary>
        bool IsCommitted { get; }
        /// <summary>What speaks against it now, in a few words, such as "too near"; null when nothing does. Asked when the next move is chosen.</summary>
        string WhyNot();
        /// <summary>Metres: how far from the target it leads by itself. A target that is no farther away than this has not gone away. 0 for a move that does not lead away.</summary>
        float LeadsTo => 0f;
        /// <summary>It did what it is there for, even when the character was thrown out of it afterwards. Asked when it is over: one that announces a phase of the fight and was cut short before is done again.</summary>
        bool WasDone => false;
    }

    /// <summary>
    /// A move that not everybody can do, or something beside it that not everybody can: the editor offers it only to those who
    /// can, and Data Validation tells of one that may be chosen by somebody who cannot. While the game runs nobody asks;
    /// for what speaks against a move only now there is <see cref="IMoveTask.WhyNot"/>.
    /// </summary>
    public interface IMoveNeeds
    {
        /// <summary>What the character lacks for it, in a few words such as "needs a shield"; null when it has everything.</summary>
        /// <param name="entry">The character as a prefab or as an asset: the entry of the Data Catalog whose moveset it is.</param>
        string Missing(UnityEngine.Object entry);
        /// <summary>
        /// The same for one that is only about to be added: what the character lacks for every one of its kind, whatever is set.
        /// Say it when <see cref="Missing"/> also looks at the settings.
        /// </summary>
        /// <param name="entry">As for <see cref="Missing"/>.</param>
        string MissingForAny(UnityEngine.Object entry) => Missing(entry);
    }
}
