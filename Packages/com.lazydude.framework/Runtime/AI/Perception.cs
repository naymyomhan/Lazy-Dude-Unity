using System;
using System.Collections.Generic;
using LazyDude.Tags;
using UnityEngine;

namespace LazyDude.AI
{
    /// <summary>What an AI knows of somebody it has noticed.</summary>
    public class PerceivedTarget
    {
        internal readonly List<PerceptionSense> noticedBy = new List<PerceptionSense>();

        /// <summary>Who it is.</summary>
        public PerceptionTarget Target { get; internal set; }
        /// <summary>Some sense notices it right now; otherwise it is only remembered.</summary>
        public bool IsNoticed => noticedBy.Count > 0;
        /// <summary>When it was last noticed, on the clock of the one who noticed.</summary>
        public float LastNoticedTime { get; internal set; }
        /// <summary>When it will be forgotten, unless it is noticed again.</summary>
        public float ForgottenAt { get; internal set; }
        /// <summary>Where its middle was when it was last noticed.</summary>
        public Vector3 LastPosition { get; internal set; }
        /// <summary>How it moved then.</summary>
        public Vector3 LastVelocity { get; internal set; }

        /// <summary>This sense notices it right now.</summary>
        public bool IsNoticedBy(PerceptionSense sense) => noticedBy.Contains(sense);
        /// <summary>A sense of this kind notices it right now.</summary>
        public bool IsNoticedBy<T>() where T : PerceptionSense { foreach (var sense in noticedBy) if (sense is T) return true; return false; }
    }

    /// <summary>
    /// The senses of an AI and its memory of whom it noticed. Others are noticed when they carry a
    /// <see cref="PerceptionTarget"/>.
    /// </summary>
    [DisallowMultipleComponent, AddComponentMenu("LazyDude/Perception")]
    public class Perception : MonoBehaviour, IDebugInfo, IValidated
    {
        [SerializeReference, SubclassPicker] List<PerceptionSense> senses = new List<PerceptionSense> { new SightSense() };
        [Tooltip("Whom it notices, by their gameplay tags. Empty: everybody. Somebody who does not fit any more, for example because he died, is forgotten at once.")]
        [SerializeField] GameplayTagQuery whom = new GameplayTagQuery();
        [Tooltip("Middle of its body, from its feet.")]
        [SerializeField] Vector3 center = Vector3.up;
        [Tooltip("Its eyes, from its feet.")]
        [SerializeField] Vector3 eyes = Vector3.up * 1.7f;
        [Tooltip("Layers that block the view.")]
        [SerializeField] LayerMask walls = 1;
        [Tooltip("Seconds between two looks. 0 looks in every frame.")]
        [SerializeField, Min(0f)] float interval = 0.1f;
        [Tooltip("Runs by itself. Switch it off when a script calls Tick, to fix the order with its own work.")]
        [SerializeField] bool automatic = true;

        readonly List<PerceivedTarget> targets = new List<PerceivedTarget>();
        readonly List<PerceptionSense> noticing = new List<PerceptionSense>();
        ActorClock clock;
        PerceptionTarget self;
        float now, nextLook;

        /// <summary>Everybody it knows of: noticed right now or still remembered.</summary>
        public IReadOnlyList<PerceivedTarget> Targets => targets;
        /// <summary>Its senses.</summary>
        public IReadOnlyList<PerceptionSense> Senses => senses;
        /// <summary>The middle of its body.</summary>
        public Vector3 Center => transform.TransformPoint(center);
        /// <summary>Its eyes.</summary>
        public Vector3 EyePosition => transform.TransformPoint(eyes);

        /// <summary>Somebody is noticed whom no sense noticed before.</summary>
        public event Action<PerceivedTarget> Noticed;
        /// <summary>No sense notices it any more; the memory starts to run.</summary>
        public event Action<PerceivedTarget> Lost;
        /// <summary>The memory is over.</summary>
        public event Action<PerceivedTarget> Forgotten;
        /// <summary>It heard a noise, also one that nobody in particular made.</summary>
        public event Action<Noise> Heard;

        void Awake()
        {
            clock = ActorClock.Of(this);
            self = GetComponent<PerceptionTarget>();
        }

        void OnEnable()
        {
            Noise.Made += OnNoise;
            nextLook = now + UnityEngine.Random.value * interval;   // not all of them in the same frame
        }

        void OnDisable()
        {
            Noise.Made -= OnNoise;
            targets.Clear();
        }

        void Update() { if (automatic) Tick(clock.Delta()); }

        /// <summary>Lets time pass and looks around when it is time to.</summary>
        public void Tick(float dt)
        {
            if (!isActiveAndEnabled) return;
            now += dt;
            if (now < nextLook) return;
            nextLook = now + interval;
            for (int i = 0; i < PerceptionTarget.All.Count; i++) if (PerceptionTarget.All[i] is var target && target != self && Concerns(target)) Look(target);
            for (int i = targets.Count - 1; i >= 0; i--)
            {
                var known = targets[i];
                bool gone = !known.Target || !known.Target.isActiveAndEnabled || !Concerns(known.Target);
                if (!gone && (known.IsNoticed || now <= known.ForgottenAt)) continue;
                targets.RemoveAt(i);
                Forgotten?.Invoke(known);
            }
        }

