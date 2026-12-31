using System.Collections.Generic;
using LazyDude.Animation;
using LazyDude.EditorTools;
using LazyDude.Gameplay;
using UnityEngine;
using static LazyDude.EditorTools.PartStage;

namespace LazyDude.AI.EditorTools
{
    /// <summary>The pictures of the moves and of the windows of a montage that this package has.</summary>
    sealed class MovePictures : PartPictures
    {
        const float Blade = 12f, Up = 125f, Through = -35f;   // of a blow from above
        const float Opens = 0.45f, Closes = 0.58f;            // when it hits

        protected internal override IEnumerable<PartPicture> All => new[]
        {
            new PartPicture(typeof(ApproachTargetTask), "", 0.45f, Approach),
            new PartPicture(typeof(BackOffTask), "", 0.45f, BackOff),
            new PartPicture(typeof(FaceTargetTask), "", 0.85f, Turn),
            new PartPicture(typeof(WalkAroundTask), "", 0.1f, WalkAround, 4f),
            new PartPicture(typeof(HopMove), "", 0.5f, Hop, 1.6f),
            new PartPicture(typeof(AttackMove), "", 0.55f, Attack, 2.4f),
            new PartPicture(typeof(WeaponTraceNotify), "", 0.52f, BladeHits),
            new PartPicture(typeof(BodyTraceNotify), "", 0.52f, BodyHits),
            new PartPicture(typeof(MotionWarpWindow), "", 0.4f, MovesIn),
            new PartPicture(typeof(MotionWarpWindow), "height", 0.42f, Plunge),
            new PartPicture(typeof(GuardMove), "", 0.55f, Guard),
            new PartPicture(typeof(ParryMove), "", 0.55f, Parry),
            new PartPicture(typeof(AwaitOpeningMove), "", 0.72f, Await, 3.2f),
            new PartPicture(typeof(CatchBreathMove), "", 0.3f, Breathe, 2.6f),
            new PartPicture(typeof(LaunchWindow), "", 0.62f, Launch),
            new PartPicture(typeof(ProjectileAsset), "commitsBefore", 0.72f, Follow, 2.8f),
            new PartPicture(typeof(AreaWindow), "", 0.74f, Area),
            new PartPicture(typeof(HoverWindow), "", 0.55f, Hover, 3.2f),
            new PartPicture(typeof(PowerUpMove), "", 0.55f, PowerUp, 2.6f),
        };

        static Vector2 On(float x, float up = 0f) => new Vector2(x, Ground - up);
        static void Other(PartStage on, float x = 80f) => on.Person(Target, new Figure(x, -1f));
        // Swings from above; the arc behind the blade is only there while it hits.
        static float Swing(float time) => time < Opens ? PartStage.Move(-40f, Up, 0.12f, 0.36f, time) : PartStage.Move(Up, Through, Opens, Closes, time);
        static void Trail(PartStage on, float x, float time, Color color)
        {
            if (time > Opens && time < Closes + 0.12f) on.Arc(color, 2f, On(x, 20f), 18f, Up, Mathf.Max(Through, Swing(time)));
        }

        static void Approach(PartStage on, float t)
        {
            on.Floor();
            float go = Ease(0.05f, 0.85f, t);
            on.Arrow(Faint, On(16f, 38f), On(60f, 38f));
            on.Person(Actor, new Figure(Mathf.Lerp(14f, 58f, go)) { stride = go >= 1f ? 0f : go * 4f + 0.001f, lean = 6f, blade = Blade });
            Other(on);
        }

        static void BackOff(PartStage on, float t)
        {
            on.Floor();
            float go = Ease(0.05f, 0.85f, t);
            on.Arrow(Faint, On(60f, 38f), On(16f, 38f));
            on.Person(Actor, new Figure(Mathf.Lerp(58f, 16f, go)) { stride = go >= 1f ? 0f : -go * 3f - 0.001f, lean = -4f, blade = Blade });
            Other(on);
        }

        static void Turn(PartStage on, float t)
        {
            on.Floor();
            on.Bow(Faint, On(24f, 36f), On(46f, 36f), 8f);
            on.Person(Actor, new Figure(35f, Mathf.Cos(Ease(0.25f, 0.65f, t) * Mathf.PI) * -1f) { arm = -20f, blade = Blade });
            Other(on);
        }

