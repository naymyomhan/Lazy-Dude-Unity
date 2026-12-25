using LazyDude.Abilities;
using LazyDude.Tags;
using UnityEngine;

namespace LazyDude.Samples
{
    /// <summary>Turns the player's buttons into walking and abilities.</summary>
    [DefaultExecutionOrder(-100), RequireComponent(typeof(Fighter))]   // the fighter walks in the same frame
    public class ArenaPlayer : MonoBehaviour
    {
        const float BufferTime = 0.35f;

        Fighter fighter;
        Transform view;
        GameplayTag buffered;
        float bufferedUntil;

        void Awake() => fighter = GetComponent<Fighter>();
        void Start() => view = Camera.main.transform;

        void Update()
        {
            var stick = ArenaInput.Move;
            // Half a stick walks, like the Shift key does.
            fighter.Walk(Quaternion.Euler(0f, view.eulerAngles.y, 0f) * new Vector3(stick.x, 0f, stick.y).normalized * Mathf.Min(stick.magnitude * 2f, 1f));
            fighter.Runs = stick.magnitude > 0.6f && !ArenaInput.Walks && !fighter.Abilities.Tags.HasTag(ArenaTags.Heal);

            if (ArenaInput.Attack) Press(ArenaTags.InputAttack);
            if (ArenaInput.Dodge) Press(ArenaTags.InputDodge);
            if (ArenaInput.Heal) Press(ArenaTags.InputHeal);
            // A button that is pressed a little too early still counts.
            if (buffered.IsValid && (fighter.Abilities.PressInput(buffered) || Time.time > bufferedUntil)) buffered = GameplayTag.None;

            fighter.Look.Point = fighter.FindEnemy(8f, 100f) is { } enemy ? enemy.Center + Vector3.up * 0.5f : null;
            fighter.Look.Weight = fighter.Montages.FullBodyActive ? 0f : 1f;
        }

        void Press(GameplayTag button) => (buffered, bufferedUntil) = (button, Time.time + BufferTime);
    }
}
