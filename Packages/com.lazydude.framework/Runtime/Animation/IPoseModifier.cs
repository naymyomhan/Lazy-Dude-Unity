namespace LazyDude.Animation
{
    /// <summary>
    /// A component that changes the pose after the Animator, such as <see cref="LookAt"/>. While a <see cref="Ragdoll"/>
    /// has the body, all of them are switched off. Implement it on your own components too.
    /// </summary>
    public interface IPoseModifier { }
}
