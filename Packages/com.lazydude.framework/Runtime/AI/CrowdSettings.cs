using System.Collections.Generic;
using LazyDude.Tags;
using UnityEngine;

namespace LazyDude.AI
{
    /// <summary>
    /// How several enemies fight one target: how many of them attack at once and who comes first (<see cref="AttackTokens"/>),
    /// who presses it and who holds back, and how they share out the places around it (<see cref="CrowdRing"/>). The values are
    /// read when they are used, so they can be changed while the game runs.
    /// </summary>
    [CreateAssetMenu(menuName = "LazyDude/Crowd Settings")]
    public class CrowdSettings : ScriptableObject, IValidated
    {
        /// <summary>How many tokens there are.</summary>
        [Header("Attacking")]
        [Tooltip("An attack needs one or more of them, so this many can attack at once.")]
        [Min(1)] public int tokens = 2;
        /// <summary>Seconds between the blows of two attackers.</summary>
        [Tooltip("Seconds between the blows of two attackers. Longer than the target reels, so that it can always get out of the way of the second one. 0: they may land together.")]
        [Min(0f)] public float timeBetweenBlows = 1.15f;
        /// <summary>While the target's tags fit, nobody gets a token and no attack begins.</summary>
        [Tooltip("While the gameplay tags of the target fit, nobody gets a token and no attack begins. Empty: never.")]
        public GameplayTagQuery pausedBy = new GameplayTagQuery();

        /// <summary>Points for every second since somebody's last attack.</summary>
        [Header("Who Comes First")]
        [Tooltip("Points for every second since its last attack. Whoever has the most points gets the next token.")]
        [Min(0.01f)] public float perSecondWaited = 1f;
        /// <summary>Points off for every metre to the target.</summary>
        [Tooltip("Points off for every metre between it and the target.")]
        [Min(0f)] public float perMetreAway = 1f;
        /// <summary>Points off for somebody the camera does not see.</summary>
        [Tooltip("Points off while the camera does not see it. It still gets its turn, only later.")]
        [Min(0f)] public float outOfView = 2f;
        /// <summary>Somebody farther away than this loses its token to one who is nearer.</summary>
        [Tooltip("Somebody who has a token, does not attack yet and is farther away than this loses it to one who waits nearer.")]
        [Min(0f)] public float keepWithin = 6f;

        /// <summary>How many press the target; see <see cref="CrowdRole"/>.</summary>
        [Header("Roles")]
        [Tooltip("So many press the target. The others hold back, until one in front gives way or the target comes to them. What each role does is up to the movesets: with a situation that asks for the Crowd Role.")]
        [Min(1)] public int inFront = 2;
        /// <summary>How many surround it behind those. Everybody else watches.</summary>
        [Tooltip("So many surround it behind those, ready to step in. Everybody else watches from farther away.")]
        [Min(0)] public int around = 2;
        /// <summary>Seconds somebody stays in front while others hold back.</summary>
        [Tooltip("Seconds somebody stays in front while others hold back, at random between the two. Then it trades places with the one who comes first. Both 0: it stays.")]
        public FloatRange frontFor = new FloatRange(8f, 14f);

        /// <summary>Degrees between two of them, seen from the target.</summary>
        [Header("Places Around the Target")]
        [Tooltip("Degrees between two of them, seen from the target. When there are too many for that, they share the circle. Two who strike from 1.4 m away are 1.2 m apart at 50 degrees.")]
        [Range(0f, 180f)] public float spacing = 45f;
        /// <summary>Nobody walks up to another one closer than this.</summary>
        [Tooltip("Metres from middle to middle: nobody who waits walks up to another one closer than this.")]
        [Min(0f)] public float elbowRoom = 1.2f;

        /// <inheritdoc/>
        public void Validate(List<string> problems)
        {
            if (tokens < 1) problems.Add("Tokens has to be at least 1, or nobody ever attacks.");
            if (perSecondWaited <= 0f) problems.Add("Per Second Waited has to be more than 0, or somebody far away never gets a turn.");
            if (!frontFor.IsSound) problems.Add("Front For: the first number must not be larger than the second.");
        }
    }
}
