using LazyDude.Abilities;
using LazyDude.Animation;
using UnityEngine;

namespace LazyDude.Samples
{
    /// <summary>Stabs somebody who does not look. Both play their part of a <see cref="PairedAnimation"/>.</summary>
    [CreateAssetMenu(menuName = "LazyDude/Samples/Backstab Ability")]
    public class BackstabAbility : GameplayAbility
    {
        [SerializeField, Required] PairedAnimation scene;
        [Tooltip("Gets the damage as Data.Damage.")]
        [SerializeField, Required] GameplayEffect hit;
        [SerializeField, Min(0f)] float damage = 100f;

        Fighter fighter, victim;
        PairedPlayback playback;

        protected override void OnGiven() => fighter = GetComponent<Fighter>();

        Fighter FindVictim() => fighter.FindEnemy(2.5f, 60f) is { IsUp: true } enemy && scene.CanPlay(fighter.Montages, enemy.Montages) ? enemy : null;

        protected override bool CanActivate() => fighter.IsUp && FindVictim();

        protected override void OnActivate()
        {
            victim = FindVictim();
            if (!victim || !Commit()) { End(); return; }
            CanBeCancelled = false;
            victim.Abilities.CancelAllAbilities();
            victim.Abilities.Tags.Add(ArenaTags.Held);
            playback = scene.Play(fighter.Montages, victim.Montages);
            playback.Ended += OnSceneEnded;
            Run(new WaitEvent(ArenaTags.Act)).Received = (_, _) => Stab();
        }

        void Stab()
        {
            var context = Owner.MakeContext(fighter.gameObject, this);
            context.point = victim.transform.position + Vector3.up * 1.15f;
            victim.Abilities.ApplyToSelf(Owner.MakeSpec(hit, 1f, context).SetMagnitude(ArenaTags.Damage, -damage));
        }

        void OnSceneEnded(bool cutShort) => End();

        protected override void OnEnd(bool cancelled)
        {
            if (playback == null) return;
            playback.Ended -= OnSceneEnded;
            if (playback.IsPlaying) playback.Stop();
            if (victim) victim.Abilities.Tags.Remove(ArenaTags.Held);   // from now on it may fall
            (playback, victim) = (null, null);
        }
    }
}
