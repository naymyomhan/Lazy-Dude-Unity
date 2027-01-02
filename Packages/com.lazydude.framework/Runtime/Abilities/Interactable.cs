using System.Collections.Generic;
using LazyDude.Tags;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace LazyDude.Abilities
{
    /// <summary>
    /// Something in the world that a character can use from nearby with one button: a door, a lever, a place to rest. It only
    /// says so with an event; the ability of the character that the event starts does the rest and gets this object as the data
    /// of the event. A character without such an ability does not notice it.
    /// </summary>
    [AddComponentMenu("LazyDude/Interactable")]
    [NoAutoStaticsCleanup]
    public class Interactable : MonoBehaviour, IValidated
    {
        static readonly List<Interactable> all = new List<Interactable>();
        /// <summary>Every enabled one.</summary>
        public static IReadOnlyList<Interactable> All => all;

        [Tooltip("What the player reads next to the button, for example Open.")]
        [SerializeField] string words = "Use";
        [Tooltip("Goes to whoever uses it. The ability that has it among its Triggers does the rest.")]
        [SerializeField, TagFilter("Event")] GameplayTag sends;
        [Tooltip("Metres from here, over the ground, from which it can be used.")]
        [SerializeField, Min(0.1f)] float reach = 1.5f;
        [Tooltip("Metres that the feet of the user may be higher or lower than this object, so that nobody uses it from another floor.")]
        [SerializeField, Min(0f)] float height = 1f;
        [Tooltip("Who may use it now, by the tags of the character. Empty: everybody.")]
        [SerializeField] GameplayTagQuery users = new GameplayTagQuery();
        [Tooltip("What the player reads when Users says no.")]
        [SerializeField] string refusal = "";

        /// <summary>What the player reads next to the button.</summary>
        public string Words => words;
        /// <summary>What the player reads when it does not let him.</summary>
        public string Refusal => lockedBecause ?? refusal;
        /// <summary>The event that goes to its user.</summary>
        public GameplayTag Sends => sends;
        /// <summary>Metres over the ground from which it can be used.</summary>
        public float Reach => reach;

        string lockedBecause;

        /// <summary>Nobody can use it until <see cref="Unlock"/>, for example a door that somebody guards.</summary>
        public bool IsLocked => lockedBecause != null;

        /// <summary>From now on it is found, but lets nobody use it.</summary>
        /// <param name="because">What the player reads meanwhile.</param>
        public void Lock(string because) => lockedBecause = because ?? "";

        /// <summary>It can be used again, by whom <c>Users</c> allows.</summary>
        public void Unlock() => lockedBecause = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Forget() => all.Clear();

        void OnEnable() => all.Add(this);
        void OnDisable() => all.Remove(this);

        /// <summary>Somebody with his feet here is near enough.</summary>
        public bool IsInReach(Vector3 feet) => Mathf.Abs(feet.y - transform.position.y) <= height && LazyMath.Flat(feet - transform.position).magnitude <= reach;

        /// <summary>It lets this character use it now. Whether he can is another question.</summary>
        public bool Allows(IGameplayTagged user) => !IsLocked && (users.IsEmpty || users.Matches(user));

        /// <summary>
        /// The nearest one in reach for which this character has an ability that could start now; null when there is none. It
        /// may still refuse him: ask <see cref="Allows"/>.
        /// </summary>
        public static Interactable FindFor(AbilitySystemComponent user)
        {
            Vector3 feet = user.transform.position;
            Interactable nearest = null;
            float least = float.PositiveInfinity;
            foreach (var thing in all)
            {
                if (!thing.IsInReach(feet)) continue;
                float distance = LazyMath.Flat(feet - thing.transform.position).sqrMagnitude;
                if (distance >= least || !user.CanTrigger(thing.sends)) continue;
                (nearest, least) = (thing, distance);
            }
            return nearest;
        }

        /// <summary>This character uses it: its event starts his ability.</summary>
        /// <returns>False when it does not allow him, or when he cannot now; nothing happens then.</returns>
        public bool Use(AbilitySystemComponent user)
        {
            if (!Allows(user.Tags) || !user.CanTrigger(sends)) return false;
            user.SendEvent(sends, new AbilityEvent { instigator = user, data = this });
            return true;
        }

        /// <inheritdoc/>
        public void Validate(List<string> problems)
        {
            if (!sends.IsValid) problems.Add("Sends: choose an event, or nothing happens when it is used.");
            if (string.IsNullOrWhiteSpace(words)) problems.Add("Words: write what the player reads next to the button.");
            if (!users.IsEmpty && string.IsNullOrWhiteSpace(refusal)) problems.Add("Refusal: write what the player reads when Users does not let him.");
        }

        void OnDrawGizmosSelected()
        {
            const int Sides = 32;
            Gizmos.color = new Color(0.35f, 0.85f, 0.5f);
            Vector3 Edge(int side) => transform.position + LazyMath.YawToDirection(side * 360f / Sides) * reach;
            for (int i = 0; i < Sides; i++) Gizmos.DrawLine(Edge(i), Edge(i + 1));
        }
    }
}