        static void WalkAround(PartStage on, float t)
        {
            on.Floor();
            float angle = t * 2f * Mathf.PI, depth = Mathf.Sin(angle);
            on.Arc(Faint, 1.2f, new Vector2(50f, Ground - 3f), 36f, 0f, 360f, 0.17f);
            var who = new Figure(50f + Mathf.Cos(angle) * 36f, -Mathf.Cos(angle)) { size = 1f - depth * 0.14f, lift = 3f + depth * 6f, stride = t * 8f + 0.001f, blade = Blade * 0.7f };
            if (depth > 0f) on.Person(Actor, who);
            on.Person(Target, new Figure(50f, Mathf.Cos(angle)) { lift = 3f });
            if (depth <= 0f) on.Person(Actor, who);
        }

        static void Hop(PartStage on, float t)
        {
            on.Floor();
            Vector2 from = On(56f), to = On(20f);
            on.Bow(Faint, from + Vector2.down * 26f, to + Vector2.down * 26f, 10f);
            float go = Mathf.InverseLerp(0.25f, 0.7f, t);
            var at = OnBow(from, to, 10f, go);
            on.Person(Actor, new Figure(at.x) { lift = Ground - at.y, lean = go > 0f && go < 1f ? 12f : 0f, crouch = go <= 0f ? Ease(0.05f, 0.22f, t) * 0.7f : go < 1f ? 0.5f : 1f - Ease(0.7f, 0.9f, t), blade = Blade });
            Other(on);
        }

        static void Attack(PartStage on, float t)
        {
            on.Floor();
            float go = Ease(0f, 0.34f, t), x = Mathf.Lerp(20f, 56f, go);
            on.Arrow(Faint, On(14f, 42f), On(46f, 42f));
            Trail(on, x, t, Strike);
            on.Person(Actor, new Figure(x) { stride = go >= 1f ? 0f : go * 3f + 0.001f, arm = Swing(t), blade = Blade, lean = t > Opens ? 10f : 0f });
            on.Person(Target, new Figure(82f, -1f) { lean = Ease(0.52f, 0.6f, t) * (1f - Ease(0.75f, 0.95f, t)) * -14f });
            on.Sparks(Strike, On(80f, 18f), Hit(t));
        }

        // Rises when the blow lands and is gone soon.
        static float Hit(float t, float at = 0.52f) => t < at ? 0f : Mathf.Clamp01((at + 0.16f - t) / 0.16f);

        static void BladeHits(PartStage on, float t)
        {
            Trail(on, 54f, t, Strike);
            bool open = t >= Opens && t <= Closes;
            on.Person(Actor, new Figure(54f) { arm = Swing(t), blade = 16f, lean = t > Opens ? 10f : 0f, edge = open ? Strike : default });
            Other(on, 82f);
            on.Sparks(Strike, On(80f, 18f), Hit(t));
            on.Window(Strike, Opens, Closes, t);
        }

        static void BodyHits(PartStage on, float t)
        {
            float kick = Ease(0.3f, 0.48f, t) * (1f - Ease(0.62f, 0.85f, t));
            on.Person(Actor, new Figure(64f) { kick = kick, lean = -18f * kick, arm = 40f });
            on.Person(Target, new Figure(80f, -1f) { lean = -14f * Ease(0.48f, 0.56f, t) * (1f - Ease(0.75f, 0.95f, t)) });
            on.Sparks(Strike, On(76f, 14f), Hit(t, 0.47f));
            on.Window(Strike, Opens, Closes, t);
        }

        static void MovesIn(PartStage on, float t)
        {
            float x = PartStage.Move(16f, 56f, 0.25f, Opens, t);
            on.Arrow(Shine, On(18f, 3f), On(50f, 3f));
            Trail(on, x, t, Strike);
            on.Person(Actor, new Figure(x) { arm = Swing(t), blade = Blade, lean = x > 17f && x < 55f ? 20f : 6f, stride = x > 17f && x < 55f ? 0.5f : 0f });
            Other(on, 82f);
            on.Sparks(Strike, On(80f, 18f), Hit(t));
            on.Window(Shine, 0.25f, Opens, t);
        }

        static void Plunge(PartStage on, float t)
        {
            Vector2 from = On(16f), to = On(64f);
            float go = Mathf.InverseLerp(0.2f, 0.6f, t);
            var at = OnBow(from, to, 24f, go);
            on.Bow(Faint, from + Vector2.down * 4f, to + Vector2.down * 4f, 24f);
            on.Person(Actor, new Figure(at.x) { lift = Ground - at.y, arm = go < 0.75f ? 110f : PartStage.Move(110f, -30f, 0.5f, 0.62f, t), blade = Blade, size = 0.85f, crouch = go > 0f && go < 1f ? 0.6f : 0f });
            Other(on, 82f);
            on.Sparks(Strike, On(80f, 10f), Hit(t, 0.6f));
            on.Window(Shine, 0.2f, 0.6f, t);
        }

