using LazyDude.Abilities;
using LazyDude.Animation;
using UnityEngine;

namespace LazyDude.Samples
{
    /// <summary>
    /// Plays a montage: a sword combo, a dodge, a sip from the flask. What happens in between, such as the sword that hits
    /// or the moment nothing can hurt, are events of the montage. Cost, cooldown and tags are settings of the asset.
    /// </summary>
    [CreateAssetMenu(menuName = "LazyDude/Samples/Montage Ability")]
    public class MontageAbility : GameplayAbility
    {
        [Header("Montage")]
        [SerializeField, Required] MontageAsset montage;
        [Tooltip("Played one after another when the button is pressed again in time. Empty: the first section.")]
        [SerializeField] string[] combo = { };
        [Tooltip("Seconds after an attack in which the next one continues the combo.")]
        [SerializeField, Min(0f)] float comboTime = 0.6f;
        [Tooltip("Turns at once to where the stick points.")]
        [SerializeField] bool followsStick = true;
        [Tooltip("Goes for an enemy up to this far away. The montage needs a Motion Warp window with the target 'Enemy'.")]
        [SerializeField, Min(0f)] float reach;
        [Tooltip("Applied to itself at Event.Act.")]
        [SerializeField] GameplayEffect effect;

        int next;
        float comboUntil;
        Fighter fighter;

        protected override void OnGiven() => fighter = GetComponent<Fighter>();
        protected override bool CanActivate() => fighter.IsUp;

        protected override void OnActivate()
        {
            if (!Commit()) { End(); return; }
            if (followsStick && fighter.Wish.sqrMagnitude > 0.01f) fighter.transform.rotation = Quaternion.LookRotation(fighter.Wish);

            fighter.Warping.RemoveTarget("Enemy");
            if (reach > 0f && fighter.FindEnemy(reach, 75f) is { } enemy)
            {
                // One sword's length in front of the enemy, on the side it is attacked from.
                Vector3 way = LazyMath.Flat(enemy.transform.position - fighter.transform.position);
                fighter.Warping.SetTarget("Enemy", enemy.transform.position - way.normalized * 1.25f, Quaternion.LookRotation(way));
            }

            if (fighter.Clock.Now > comboUntil) next = 0;
            var play = Run(new PlayMontage(montage, combo.Length > 0 ? combo[next] : null));
            if (combo.Length > 0) next = (next + 1) % combo.Length;
            play.BlendingOut = play.Completed = End;
            play.Interrupted = () => Cancel();
            if (!IsActive) return;
            Run(new WaitEvent(ArenaTags.Recover)).Received = (_, _) => End();   // the montage goes on until something else starts
            if (effect) Run(new WaitEvent(ArenaTags.Act)).Received = (_, _) => Owner.ApplyToSelf(MakeSpec(effect));
        }

        protected override void OnEnd(bool cancelled) => comboUntil = cancelled ? 0f : fighter.Clock.Now + comboTime;
    }
}
