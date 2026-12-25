using System;
using System.Collections.Generic;
using UnityEngine;

namespace LazyDude.AI
{
    /// <summary>Whose position a query uses.</summary>
    public enum QuerySubject
    {
        /// <summary>The one who asks.</summary>
        Self,
        /// <summary>The one it is about.</summary>
        Target,
    }

    /// <summary>One place that a query looked at.</summary>
    public class QueryPoint
    {
        /// <summary>Where it is, on the ground.</summary>
        public Vector3 Position { get; internal set; }
        /// <summary>0 to 1, higher is better; the weighted mean of its tests.</summary>
        public float Score { get; internal set; }
        /// <summary>The test that ruled it out; null when it is good.</summary>
        public QueryTest FailedBy { get; internal set; }
        /// <summary>It passed all tests.</summary>
        public bool IsGood => FailedBy == null;
    }

    /// <summary>What a query knows while it runs.</summary>
    public class QueryRun
    {
        internal QueryRun(Vector3 self, Vector3 selfForward, Vector3 target, Vector3 targetForward, PerceptionTarget asker)
            => (Self, SelfForward, Target, TargetForward, Asker) = (self, selfForward, target, targetForward, asker);

        /// <summary>Feet of the one who asks.</summary>
        public Vector3 Self { get; }
        /// <summary>Where it looks.</summary>
        public Vector3 SelfForward { get; }
        /// <summary>Feet of the one it is about.</summary>
        public Vector3 Target { get; }
        /// <summary>Where that one looks.</summary>
        public Vector3 TargetForward { get; }
        /// <summary>The one who asks, if it can be noticed; tests about others leave it out.</summary>
        public PerceptionTarget Asker { get; }

        /// <summary>Feet of a subject.</summary>
        public Vector3 PositionOf(QuerySubject subject) => subject == QuerySubject.Self ? Self : Target;
        /// <summary>Where a subject looks.</summary>
        public Vector3 ForwardOf(QuerySubject subject) => subject == QuerySubject.Self ? SelfForward : TargetForward;
    }

    /// <summary>
    /// Finds the best place for something: points are made, tests rule some of them out and give the others a score.
    /// Ask with <see cref="FindBest(Component, Component, out Vector3)"/>, or put an Environment Query Preview into the scene to see the points.
    /// </summary>
    [CreateAssetMenu(menuName = "LazyDude/Environment Query")]
    public class EnvironmentQuery : ScriptableObject, IValidated
    {
        /// <summary>Makes the points.</summary>
        [Tooltip("Makes the points to choose from.")]
        [SerializeReference, SubclassPicker] public QueryGenerator points = new RingGenerator();
        /// <summary>Judge the points.</summary>
        [SerializeReference, SubclassPicker] public List<QueryTest> tests = new List<QueryTest>();
        /// <summary>1 takes the best point; less takes any of those whose score is at least this share of the best.</summary>
        [Tooltip("1 takes the best point. 0.9 takes any point that is nearly as good, so that not everybody chooses the same.")]
        [Range(0f, 1f)] public float choice = 1f;

        /// <summary>Finds a good place for somebody.</summary>
        /// <param name="self">Who asks.</param>
        /// <param name="target">Whom it is about; may be null when nothing in the query uses it.</param>
        /// <returns>False when no point passes the tests.</returns>
        public bool FindBest(Component self, Component target, out Vector3 position)
        {
            var found = Pick(Judge(RunFor(self, target), choice >= 1f));
            position = found?.Position ?? self.transform.position;
            return found != null;
        }

        /// <summary>Makes and judges all points, for a preview or to use several of them. The best ones come first.</summary>
        public List<QueryPoint> FindAll(Component self, Component target) => Judge(RunFor(self, target), false);

        static QueryRun RunFor(Component self, Component target)
        {
            Transform from = self.transform, to = target ? target.transform : from;
            return new QueryRun(from.position, from.forward, to.position, to.forward, self.GetComponentInParent<PerceptionTarget>());
        }

        QueryPoint Pick(List<QueryPoint> judged)
        {
            int good = 0;
            while (good < judged.Count && judged[good].IsGood && judged[good].Score >= judged[0].Score * choice) good++;
            return good == 0 ? null : judged[choice >= 1f ? 0 : UnityEngine.Random.Range(0, good)];
        }

        /// <summary>
        /// Cheap tests see every point. The expensive ones, such as a path, start with the most promising point and stop
        /// as soon as no other point could still become better, when only the best one is wanted.
        /// </summary>
        internal List<QueryPoint> Judge(QueryRun run, bool onlyBest)
        {
            var result = new List<QueryPoint>();
            if (points == null) return result;
            var positions = new List<Vector3>();
            points.Make(run, positions);

            var cheap = tests.FindAll(t => t != null && !t.IsExpensive);
            var expensive = tests.FindAll(t => t != null && t.IsExpensive);
            float weights = 0f, open = 0f;
            foreach (var test in cheap) weights += test.weight;
            foreach (var test in expensive) { weights += test.weight; open += test.weight; }

            foreach (var position in positions)
            {
                var point = new QueryPoint { Position = position };
                Apply(cheap, point);
                result.Add(point);
            }
            Sort(result);
            float best = -1f;
            for (int i = 0; i < result.Count && expensive.Count > 0; i++)
            {
                var point = result[i];
                if (!point.IsGood) break;   // the failed ones are at the end
                if (onlyBest && point.Score + open <= best) { result.RemoveRange(i, result.Count - i); break; }
                Apply(expensive, point);
                if (point.IsGood) best = Mathf.Max(best, point.Score);
            }
            foreach (var point in result) point.Score = weights > 0f ? point.Score / weights : 1f;
            Sort(result);
            return result;

            void Apply(List<QueryTest> some, QueryPoint point)
            {
                foreach (var test in some)
                {
                    if (!test.Judge(run, point.Position, out float score)) { (point.FailedBy, point.Score) = (test, 0f); return; }
                    point.Score += Mathf.Clamp01(score) * test.weight;
                }
            }
        }

        // Stable, so that equal points keep the order in which they were made.
        static void Sort(List<QueryPoint> list)
        {
            var order = new Dictionary<QueryPoint, int>();
            for (int i = 0; i < list.Count; i++) order[list[i]] = i;
            list.Sort((a, b) => a.IsGood != b.IsGood ? (a.IsGood ? -1 : 1) : a.Score != b.Score ? b.Score.CompareTo(a.Score) : order[a].CompareTo(order[b]));
        }

        /// <inheritdoc/>
        public void Validate(List<string> problems)
        {
            if (points == null) problems.Add("Choose under Points how the points are made.");
            else points.Validate(problems);
            if (tests.Contains(null)) problems.Add("A test has lost its class. Remove it.");
            foreach (var test in tests) test?.Validate(problems);
        }
    }
}
