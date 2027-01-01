using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace LazyDude.Animation.EditorTools
{
    /// <summary>Works out from the bones what gameplay needs to know about a clip: root motion, curves and footfalls.</summary>
    public static class ClipAnalyzer
    {
        const float MovingSpeed = 0.5f;          // m/s
        const float TurnAngle = 20f;             // degrees
        const float StandingDistance = 0.005f;   // m
        const float RunningSpeed = 3f;           // m/s
        // Footfalls in a cycle: slower than this share of the foot's median speed.
        const float CyclePlantShare = 0.35f;
        const float OnTheSpotDistance = 0.1f;    // m that a clip may go and still count as one that walks on the spot
        const float LowestHeight = 0.015f;       // m above the lowest place of both balls: this foot carries the body
        const float LandingTime = 0.04f;         // s from first contact until the foot has slowed down that far
        // Footfalls while stopping: the median is no guide there, so an absolute speed and height.
        const float StopPlantSpeed = 0.2f;       // m/s
        const float StopPlantHeight = 0.04f;     // m
        const float PlantHoldTime = 0.03f;       // s

        /// <summary>A first guess that the import window offers; the user can choose another kind.</summary>
        public static ClipKind Guess(RawClip raw, bool loop)
        {
            int last = raw.rootPositions.Length - 1;
            if (raw.hips != null)
            {
                float goes = LazyMath.Flat(raw.hips[^1] - raw.hips[0]).magnitude;
                if (loop) return goes / raw.length > MovingSpeed ? ClipKind.Cycle : ClipKind.Pose;
                return Mathf.Abs(raw.hipsYaw[^1]) > TurnAngle && goes < OnTheSpotDistance ? ClipKind.Turn : ClipKind.Action;
            }
            float start = SpeedAt(raw, 0f), end = SpeedAt(raw, raw.length);
            if (loop) return start > MovingSpeed ? ClipKind.Cycle : ClipKind.Pose;
            // A stop only ever slows down and takes several steps; an attack speeds up first, a dodge is one leap.
            float fastest = Enumerable.Range(0, 21).Max(i => SpeedAt(raw, raw.length * i / 20f));
            if (start > MovingSpeed && end < 0.05f && start > fastest * 0.8f && StopFootfalls(raw).Length >= 3) return ClipKind.Stop;
            float moved = LazyMath.Flat(raw.rootPositions[last] - raw.rootPositions[0]).magnitude;
            float turned = Mathf.Abs(raw.rootYaw[last] - raw.rootYaw[0]);
            if (turned > TurnAngle && moved < 0.1f) return ClipKind.Turn;
            if (turned < 1f && moved < 0.01f && fastest < 0.05f) return ClipKind.Pose;
            return ClipKind.Action;
        }

        /// <summary>Writes the data for the chosen kind.</summary>
        public static void Fill(ClipInfo info, RawClip raw, ClipKind kind)
        {
            info.kind = kind;
            info.length = raw.length;
            info.rootSampleRate = raw.rootRate;
            // A pose keeps its root movement inside the clip, so there is nothing left to apply to the character.
            info.rootPositions = kind == ClipKind.Pose ? Array.Empty<Vector3>() : raw.rootPositions.ToArray();
            info.rootYaw = kind == ClipKind.Pose ? Array.Empty<float>() : raw.rootYaw.ToArray();
            info.remainingDistance = kind == ClipKind.Stop ? RemainingDistance(raw) : new AnimationCurve();
            info.remainingTurnYaw = kind == ClipKind.Turn ? RemainingTurn(raw) : new AnimationCurve();
            if (info.handMadeMarkers) return;
            info.markers = kind == ClipKind.Cycle ? CycleFootfalls(raw) : kind == ClipKind.Stop ? StopFootfalls(raw) : Array.Empty<SyncMarker>();
        }

        #region Curves
        static AnimationCurve RemainingDistance(RawClip raw)
        {
            Vector3 stop = raw.rootPositions[^1];
            var values = raw.rootPositions.Select(p => LazyMath.Flat(stop - p).magnitude).ToArray();
            // Distance matching searches this curve, so it must never rise again.
            for (int i = 1; i < values.Length; i++) values[i] = Mathf.Min(values[i], values[i - 1]);
            return Linear(raw, values);
        }

        static AnimationCurve RemainingTurn(RawClip raw) => Linear(raw, raw.rootYaw.Select(yaw => raw.rootYaw[^1] - yaw).ToArray());

        static AnimationCurve Linear(RawClip raw, float[] values)
        {
            var curve = new AnimationCurve(values.Select((v, i) => new Keyframe(raw.length * i / (values.Length - 1), v)).ToArray());
            for (int i = 0; i < curve.length; i++)
            {
                AnimationUtility.SetKeyLeftTangentMode(curve, i, AnimationUtility.TangentMode.Linear);
                AnimationUtility.SetKeyRightTangentMode(curve, i, AnimationUtility.TangentMode.Linear);
            }
            return curve;
        }
        #endregion

        #region Footfalls
        /// <summary>A foot lands when its heel or its ball stops travelling over the ground, whichever is first.</summary>
        static SyncMarker[] CycleFootfalls(RawClip raw)
        {
            var falls = new List<SyncMarker>();
            int hold = HoldSamples(raw);
            bool onTheSpot = LazyMath.Flat(raw.rootPositions[^1] - raw.rootPositions[0]).magnitude < OnTheSpotDistance;
            Vector3 way = onTheSpot ? WayOverGround(raw) : Vector3.zero;
            if (onTheSpot && way.magnitude < OnTheSpotDistance) return Array.Empty<SyncMarker>();   // it stands
            foreach (var track in raw.feet)
            {
                float[] heel = Speeds(raw, track.heel, way), ball = Speeds(raw, track.ball, way);
                int count = heel.Length;
                // In a slow walk a foot is down for more than half of the time, so there the median says nothing.
                float limit = (onTheSpot ? way.magnitude : heel.OrderBy(s => s).ElementAt(count / 2)) * CyclePlantShare;
                // On the spot a foot in the air also goes back for a moment, as fast as the ground.
                float heelGround = onTheSpot ? track.heel.Min(p => p.y) + StopPlantHeight : float.MaxValue;
                float ballGround = onTheSpot ? track.ball.Min(p => p.y) + StopPlantHeight : float.MaxValue;
                // The clip loops, so the sample after the last one is the first one.
                bool Planted(int i)
                {
                    i = (i + count) % count;
                    return heel[i] < limit && track.heel[i + 1].y < heelGround || ball[i] < limit && track.ball[i + 1].y < ballGround;
                }
                for (int i = 0; i < count; i++)
                    if (!Planted(i - 1) && Enumerable.Range(i, hold).All(Planted))
                        falls.Add(new SyncMarker { foot = track.foot, time = Mathf.Repeat((i + 1) * raw.FootStep - LandingTime, raw.length) });
            }
            var steps = Alternate(falls);
            if (steps.Count > 1 && steps[0].foot == steps[^1].foot) steps.RemoveAt(steps.Count - 1);
            return steps.ToArray();
        }

        /// <summary>Metres per second that a clip which walks on the spot would go: a foot on the ground goes back under the body.</summary>
        static Vector3 WayOverGround(RawClip raw)
        {
            float ground = raw.feet.Min(f => f.ball.Min(p => p.y)) + LowestHeight;
            var back = raw.feet.SelectMany(f => Enumerable.Range(1, f.ball.Length - 1)
                .Where(i => f.ball[i].y < ground && f.ball[i - 1].y < ground).Select(i => (f.ball[i - 1] - f.ball[i]) / raw.FootStep)).ToArray();
            float Median(Func<Vector3, float> of) => back.Select(of).OrderBy(v => v).ElementAt(back.Length / 2);
            return back.Length == 0 ? Vector3.zero : new Vector3(Median(v => v.x), 0f, Median(v => v.z));
        }

        static SyncMarker[] StopFootfalls(RawClip raw)
        {
            float standing = RemainingDistance(raw).keys.First(k => k.value <= StandingDistance).time;
            // A runner lands on the ball and rolls over it: the heel never stands still. A walker's heel does.
            bool running = SpeedAt(raw, 0f) > RunningSpeed;
            var falls = new List<SyncMarker>();
            int hold = HoldSamples(raw);
            foreach (var track in raw.feet)
            {
                var bone = running ? track.ball : track.heel;
                var speed = Speeds(raw, bone);
                float ground = bone.Min(p => p.y) + StopPlantHeight;
                bool Planted(int i) => i >= 0 && i < speed.Length && speed[i] < StopPlantSpeed && bone[i + 1].y < ground;
                for (int i = 0; i < speed.Length && (i + 1) * raw.FootStep <= standing + 0.05f; i++)
                    if (!Planted(i - 1) && Enumerable.Range(i, hold).All(Planted))
                        falls.Add(new SyncMarker { foot = track.foot, time = (i + 1) * raw.FootStep });
            }
            return Alternate(falls).ToArray();
        }

        static int HoldSamples(RawClip raw) => Mathf.Max(2, Mathf.RoundToInt(PlantHoldTime / raw.FootStep));

        static List<SyncMarker> Alternate(List<SyncMarker> falls)
        {
            var steps = new List<SyncMarker>();
            foreach (var fall in falls.OrderBy(f => f.time))
                if (steps.Count == 0 || steps[^1].foot != fall.foot) steps.Add(fall);
            return steps;
        }

        static float[] Speeds(RawClip raw, Vector3[] track, Vector3 way = default)
            => Enumerable.Range(1, track.Length - 1).Select(i => LazyMath.Flat((track[i] - track[i - 1]) / raw.FootStep + way).magnitude).ToArray();
        #endregion

        static float SpeedAt(RawClip raw, float time)
        {
            int window = Mathf.Clamp(Mathf.RoundToInt(0.1f * raw.rootRate), 1, raw.rootPositions.Length - 1);
            int from = Mathf.Clamp(Mathf.RoundToInt(time * raw.rootRate), 0, raw.rootPositions.Length - 1 - window);
            return LazyMath.Flat(raw.rootPositions[from + window] - raw.rootPositions[from]).magnitude * raw.rootRate / window;
        }
    }
}