        // The other one strikes.
        static void Guard(PartStage on, float t)
        {
            on.Floor();
            bool again = t > 0.5f;
            float one = Mathf.Repeat(t * 2f, 1f), arm = one < 0.5f ? PartStage.Move(-20f, 120f, 0.05f, 0.4f, one) : PartStage.Move(120f, 15f, 0.5f, 0.62f, one);
            on.Person(Actor, new Figure(36f) { shield = true, lean = again || one > 0.62f ? -3f * Hit(one, 0.62f) : 0f, arm = -80f });
            on.Person(Target, new Figure(66f, -1f) { arm = arm, blade = Blade });
            on.Sparks(Shine, On(46f, 20f), Hit(one, 0.6f));
        }

        static void Parry(PartStage on, float t)
        {
            on.Floor();
            float thrown = Ease(0.5f, 0.6f, t) * (1f - Ease(0.85f, 1f, t));
            on.Person(Actor, new Figure(36f) { arm = PartStage.Move(-30f, 60f, 0.42f, 0.55f, t), blade = Blade, lean = 6f * thrown });
            on.Person(Target, new Figure(66f, -1f) { arm = t < 0.5f ? t < 0.4f ? PartStage.Move(-20f, 120f, 0.05f, 0.35f, t) : PartStage.Move(120f, 40f, 0.4f, 0.5f, t) : 40f + 110f * thrown, blade = Blade, lean = -22f * thrown });
            on.Sparks(Color.white, On(51f, 27f), Hit(t, 0.5f));
        }

        static void Await(PartStage on, float t)
        {
            on.Floor();
            float sway = Mathf.Sin(t * 4f * Mathf.PI) * 4f * (1f - Ease(0.6f, 0.65f, t));
            on.Person(Actor, new Figure(22f + sway) { stride = t < 0.62f ? t * 6f + 0.001f : 0f, blade = Blade, lean = Ease(0.66f, 0.74f, t) * 12f });
            // It misses, and that is what was waited for.
            on.Person(Target, new Figure(70f, -1f) { arm = t < 0.55f ? PartStage.Move(-30f, 120f, 0.3f, 0.48f, t) : PartStage.Move(120f, -50f, 0.55f, 0.63f, t), blade = Blade, lean = Ease(0.55f, 0.64f, t) * 24f });
            if (t < 0.64f || t > 0.92f) return;
            on.Line(Shine, 2.6f, On(22f, 45f), On(22f, 38f));
            on.Dot(Shine, On(22f, 34.5f), 1.5f);
        }

        static void Breathe(PartStage on, float t)
        {
            on.Floor();
            float breath = Mathf.Sin(t * 4f * Mathf.PI);
            on.Person(Actor, new Figure(38f) { lean = 24f + breath * 4f, crouch = 0.45f, arm = -75f, blade = Blade * 0.8f });
            float puff = Mathf.Repeat(t * 2f, 1f);
            on.Dot(new Color(1f, 1f, 1f, 0.4f * (1f - puff)), On(56f + puff * 9f, 21f + puff * 4f), 1.5f + puff * 2f);
            on.Dot(new Color(1f, 1f, 1f, 0.3f * (1f - puff)), On(54f + puff * 6f, 24f + puff * 7f), 1f + puff * 1.5f);
            Other(on, 84f);
        }

        static void Launch(PartStage on, float t)
        {
            on.Person(Actor, new Figure(20f) { arm = t < 0.4f ? PartStage.Move(-40f, 130f, 0.1f, 0.35f, t) : PartStage.Move(130f, 0f, 0.4f, 0.48f, t), lean = t > 0.4f ? 8f : 0f });
            Other(on, 82f);
            float go = Mathf.InverseLerp(0.45f, 0.78f, t);
            on.Line(Faint, 1f, On(32f, 20f), On(76f, 18f));
            if (go > 0f && go < 1f) { float x = Mathf.Lerp(32f, 76f, go); on.Line(Strike, 2.4f, On(x - 9f, 20f), On(x, 20f)); on.Dot(Strike, On(x, 20f), 2f); }
            on.Sparks(Strike, On(80f, 19f), Hit(t, 0.78f));
            on.Window(Strike, 0.42f, 0.5f, t);
        }

