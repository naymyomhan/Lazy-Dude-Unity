using System;
using System.Collections.Generic;
using System.Linq;
using LazyDude.Gameplay;
using LazyDude.Tags;
using UnityEngine;

namespace LazyDude.Animation
{
    /// <summary>
    /// What every attack is: a section of a montage, and how it comes to its target. All the rest is read from the windows of the
    /// montage: when its blows land, what it lets fly, which ground it strikes. Derive your own attack asset from it and add what a
    /// blow of your game does, such as its damage.
    /// </summary>
    public abstract class AttackAsset : ScriptableObject, IValidated
    {
        /// <summary>The target of the <see cref="MotionWarpWindow"/>s that carry an attack to whom it is for.</summary>
        public const string WarpTarget = "AttackTarget";

        /// <summary>How it looks and when it hits.</summary>
        [Required] public MontageAsset montage;
        /// <summary>The section that it begins with; empty for the first one.</summary>
        [Tooltip("Empty: the first section.")]
        public string section = "";

        /// <summary>How far away a target may be, centre to centre, that it is carried to or that its shots are aimed at.</summary>
        [Header("Warp")]
        [Tooltip("The Motion Warping window of the montage carries the attack to a target that is at most this far away, centre to centre, and its shots are aimed at such a one. Others are not warped to, and shots fly straight ahead. 0: the attack has no such window and does not shoot.")]
        [Min(0f)] public float warpRange;
        /// <summary>How many degrees off the front the target may be.</summary>
        [Tooltip("The target may be at most so many degrees off the front.")]
        [Range(0f, 180f)] public float warpAngle = 30f;
        /// <summary>Metres kept to the target, centre to centre.</summary>
        [Tooltip("Distance kept to the target, centre to centre, when the window closes.")]
        [Min(0f)] public float warpDistance = 1f;
        /// <summary>Metres to the right of the target; below 0 to its left.</summary>
        [Tooltip("The attack passes its target and leaves it this far to its right, for a blade that comes down beside the body. Below 0: to its left. 0: straight at it.")]
        public float warpSide;

        /// <summary>The section that it begins with.</summary>
        public string SectionName => section == "" && montage && montage.sections.Length > 0 ? montage.sections[0].name : section;

        // The attack goes on through the sections that follow by themselves.
        IEnumerable<AnimNotify> Played => montage ? montage.PlayedFrom(SectionName).SelectMany(p => p.Section.notifies.OrderBy(n => n.time)) : Enumerable.Empty<AnimNotify>();

        /// <summary>It strikes with the blade of a weapon, at least once.</summary>
        public bool UsesWeapon => Played.Any(n => n is WeaponTraceNotify);

        /// <summary>Seconds from its start until its first Weapon Trace, Body Trace or Launch window opens: when the blow lands, or the first shot goes. Of a Hover window it is when the first weapon goes, of an Area window when the area strikes. 0 without a window.</summary>
        public float BlowTime
        {
            get
            {
                float before = 0f;
                var section = montage ? montage.Section(SectionName) : null;
                for (int i = 0; section != null && i < montage.sections.Length; i++)
                {
                    float first = float.PositiveInfinity;
                    foreach (var notify in section.notifies)
                    {
                        if (notify is HitWindowNotify or LaunchWindow || notify is HoverWindow { hover: var asset } && asset || notify is AreaWindow { area: var ground } && ground) first = Mathf.Min(first, (notify.time - section.start) / section.rate + WaitsFor(notify));
                    }
                    if (first < float.PositiveInfinity) return before + first;
                    before += section.Length / section.rate;
                    section = montage.Section(section.next);
                }
                return 0f;
            }
        }

        // What hovers goes later than its window opens, and an area strikes later, by a clock of its own.
        static float WaitsFor(AnimNotify notify) => notify is HoverWindow { hover: var asset } && asset ? asset.GoesAt(0) : notify is AreaWindow { area: var ground } && ground ? ground.warns : 0f;

