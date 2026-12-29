using System;
using System.Collections.Generic;
using System.Linq;
using LazyDude.Animation;
using LazyDude.EditorTools;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace LazyDude.AI.EditorTools
{
    /// <summary>
    /// The sections of a montage that an attack plays, and whoever else plays them. Here the files are looked at: whatever names
    /// the montage may play them, also what is no attack.
    /// </summary>
    sealed class AttackRun
    {
        readonly HashSet<string> shared = new HashSet<string>();

        public AttackRun(AttackKind kind, CatalogGraph graph, Object attack)
        {
            (Montage, Start) = (kind.Montage(attack), kind.Start(attack));
            Sections = Montage.PlayedFrom(Start).Select(p => p.Section).ToList();
            string path = AssetDatabase.GetAssetPath(Montage), own = AssetDatabase.GetAssetPath(attack);
            var others = new List<(string, HashSet<string>)>();
            var named = CatalogRemoval.NamedBy(graph, new[] { path })[path];
            IsMontageFree = named.All(by => by == own);
            foreach (string file in named.Where(by => by != own).OrderBy(by => by, StringComparer.Ordinal)) others.Add((System.IO.Path.GetFileNameWithoutExtension(file), PlayedBy(AssetDatabase.LoadMainAssetAtPath(file))));
            foreach (var section in Montage.sections.Where(s => !Sections.Contains(s) && !string.IsNullOrEmpty(s.next))) others.Add(($"The section {section.name}", Run(section.name)));
            foreach (var (_, played) in others) shared.UnionWith(played);
            Others = others.Where(o => Sections.Any(s => o.Item2.Contains(s.name))).Select(o => o.Item1).ToList();
        }

        public MontageAsset Montage { get; }
        /// <summary>The first section.</summary>
        public string Start { get; }
        /// <summary>What it plays, in order.</summary>
        public IReadOnlyList<MontageSection> Sections { get; }
        /// <summary>Names of whatever else plays one of these sections.</summary>
        public IReadOnlyList<string> Others { get; }
        /// <summary>The sections that nothing else plays.</summary>
        public IEnumerable<MontageSection> Own => Sections.Where(s => !shared.Contains(s.name));
        /// <summary>Nothing else names the montage at all.</summary>
        public bool IsMontageFree { get; }

        HashSet<string> Run(string start) => Montage.PlayedFrom(start).Select(p => p.Section.name).ToHashSet();
        HashSet<string> All => Montage.sections.Select(s => s.name).ToHashSet();

        // An attack says which section it begins with. Of anything else a text may be the name of one; without any it is not known
        // what it plays, so it may be each of them.
        HashSet<string> PlayedBy(Object asset)
        {
            if (AttackKind.Of(asset) is { } kind) return kind.Montage(asset) == Montage && kind.Start(asset) is { } start ? Run(start) : new HashSet<string>();
            if (!asset || asset is SceneAsset) return All;
            var texts = CatalogGraph.Holders(asset).SelectMany(Texts).Where(t => Montage.Section(t) != null).ToList();
            return texts.Count == 0 ? All : texts.SelectMany(Run).ToHashSet();
        }

        static IEnumerable<string> Texts(Object holder)
        {
            using var data = new SerializedObject(holder);
            var field = data.GetIterator();
            var met = new HashSet<long>();
            for (bool inside = true; field.Next(inside);)
            {
                inside = field.propertyType == SerializedPropertyType.Generic || field.propertyType == SerializedPropertyType.ManagedReference && met.Add(field.managedReferenceId);
                if (field.propertyType == SerializedPropertyType.String && field.stringValue != "") yield return field.stringValue;
            }
        }
    }
}
