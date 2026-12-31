using System;
using System.Collections.Generic;
using UnityEngine;

namespace LazyDude.Gameplay
{
    /// <summary>How projectiles that hover are placed around their owner.</summary>
    public enum HoverShape
    {
        /// <summary>An arch: the middle one is highest.</summary>
        Arc,
        /// <summary>A bowl that is open to the owner: the middle one is lowest and farthest ahead.</summary>
        Bowl,
        /// <summary>A ring around the owner. Tilted by 90 degrees it stands upright.</summary>
        Circle,
        /// <summary>Side by side.</summary>
        Line,
        /// <summary>Places of your own.</summary>
        Custom,
    }

    /// <summary>Which one of several goes first.</summary>
    public enum HoverOrder
    {
        /// <summary>As the owner sees them.</summary>
        LeftToRight,
        /// <summary>As the owner sees them.</summary>
        RightToLeft,
        /// <summary>The middle one first, then the ones beside it.</summary>
        MiddleOut,
        /// <summary>The outer ones first.</summary>
        SidesIn,
        /// <summary>Another order every time.</summary>
        Random,
    }

    /// <summary>Where projectiles point while they hover.</summary>
    public enum HoverFacing
    {
        /// <summary>At the target, all the time.</summary>
        Target,
        /// <summary>The way the owner looks.</summary>
        Ahead,
        /// <summary>Away from the middle of the shape.</summary>
        Outward,
    }

    /// <summary>
    /// Projectiles that appear around somebody, stay in the air for a while and then go one after the other: how many, in which
    /// shape, and when each of them goes. A Hover window of a montage calls them; see <see cref="Hovering"/>.
    /// </summary>
    [CreateAssetMenu(menuName = "LazyDude/Hovering Projectiles", fileName = "HV_New")]
    public class HoverAsset : ScriptableObject, IValidated
    {
        /// <summary>What hovers and flies.</summary>
        [Header("Appear"), Required, Tooltip("What hovers, and flies when its turn has come. How it follows its target on the way is in there.")]
        public ProjectileAsset projectile;
        /// <summary>How many. A Custom shape has as many as it has places.</summary>
        [Range(1, 32), Tooltip("How many.")]
        public int count = 8;
        /// <summary>Seconds from one to the next while they appear. 0: all at once.</summary>
        [Min(0f), Tooltip("Seconds from one to the next while they appear. 0: all at once.")]
        public float appearsEvery = 0.08f;
        /// <summary>Seconds that one needs to grow to its size.</summary>
        [Min(0f), Tooltip("Seconds that one needs to grow to its size, and to shrink when it is gone without a shot.")]
        public float growsIn = 0.2f;
        /// <summary>Played where one appears.</summary>
        [Tooltip("Played where one appears.")]
        public ParticleSystem appearEffect;
        /// <summary>Heard where one appears.</summary>
        [Tooltip("Heard where one appears.")]
        public OneShotSound appearSound = new OneShotSound();

        /// <summary>How they are placed.</summary>
        [Header("Places"), Tooltip("How they are placed around the owner.")]
        public HoverShape shape = HoverShape.Arc;
        /// <summary>Metres from one side to the other.</summary>
        [Min(0f), Tooltip("Metres from one side to the other.")]
        public float width = 3f;
        /// <summary>Metres between the ends and the middle of an arc or a bowl.</summary>
        [Min(0f), Tooltip("Metres between the ends and the middle of an arc or a bowl.")]
        public float bend = 0.7f;
        /// <summary>Metres of its middle above the feet of the owner.</summary>
        [Tooltip("Metres above the feet of the owner: the ends of an arc or a bowl, the middle of the others. A bigger owner has them higher.")]
        public float height = 2f;
        /// <summary>Metres before the owner; below 0 behind.</summary>
        [Tooltip("Metres before the owner; below 0 behind.")]
        public float ahead = -0.3f;
        /// <summary>Degrees that the whole shape is leaned back.</summary>
        [Range(-90f, 90f), Tooltip("Degrees that the whole shape is leaned back.")]
        public float tilt;
        /// <summary>The places of a Custom shape: right, up and ahead of its middle.</summary>
        [Tooltip("One for each: metres to the right, up and ahead of the point that Height and Ahead give.")]
        public Vector3[] places = { new Vector3(-0.5f, 0f, 0f), new Vector3(0.5f, 0f, 0f) };

