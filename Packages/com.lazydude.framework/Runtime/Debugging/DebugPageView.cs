using UnityEngine;
using UnityEngine.UIElements;

namespace LazyDude.Debugging
{
    /// <summary>Shows the lines of a <see cref="DebugPage"/>; for the game view and for editor windows.</summary>
    public class DebugPageView : VisualElement
    {
        /// <summary>The styles of the debugger.</summary>
        public static StyleSheet Styles => Resources.Load<StyleSheet>("LazyDude/DebuggerStyle");

        /// <summary>An empty view.</summary>
        public DebugPageView()
        {
            styleSheets.Add(Styles);
            AddToClassList("debug-page");
        }

        /// <summary>Shows a page. Elements are used again, so this can be called often.</summary>
        public void Show(DebugPage page)
        {
            while (childCount < page.Lines.Count) Add(new LineView());
            for (int i = 0; i < childCount; i++)
            {
                bool used = i < page.Lines.Count;
                ElementAt(i).style.display = used ? DisplayStyle.Flex : DisplayStyle.None;
                if (used) ((LineView)ElementAt(i)).Show(page.Lines[i]);
            }
        }

        class LineView : VisualElement
        {
            readonly Label title = new Label(), value = new Label(), barText = new Label();
            readonly VisualElement bar = new VisualElement(), fill = new VisualElement();

            public LineView()
            {
                pickingMode = PickingMode.Ignore;
                title.AddToClassList("debug-page__name");
                value.AddToClassList("debug-page__value");
                bar.AddToClassList("debug-page__bar");
                fill.AddToClassList("debug-page__fill");
                bar.Add(fill);
                bar.Add(barText);
                Add(title);
                Add(value);
                Add(bar);
            }

            public void Show(DebugPage.Line line)
            {
                bool heading = line.Kind == DebugPage.LineKind.Title || line.Kind == DebugPage.LineKind.Group;
                EnableInClassList("debug-page__title", line.Kind == DebugPage.LineKind.Title);
                EnableInClassList("debug-page__group", line.Kind == DebugPage.LineKind.Group);
                EnableInClassList("debug-page__row", !heading);
                title.EnableInClassList("debug-page__name", !heading);
                title.text = line.Name;
                value.style.display = line.Kind == DebugPage.LineKind.Row ? DisplayStyle.Flex : DisplayStyle.None;
                bar.style.display = line.Kind == DebugPage.LineKind.Bar ? DisplayStyle.Flex : DisplayStyle.None;
                value.text = barText.text = line.Value;
                value.style.color = line.Color;
                fill.style.backgroundColor = line.Color;
                fill.style.width = Length.Percent(line.Fill * 100f);
            }
        }
    }
}
