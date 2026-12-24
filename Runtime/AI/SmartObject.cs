using System;
using System.Collections.Generic;
using LazyDude.Animation;
using LazyDude.Tags;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.Events;

namespace LazyDude.AI
{
    /// <summary>A place at a <see cref="SmartObject"/> for one user.</summary>
    [Serializable] public class SmartSlot
    {
        /// <summary>Where the user stands, from the object.</summary>
        public Vector3 position = Vector3.forward;
        /// <summary>Where the user looks, in degrees from the object's forward.</summary>
        [Range(-180f, 180f)] public float yaw = 180f;

        internal SmartObjectClaim claim;
        internal float freeAt;
    }

    /// <summary>A place that somebody has reserved. Give it back with <see cref="Release"/>.</summary>
    public class SmartObjectClaim
    {
        internal SmartObjectClaim(SmartObject target, int slot, GameObject user) => (Object, Slot, User) = (target, slot, user);

        /// <summary>The object.</summary>
        public SmartObject Object { get; }
        /// <summary>Number of the place at the object.</summary>
        public int Slot { get; }
        /// <summary>Who reserved it.</summary>
        public GameObject User { get; }
        /// <summary>The user has arrived and uses it.</summary>
        public bool InUse { get; private set; }
        /// <summary>It has not been given back, and object and user still exist.</summary>
        public bool IsValid => !released && Object && Object.isActiveAndEnabled && User;
        /// <summary>Where to stand.</summary>
        public Vector3 Position => Object.SlotPosition(Slot);
        /// <summary>Where to look, in degrees.</summary>
        public float Yaw => Object.SlotYaw(Slot);

        bool released;

        /// <summary>The user has arrived and begins.</summary>
        public void Use()
        {
            if (InUse || !IsValid) return;
            InUse = true;
            Object.NotifyUsed(this, true);
        }

        /// <summary>Gives the place back; the user is done or was interrupted.</summary>
        public void Release()
        {
            if (released) return;
            released = true;
            if (Object) Object.Free(this);
        }
    }

    /// <summary>
    /// A place in the level where an AI can do something: sit on a bench, warm its hands at a fire, look through a
    /// window. The object knows what to do there, so the AI only asks for something to do nearby. Every place can be
    /// reserved by one user.
    /// </summary>
    [AddComponentMenu("LazyDude/Smart Object")]
    [NoAutoStaticsCleanup]
    public class SmartObject : MonoBehaviour, IValidated
    {
        /// <summary>An event with the user.</summary>
        [Serializable] public class UserEvent : UnityEvent<GameObject> { }

        static readonly List<SmartObject> all = new List<SmartObject>();
        /// <summary>Every enabled object in the scene.</summary>
        public static IReadOnlyList<SmartObject> All => all;

        [Tooltip("What can be done here, for example Activity.Sit. AIs ask for it.")]
        [SerializeField] GameplayTagContainer activities = new GameplayTagContainer();
        [Tooltip("Who may use it, by the user's gameplay tags. Empty: everybody.")]
        [SerializeField] GameplayTagQuery users = new GameplayTagQuery();
        [SerializeField] List<SmartSlot> slots = new List<SmartSlot> { new SmartSlot() };

        [Tooltip("Played by the user; a montage that loops goes on until the time is over. Empty: it only stands there.")]
        [SerializeField] MontageAsset montage;
        [Tooltip("Section where the montage starts. Empty: the first one.")]
        [SerializeField] string section = "";
        [Tooltip("Seconds that a use lasts: a random time between both. 0 and 0 with a montage: until the montage ends.")]
        [SerializeField] Vector2 seconds = new Vector2(5f, 10f);
        [Tooltip("Seconds until a place can be used again.")]
        [SerializeField, Min(0f)] float cooldown = 5f;
        [SerializeField] UserEvent onUseStarted = new UserEvent();
        [SerializeField] UserEvent onUseEnded = new UserEvent();

        /// <summary>What can be done here.</summary>
        public GameplayTagContainer Activities => activities;
        /// <summary>Its places.</summary>
        public IReadOnlyList<SmartSlot> Slots => slots;
        /// <summary>What the user plays; null when it only stands there.</summary>
        public MontageAsset Montage => montage;
        /// <summary>Where the montage starts; empty for its first section.</summary>
        public string Section => section;
        /// <summary>A length for one use; 0 to use it until its montage ends.</summary>
        public float RollSeconds() => UnityEngine.Random.Range(seconds.x, seconds.y);
        /// <summary>Somebody begins to use it.</summary>
        public event Action<SmartObjectClaim> UseStarted;
        /// <summary>Somebody stops using it.</summary>
        public event Action<SmartObjectClaim> UseEnded;

        void OnEnable() => all.Add(this);

