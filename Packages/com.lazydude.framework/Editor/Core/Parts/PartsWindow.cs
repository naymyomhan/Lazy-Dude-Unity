using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace LazyDude.EditorTools
{
    /// <summary>
    /// The list of everything that a game is made of, by the numbers of its <see cref="PartLabels"/>: what each part does, whether
    /// it comes from a package or was written in the project, and who uses it, read from the data itself.
    /// </summary>
    class PartsWindow : EditorWindow
    {
        const double Settle = 0.8;   // seconds without a change before everything is looked through again
        const int MaxNames = 6;

        [SerializeField] string chosen = "", text = "";
        [SerializeField] List<string> hidden = new List<string>();   // letters of groups, and origins

        readonly PartUses uses = new PartUses();
        IReadOnlyList<DataCatalog> catalogs;
        List<PartLabel> shown = new List<PartLabel>();
        VisualElement filters, side;
        PartPictureView moving;
        PartPicture moved;
        ListView list;
        double lookAt;

        [MenuItem(EditorUi.Menu + "Parts", false, 13)]
        static void Open() => GetWindow<PartsWindow>("Parts").minSize = new Vector2(620f, 320f);

        static IEnumerable<PartLabel> Labels => PartLabels.All.SelectMany(a => a.labels);

        #region Life
        void OnEnable()
        {
            EditorApplication.projectChanged += Renew;
            Undo.undoRedoPerformed += Later;
            ObjectChangeEvents.changesPublished += OnChanges;
            EditorApplication.update += Work;
        }

        void OnDisable()
        {
            EditorApplication.projectChanged -= Renew;
            Undo.undoRedoPerformed -= Later;
            ObjectChangeEvents.changesPublished -= OnChanges;
            EditorApplication.update -= Work;
        }

        void CreateGUI() => Begin(DataCatalog.All());

        /// <summary>Builds the window; the entries of these catalogs are those who use the parts.</summary>
        internal void Begin(IReadOnlyList<DataCatalog> who)
        {
            catalogs = who;
            rootVisualElement.Clear();
            rootVisualElement.styleSheets.Clear();
            EditorUi.Style(rootVisualElement);
            list = null;
            if (PartLabels.All.Count == 0)
            {
                rootVisualElement.Add(EditorUi.Empty("This project gives its parts no numbers yet. A Part Labels asset does: it names the groups, and the number, name and class of every part.", "New Part Labels…", Make));
                return;
            }
            var search = new ToolbarSearchField { value = text, tooltip = "Finds a part by number, name, explanation, or by who uses it" };
            search.style.width = StyleKeyword.Auto;
            search.RegisterValueChangedCallback(e => { text = e.newValue; Filter(); });
            filters = EditorUi.Box("parts__groups");
            list = new ListView { fixedItemHeight = 34f, selectionType = SelectionType.Single, makeItem = () => EditorUi.Box("parts__row"), bindItem = Bind };
            list.AddToClassList("tool__list");
            list.selectionChanged += _ => { if (list.selectedIndex >= 0) Select(shown[list.selectedIndex].number); };
            side = new ScrollView();
            side.AddToClassList("tool__side");
            side.AddToClassList("tool__grow");
            rootVisualElement.Add(EditorUi.Split(1, 330f, TwoPaneSplitViewOrientation.Horizontal, "parts", EditorUi.Box("tool__pane", search, filters, list), side));
            Filter();
            uses.Begin(catalogs, Labels);
        }

        void Make()
        {
            string path = EditorUtility.SaveFilePanelInProject("New Part Labels", "Part Labels", "asset", "Where to keep the numbers of the parts.");
            if (path == "") return;
            var asset = CreateInstance<PartLabels>();
            asset.groups.Add(new PartGroup());
            AssetDatabase.CreateAsset(asset, path);
            PartLabels.Forget();
            Selection.activeObject = asset;
            Begin(catalogs);
        }
        #endregion

        #region The list
        void Filter()
        {
            if (list == null) return;
            filters.Clear();
            foreach (var group in PartLabels.All.SelectMany(a => a.groups))
            {
                var badge = new Label(group.letters);
                badge.AddToClassList("badge");
                badge.style.backgroundColor = group.color;
                badge.style.color = group.color.grayscale > 0.45f ? new Color(0.08f, 0.08f, 0.08f) : Color.white;
                filters.Add(Switch(group.letters, group.says, badge, new Label(group.name)));
            }
            foreach (string origin in Labels.Select(OriginOf).Where(o => o != null).Distinct().OrderBy(o => o == PartTypes.Project ? 1 : 0))
                filters.Add(Switch(origin, origin == PartTypes.Project ? "Written in this project" : $"Comes with {origin}", new Label(origin)));
            shown = Labels.Where(l => !hidden.Contains(l.Letters) && !(OriginOf(l) is { } origin && hidden.Contains(origin)) && Has(l)).ToList();
            list.itemsSource = shown;
            list.Rebuild();
            if (shown.All(l => l.number != chosen)) chosen = shown.FirstOrDefault()?.number ?? "";
            list.SetSelectionWithoutNotify(shown.Where(l => l.number == chosen).Select(l => shown.IndexOf(l)));
            ShowPart();
        }

        VisualElement Switch(string key, string tip, params VisualElement[] content)
        {
            var button = new Button(() => { if (!hidden.Remove(key)) hidden.Add(key); Filter(); }) { tooltip = tip + "\nA click hides or shows them." };
            button.AddToClassList("parts__group");
            button.EnableInClassList("parts__group--off", hidden.Contains(key));
            foreach (var one in content) button.Add(one);
            return button;
        }

        bool Has(PartLabel label)
        {
            string wanted = text.Trim();
            return wanted == "" || new[] { label.number, label.title, label.says, label.where }.Concat(uses.Of(label).Select(u => u.Name)).Any(t => t.IndexOf(wanted, StringComparison.OrdinalIgnoreCase) >= 0);
        }

        static string OriginOf(PartLabel label) => label.state == PartState.Built && label.Type is { } type ? PartTypes.OriginOf(type) : null;

        void Bind(VisualElement row, int index)
        {
            var label = shown[index];
            row.Clear();
            row.EnableInClassList("parts__row--missing", label.state != PartState.Built);
            row.Add(new PartPictureView(PartPictures.Of(label), false));
            row.Add(EditorUi.Badge(label));
            row.Add(new Label(label.title) { name = "title" });
            if (OriginOf(label) != null) row.Add(EditorUi.Origin(label.Type));
            row.Add(new Label(label.state switch { PartState.NotBuilt => "not built yet", PartState.Dropped => "dropped", _ => Who(label) }) { name = "used" });
        }

        string Who(PartLabel label)
        {
            var all = uses.Of(label);
            if (all.Count == 0) return uses.IsKnown ? "nobody" : "…";
            return all.Count <= MaxNames ? string.Join(", ", all.Select(u => u.Name)) : string.Join(", ", all.GroupBy(u => u.Catalog.Title).Select(g => $"{g.Count()} {g.Key}"));
        }
        #endregion

        #region One part
        /// <summary>Shows a part by its number.</summary>
        internal void Select(string number)
        {
            chosen = number;
            list.SetSelectionWithoutNotify(shown.Where(l => l.number == chosen).Select(l => shown.IndexOf(l)));
            ShowPart();
        }

        void ShowPart()
        {
            var offset = ((ScrollView)side).scrollOffset;
            side.Clear();
            var label = shown.FirstOrDefault(l => l.number == chosen);
            if (label == null) { side.Add(EditorUi.Hint("Nothing fits what is typed and switched on.")); return; }
            var group = PartLabels.GroupOf(label);
            side.Add(EditorUi.Box("parts__title", EditorUi.Badge(label), new Label(label.title) { name = "title" }, OriginOf(label) != null ? EditorUi.Origin(label.Type) : null));
            if (PartPictures.Of(label) is { } picture)
            {
                // It goes on moving while the rest is told anew.
                if (moving == null || moved != picture) (moving, moved) = (new PartPictureView(picture, true), picture);
                side.Add(moving);
            }
            if (label.says != "") side.Add(EditorUi.Text(label.says, "parts__says"));
            if (group != null) side.Add(Fact("Kind", group.says == "" ? group.name : $"{group.name}: {group.says}"));
            if (label.where != "") side.Add(Fact("Set in", label.where));
            if (label.state != PartState.Built) { side.Add(Fact("State", label.state == PartState.NotBuilt ? "Planned, not built yet." : "It was planned once and dropped.")); return; }
            side.Add(Fact("In code", string.Join("\n", label.matches.Select(Words))));

            var all = uses.Of(label);
            if (all.Count == 0) { side.Add(EditorUi.Heading("Used by")); side.Add(EditorUi.Hint(uses.IsKnown ? "Nobody uses it now." : "Looking…")); return; }
            foreach (var catalog in all.GroupBy(u => u.Catalog))
            {
                side.Add(EditorUi.Heading($"Used by {catalog.Count()} {catalog.Key.Title}"));
                foreach (var use in catalog)
                {
                    var fold = new Foldout { text = use.Name, value = catalog.Count() <= 3, viewDataKey = "" };
                    foreach (var find in use.At)
                    {
                        var open = EditorUi.Button(find.ToString(), "Opens it there.", find.Open);
                        open.AddToClassList("tool__link");
                        open.AddToClassList("parts__use");
                        fold.Add(open);
                    }
                    side.Add(fold);
                }
            }
            side.schedule.Execute(() => ((ScrollView)side).scrollOffset = offset).ExecuteLater(30);
        }

        static VisualElement Fact(string what, string text) => EditorUi.Box("parts__fact", new Label(what) { name = "what" }, new Label(text) { name = "text" });

        static string Words(PartMatch match)
        {
            string type = match.type.Substring(match.type.LastIndexOf('.') + 1);
            return match.field == "" ? type : $"{type}, {ObjectNames.NicifyVariableName(match.field)}" + match.test switch { PartTest.Is => " is " + match.value, PartTest.IsNot => " is not " + match.value, _ => "" };
        }
        #endregion

        #region Following changes
        void Later() => lookAt = EditorApplication.timeSinceStartup + Settle;

        void Renew()
        {
            PartLabels.Forget();
            if (catalogs == null) return;
            if (list == null != (PartLabels.All.Count == 0)) Begin(catalogs); else Later();
        }

        void OnChanges(ref ObjectChangeEventStream stream)
        {
            for (int i = 0; i < stream.length; i++)
                if (stream.GetEventType(i) is ObjectChangeKind.ChangeAssetObjectProperties or ObjectChangeKind.CreateAssetObject or ObjectChangeKind.DestroyAssetObject) { Later(); return; }
        }

        void Work()
        {
            if (list == null || EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (lookAt > 0.0 && EditorApplication.timeSinceStartup >= lookAt) { lookAt = 0.0; Filter(); uses.Begin(catalogs, Labels); }
            if (uses.IsWorking && uses.Step(8)) Filter();
        }

        /// <summary>For tests: looks through everything now.</summary>
        internal void Finish() { while (uses.IsWorking) uses.Step(1000); Filter(); }
        internal IReadOnlyList<PartLabel> Shown => shown;
        internal string WhoUses(string number) => Who(Labels.First(l => l.number == number));
        internal void Type(string wanted) { text = wanted; Filter(); }
        #endregion
    }
}
