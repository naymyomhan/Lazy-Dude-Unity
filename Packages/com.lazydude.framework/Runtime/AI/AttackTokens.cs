using System.Collections.Generic;
using LazyDude.Tags;
using UnityEngine;

namespace LazyDude.AI
{
    /// <summary>
    /// The place of one attacker among those who fight a target. It asks for its turn, strikes while it has one, and
    /// gives it back. Get it from <see cref="AttackTokens.Join"/>.
    /// </summary>
    public class AttackTurn
    {
        readonly AttackTokens tokens;
        internal bool waits, first;
        internal float since;

        internal AttackTurn(AttackTokens tokens, GameObject user, float now) => (this.tokens, User, since) = (tokens, user, now);

        /// <summary>Whose it is.</summary>
        public GameObject User { get; }
        /// <summary>It may attack.</summary>
        public bool IsHeld { get; internal set; }
        /// <summary>It attacks; nobody can take its turn away.</summary>
        public bool IsStriking { get; private set; }
        /// <summary>How many tokens it has, or asks for.</summary>
        public int Cost { get; internal set; } = 1;
        /// <summary>Somebody else waits for a turn.</summary>
        public bool OthersWait => tokens.AnyWaits(this);

        /// <summary>
        /// Says that it wants to attack, or goes on with its turn. It gets a turn at once while nobody else waits and
        /// there are enough tokens. Otherwise the turns are given out once per frame: call it every frame until it is
        /// true, and <see cref="Release"/> when the wish is gone.
        /// </summary>
        /// <param name="cost">Tokens that its cheapest attack takes.</param>
        /// <param name="first">Goes before everybody who does not say this, for example to strike back.</param>
        /// <param name="takesOver">Takes the turn of somebody who is farther away and does not strike yet, when none is left: for one whom the target walks up to.</param>
        /// <returns>It has a turn.</returns>
        public bool Ask(int cost = 1, bool first = false, bool takesOver = false)
        {
            if (IsHeld) return true;
            (waits, this.first, Cost) = (true, first, Mathf.Max(1, cost));
            if (tokens.IsPaused) return false;
            if (takesOver ? tokens.Fits(Cost, this) || tokens.TakeOver(this) : !OthersWait && tokens.Fits(Cost, this)) tokens.Give(this);
            return IsHeld;
        }

        /// <summary>There are enough tokens for an attack, with those that it has.</summary>
        public bool CanAfford(int cost) => tokens.Fits(cost, this);

        /// <summary>Takes as many tokens as the attack it chose needs. False: there are not enough.</summary>
        public bool Pay(int cost)
        {
            if (!IsHeld || !CanAfford(cost)) return false;
            Cost = Mathf.Max(1, cost);
            return true;
        }

        /// <summary>An attack can begin now: its blow would not land too close to one of somebody else.</summary>
        /// <param name="blowIn">Seconds from the start of the attack until its blow lands.</param>
        public bool CanStrike(float blowIn) => CanStrike(blowIn, blowIn);

        /// <summary>An attack with several blows can begin now: none of them would land too close to one of somebody else.</summary>
        /// <param name="firstIn">Seconds from the start of the attack until its first blow lands.</param>
        /// <param name="lastIn">Seconds until its last one lands.</param>
        public bool CanStrike(float firstIn, float lastIn) => IsHeld && tokens.IsClear(this, firstIn, lastIn);

        /// <summary>An attack begins. Call it for every attack of a combo.</summary>
        /// <param name="blowIn">Seconds until its blow lands.</param>
        public void Strike(float blowIn) => Strike(blowIn, blowIn);

        /// <summary>An attack with several blows begins, for example two cuts or a volley of shots: nobody else strikes between them.</summary>
        /// <param name="firstIn">Seconds until its first blow lands.</param>
        /// <param name="lastIn">Seconds until its last one lands.</param>
        public void Strike(float firstIn, float lastIn)
        {
            IsStriking = true;
            tokens.Announce(this, firstIn, lastIn);
        }

