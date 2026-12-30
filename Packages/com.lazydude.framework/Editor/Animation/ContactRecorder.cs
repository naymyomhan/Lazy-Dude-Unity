using System;
using System.Collections.Generic;
using System.Linq;
using LazyDude.EditorTools;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace LazyDude.Animation.EditorTools
{
    /// <summary>
    /// Reads from the clips where the hand and the touched bone of every <see cref="PairedContact"/> are while it touches. It does so
    /// by itself whenever the scene, one of its montages or one of its clips changes, so the places in the game are always those of
    /// the clips that are played.
    /// </summary>
    class ContactRecorder : AssetPostprocessor
    {
        const float Every = 0.1f, Same = 1e-3f;
        const int Most = 30;

        static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            if (imported.Length == 0) return;
            var changed = new HashSet<string>(imported);
            bool database = imported.Any(p => AssetDatabase.GetMainAssetTypeAtPath(p) == typeof(AnimationDatabase));
            foreach (string path in AssetDatabase.FindAssets("t:" + nameof(PairedAnimation)).Select(AssetDatabase.GUIDToAssetPath))
            {
                if (!database && !AssetDatabase.GetDependencies(path, true).Any(changed.Contains)) continue;
                var scene = AssetDatabase.LoadAssetAtPath<PairedAnimation>(path);
                if (scene && Update(scene)) AssetDatabase.SaveAssetIfDirty(scene);
            }
        }

        /// <summary>Reads all contacts again. True when something was different.</summary>
        public static bool Update(PairedAnimation scene)
        {
            bool changed = false;
            foreach (var (contact, limb, hands, bones) in Read(scene))
            {
                if (IsSame(contact, limb, hands, bones)) continue;
                (contact.limb, contact.hands, contact.bones) = (limb, hands, bones);
                changed = true;
            }
            if (changed) EditorUtility.SetDirty(scene);
            return changed;
        }

        /// <summary>What was read is still what the clips do.</summary>
        public static bool IsCurrent(PairedAnimation scene) => Read(scene).All(r => IsSame(r.contact, r.limb, r.hands, r.bones));

        static bool IsSame(PairedContact contact, Limb limb, Pose[] hands, Pose[] bones) => contact.limb == limb && AreSame(contact.hands, hands) && AreSame(contact.bones, bones);

        static bool AreSame(Pose[] a, Pose[] b) => a.Length == b.Length && !a.Where((pose, i) => Vector3.Distance(pose.position, b[i].position) > Same || Quaternion.Angle(pose.rotation, b[i].rotation) > 0.1f).Any();

        static List<(PairedContact contact, Limb limb, Pose[] hands, Pose[] bones)> Read(PairedAnimation scene)
        {
            var read = new List<(PairedContact, Limb, Pose[], Pose[])>();
            if (scene.contacts.Count == 0) return read;
            using var actors = new Actors(scene, false);
            foreach (var contact in scene.contacts)
            {
                List<Pose> hands = new List<Pose>(), bones = new List<Pose>();
                var limb = contact.limb;
                bool first = true;
                foreach (var (window, played) in scene.WindowsOf(contact))
                {
                    if (window.limb is Limb.LeftFoot or Limb.RightFoot || actors[contact.role] is not { } who || actors[contact.other] is not { } other) break;
                    if (first) limb = window.limb;
                    first = false;
                    if (window.limb != limb) continue;
                    // On its way in the hand is not there yet.
                    float from = played.TimeOf(window.time) + window.blendIn, to = Mathf.Max(played.TimeOf(window.End), from);
                    int count = Mathf.Clamp(Mathf.CeilToInt((to - from) / Every), 1, Most);
                    for (int i = 0; i <= count; i++)
                    {
                        float moment = Mathf.Lerp(from, to, i / (float)count);
                        who.Show(moment, Pose.identity);
                        other.Show(moment, Pose.identity);
                        if (other.Place(contact.bone) is not { } bone) break;
                        hands.Add(who.Wrist(limb));
                        bones.Add(bone);
                    }
                }
                read.Add((contact, limb, hands.ToArray(), bones.ToArray()));
            }
            return read;
        }

        /// <summary>One character for every role, out of sight.</summary>
        public sealed class Actors : IDisposable
        {
            readonly PairedActor[] actors;

            /// <param name="ownBodies">Those of the montages' pictures, with what they hold there; otherwise those that the clips were imported for.</param>
            public Actors(PairedAnimation scene, bool ownBodies) => actors = scene.roles.Select(r => PairedActor.Make(r, Hidden, ownBodies)).ToArray();

            public PairedActor this[int role] => role < actors.Length ? actors[role] : null;

            static GameObject Hidden(GameObject prefab)
            {
                var copy = Object.Instantiate(prefab);
                copy.hideFlags = HideFlags.HideAndDontSave;
                return copy;
            }

            public void Dispose() { foreach (var actor in actors) actor?.Dispose(); }
        }
    }

    /// <summary>Whether a contact can work with the clips and what is held in the picture of the montage.</summary>
    static class ContactChecks
    {
        /// <summary>A line that passes its place by more than this is seen.</summary>
        const float Seen = 0.03f;

        /// <summary>What every contact of a scene has in its hand, from the pictures of the montages.</summary>
        public static Dictionary<PairedContact, HeldLine> Held(PairedAnimation scene)
        {
            var held = new Dictionary<PairedContact, HeldLine>();
            if (scene.contacts.Count == 0) return held;
            using var actors = new ContactRecorder.Actors(scene, true);
            foreach (var contact in scene.contacts)
            {
                if (!contact.IsRecorded || contact.role >= scene.roles.Count || actors[contact.role] is not { } who) continue;
                who.Show(0f, Pose.identity);
                held[contact] = who.Held(contact.limb);
            }
            return held;
        }

        /// <summary>One sentence about how it fits, and whether that is bad.</summary>
        /// <param name="sizeOf">Size of each role.</param>
        public static string Describe(PairedAnimation scene, PairedContact contact, IReadOnlyDictionary<PairedContact, HeldLine> held, Func<int, float> sizeOf, out bool isBad)
        {
            isBad = false;
            if (!held.TryGetValue(contact, out var line) || contact.role >= scene.roles.Count || contact.other >= scene.roles.Count) return "";
            Pose Place(int role) => scene.PlaceIn(role, sizeOf, c => held.TryGetValue(c, out var l) ? l : (HeldLine?)null);
            Pose own = Place(contact.role), other = Place(contact.other);
            float missed = contact.Missed(own, sizeOf(contact.role), line, other, sizeOf(contact.other), out float shifted, out float turned);
            string text = $"They start {LazyMath.Flat(own.position - other.position).magnitude:0.00} m apart. The hand moves up to {shifted * 100f:0} cm{(turned > 0.5f ? $" and turns {turned:0} degrees" : "")}.";
            isBad = missed > Seen;
            return isBad ? $"{text} It still passes {missed * 100f:0} cm beside the place: the clip does not go there. Choose another bone, another moment or another clip, or let the hand go farther." : text;
        }
    }

    /// <summary>What the Inspector of a paired animation warns about, for Data Validation.</summary>
    class ContactRule : ValidationRule
    {
        public override IEnumerable<string> Check(Object target)
        {
            if (target is not PairedAnimation scene || scene.contacts.Count == 0) yield break;
            if (!ContactRecorder.IsCurrent(scene)) yield return "The clips changed since the contacts were read. Import this asset again.";
            var held = ContactChecks.Held(scene);
            foreach (var contact in scene.contacts)
            {
                string text = ContactChecks.Describe(scene, contact, held, _ => 1f, out bool isBad);
                if (isBad) yield return $"{contact.name}: {text}";
            }
        }
    }
}
