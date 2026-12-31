using System;
using System.Collections.Generic;
using LazyDude.Abilities;
using LazyDude.Animation;
using LazyDude.Tags;
using UnityEngine;

namespace LazyDude.AI
{
    // What the ready-made moves ask a character for. Each of them is a component of the character, or its AI. One that lacks a part
    // simply does not have it: the editor then says so where a move is chosen that needs it.

    /// <summary>Somebody who takes turns with others to attack. Implement it in the AI, for example with <see cref="AttackTokens"/>.</summary>
    public interface ITurnTaker
    {
        /// <summary>Asks for its turn to attack, or goes on with it. Ask in every tick: a turn that nobody asks for any more is over.</summary>
        /// <param name="first">It answers to something and goes before the others.</param>
        /// <returns>It may attack.</returns>
        bool AskForTurn(bool first = false);
    }

    /// <summary>Somebody who can do an <see cref="AttackMove"/>. Implement it in the AI.</summary>
    public interface IAttacker : IFighter, ITurnTaker
    {
        /// <summary>No path leads to the target; it strikes from where it stands.</summary>
        bool IsTargetUnreachable { get; }
        /// <summary>The target is this close, and not a floor above or below.</summary>
        /// <param name="range">Metres between the two bodies.</param>
        bool IsInRange(float range);
        /// <summary>There is ground, and air if it rises, to where this attack would carry it.</summary>
        bool HasRoomFor(AttackAsset attack);
        /// <summary>Nothing would stop what this attack lets fly. True for one that does not shoot.</summary>
        bool HasClearShot(AttackAsset attack);
        /// <summary>Somebody else of its side stands between it and its target, where this attack would go.</summary>
        bool IsSomebodyInWayOf(AttackAsset attack);

        /// <summary>There are so many <see cref="AttackTokens"/> for an attack.</summary>
        bool CanAfford(int tokens);
        /// <summary>It has made up its mind to attack and takes so many tokens. False: there are not enough.</summary>
        bool PayForAttack(int tokens);
        /// <summary>It took too long: whoever else waits for a turn comes first.</summary>
        void LetOthersGoFirst();
        /// <summary>Its attack is over, or it gave it up: somebody else may have the turn.</summary>
        void EndTurn();
        /// <summary>It has attacked: from here until its next attack is a new round.</summary>
        void EndRound();

        /// <summary>The target has to be at most so many degrees off its front, so it turns sooner than usual; null: nothing needs that.</summary>
        float? TurnsWithin { get; set; }
        /// <summary>Nothing keeps its arms from striking, such as a guard that still holds against a blow.</summary>
        bool IsReadyToStrike { get; }
        /// <summary>A blow of this attack would not land at a wrong moment, for example too close to that of somebody else.</summary>
        bool CanStrike(AttackAsset attack);
        /// <summary>Begins an attack on its target.</summary>
        /// <param name="attack">What it does.</param>
        /// <param name="goesOn">Asked where the next attack of a combo could start: true ends this one there.</param>
        /// <returns>False when it cannot do it now.</returns>
        bool Strike(AttackAsset attack, Func<bool> goesOn);
        /// <summary>It attacks at this moment.</summary>
        bool IsAttacking { get; }
        /// <summary>Blows of its own that hit a body, not a guard, since it lives. A change says that one did.</summary>
        int BodiesHit { get; }
        /// <summary>It goes on with its string of blows whatever comes from the front, see <see cref="AttackMove.pressesOn"/>.</summary>
        bool PressesOn { get; set; }

        /// <summary>What it lacks for an attack, in a few words such as "needs a weapon"; null when it has everything. The editor asks a prefab.</summary>
        /// <param name="attack">Null: for any attack.</param>
        string Lacks(AttackAsset attack);
    }

    /// <summary>Somebody who can do a <see cref="HopMove"/>. A component of the character.</summary>
    public interface IHopper
    {
        /// <summary>How big it is, 1 as its clips were made.</summary>
        float Size { get; }
        /// <summary>It can hop now, and there is ground in that direction.</summary>
        /// <param name="direction">Where to, in the world.</param>
        /// <param name="room">So many metres of ground.</param>
        bool CanHop(Vector3 direction, float room);
        /// <summary>Hops, looking where it looks now.</summary>
        /// <param name="direction">Where to, in the world.</param>
        /// <param name="distance">So many metres.</param>
        /// <param name="watches">Whom it looks at meanwhile.</param>
        /// <returns>False when it cannot do that now.</returns>
        bool Hop(Vector3 direction, float distance, Transform watches);
        /// <summary>It hops at this moment.</summary>
        bool IsHopping { get; }

        /// <summary>What it lacks to hop at all, in a few words; null when it has everything. The editor asks a prefab.</summary>
        string LacksToHop { get; }
        /// <summary>Why it cannot hop so many degrees off its front; null when it can. The editor asks a prefab.</summary>
        /// <param name="off">Degrees to the right; below 0 to the left.</param>
        string WhyNoHopTo(float off);
        /// <summary>What looks wrong about such a hop, for example that it glides; null when nothing does. The editor asks a prefab.</summary>
        /// <param name="off">Degrees to the right; below 0 to the left.</param>
        /// <param name="distance">Metres.</param>
        string WhatLooksWrong(float off, float distance) => null;
    }

    /// <summary>Somebody who can hold a guard up. A component of the character.</summary>
    public interface IGuarder
    {
        /// <summary>It holds its guard up as soon as it can and as long as this is set.</summary>
        bool WantsGuard { get; set; }
        /// <summary>It can hold its guard up now.</summary>
        bool CanGuard { get; }
        /// <summary>The guard is up.</summary>
        bool IsGuarding { get; }
        /// <summary>It has made up its mind to guard until its next attack, see <see cref="HoldGuardTask"/>.</summary>
        bool GuardsThisRound { get; }
        /// <summary>An event after which the guard should stay up: the target begins an attack, or a blow came.</summary>
        bool HasToGuardAfter(GameplayTag tag);
        /// <summary>What it lacks to guard, in a few words such as "needs a shield"; null when it has everything. The editor asks a prefab.</summary>
        string LacksToGuard { get; }
    }

    /// <summary>Tells the editor which abilities a character will have, for moves that are made of one. A component of the character.</summary>
    public interface IAbilityUser
    {
        /// <summary>The assets.</summary>
        IReadOnlyList<GameplayAbility> KnownAbilities { get; }
    }

    /// <summary>A task of a fighter, for moves and for what goes on beside them.</summary>
    [Serializable] public abstract class FighterTask : StateTask
    {
        /// <summary>The AI as a fighter; null when it is none.</summary>
        protected IFighter Fighter { get; private set; }
        /// <inheritdoc/>
        protected override void OnBound() => Fighter = Agent as IFighter;

        /// <summary>A part of a character that the editor knows as a prefab: the component that is one, or one beside it. Null when it has none, and for an asset.</summary>
        /// <param name="entry">As <see cref="IMoveNeeds.Missing"/> gets it.</param>
        protected static T PartOf<T>(UnityEngine.Object entry) where T : class
            => entry as T ?? entry switch { GameObject body => body.GetComponent<T>(), Component part => part.GetComponent<T>(), _ => null };
    }
}