        /// <summary>Counts as if it had just attacked: everybody who waits longer comes before it.</summary>
        public void GoToTheBack() => since = tokens.Now;

        /// <summary>Gives its turn back, or does not want one any more. A blow that has not landed yet will not come.</summary>
        public void Release()
        {
            (IsHeld, IsStriking, waits, first) = (false, false, false, false);
            tokens.Forget(this);
        }
    }

    /// <summary>
    /// Lets those who fight this object take turns: there are only so many tokens, and an attack needs one. Who waits
    /// longest comes first, rather somebody near and in view; blows of two attackers keep a time between them. Put it on
    /// the target, for example the player. Somebody who is destroyed or switched off loses its turn by itself.
    /// </summary>
    [DisallowMultipleComponent, AddComponentMenu("LazyDude/Attack Tokens")]
    [DefaultExecutionOrder(-40)]   // the turns are given out before the AIs of the same frame ask
    public class AttackTokens : MonoBehaviour, IDebugInfo
    {
        // Two who are about as far away would take the token from each other all the time.
        const float KeepMargin = 1f;

        [SerializeField, Required] CrowdSettings settings;
        [Tooltip("Whoever this camera does not see comes later. None: everybody counts as seen.")]
        [SerializeField] Camera view;

        readonly List<AttackTurn> turns = new List<AttackTurn>();
        readonly List<(AttackTurn of, float first, float last)> blows = new List<(AttackTurn, float, float)>();
        IGameplayTagOwner tagOwner;

        /// <summary>The values.</summary>
        public CrowdSettings Settings { get => settings; set => settings = value; }
        /// <summary>Whoever this camera does not see comes later; null when everybody counts as seen.</summary>
        public Camera View { get => view; set => view = value; }
        /// <summary>Everybody who fights it.</summary>
        public IReadOnlyList<AttackTurn> Turns => turns;
        /// <summary>Tokens that somebody has.</summary>
        public int Taken { get { int taken = 0; foreach (var turn in turns) if (turn.IsHeld) taken += Price(turn.Cost); return taken; } }
        /// <summary>Nobody gets a token now, because of the tags of this object.</summary>
        public bool IsPaused => tagOwner != null && !settings.pausedBy.IsEmpty && settings.pausedBy.Matches(tagOwner.Tags);
        internal float Now { get; private set; }

        void Awake() => tagOwner = GetComponentInParent<IGameplayTagOwner>();
        void OnDisable() { foreach (var turn in turns) turn.Release(); }
        void Update() => Tick(Time.deltaTime);

        /// <summary>Somebody fights this object from now on. Give the turn back with <see cref="Leave"/>.</summary>
        public AttackTurn Join(GameObject user)
        {
            foreach (var turn in turns) if (turn.User == user) return turn;
            var joined = new AttackTurn(this, user, Now);
            turns.Add(joined);
            return joined;
        }

        /// <summary>Somebody does not fight it any more.</summary>
        public void Leave(AttackTurn turn)
        {
            turn.Release();
            turns.Remove(turn);
        }

        /// <summary>Gives out the turns. Happens by itself in every frame.</summary>
        public void Tick(float dt)
        {
            Now += dt;
            for (int i = turns.Count - 1; i >= 0; i--)
            {
                var turn = turns[i];
                if (turn.User && turn.User.activeInHierarchy) continue;
                turn.Release();
                if (!turn.User) turns.RemoveAt(i);
            }
            for (int i = blows.Count - 1; i >= 0; i--) if (blows[i].last < Now - settings.timeBetweenBlows) blows.RemoveAt(i);
            if (IsPaused) return;
            // Strictly one after the other: if a cheap attack could overtake an expensive one, that one might never get its turn.
            while (Best() is { } next && (Fits(next.Cost, next) || TakeFromFarAway(next))) Give(next);
        }

        internal void Give(AttackTurn turn) => (turn.IsHeld, turn.waits) = (true, false);