        /// <summary>Seconds that they hover when all are there, until the first one goes.</summary>
        [Header("Hover"), Min(0f), Tooltip("Seconds that they hover when all are there, until the first one goes.")]
        public float hovers = 1f;
        /// <summary>Metres that they rise and sink.</summary>
        [Min(0f), Tooltip("Metres that they rise and sink, so they look alive.")]
        public float sways = 0.04f;
        /// <summary>Seconds that they lag behind their owner.</summary>
        [Min(0f), Tooltip("Seconds that they lag behind when the owner moves or turns. 0: as if they were fixed to it.")]
        public float lags = 0.12f;
        /// <summary>Where they point.</summary>
        [Tooltip("Where they point while they hover. Every one turns to the target when it is about to go.")]
        public HoverFacing points = HoverFacing.Target;

        /// <summary>Which one goes first.</summary>
        [Header("Go"), Tooltip("Which one goes first, as the owner sees them.")]
        public HoverOrder order = HoverOrder.LeftToRight;
        /// <summary>Seconds from one to the next. 0: all at once.</summary>
        [Min(0f), Tooltip("Seconds from one to the next. 0: all at once.")]
        public float goesEvery = 0.6f;
        /// <summary>Seconds that one draws back before it goes, as a warning.</summary>
        [Min(0f), Tooltip("Seconds that one draws back before it goes, as a warning.")]
        public float warns = 0.25f;
        /// <summary>Metres that it draws back.</summary>
        [Min(0f), Tooltip("Metres that it draws back meanwhile.")]
        public float drawsBack = 0.3f;
        /// <summary>Played on the one that is about to go.</summary>
        [Tooltip("Played on the one that is about to go.")]
        public ParticleSystem warnEffect;
        /// <summary>Heard from the one that is about to go.</summary>
        [Tooltip("Heard from the one that is about to go.")]
        public OneShotSound warnSound = new OneShotSound();
        /// <summary>Seconds they wait for a target that they cannot reach, until they are gone.</summary>
        [Min(0f), Tooltip("While there is no target, or a wall is before it, none goes. After so many seconds of that they are gone.")]
        public float patience = 5f;

        /// <summary>How many there are.</summary>
        public int Count => shape == HoverShape.Custom ? places.Length : count;
        /// <summary>Seconds after the first one appears when the one goes whose turn it is as this number, if nothing is in the way.</summary>
        public float GoesAt(int turn) => (Count - 1) * appearsEvery + Mathf.Max(hovers, warns) + turn * goesEvery;

        /// <summary>Where one hovers: metres to the right, up and ahead of the feet of the owner. They count from the left to the right.</summary>
        public Vector3 Place(int index)
        {
            int all = Count;
            float at = all > 1 ? (float)index / (all - 1) : 0.5f;   // 0 is the left end, 1 the right one
            float half = width * 0.5f, angle = Mathf.PI * (1f - at), round = 2f * Mathf.PI * ((index + 0.5f) / all - 0.5f);
            Vector3 place = shape switch
            {
                HoverShape.Arc => new Vector3(Mathf.Cos(angle) * half, Mathf.Sin(angle) * bend, 0f),
                HoverShape.Bowl => new Vector3(Mathf.Cos(angle) * half, -Mathf.Sin(angle) * bend, Mathf.Sin(angle) * bend),
                HoverShape.Circle => new Vector3(Mathf.Sin(round) * half, 0f, Mathf.Cos(round) * half),
                HoverShape.Line => new Vector3((at - 0.5f) * width, 0f, 0f),
                _ => places[index],
            };
            return new Vector3(0f, height, ahead) + Quaternion.Euler(-tilt, 0f, 0f) * place;
        }

        /// <summary>The numbers of all, in the order in which they go.</summary>
        public int[] Turns()
        {
            var turns = new int[Count];
            var keys = new float[turns.Length];
            float middle = (turns.Length - 1) * 0.5f;
            for (int i = 0; i < turns.Length; i++)
            {
                turns[i] = i;
                // Of two that are equally far from the middle the left one goes first.
                float aside = Mathf.Abs(i - middle) + (i > middle ? 0.1f : 0f);
                keys[i] = order switch { HoverOrder.RightToLeft => -i, HoverOrder.MiddleOut => aside, HoverOrder.SidesIn => (i > middle ? 0.2f : 0f) - aside, HoverOrder.Random => UnityEngine.Random.value, _ => i };
            }
            Array.Sort(keys, turns);
            return turns;
        }

        void IValidated.Validate(List<string> problems)
        {
            if (Count == 0) problems.Add("Places is empty, so nothing hovers. Add one for each, or choose another Shape.");
            if (projectile && projectile.gravity > 0f) problems.Add($"{projectile.name} falls. That works, but it is aimed higher than it points while it hovers.");
        }
    }
}