        /// <summary>
        /// Seconds from its start until its first and its last blow land on somebody so far away. What it lets fly needs its time to
        /// get there. Of weapons that hover only the first one counts: they go on long after the attack, and nobody waits for that.
        /// </summary>
        /// <param name="pace">How fast it is played, 1 as it was made. What flies or lies on the ground by then has its own time.</param>
        public (float first, float last) BlowsAt(float gap, float pace = 1f)
        {
            float first = float.PositiveInfinity, last = 0f, before = 0f;
            var section = montage ? montage.Section(SectionName) : null;
            for (int i = 0; section != null && i < montage.sections.Length; i++)
            {
                foreach (var notify in section.notifies)
                {
                    if (notify is HitWindowNotify) Lands(notify.time, 0f);
                    else if (notify is LaunchWindow { projectile: var shot } launch && shot)
                        for (int n = 0; n < launch.count; n++) Lands(launch.TimeOf(n), gap / shot.speed);
                    else if (notify is HoverWindow { hover: var asset } && asset && asset.projectile) Lands(notify.time, WaitsFor(notify) + gap / asset.projectile.speed);
                    else if (notify is AreaWindow { area: var ground } && ground)
                        for (int n = 0; n < ground.times; n++) Lands(notify.time, ground.comesEvery * n + ground.Reaches(gap));
                }
                before += section.Length / section.rate;
                section = montage.Section(section.next);

                void Lands(float at, float flies)
                {
                    float blow = (before + (at - section.start) / section.rate) / pace + flies;
                    (first, last) = (Mathf.Min(first, blow), Mathf.Max(last, blow));
                }
            }
            return first <= last ? (first, last) : (0f, 0f);
        }

        /// <summary>How far above its target it rises before it comes down on it: the highest Above of its Motion Warping windows. 0: it does not come from above.</summary>
        public float Rise
        {
            get
            {
                float most = 0f;
                var section = montage ? montage.Section(SectionName) : null;
                for (int i = 0; section != null && i < montage.sections.Length; i++, section = montage.Section(section.next))
                    foreach (var notify in section.notifies) if (Carries(notify, out var window)) most = Mathf.Max(most, window.above);
                return most;
            }
        }

        /// <summary>What it lets fly; the first one, if there are several kinds. Null: it does not shoot.</summary>
        public ProjectileAsset Shot
        {
            get
            {
                var section = montage ? montage.Section(SectionName) : null;
                for (int i = 0; section != null && i < montage.sections.Length; i++, section = montage.Section(section.next))
                    foreach (var notify in section.notifies)
                    {
                        var shot = notify is LaunchWindow launch ? launch.projectile : notify is HoverWindow { hover: var asset } && asset ? asset.projectile : null;
                        if (shot) return shot;
                    }
                return null;
            }
        }

        /// <summary>What it lets hover around the character; the first, if there are several. Null: nothing.</summary>
        public HoverAsset Hovers => Played.OfType<HoverWindow>().Select(w => w.hover).FirstOrDefault(h => h);

        /// <summary>The areas that it strikes.</summary>
        public IEnumerable<AreaAsset> Areas => Played.OfType<AreaWindow>().Select(w => w.area).Where(a => a).Distinct();

        /// <summary>It turns to its target, and perhaps rises, but does it from where it stands: none of its Motion Warping windows bends the way over the ground.</summary>
        public bool StaysInPlace
        {
            get
            {
                bool warps = false;
                var section = montage ? montage.Section(SectionName) : null;
                for (int i = 0; section != null && i < montage.sections.Length; i++, section = montage.Section(section.next))
                    foreach (var notify in section.notifies)
                    {
                        if (notify is not MotionWarpWindow { target: WarpTarget } window) continue;
                        if (window.translation) return false;
                        warps = true;
                    }
                return warps;
            }
        }

        // A window that decides the height of the attacker.
        static bool Carries(AnimNotify notify, out MotionWarpWindow window) => (window = notify as MotionWarpWindow) is { height: true, target: WarpTarget };

