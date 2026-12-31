using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace LazyDude.EditorTools
{
    /// <summary>One card on the page of an entry. Derive from it to show something in a way of its own.</summary>
    public abstract class CatalogCard
    {
        protected CatalogCard(string title) => Title = title;

        /// <summary>Its heading.</summary>
        public string Title { get; }
        /// <summary>The assets that are edited with it. The page says who else uses them, and what Data Validation finds in them.</summary>
        public virtual IEnumerable<Object> Assets => Array.Empty<Object>();
        /// <summary>The card is built anew when this changes; values that change are a matter of <see cref="Refresh"/>.</summary>
        public virtual string Shape => Ids(Assets);

        /// <summary>Makes its content.</summary>
        public abstract VisualElement Build();
        /// <summary>Something has changed. The card is described anew after every change; this is what it would be now.</summary>
        public virtual void Refresh(CatalogCard now) { }

        /// <summary>Of the assets that the card shows only in part, the paths of the fields it shows. The last card of the page has the rest.</summary>
        public virtual IEnumerable<(Object asset, IReadOnlyList<string> fields)> Parts => Array.Empty<(Object, IReadOnlyList<string>)>();

        /// <summary>
        /// What is wrong with the entry, as only this card can know: that it is told to do what it cannot do, for example. The page
        /// and Data Validation say it. One sentence per mistake, saying what to do.
        /// </summary>
        public virtual void Check(List<string> problems) { }

        /// <summary>
        /// Lets the entry have one of its own of what it shares, at the place where that is shown.
        /// </summary>
        /// <param name="shared">The assets of the card that others use as well.</param>
        /// <param name="own">Does it.</param>
        /// <returns>False when the card has no such place; then it is offered above its content.</returns>
        internal virtual bool Offer(IReadOnlyCollection<Object> shared, Action<Object> own) => false;

        /// <summary>The element that shows a place of an asset, such as a row; null for the card as a whole.</summary>
        internal virtual VisualElement At(Object asset, string place) => null;

        internal const string OwnText = "Make Its Own…", OwnTip = "Copies it for this one alone. The others keep what they have.";

        internal static string Ids(IEnumerable<Object> assets) => string.Join(" ", assets.Select(a => a ? a.GetEntityId().ToString() : "-"));

        /// <summary>The whole of an asset, as its Inspector shows it.</summary>
        internal static VisualElement Whole(Object asset)
        {
            var inspector = new InspectorElement(asset);
            inspector.AddToClassList("catalog__whole");
            if (inspector.Q("PropertyField:m_Script") is { } script) EditorUi.Show(script, false);
            return EditorUi.Box("catalog__fields", inspector);
        }

        internal static VisualElement Problem(string text) => EditorUi.Box("summary summary--problem", new Label(text));

        /// <summary>Name of a field as the Inspector writes it, for one inside another with both names.</summary>
        internal static string NameOf(string path) => string.Join(" ", path.Replace(".Array.data[", " [").Split('.').Select(ObjectNames.NicifyVariableName));
    }

    /// <summary>Fields of one asset, or all of it.</summary>
    sealed class FieldsCard : CatalogCard
    {
        readonly Object asset;
        readonly string[] fields;

        public FieldsCard(string title, Object asset, string[] fields) : base(title) => (this.asset, this.fields) = (asset, fields);

        public override IEnumerable<Object> Assets { get { if (asset) yield return asset; } }
        public override string Shape => base.Shape + " " + string.Join(",", fields);
        public override IEnumerable<(Object asset, IReadOnlyList<string> fields)> Parts { get { if (asset && fields.Length > 0) yield return (asset, fields); } }

        public override VisualElement Build()
        {
            if (!asset) return EditorUi.Hint("There is none here.");
            if (fields.Length == 0) return Whole(asset);
            // The heading of the card stands in place of those that the fields have in the Inspector.
            var content = EditorUi.Box("catalog__fields catalog__fields--named");
            var data = new SerializedObject(asset);
            foreach (string path in fields)
                content.Add(data.FindProperty(path) is { } field ? new PropertyField(field) { name = path } : Problem($"{asset.GetType().Name} has no field '{path}'."));
            content.Bind(data);
            return content;
        }
    }

    /// <summary>Every field that a page would otherwise not show, of the entry and of the assets that its cards show in part.</summary>
    sealed class RestCard : CatalogCard
    {
        readonly List<(Object asset, List<string> fields)> rest;

        RestCard(List<(Object, List<string>)> rest) : base($"Everything Else ({rest.Sum(r => r.Item2.Count)})") => this.rest = rest;

        /// <summary>Null when the cards show everything.</summary>
        internal static RestCard For(CatalogPage page)
        {
            var named = new Dictionary<Object, HashSet<string>> { [page.Entry] = new HashSet<string>() };
            foreach (var (asset, fields) in page.Cards.SelectMany(c => c.Parts))
            {
                if (!named.TryGetValue(asset, out var paths)) named[asset] = paths = new HashSet<string>();
                paths.UnionWith(fields);
            }
            // One card may show an asset in part, and another all of it.
            var whole = page.Cards.SelectMany(c => c.Assets.Except(c.Parts.Select(p => p.asset))).ToHashSet();
            var rest = named.Where(n => !whole.Contains(n.Key)).Select(n => (n.Key, Unnamed(n.Key, n.Value))).Where(r => r.Item2.Count > 0).ToList();
            return rest.Count > 0 ? new RestCard(rest) : null;
        }

        static List<string> Unnamed(Object asset, HashSet<string> named)
        {
            var found = new List<string>();
            using var data = new SerializedObject(asset);
            var field = data.GetIterator();
            for (bool inside = true; field.NextVisible(inside);)
            {
                inside = false;
                if (field.propertyPath == "m_Script" || named.Contains(field.propertyPath)) continue;
                // Of a group that is shown in part only the others are left; a list is shown whole.
                if (!field.isArray && named.Any(n => n.StartsWith(field.propertyPath + "."))) { inside = true; continue; }
                found.Add(field.propertyPath);
            }
            return found;
        }

        public override IEnumerable<Object> Assets => rest.Select(r => r.asset);
        public override string Shape => string.Join(" ", rest.Select(r => Ids(new[] { r.asset }) + ":" + string.Join(",", r.fields)));

        public override VisualElement Build()
        {
            var content = new VisualElement();
            foreach (var (asset, fields) in rest)
            {
                if (rest.Count > 1) content.Add(EditorUi.Text($"{asset.name}  ({ObjectNames.NicifyVariableName(asset.GetType().Name)})", "cards__label"));
                var group = EditorUi.Box("catalog__fields");
                var data = new SerializedObject(asset);
                foreach (string path in fields) group.Add(new PropertyField(data.FindProperty(path)) { name = path });
                group.Bind(data);
                content.Add(group);
            }
            return content;
        }
    }
}