        /// <summary>Somebody it deals with at all, whether it notices them now or not.</summary>
        public bool Concerns(PerceptionTarget target) => whom.IsEmpty || target.Tags != null && whom.Matches(target.Tags);

        void Look(PerceptionTarget target)
        {
            var known = Find(target);
            noticing.Clear();
            foreach (var sense in senses) if (sense != null && sense.Notices(this, target, known)) noticing.Add(sense);
            if (noticing.Count == 0 && known == null) return;
            bool before = known != null && known.IsNoticed;
            known ??= Add(target);
            known.noticedBy.Clear();
            known.noticedBy.AddRange(noticing);
            if (known.IsNoticed)
            {
                Remember(known, noticing);
                if (!before) Noticed?.Invoke(known);
            }
            else if (before) Lost?.Invoke(known);
        }

        PerceivedTarget Add(PerceptionTarget target)
        {
            var known = new PerceivedTarget { Target = target, ForgottenAt = float.NegativeInfinity };
            targets.Add(known);
            return known;
        }

        void Remember(PerceivedTarget known, List<PerceptionSense> by)
        {
            known.LastNoticedTime = now;
            known.LastPosition = known.Target.Center;
            known.LastVelocity = known.Target.Velocity;
            foreach (var sense in by) known.ForgottenAt = Mathf.Max(known.ForgottenAt, now + sense.memory);
        }

        #region For other code
        /// <summary>What it knows of a target; null when it is not known.</summary>
        public PerceivedTarget Find(PerceptionTarget target) => targets.Find(t => t.Target == target);
        /// <summary>The first sense of a kind; null when it has none.</summary>
        public T GetSense<T>() where T : PerceptionSense { foreach (var sense in senses) if (sense is T found) return found; return null; }
        /// <summary>It sees the target right now.</summary>
        public bool Sees(PerceptionTarget target) => Find(target) is { } known && known.IsNoticedBy<SightSense>();

        /// <summary>Nothing blocks the view of one of the target's points.</summary>
        public bool HasLineOfSight(PerceptionTarget target)
        {
            foreach (var point in target.Points) if (HasLineOfSight(target.transform.TransformPoint(point))) return true;
            return false;
        }

        /// <summary>Nothing blocks the view from its eyes to a point.</summary>
        public bool HasLineOfSight(Vector3 point) => !Physics.Linecast(EyePosition, point, walls, QueryTriggerInteraction.Ignore);

        /// <summary>
        /// Makes it know a target without any sense, for example because a friend called. It is remembered for the
        /// seconds given.
        /// </summary>
        public PerceivedTarget Tell(PerceptionTarget target, float memory) => Tell(target, target.Center, memory);

        PerceivedTarget Tell(PerceptionTarget target, Vector3 position, float memory)
        {
            var known = Find(target);
            bool isNew = known == null;
            known ??= Add(target);
            known.LastNoticedTime = now;
            known.LastPosition = position;
            known.LastVelocity = target.Velocity;
            known.ForgottenAt = Mathf.Max(known.ForgottenAt, now + memory);
            if (isNew) Noticed?.Invoke(known);
            return known;
        }

        /// <summary>It was hurt. With a <see cref="DamageSense"/> it now knows by whom.</summary>
        public void ReportDamage(PerceptionTarget attacker)
        {
            if (isActiveAndEnabled && attacker && GetSense<DamageSense>() is { } sense && Concerns(attacker)) Tell(attacker, sense.memory);
        }

        void OnNoise(Noise noise)
        {
            if (noise.Source && noise.Source == self || !(GetSense<HearingSense>() is { } ears) || !ears.Hears(this, noise)) return;
            if (noise.Source && Concerns(noise.Source)) Tell(noise.Source, noise.Position, ears.memory);
            Heard?.Invoke(noise);
        }

        /// <summary>Forgets everybody.</summary>
        public void ForgetAll()
        {
            var known = targets.ToArray();
            targets.Clear();
            foreach (var target in known) Forgotten?.Invoke(target);
        }
        #endregion

        /// <inheritdoc/>
        public void Validate(List<string> problems)
        {
            if (senses.Contains(null)) problems.Add("A sense has lost its class. Remove it.");
            if (senses.Count == 0) problems.Add("It has no senses, so it never notices anybody.");
            foreach (var sense in senses) sense?.Validate(problems);
            if (walls == 0 && GetSense<SightSense>() != null) problems.Add("Walls: no layer blocks the view, so it sees through everything.");
        }

        string IDebugInfo.DebugTitle => "Perception";
        int IDebugInfo.DebugOrder => 25;

        void IDebugInfo.Describe(DebugPage page)
        {
            foreach (var sense in senses) sense?.Draw(this, page);
            if (targets.Count == 0) page.Row("Knows", "nobody", DebugPage.Quiet);
            foreach (var known in targets)
            {
                if (!known.Target) continue;
                if (known.IsNoticed)
                {
                    page.Row(known.Target.name, string.Join(", ", known.noticedBy.ConvertAll(s => StateTreePart.Words(s.GetType().Name).ToLowerInvariant())), DebugPage.Good);
                    page.Path(DebugPage.Bad, EyePosition, known.Target.Center);
                }
                else
                {
                    page.Timer(known.Target.name, known.ForgottenAt - now, Mathf.Max(known.ForgottenAt - known.LastNoticedTime, 0.01f));
                    page.Point(known.LastPosition, DebugPage.Warn, "last noticed");
                }
            }
        }
    }
}