        // From above: yellow it follows, red it goes straight on and can be dodged.
        static void Follow(PartStage on, float t)
        {
            const float Commits = 0.6f;
            Vector2 start = new Vector2(12f, 46f);
            Vector2 Walks(float at) => new Vector2(84f, PartStage.Move(48f, 12f, 0.05f, 1f, at));
            Vector2 Flies(float at)
            {
                var place = start;
                var way = Vector2.right;
                for (float s = 0f; s < at; s += 0.02f)
                {
                    if (s < Commits) way = Vector2.Lerp(way, (Walks(s) - place).normalized, 0.25f).normalized;
                    place += way * 1.52f;
                }
                return place;
            }
            on.Dot(Actor, start, 4.5f);
            on.Dot(Target, Walks(t), 4.5f);
            on.Arrow(Faint, new Vector2(94f, 48f), new Vector2(94f, 14f));
            var past = Flies(0f);
            for (float s = 0.04f; s <= t; s += 0.04f) { var next = Flies(s); on.Line(s <= Commits + 0.01f ? Shine : Strike, 1.6f, past, next); past = next; }
            on.Dot(t < Commits ? Shine : Strike, Flies(t), 2.6f);
        }

        static void Area(PartStage on, float t)
        {
            float wave = Mathf.InverseLerp(0.5f, 0.9f, t);
            var centre = On(34f, 1f);
            if (t < 0.5f) on.Arc(new Color(Shine.r, Shine.g, Shine.b, 0.25f + 0.75f * Ease(0.1f, 0.5f, t)), 1.4f, centre, 44f, 0f, 360f, 0.2f);
            else if (wave < 1f) for (int i = 0; i < 3; i++) if (wave * 46f - i * 8f > 4f) on.Arc(new Color(Strike.r, Strike.g, Strike.b, (1f - i * 0.3f) * (1f - wave * 0.5f)), 2.4f - i * 0.6f, centre, wave * 46f - i * 8f, 0f, 360f, 0.2f);
            on.Person(Actor, new Figure(34f) { arm = t < 0.4f ? PartStage.Move(-40f, 110f, 0.05f, 0.3f, t) : PartStage.Move(110f, -60f, 0.4f, 0.5f, t), blade = Blade, crouch = Ease(0.4f, 0.5f, t) * 0.8f * (1f - Ease(0.85f, 1f, t)) });
            Other(on, 74f);
            on.Sparks(Strike, On(72f, 6f), Hit(t, 0.84f));
            on.Window(Strike, 0.5f, 0.86f, t);
        }

        static void Hover(PartStage on, float t)
        {
            const int Count = 5;
            on.Person(Actor, new Figure(26f) { arm = t < 0.9f ? 50f : -40f });
            Other(on, 84f);
            for (int i = 0; i < Count; i++)
            {
                float angle = Mathf.Lerp(160f, 20f, i / (Count - 1f)) * Mathf.Deg2Rad, goes = 0.42f + (Count - 1 - i) * 0.09f, fly = Mathf.InverseLerp(goes, goes + 0.13f, t);
                if (t < 0.05f + i * 0.05f || fly >= 1f) continue;
                Vector2 rests = On(26f + Mathf.Cos(angle) * 21f, 22f + Mathf.Sin(angle) * 22f + Mathf.Sin(t * 20f + i) * 0.6f), hits = On(82f, 20f), at = Vector2.Lerp(rests, hits, fly * fly), way = (hits - rests).normalized;
                on.Line(fly > 0f ? Strike : Shine, 2f, at - way * 5f, at + way * 5f);
            }
            for (int i = 0; i < Count; i++) on.Sparks(Strike, On(81f, 20f), Hit(t, 0.55f + i * 0.09f) * 0.7f);
            on.Window(Strike, 0.08f, 0.9f, t);
        }

        static void PowerUp(PartStage on, float t)
        {
            on.Floor();
            float gathers = Ease(0.05f, 0.42f, t), burst = Mathf.InverseLerp(0.45f, 0.75f, t), strong = Ease(0.45f, 0.52f, t) * (1f - Ease(0.93f, 1f, t));
            for (int i = 0; i < 6; i++)
            {
                float rise = Mathf.Repeat(t * 3f + i / 6f, 1f), x = 38f + (i - 2.5f) * 5f;
                if (gathers > 0.1f) on.Line(new Color(Shine.r, Shine.g, Shine.b, (1f - rise) * 0.9f), 1.5f, On(x, 4f + rise * 34f), On(x, 9f + rise * 34f));
            }
            if (burst > 0f && burst < 1f) on.Arc(new Color(Shine.r, Shine.g, Shine.b, 1f - burst), 2.2f, On(38f, 14f), 8f + burst * 26f);
            on.Person(Color.Lerp(Actor, Shine, strong * 0.6f), new Figure(38f) { size = 1f + 0.15f * strong, crouch = gathers * (1f - strong) * 0.7f, arm = -60f + 170f * strong, blade = Blade });
            Other(on, 84f);
        }
    }
}
