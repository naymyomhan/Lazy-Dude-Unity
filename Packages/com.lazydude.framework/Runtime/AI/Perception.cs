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
        /// <summary>How sure the AI is of it, from 0 to 1. Always 1 when it does not become aware gradually.</summary>
        public float Awareness { get; internal set; }
        /// <summary>The same as a level. At Alert it is known who and where it is.</summary>
        public AwarenessLevel Level { get; internal set; }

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
        // What is left of being sure when it loses somebody.
        const float AlmostSure = 0.99f;

        [SerializeReference, SubclassPicker] List<PerceptionSense> senses = new List<PerceptionSense> { new SightSense() };
        [Tooltip("How it becomes sure of somebody it notices.")]
        [SerializeField] AwarenessSettings awareness = new AwarenessSettings();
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
        ISensesOwner owner;
        bool isAwake;
        float now, nextLook, lastLook, onGuardUntil = float.NegativeInfinity;

        /// <summary>Everybody it knows of: noticed right now or still remembered.</summary>
        public IReadOnlyList<PerceivedTarget> Targets => targets;
        /// <summary>The asset its senses come from; null when it uses its own.</summary>
        public SensesAsset Asset => (isAwake ? owner : GetComponent<ISensesOwner>())?.Senses;
        /// <summary>Its senses: those of its <see cref="ISensesOwner"/>, or else its own.</summary>
        public IReadOnlyList<PerceptionSense> Senses => Asset is { } asset && asset ? asset.senses : senses;
        /// <summary>How it becomes sure of somebody.</summary>
        public AwarenessSettings Awareness => Asset is { } asset && asset ? asset.awareness : awareness;
        /// <summary>The middle of its body.</summary>
        public Vector3 Center => transform.TransformPoint(center);
        /// <summary>Its eyes.</summary>
        public Vector3 EyePosition => transform.TransformPoint(eyes);

        /// <summary>The highest level of anybody it knows of.</summary>
        public AwarenessLevel Level
        {
            get
            {
                var highest = AwarenessLevel.Unaware;
                foreach (var known in targets) if (known.Level > highest) highest = known.Level;
                return highest;
            }
        }
        /// <summary>Whom it suspects most, without being sure of him; null when it is not even suspicious.</summary>
        public PerceivedTarget MostSuspicious
        {
            get
            {
                PerceivedTarget most = null;
                foreach (var known in targets) if (known.Level is AwarenessLevel.Suspicious or AwarenessLevel.Search && (most == null || known.Awareness > most.Awareness)) most = known;
                return most;
            }
        }
        /// <summary>It lost somebody it was sure of a short while ago and becomes aware faster.</summary>
        public bool IsOnGuard => now < onGuardUntil;
        /// <summary>While this is set its awareness does not fall, for example as long as it searches.</summary>
        public bool HoldsAwareness { get; set; }

        /// <summary>It became more or less sure of somebody: who, and the level before.</summary>
        public event Action<PerceivedTarget, AwarenessLevel> LevelChanged;
        /// <summary>Somebody is noticed whom no sense noticed before. That is not yet to be sure of him, see <see cref="LevelChanged"/>.</summary>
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
            owner = GetComponent<ISensesOwner>();
            isAwake = true;
        }

        void OnEnable()
        {
            Noise.Made += OnNoise;
            lastLook = now;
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
            float passed = now - lastLook;
            lastLook = now;
            for (int i = 0; i < PerceptionTarget.All.Count; i++) if (PerceptionTarget.All[i] is var target && target != self && Concerns(target)) Look(target, passed);
            for (int i = targets.Count - 1; i >= 0; i--)
            {
                var known = targets[i];
                bool gone = !known.Target || !known.Target.isActiveAndEnabled || !Concerns(known.Target);
                if (!gone && (known.IsNoticed || StaysAware(known, passed))) continue;
                targets.RemoveAt(i);
                Forgotten?.Invoke(known);
            }
        }

        // What is left of somebody it does not notice now.
        bool StaysAware(PerceivedTarget known, float passed)
        {
            bool gradual = Awareness.gradual;
            if (now <= known.ForgottenAt && (!gradual || known.Level == AwarenessLevel.Alert)) return true;
            if (!gradual) return false;
            if (known.Level == AwarenessLevel.Alert)
            {
                onGuardUntil = now + Awareness.onGuardTime;
                SetAwareness(known, AlmostSure);
            }
            else if (!HoldsAwareness && now - known.LastNoticedTime > Awareness.hold) SetAwareness(known, known.Awareness - Awareness.drain * passed);
            return known.Awareness > 0f;
        }

        void SetAwareness(PerceivedTarget known, float value)
        {
            known.Awareness = Mathf.Clamp01(value);
            var (before, level) = (known.Level, Awareness.LevelAt(known.Awareness));
            if (level == before) return;
            known.Level = level;
            LevelChanged?.Invoke(known, before);
        }

        /// <summary>Somebody it deals with at all, whether it notices them now or not.</summary>
        public bool Concerns(PerceptionTarget target) => whom.IsEmpty || target.Tags != null && whom.Matches(target.Tags);

        void Look(PerceptionTarget target, float passed)
        {
            var known = Find(target);
            noticing.Clear();
            foreach (var sense in Senses) if (sense != null && sense.Notices(this, target, known)) noticing.Add(sense);
            if (noticing.Count == 0 && known == null) return;
            bool before = known != null && known.IsNoticed;
            known ??= Add(target);
            known.noticedBy.Clear();
            known.noticedBy.AddRange(noticing);
            if (known.IsNoticed)
            {
                Remember(known, noticing);
                SetAwareness(known, known.Awareness + Gain(known, passed));
                if (!before) Noticed?.Invoke(known);
            }
            else if (before) Lost?.Invoke(known);
        }

        // What the senses that notice it add to the awareness in so many seconds: the quickest one counts.
        float Gain(PerceivedTarget known, float passed)
        {
            if (!Awareness.gradual) return 1f;
            float least = float.PositiveInfinity;
            foreach (var sense in noticing) least = Mathf.Min(least, sense.SecondsToBeSure(this, known.Target, known));
            return least <= 0f ? 1f : passed * Pace / least;
        }

        float Pace => IsOnGuard ? Awareness.onGuardPace : 1f;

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
        public T GetSense<T>() where T : PerceptionSense { foreach (var sense in Senses) if (sense is T found) return found; return null; }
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
        /// Makes it sure of a target without any sense, for example because a story begins that way. It is remembered for
        /// the seconds given.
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
            SetAwareness(known, 1f);
            if (isNew) Noticed?.Invoke(known);
            return known;
        }

        /// <summary>
        /// Gives it an idea that somebody is at a place, for example because a friend called. An AI that does not become
        /// aware gradually is sure of him at once.
        /// </summary>
        /// <param name="awareness">So aware it is at least then, from 0 to almost 1. To make it sure of him use <see cref="Tell(PerceptionTarget, float)"/>.</param>
        public PerceivedTarget Suspect(PerceptionTarget target, Vector3 position, float awareness)
        {
            var known = Find(target);
            if (known is { Level: AwarenessLevel.Alert }) return known;
            bool isNew = known == null;
            known ??= Add(target);
            (known.LastNoticedTime, known.LastPosition, known.LastVelocity) = (now, position, Vector3.zero);
            SetAwareness(known, Awareness.gradual ? Mathf.Max(known.Awareness, Mathf.Min(awareness, AlmostSure)) : 1f);
            if (isNew) Noticed?.Invoke(known);
            return known;
        }

        /// <summary>It lets go of what it suspects: nobody it is not sure of counts for more than this from now on.</summary>
        /// <param name="awareness">From 0 to 1.</param>
        public void CalmDown(float awareness = 0f)
        {
            foreach (var known in targets.ToArray())
                if (known.Level != AwarenessLevel.Alert && known.Awareness > awareness) SetAwareness(known, awareness);
        }

        /// <summary>It was hurt. With a <see cref="DamageSense"/> it now knows by whom.</summary>
        public void ReportDamage(PerceptionTarget attacker)
        {
            if (isActiveAndEnabled && attacker && GetSense<DamageSense>() is { } sense && Concerns(attacker)) Tell(attacker, sense.memory);
        }

        void OnNoise(Noise noise)
        {
            if (noise.Source && noise.Source == self || !(GetSense<HearingSense>() is { } ears) || !ears.Hears(this, noise, out float gain)) return;
            if (noise.Source && Concerns(noise.Source))
            {
                var known = Find(noise.Source);
                float awareness = known?.Awareness ?? 0f;
                // Whom it is sure of it keeps track of by what it hears. Anybody else it only suspects, up to what noises alone can do.
                if (!Awareness.gradual || awareness >= 1f || ears.upTo >= 1f && awareness + gain * Pace >= 1f) Tell(noise.Source, noise.Position, ears.memory);
                else Suspect(noise.Source, noise.Position, Mathf.Min(awareness + gain * Pace, ears.upTo));
            }
            Heard?.Invoke(noise);
        }

        /// <summary>Forgets everybody.</summary>
        public void ForgetAll()
        {
            var known = targets.ToArray();
            targets.Clear();
            onGuardUntil = float.NegativeInfinity;
            foreach (var target in known) Forgotten?.Invoke(target);
        }
        #endregion

        /// <inheritdoc/>
        public void Validate(List<string> problems)
        {
            if (!Asset) SensesAsset.Validate(senses, awareness, problems);   // an asset says it itself
            if (walls == 0 && GetSense<SightSense>() != null) problems.Add("Walls: no layer blocks the view, so it sees through everything.");
        }

        string IDebugInfo.DebugTitle => "Perception";
        int IDebugInfo.DebugOrder => 25;

        void IDebugInfo.Describe(DebugPage page)
        {
            foreach (var sense in Senses) sense?.Draw(this, page);
            if (IsOnGuard) page.Timer("On its guard", onGuardUntil - now, Awareness.onGuardTime);
            if (targets.Count == 0) page.Row("Knows", "nobody", DebugPage.Quiet);
            foreach (var known in targets)
            {
                if (!known.Target) continue;
                if (Awareness.gradual) page.Bar($"{known.Level} of {known.Target.name}", known.Awareness, 1f, known.Level switch { AwarenessLevel.Alert => DebugPage.Bad, AwarenessLevel.Unaware => DebugPage.Quiet, _ => DebugPage.Warn });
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
