using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

namespace LazyDude.EditorTools
{
    /// <summary>Says at the top of an Inspector in words what an asset does, and what is wrong with it.</summary>
    public class SummaryBox : VisualElement
    {
        readonly Func<string> describe;
        readonly Func<IEnumerable<string>> problems;

        /// <summary>Follows the asset while it is edited.</summary>
        public SummaryBox(SerializedObject target, Func<string> describe, Func<IEnumerable<string>> problems)
        {
            (this.describe, this.problems) = (describe, problems);
            this.TrackSerializedObjectValue(target, _ => Refresh());
            Refresh();
        }

        void Refresh()
        {
            Clear();
            Add(EditorUi.Box("summary", new Label(describe())));
            foreach (string problem in problems()) Add(EditorUi.Box("summary summary--problem", new Label(problem)));
        }
    }
}