        /// <summary>
        /// The way of an attacker to a target: straight, on a line that leaves the target <see cref="warpSide"/> beside it.
        /// Too close already, it only turns; from above it comes down farther back. One that <see cref="StaysInPlace"/> has no way.
        /// </summary>
        /// <param name="distance">To the target now, centre to centre.</param>
        /// <param name="size">Of the attacker: longer arms strike from farther away.</param>
        /// <returns>Metres ahead, below 0 back, and how many degrees that line is turned away from the target.</returns>
        public (float ahead, float turn) Approach(float distance, float size)
        {
            if (StaysInPlace) return default;
            float keep = warpDistance * size, side = Mathf.Clamp(warpSide * size, -keep, keep);
            float ahead = Mathf.Sqrt(Mathf.Max(0f, distance * distance - side * side)) - Mathf.Sqrt(keep * keep - side * side);
            return (Rise > 0f ? ahead : Mathf.Max(0f, ahead), distance > 0f ? -Mathf.Asin(Mathf.Clamp(side / distance, -1f, 1f)) * Mathf.Rad2Deg : 0f);
        }

        /// <summary>Its montage sends an event while it plays.</summary>
        public bool HasEvent(GameplayTag tag) => Played.Any(n => n is EventNotify sent && sent.tag == tag);

        /// <summary>
        /// What is missing so that another attack can follow it in a combo, as a sentence that says what to do; null when nothing is. A
        /// game whose montages tell where the next blow may start answers it here.
        /// </summary>
        public virtual string WhyNothingFollows => null;

        /// <summary>It hits in some other way than by a window of its montage, for example by an event.</summary>
        protected virtual bool HitsWithoutWindow => false;

        /// <summary>Adds one sentence per setting that makes no sense.</summary>
        public virtual void Validate(List<string> problems)
        {
            if (!montage) return;
            var played = montage.Section(SectionName);
            if (played == null) { problems.Add($"{montage.name} has no section '{section}'. Choose one of its sections."); return; }
            var notifies = Played.ToList();
            bool shoots = notifies.Exists(n => n is LaunchWindow or HoverWindow);
            bool strikes = notifies.Exists(n => n is AreaWindow);
            if (!HitsWithoutWindow && !shoots && !strikes && !notifies.Exists(n => n is HitWindowNotify)) problems.Add($"{montage.name}, {played.name} has no Weapon Trace, Body Trace, Launch, Hover or Area window, so the attack hits nothing. Add one in the Montage Editor.");
            bool warps = notifies.Exists(n => n is MotionWarpWindow window && window.target == WarpTarget);
            if (shoots && warpRange <= 0f) problems.Add($"Warp Range is 0, so its shots only fly straight ahead. Set it to how far away a target may be that they are aimed at.");
            bool seeks = Areas.Any(a => a.place == AreaPlace.Target || a.turnsToTarget);
            if (seeks && warpRange <= 0f) problems.Add($"Warp Range is 0, so its area never finds the target. Set it to how far away a target may be.");
            if (warps && !StaysInPlace && warpRange <= warpDistance) problems.Add($"Warp Range ({warpRange:0.##} m) has to be longer than Warp Distance ({warpDistance:0.##} m), or the attack never comes closer.");
            if (warps && !StaysInPlace && Mathf.Abs(warpSide) >= warpDistance) problems.Add($"Warp Side ({warpSide:0.##} m) has to be shorter than Warp Distance ({warpDistance:0.##} m): the target is never farther to the side than it is away.");
            if (Rise > 0f && Played.OfType<MotionWarpWindow>().LastOrDefault(w => Carries(w, out _)) is { above: > 0f }) problems.Add($"{montage.name}, {played.name} rises {Rise:0.#} m above its target and nothing brings it down. End it with a Motion Warping window that has Height and Above 0.");
            if (!warps && !shoots && !seeks && warpRange > 0f) problems.Add($"Warp Range does nothing: {montage.name}, {played.name} has no Motion Warping window with the target {WarpTarget} and no Launch, Hover or Area window that needs one. Add one in the Montage Editor, or set Warp Range to 0.");
        }
    }
}
