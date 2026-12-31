using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace LazyDude.EditorTools
{
    /// <summary>
    /// The first card of a page: a map of the files that the entry is made of. Every box says what the file is for and who else
    /// uses it; a click opens it.
    /// </summary>
    sealed class FilesCard : CatalogCard
    {
        const string AllKey = "LazyDude.Catalog.AllFiles";
        const int Unfolded = 4;   // boxes in a row at first

        readonly DataCatalog catalog;
        readonly Object entry;
        readonly Action<DataCatalog, Object> show;
        readonly VisualElement content = new VisualElement();
        readonly HashSet<string> opened = new HashSet<string>();
        CatalogGraph graph;
        string shown;

        public FilesCard(DataCatalog catalog, Object entry, Action<DataCatalog, Object> show) : base("Its Files") => (this.catalog, this.entry, this.show) = (catalog, CatalogGraph.Main(entry), show);

        /// <inheritdoc/>
        public override VisualElement Build()
        {
            Fill();
            return content;
        }

        /// <summary>Everything has been looked through. Null: not yet.</summary>
        public void Take(CatalogGraph now)
        {
            if (now == graph) return;
            graph = now;
            if (content.panel != null || content.childCount > 0) Fill();
        }

        void Fill()
        {
            if (graph == null || !entry)
            {
                content.Clear();
                shown = null;
                content.Add(EditorUi.Hint(EditorApplication.isPlayingOrWillChangePlaymode ? "The files are looked through when the game does not run." : "Looking through the files…"));
                return;
            }
            bool all = EditorPrefs.GetBool(AllKey, false);
            var files = new CatalogFiles(graph, catalog, entry, all);
            string now = all + Told(files.Root) + files.Common;
            if (now == shown) return;
            shown = now;
            content.Clear();
            var head = EditorUi.Box("files__legend", Mark("files__mark--own", "only its own"), Mark("files__mark--shared", "shared: a change is a change for the others as well"), Mark("files__mark--page", "has a page here"));
            if (files.Common > 0)
            {
                var common = new Toggle { text = $"also the {files.Common} that most others use", value = all, tooltip = $"Files that more than half of all {catalog.Title} are made of." };
                common.RegisterValueChangedCallback(e => { EditorPrefs.SetBool(AllKey, e.newValue); Fill(); });
                head.Add(common);
            }
            content.Add(head);
            var scroll = new ScrollView(ScrollViewMode.Horizontal);
            scroll.AddToClassList("files");
            scroll.Add(Branch(files.Root, 1, ""));
            content.Add(scroll);
        }

        static string Told(CatalogFiles.Node node) => string.Join(",", node.files.Select(f => f.asset.name + f.asset.GetEntityId() + string.Join("+", f.others))) + "(" + string.Concat(node.below.Select(Told)) + ")";
        static VisualElement Mark(string kind, string text) => EditorUi.Box("files__key", EditorUi.Box("files__mark " + kind), EditorUi.Text(text, "files__key-text"));

        VisualElement Branch(CatalogFiles.Node node, int depth, string above)
        {
            string key = above + "/" + node.purpose.Name + (node.files.Count == 1 ? node.files[0].asset.name : "");
            var branch = EditorUi.Box("files__branch", Box(node, depth == 1));
            if (node.below.Count == 0) return branch;
            if (depth >= Unfolded && !opened.Contains(key))
            {
                int more = node.Below;
                var open = EditorUi.Button($"+ {more}", $"Shows the {(more == 1 ? "file" : $"{more} files")} that it leads to.", () => { opened.Add(key); shown = null; Fill(); });
                open.AddToClassList("files__more");
                branch.Add(open);
                return branch;
            }
            branch.Add(EditorUi.Box("files__out"));
            branch.Add(EditorUi.Box("files__below", node.below.Select((n, i) =>
                EditorUi.Box("files__child", i < node.below.Count - 1 ? EditorUi.Box("files__trunk") : null, EditorUi.Box("files__stem"), Branch(n, depth + 1, key))).ToArray()));
            return branch;
        }

        VisualElement Box(CatalogFiles.Node node, bool isRoot)
        {
            var files = node.files;
            int own = files.Count(f => f.others.Count == 0);
            string uses = isRoot ? "" : files.Count == 1 ? own == 1 ? "only its own" : "also " + string.Join(", ", files[0].others) : own == files.Count ? "only its own" : own == 0 ? "shared" : $"{own} its own, {files.Count - own} shared";
            Button box = null;
            box = new Button(() =>
            {
                if (isRoot) Find(files[0].asset);
                else if (node.page is { } page) show(page.catalog, page.entry);
                else if (files.Count == 1) Open(files[0].asset);
                else EditorUi.DropDown(box, files.Select(f => (f.asset.name + (f.others.Count > 0 ? "    (also " + string.Join(", ", f.others) + ")" : ""), false, (Action)(() => Open(f.asset)))).ToArray());
            });
            box.AddToClassList("files__box");
            box.AddToClassList(isRoot ? "files__box--root" : node.page != null ? "files__box--page" : own > 0 ? "files__box--own" : "files__box--shared");
            box.Add(EditorUi.Text(files.Count == 1 ? files[0].asset.name : $"{files.Count} × {node.purpose.Name}", "files__name"));
            box.Add(EditorUi.Text(files.Count == 1 ? node.purpose.Purpose == "" ? node.purpose.Name : node.purpose.Name + ": " + node.purpose.Purpose : node.purpose.Purpose, "files__purpose"));
            if (uses != "") box.Add(EditorUi.Text(uses, "files__uses"));
            string made = DataPurposeAttribute.MadeWith(files[0].asset);
            box.tooltip = (files.Count == 1 ? AssetDatabase.GetAssetPath(files[0].asset) : string.Join("\n", files.Select(f => f.asset.name))) + $"\n\n{node.purpose.Name}: {node.purpose.Purpose}"
                + (files.Count == 1 && own == 0 && !isRoot ? "\nAlso used by " + string.Join(", ", files[0].others) : "") + (made != null ? "\nMade with " + made : "")
                + (isRoot ? "" : node.page != null ? "\n\nClick to see its page." : files.Count == 1 ? "\n\nClick to open it." : "\n\nClick to choose one.");
            return box;
        }

        // In the window that is made for it, or in the Inspector.
        static void Open(Object asset)
        {
            Find(asset);
            PartSource.Of(asset)?.Open(asset, "");
        }

        static void Find(Object asset)
        {
            Selection.activeObject = asset;
            EditorGUIUtility.PingObject(asset);
        }
    }
}
