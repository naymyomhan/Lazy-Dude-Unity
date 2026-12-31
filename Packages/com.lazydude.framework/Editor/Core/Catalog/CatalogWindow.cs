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
    /// Tools > LazyDude > Data Catalog: lists of the things that a game is made of, and a page for each of them with everything
    /// that belongs to it. It keeps nothing itself: what is changed on a page is changed in the assets.
    /// </summary>
    class CatalogWindow : EditorWindow
    {
        const string FoldKey = "LazyDude.Catalog.Fold.";
        const int MaxNames = 5;
        const double Settle = 0.8;   // seconds without a change before everything is looked through again

        [SerializeField] string chosenCatalog = "";
        [SerializeField] Object entry;
        [SerializeField] Object beside;   // compared with the entry at a glance
        [SerializeField] bool all;
        [SerializeField] List<CatalogMade> made = new List<CatalogMade>();

        IReadOnlyList<DataCatalog> catalogs = Array.Empty<DataCatalog>();
        List<Object> entries = new List<Object>(), shown = new List<Object>();
        readonly CatalogIndex index = new CatalogIndex();
        readonly List<(CatalogCard card, VisualElement box)> shares = new List<(CatalogCard, VisualElement)>();
        readonly List<CatalogMade> unused = new List<CatalogMade>();
        readonly HashSet<CatalogCard> built = new HashSet<CatalogCard>();
        CatalogPage page;
        FilesCard files;
        GlanceCard glance;
        DataCatalog catalog;
        readonly Dictionary<CatalogCard, Foldout> folds = new Dictionary<CatalogCard, Foldout>();
        HashSet<Object> borders;
        VisualElement tabs, problems, usedBy, leftOver, madeOf;
        ToolbarSearchField search;
        Button compare, create, delete;
        ListView list;
        ScrollView content;
        bool stale;
        int edits;
        double lookAt;

        [MenuItem(EditorUi.Menu + "Data Catalog")]
        static void Open() => GetWindow<CatalogWindow>("Data Catalog").minSize = new Vector2(640f, 320f);

        #region Life
        void OnEnable()
        {
            Undo.undoRedoPerformed += OnUndo;
            EditorApplication.projectChanged += Read;
            ObjectChangeEvents.changesPublished += OnChanges;
            EditorApplication.update += Work;
        }

        void OnDisable()
        {
            Undo.undoRedoPerformed -= OnUndo;
            EditorApplication.projectChanged -= Read;
            ObjectChangeEvents.changesPublished -= OnChanges;
            EditorApplication.update -= Work;
        }

        void OnDestroy() { foreach (var one in made) DestroyImmediate(one); }

        void CreateGUI() => Begin(DataCatalog.All(), entry);

        /// <summary>Builds the window with these lists.</summary>
        internal void Begin(IReadOnlyList<DataCatalog> lists, Object first)
        {
            rootVisualElement.Clear();
            rootVisualElement.styleSheets.Clear();
            EditorUi.Style(rootVisualElement);
            (catalogs, catalog) = (lists, null);
            if (catalogs.Count == 0)
            {
                rootVisualElement.Add(EditorUi.Empty("There is no list yet. Derive a class from DataCatalog<T> in an editor script, for a kind of asset or for a component of your prefabs, and say in Describe what is on the page of one."));
                return;
            }
            tabs = EditorUi.Box("catalog__tabs");
            search = new ToolbarSearchField { tooltip = "Show only entries with this text" };
            search.style.width = StyleKeyword.Auto;
            search.RegisterValueChangedCallback(_ => { Filter(); if (all) ShowPage(); });
            list = new ListView { fixedItemHeight = 24f, selectionType = SelectionType.Single, makeItem = EditorUi.ListItem, bindItem = BindRow };
            list.AddToClassList("tool__list");
            list.selectionChanged += _ => { if (list.selectedIndex >= 0 && (all || shown[list.selectedIndex] != entry)) Select(catalog, shown[list.selectedIndex]); };
            compare = EditorUi.Button("Compare", "All of the list beside each other. The search leaves out the others.", () => Select(catalog, entry, true));
            create = EditorUi.Button("New…", "Makes a new one like one of these, with the files that belong to it.", () => CatalogNewWindow.Open(catalog, catalogs, entry, Arrive));
            delete = EditorUi.Button("Delete…", "Moves it to the trash, with the files that only it uses.", () => CatalogRemovalWindow.Open(catalogs, CatalogGraph.Main(entry), catalog.Name(entry)));
            content = new ScrollView();
            content.AddToClassList("tool__grow");
            rootVisualElement.Add(EditorUi.Split(0, 230f, TwoPaneSplitViewOrientation.Horizontal, "catalog", EditorUi.Box("tool__pane", tabs, search, EditorUi.Row(create, compare), list), EditorUi.Box("tool__pane catalog", content)));
            content.schedule.Execute(Tick).Every(200);
            Select(catalogs.FirstOrDefault(c => c.GetType().FullName == chosenCatalog) ?? catalogs[0], first, all);
        }
        #endregion

        #region The list
        /// <summary>Shows the page of an entry, or that of all, and its list.</summary>
        internal void Select(DataCatalog which, Object what, bool together = false)
        {
            bool other = which != catalog;
            (catalog, chosenCatalog, entry, all) = (which, which.GetType().FullName, what, together);
            if (other)
            {
                tabs.Clear();
                foreach (var one in catalogs)
                {
                    var tab = EditorUi.Button(one.Title, "", () => Select(one, null));
                    tab.EnableInClassList("catalog__tab--on", one == which);
                    tabs.Add(tab);
                }
                search.SetValueWithoutNotify("");
                Read();
            }
            else { Mark(); ShowPage(); }
        }

        // What is in the project may have changed.
        void Read()
        {
            if (list == null) return;
            entries = catalog.Entries();
            borders = null;
            if (!entries.Contains(entry)) entry = entries.FirstOrDefault();
            bool comparable = CatalogPage.OfAll(catalog, entries) is var about && (about.Cards.Count > 0 || about.Error != null);
            EditorUi.Show(compare, comparable);
            EditorUi.Show(create, catalog.Grows);
            all &= comparable;
            Filter();
            ShowPage();
            lookAt = 0.0;
            index.Begin(catalogs, entry, true);
        }

        void Filter()
        {
            shown = entries.Where(e => e && catalog.Name(e).IndexOf(search.value ?? "", StringComparison.OrdinalIgnoreCase) >= 0).ToList();
            list.itemsSource = shown;
            list.Rebuild();
            Mark();
        }

        void Mark()
        {
            list.SetSelectionWithoutNotify(!all && shown.Contains(entry) ? new[] { shown.IndexOf(entry) } : Array.Empty<int>());
            compare.EnableInClassList("catalog__tab--on", all);
        }

        void BindRow(VisualElement row, int at)
        {
            var one = shown[at];
            if (!one) return;
            var wrong = index.ProblemsOf(one);
            EditorUi.Bind(row, catalog.Name(one), wrong.Count == 0 ? "" : "⚠ " + wrong.Count);
            row.tooltip = AssetDatabase.GetAssetPath(one) + string.Concat(wrong.Select(p => "\n" + p));
        }
        #endregion

        #region The page
        void ShowPage()
        {
            var offset = content.scrollOffset;
            bool same = page != null && page.Entry == (all ? null : entry);
            content.Clear();
            shares.Clear();
            built.Clear();
            folds.Clear();
            (page, files, glance, stale) = (null, null, null, false);
            if (!entry) { content.Add(EditorUi.Empty(entries.Count == 0 ? $"There is nothing of the kind {catalog.EntryType.Name} in the project." : "Choose one on the left.")); return; }

            page = Describe();
            edits = page.Edits;
            content.Add(all ? EditorUi.Box("catalog__head", EditorUi.Text(shown.Count == entries.Count ? $"All {catalog.Title}" : $"{catalog.Title}, {shown.Count} of {entries.Count}", "catalog__title")) : Head());
            content.Add(usedBy = EditorUi.Box("chips"));
            content.Add(leftOver = new VisualElement());
            content.Add(problems = new VisualElement());
            if (catalog.MeasureOf(entry).Bars.Count > 0)
                content.Add(Card(glance = new GlanceCard(catalog, all ? shown : new List<Object> { entry }, all, beside != entry && entries.Contains(beside) ? beside : null, one => Select(catalog, one), one => { beside = one; ShowPage(); })));
            if (!all)
            {
                files = new FilesCard(catalog, entry, (where, who) => Select(where, who));
                files.Take(index.Graph);
                content.Add(Card(files));
            }
            content.Add(madeOf = EditorUi.Box("catalog__parts"));
            foreach (var card in page.Cards) content.Add(Card(card));
            ShowParts();
            Say();
            ShowUnused();
            // Only when the new content has its height the old place exists again.
            if (same) content.schedule.Execute(() => content.scrollOffset = offset).ExecuteLater(30);
        }

        CatalogPage Describe()
        {
            var made = all ? CatalogPage.OfAll(catalog, shown) : CatalogPage.Of(catalog, entry);
            (made.Shown, made.Catalogs, made.Made) = (one => Select(catalog, one), catalogs, Take);
            return made;
        }

        VisualElement Head()
        {
            var main = entry is Component part ? part.gameObject : entry;
            var name = EditorUi.Text(catalog.Name(entry), "catalog__title");
            name.tooltip = AssetDatabase.GetAssetPath(entry);
            var head = EditorUi.Box("catalog__head", new Image { image = AssetPreview.GetMiniThumbnail(main) }, name,
                EditorUi.Button("Select", "Selects it, so that the Inspector shows it.", () => { Selection.activeObject = main; EditorGUIUtility.PingObject(main); }));
            if (main is GameObject) head.Add(EditorUi.Button("Open Prefab", "Opens the prefab, to change its model and its parts.", () => AssetDatabase.OpenAsset(main)));
            if (catalog.Grows) head.Add(delete);
            return head;
        }

        // The one that was just made.
        void Arrive(Object made)
        {
            (entry, all) = (made, false);
            search.SetValueWithoutNotify("");
            Read();
            if (entry == made) list.ScrollToItem(shown.IndexOf(made));
            else ShowNotification(new GUIContent($"{made.name} is made, but this list leaves it out."));
            EditorGUIUtility.PingObject(made);
        }

        VisualElement Card(CatalogCard card)
        {
            bool rest = card is RestCard;
            string key = FoldKey + chosenCatalog + (all ? ".All." : ".") + (rest ? "Rest" : card.Title);
            var fold = new Foldout { text = card.Title, value = EditorPrefs.GetBool(key, !rest) };
            fold.AddToClassList("catalog__card");
            var share = EditorUi.Box("catalog__share-row");
            fold.Add(share);
            folds[card] = fold;
            shares.Add((card, share));
            // What is folded is only built when it is opened.
            void Fill()
            {
                if (!fold.value || !built.Add(card)) return;
                try { fold.Add(card.Build()); }
                catch (Exception e) { fold.Add(CatalogCard.Problem($"This card could not be shown: {e.Message}")); Debug.LogException(e); }
            }
            fold.RegisterValueChangedCallback(e =>
            {
                if (e.target != fold) return;
                EditorPrefs.SetBool(key, e.newValue);
                Fill();
            });
            Fill();
            return EditorUi.Box("section", fold);
        }

        // What the look through all entries has found out.
        void Say()
        {
            if (page == null) return;
            files?.Take(index.Graph);
            problems.Clear();
            var wrong = all ? Array.Empty<string>() : index.ProblemsOf(entry);
            if (page.Error != null && !wrong.Contains(page.Error)) problems.Add(CatalogCard.Problem(page.Error));
            foreach (string text in wrong) problems.Add(CatalogCard.Problem(text));
            usedBy.Clear();
            var users = all ? new List<(DataCatalog catalog, Object entry)>() : index.UsersOf(entry, entry).ToList();
            EditorUi.Show(usedBy, users.Count > 0);
            if (users.Count > 0) usedBy.Add(EditorUi.Hint("Used by"));
            foreach (var (where, who) in users) usedBy.Add(EditorUi.Button(where.Name(who), $"Shows its page in {where.Title}.", () => Select(where, who)));
            foreach (var (card, box) in shares)
            {
                var assets = card.Assets.Where(a => a && (all || a != entry)).Distinct().ToList();
                var shared = assets.GroupBy(Users).Where(g => g.Key != "").ToList();
                EditorUi.Show(box, shared.Count > 0);
                box.Clear();
                box.Add(EditorUi.Text("What you change here changes there as well: " + string.Join(";  ", shared.Select(g => g.Key + (assets.Count == 1 ? "" : g.Count() == assets.Count ? " (all of them)" : $" ({string.Join(", ", g.Select(a => a.name))})"))), "catalog__share"));
                // What is in a list itself is made anew there.
                var free = all ? new List<Object>() : shared.SelectMany(g => g).Where(a => !index.IsOfEntry(a)).ToList();
                if (card.Offer(free, MakeOwn) || free.Count == 0) continue;
                Button own = null;
                own = EditorUi.Button(CatalogCard.OwnText, CatalogCard.OwnTip, () =>
                {
                    if (free.Count == 1) MakeOwn(free[0]);
                    else EditorUi.DropDown(own, free.Select(a => (a.name, false, (Action)(() => MakeOwn(a)))).ToArray());
                });
                box.Add(own);
            }

            // Beside each other everybody is on the page; there it only matters who shares.
            string Users(Object asset) => all && index.UsersOf(asset, null).Count() < 2 ? "" : string.Join(", ", index.UsersOf(asset, all ? null : entry).GroupBy(u => u.catalog).Select(g => (g.Key == catalog ? "" : g.Key.Title + " › ") + Names(g.Select(u => g.Key.Name(u.entry)).ToList())));
            static string Names(List<string> all) => string.Join(", ", all.Take(MaxNames)) + (all.Count > MaxNames ? $" and {all.Count - MaxNames} more" : "");
        }
        #endregion

        #region What it is made of
        // The parts that the entry uses, for a first look; a click leads to where they are.
        void ShowParts()
        {
            madeOf.Clear();
            var groups = PartLabels.All.SelectMany(a => a.groups).Where(g => g.onPages).ToList();
            EditorUi.Show(madeOf, !all && groups.Count > 0);
            if (all || groups.Count == 0) return;
            borders ??= catalogs.SelectMany(c => c.Entries()).Select(CatalogGraph.Main).ToHashSet();
            var finds = PartUses.Walk(entry, borders, new PartReader(PartLabels.All.SelectMany(a => a.labels))).SelectMany(f => f).ToLookup(f => f.Label);
            foreach (var group in groups)
            {
                var chips = finds.Where(f => PartLabels.GroupOf(f.Key) == group).OrderBy(f => f.Key.number, StringComparer.Ordinal)
                    .Select(f => (VisualElement)EditorUi.Chip(f.Key, chip => Lead(chip, f.ToList()))).ToArray();
                if (chips.Length > 0) madeOf.Add(EditorUi.Box("catalog__parts-row", EditorUi.Text(group.name, "catalog__parts-name"), EditorUi.Box("chips tool__grow", chips)));
            }
            EditorUi.Show(madeOf, madeOf.childCount > 0);
        }

        void Lead(VisualElement from, List<PartFind> to)
        {
            if (to.Count == 1) Go(to[0]);
            else EditorUi.DropDown(from, to.Select(f => (f.ToString().Replace('/', '\u2215'), false, (Action)(() => Go(f)))).ToArray());
        }

        /// <summary>Shows where on the page a part is, or opens it when it is not on the page.</summary>
        internal void Go(PartFind to)
        {
            var card = page.Cards.FirstOrDefault(c => c.Assets.Contains(to.Asset));
            if (card == null) { to.Open(); return; }
            folds[card].value = true;
            // What was folded has no place yet.
            content.schedule.Execute(() =>
            {
                var at = card.At(to.Asset, to.Place) ?? folds[card];
                content.ScrollTo(at);
                at.AddToClassList("catalog--found");
                at.schedule.Execute(() => at.RemoveFromClassList("catalog--found")).ExecuteLater(1500);
            }).ExecuteLater(50);
        }
        #endregion

        #region Its own
        void MakeOwn(Object asset)
        {
            if (!EditorApplication.isPlayingOrWillChangePlaymode) CatalogOwnWindow.Open(catalogs, entry, asset, (plan, files) => Take(CatalogMade.Of(plan.Entry, plan.Touched, files)));
        }

        /// <summary>The entry has files of its own now.</summary>
        internal void Take(CatalogMade files)
        {
            made.Add(files);
            Read();
            EditorGUIUtility.PingObject(files.files[0]);
        }

        // After Undo the files that were made for the entry are left over; Undo knows nothing of them.
        void ShowUnused()
        {
            leftOver.Clear();
            foreach (var one in unused.Where(u => entry && u.entry == CatalogGraph.Main(entry)))
                leftOver.Add(EditorUi.Box("summary", new Label($"Nobody uses {string.Join(", ", one.files.Where(f => f).Select(f => f.name))} any more: that was undone, the {(one.files.Count(f => f) == 1 ? "file is" : "files are")} still there."),
                    EditorUi.Button("Move to Trash", "It cannot be redone then.", () => Throw(one))));
        }

        /// <summary>Removes files that were made, and that nobody uses after Undo.</summary>
        internal void Throw(CatalogMade one)
        {
            var left = one.Remove(catalogs);
            if (left.Count > 0) { ShowNotification(new GUIContent("Not removed: " + string.Join("; ", left))); return; }
            unused.Remove(one);
            ShowUnused();
        }
        #endregion

        #region Following changes
        void OnUndo()
        {
            stale = true;
            unused.Clear();
            unused.AddRange(made.Where(m => m && m.Unused(catalogs).Count > 0));
            if (page != null) ShowUnused();
        }

        void OnChanges(ref ObjectChangeEventStream stream)
        {
            for (int i = 0; i < stream.length; i++)
                if (stream.GetEventType(i) is ObjectChangeKind.ChangeAssetObjectProperties or ObjectChangeKind.CreateAssetObject or ObjectChangeKind.DestroyAssetObject) { stale = true; return; }
        }

        void Tick()
        {
            // Files are not made and not deleted while the game runs.
            create.SetEnabled(!EditorApplication.isPlayingOrWillChangePlaymode);
            delete.SetEnabled(!EditorApplication.isPlayingOrWillChangePlaymode);
            if (page == null) return;
            if (!entry) { Read(); return; }
            if (stale || page.Edits != edits) Follow();
        }

        /// <summary>Takes over what has changed in the assets.</summary>
        internal void Follow()
        {
            var now = Describe();
            if (now.Shape == page.Shape)
            {
                for (int i = 0; i < page.Cards.Count; i++) if (built.Contains(page.Cards[i])) page.Cards[i].Refresh(now.Cards[i]);
                glance?.Follow();
                (stale, edits) = (false, page.Edits);
                ShowParts();
            }
            // A field that is typed into would be gone with the old page.
            else if (IsTyping) stale = true;
            else ShowPage();
            lookAt = EditorApplication.timeSinceStartup + Settle;
        }

        bool IsTyping => focusedWindow == this && rootVisualElement.focusController?.focusedElement is VisualElement at
            && (at.ClassListContains(TextField.inputUssClassName) || at.parent?.ClassListContains(TextField.inputUssClassName) == true || at.Q(className: TextField.inputUssClassName) != null);

        void Work()
        {
            if (list == null || EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (lookAt > 0.0 && EditorApplication.timeSinceStartup >= lookAt) { lookAt = 0.0; index.Begin(catalogs, entry, false); }
            if (!index.IsWorking || !index.Step(8)) return;
            Say();
            list.RefreshItems();
        }
        #endregion
    }
}