        void OnDisable()
        {
            all.Remove(this);
            foreach (var slot in slots) slot.claim?.Release();
        }

        /// <summary>Where the user of a place stands.</summary>
        public Vector3 SlotPosition(int slot) => transform.TransformPoint(slots[slot].position);
        /// <summary>Where the user of a place looks.</summary>
        public float SlotYaw(int slot) => LazyMath.NormalizeAngle(transform.eulerAngles.y + slots[slot].yaw);
        /// <summary>Who has a place; null when it is free.</summary>
        public SmartObjectClaim ClaimOf(int slot) => slots[slot].claim is { IsValid: true } claim ? claim : null;
        /// <summary>A place can be reserved.</summary>
        public bool IsFree(int slot) => ClaimOf(slot) == null && Time.time >= slots[slot].freeAt;
        /// <summary>Somebody with these tags may use it.</summary>
        public bool Allows(IGameplayTagged tags) => users.IsEmpty || tags != null && users.Matches(tags);

        /// <summary>Reserves a place; null when it is taken.</summary>
        public SmartObjectClaim Claim(int slot, GameObject user)
            => isActiveAndEnabled && IsFree(slot) ? slots[slot].claim = new SmartObjectClaim(this, slot, user) : null;

        /// <summary>Reserves the nearest free place where something can be done.</summary>
        /// <param name="user">Who wants to use it.</param>
        /// <param name="activity">What it wants to do; None for anything.</param>
        /// <param name="radius">How far away the place may be.</param>
        /// <param name="usable">An extra question, for example whether there is a way to the place.</param>
        /// <returns>Null when there is none.</returns>
        public static SmartObjectClaim ClaimNearest(GameObject user, GameplayTag activity, float radius, Func<Vector3, bool> usable = null)
        {
            var tags = user.GetComponentInParent<IGameplayTagOwner>()?.Tags;
            Vector3 from = user.transform.position;
            var found = new List<(float distance, SmartObject thing, int slot)>();
            foreach (var thing in all)
            {
                if (activity.IsValid && !thing.activities.HasTag(activity) || !thing.Allows(tags)) continue;
                for (int i = 0; i < thing.slots.Count; i++)
                    if (Vector3.Distance(from, thing.SlotPosition(i)) is var distance && distance <= radius && thing.IsFree(i)) found.Add((distance, thing, i));
            }
            found.Sort((a, b) => a.distance.CompareTo(b.distance));
            foreach (var (_, thing, slot) in found) if (usable == null || usable(thing.SlotPosition(slot))) return thing.Claim(slot, user);
            return null;
        }

        internal void Free(SmartObjectClaim claim)
        {
            var slot = slots[claim.Slot];
            if (slot.claim != claim) return;
            slot.claim = null;
            if (!claim.InUse) return;
            slot.freeAt = Time.time + cooldown;
            NotifyUsed(claim, false);
        }

        internal void NotifyUsed(SmartObjectClaim claim, bool starts)
        {
            (starts ? UseStarted : UseEnded)?.Invoke(claim);
            (starts ? onUseStarted : onUseEnded).Invoke(claim.User);
        }

        /// <inheritdoc/>
        public void Validate(List<string> problems)
        {
            if (slots.Count == 0) problems.Add("It has no slots, so nobody can use it.");
            if (activities.IsEmpty) problems.Add("Activities: say what can be done here, or only those find it who take anything.");
            if (seconds.x > seconds.y) problems.Add("Seconds: the first number must not be larger than the second.");
            if (montage && section != "" && montage.Section(section) == null) problems.Add($"The montage '{montage.name}' has no section '{section}'.");
            if (!montage && seconds.y <= 0f) problems.Add("Without a montage it needs Seconds, or every use ends at once.");
        }

        void OnDrawGizmos()
        {
            for (int i = 0; i < slots.Count; i++)
            {
                Gizmos.color = !Application.isPlaying || IsFree(i) ? new Color(0.35f, 0.85f, 0.5f) : ClaimOf(i) is { } claim ? claim.InUse ? new Color(1f, 0.45f, 0.4f) : new Color(1f, 0.75f, 0.3f) : Color.gray;
                Vector3 at = SlotPosition(i) + Vector3.up * 0.05f, ahead = LazyMath.YawToDirection(SlotYaw(i)), side = Vector3.Cross(Vector3.up, ahead);
                Gizmos.DrawWireCube(at, new Vector3(0.5f, 0.02f, 0.5f));
                Gizmos.DrawLine(at, at + ahead * 0.6f);
                Gizmos.DrawLine(at + ahead * 0.6f, at + ahead * 0.45f + side * 0.12f);
                Gizmos.DrawLine(at + ahead * 0.6f, at + ahead * 0.45f - side * 0.12f);
            }
        }
    }
}