        /// <summary>The points of somebody: whoever has the most gets the next token.</summary>
        public float Score(AttackTurn turn)
            => (Now - turn.since) * settings.perSecondWaited - Distance(turn) * settings.perMetreAway - (IsInView(turn.User) ? 0f : settings.outOfView);

        AttackTurn Best()
        {
            AttackTurn best = null;
            float most = 0f;
            foreach (var turn in turns)
            {
                if (!turn.waits) continue;
                float score = Score(turn);
                if (best != null && (turn.first == best.first ? score <= most : best.first)) continue;
                (best, most) = (turn, score);
            }
            return best;
        }

        bool TakeFromFarAway(AttackTurn next) => Distance(next) <= settings.keepWithin && Take(next, settings.keepWithin + KeepMargin);
        internal bool TakeOver(AttackTurn next) => Take(next, Distance(next) + KeepMargin);

        // From whoever is farthest away, farther than this distance, and does not strike.
        bool Take(AttackTurn next, float distance)
        {
            AttackTurn farthest = null;
            foreach (var turn in turns)
            {
                if (!turn.IsHeld || turn.IsStriking || Distance(turn) <= distance) continue;
                (farthest, distance) = (turn, Distance(turn));
            }
            if (farthest == null) return false;
            farthest.Release();
            return Fits(next.Cost, next);
        }

        float Distance(AttackTurn turn) => LazyMath.Flat(turn.User.transform.position - transform.position).magnitude;

        /// <summary>The camera sees somebody; always when there is none.</summary>
        internal bool IsInView(GameObject user)
        {
            if (!view) return true;
            Vector3 point = view.WorldToViewportPoint(user.transform.position + Vector3.up);
            return point.z > 0f && point.x > 0f && point.x < 1f && point.y > 0f && point.y < 1f;
        }

        // An attack that costs more than there is takes all of them.
        int Price(int cost) => Mathf.Clamp(cost, 1, settings.tokens);

        internal bool Fits(int cost, AttackTurn of) => Taken - (of.IsHeld ? Price(of.Cost) : 0) + Price(cost) <= settings.tokens;

        internal bool AnyWaits(AttackTurn except)
        {
            foreach (var turn in turns) if (turn != except && turn.waits) return true;
            return false;
        }

        internal bool IsClear(AttackTurn turn, float firstIn, float lastIn)
        {
            if (IsPaused) return false;
            float apart = settings.timeBetweenBlows;
            foreach (var (of, first, last) in blows) if (of != turn && Now + firstIn - last < apart && first - (Now + lastIn) < apart) return false;
            return true;
        }

        internal void Announce(AttackTurn turn, float firstIn, float lastIn)
        {
            turn.since = Now;
            blows.Add((turn, Now + firstIn, Now + lastIn));
        }

        internal void Forget(AttackTurn turn)
        {
            for (int i = blows.Count - 1; i >= 0; i--)
            {
                var (of, first, last) = blows[i];
                if (of != turn || last <= Now) continue;
                if (first > Now) blows.RemoveAt(i);
                else blows[i] = (of, first, Now);
            }
        }

        #region Debugging
        string IDebugInfo.DebugTitle => "Attack Tokens";
        int IDebugInfo.DebugOrder => 25;

        void IDebugInfo.Describe(DebugPage page)
        {
            page.Row("Taken", $"{Taken} of {settings.tokens}{(IsPaused ? ", paused" : "")}");
            foreach (var turn in turns)
            {
                if (!turn.User) continue;
                string text = turn.IsStriking ? "attacks" : turn.IsHeld ? "has its turn" : turn.waits ? $"waits, {(turn.first ? "first, " : "")}{Score(turn):0.0} points" : "does not want to attack";
                page.Row(turn.User.name, text, turn.IsHeld ? DebugPage.Warn : turn.waits ? DebugPage.Plain : DebugPage.Quiet);
            }
        }
        #endregion
    }
}
