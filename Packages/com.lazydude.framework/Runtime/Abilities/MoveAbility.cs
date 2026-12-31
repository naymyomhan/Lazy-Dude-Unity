namespace LazyDude.Abilities
{
    /// <summary>An ability that a move waits for until it is over.</summary>
    public interface IMoveAbility
    {
        /// <summary>Asked when it is over: it did what it is there for.</summary>
        bool WasDone => true;
    }

    /// <summary>Put it on the <see cref="GameplayAbility"/> that raises a weapon and throws back the next blow: the move ParryMove does it. Done when it threw one back.</summary>
    public interface IParryAbility : IMoveAbility { }

    /// <summary>Put it on the <see cref="GameplayAbility"/> with which a character gets its breath back: the move CatchBreathMove does it.</summary>
    public interface ICatchBreathAbility : IMoveAbility { }

    /// <summary>Put it on the <see cref="GameplayAbility"/> that makes a character stronger for a time: the move PowerUpMove does it. Done when the power came.</summary>
    public interface IPowerUpAbility : IMoveAbility { }
}
