using System;
using System.Collections.Generic;
using System.Linq;
using LazyDude.Animation;
using LazyDude.EditorTools;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace LazyDude.AI.EditorTools
{
    /// <summary>
    /// Tells the Data Catalog how a game's attack asset plays its montage, so that new attacks can be made from clips. Derive
    /// from <see cref="AttackKind{T}"/> in an editor assembly; it is found by itself, and a table of attacks gets its buttons
    /// with <see cref="AttackCatalog.New{T}(CatalogTable{T}, AttackKind{T}, Moveset)"/>.
    /// </summary>
    public abstract class AttackKind
    {
        internal abstract Type AttackType { get; }
        internal abstract MontageAsset Montage(Object attack);
        internal abstract string Section(Object attack);
        internal abstract void Point(Object attack, MontageAsset montage, string section);
        internal abstract void FitMove(Object attack, StateTask move, float farther);
        internal abstract GameObject Item(Object entry, MontageAsset montage);

        /// <summary>That of an asset; null for one that is no attack.</summary>
        internal static AttackKind Of(Object asset) => Kinds.All.FirstOrDefault(k => k.AttackType.IsInstanceOfType(asset));

        /// <summary>The first of the sections that an attack plays; null when it plays nothing.</summary>
        internal string Start(Object attack)
        {
            var montage = Montage(attack);
            string section = Section(attack);
            return !montage || montage.sections.Length == 0 ? null : string.IsNullOrEmpty(section) ? montage.sections[0].name : montage.Section(section)?.name;
        }

        /// <summary>The other attacks of the project that play one of its sections: changing it there changes them.</summary>
        internal List<Object> SharedBy(Object attack)
        {
            var montage = Montage(attack);
            if (Start(attack) is not { } start) return new List<Object>();
            var own = montage.PlayedFrom(start).Select(p => p.Section).ToHashSet();
            return AssetDatabase.FindAssets("t:" + AttackType.Name).Select(id => AssetDatabase.LoadAssetAtPath(AssetDatabase.GUIDToAssetPath(id), AttackType))
                .Where(a => a && a != attack && Montage(a) == montage && Start(a) is { } its && montage.PlayedFrom(its).Any(p => own.Contains(p.Section))).OrderBy(a => a.name).ToList();
        }

        /// <summary>
        /// Says which other attacks play the same sections of a montage, for the Inspector of an attack, above its
        /// <see cref="LazyDude.Animation.EditorTools.MontagePicture"/>. Empty when it is the only one.
        /// </summary>
        public static VisualElement Sharing(ScriptableObject attack)
        {
            var place = new VisualElement();
            var others = Of(attack)?.SharedBy(attack);
            if (others == null || others.Count == 0) return place;
            EditorUi.Style(place);
            place.Add(EditorUi.Hint($"{string.Join(", ", others.Take(4).Select(o => o.name))}{(others.Count > 4 ? $" and {others.Count - 4} more play" : others.Count > 1 ? " play" : " plays")} the same clips and windows. What is dragged here changes there as well. Make Its Own in the Data Catalog gives this one its own."));
            return place;
        }

        static class Kinds
        {
            internal static readonly AttackKind[] All = TypeCache.GetTypesDerivedFrom<AttackKind>().Where(t => !t.IsAbstract && !t.ContainsGenericParameters).Select(t => (AttackKind)Activator.CreateInstance(t)).ToArray();
        }
    }

    /// <summary>How attacks of one class play their montage. It needs a constructor without parameters.</summary>
    public abstract class AttackKind<T> : AttackKind where T : ScriptableObject
    {
        /// <summary>The montage that an attack plays.</summary>
        protected abstract MontageAsset MontageOf(T attack);
        /// <summary>The section that it begins with; empty for the first one.</summary>
        protected abstract string SectionOf(T attack);
        /// <summary>Lets an attack play another montage from another section.</summary>
        protected abstract void Play(T attack, MontageAsset montage, string section);

        /// <summary>
        /// Adapts a move to a new attack, or to one that has other clips now, for example the distance from which it is begun. It
        /// gets every task of the move once, which names the attack already.
        /// </summary>
        /// <param name="attack">The attack.</param>
        /// <param name="move">A task of a move that does it.</param>
        /// <param name="farther">Metres that it reaches farther than the one that it was made like, or than before; less than 0 when not as far.</param>
        protected virtual void Fit(T attack, StateTask move, float farther) { }

        /// <summary>What a character holds in the picture. By itself what the montage says.</summary>
        /// <param name="entry">The entry of the catalog whose attack it is.</param>
        /// <param name="montage">The montage.</param>
        protected virtual GameObject ItemOf(Object entry, MontageAsset montage) => montage.previewItem;

        internal sealed override Type AttackType => typeof(T);
        internal sealed override MontageAsset Montage(Object attack) => MontageOf((T)attack);
        internal sealed override string Section(Object attack) => SectionOf((T)attack);
        internal sealed override void Point(Object attack, MontageAsset montage, string section) => Play((T)attack, montage, section);
        internal sealed override void FitMove(Object attack, StateTask move, float farther) => Fit((T)attack, move, farther);
        internal sealed override GameObject Item(Object entry, MontageAsset montage) => ItemOf(entry, montage);
    }
}
