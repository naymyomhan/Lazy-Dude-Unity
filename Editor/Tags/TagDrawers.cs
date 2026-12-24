using System.Reflection;
using LazyDude.EditorTools;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

namespace LazyDude.Tags.EditorTools
{
    /// <summary>One tag: a button that opens the picker.</summary>
    public class GameplayTagField : BaseField<string>
    {
        readonly Button button;

        /// <param name="filter">Only offers these tags and everything below them; null for all.</param>
        public GameplayTagField(string label, string[] filter = null) : this(label, new VisualElement(), filter) { }

        GameplayTagField(string label, VisualElement input, string[] filter) : base(label, input)
        {
            EditorUi.Style(this);
            AddToClassList(alignedFieldUssClassName);
            input.style.flexDirection = FlexDirection.Row;
            button = new Button(() => TagPicker.PickOne(input, Current, filter, tag => value = tag.Name));
            button.AddToClassList("tag-field__button");
            var clear = EditorUi.Button("×", "No tag", () => value = "");
            input.Add(button);
            input.Add(clear);
            SetValueWithoutNotify("");
        }

        GameplayTag Current => GameplayTag.IsValidName(value) ? new GameplayTag(value) : GameplayTag.None;

        /// <inheritdoc/>
        public override void SetValueWithoutNotify(string newValue)
        {
            base.SetValueWithoutNotify(newValue);
            var tag = Current;
            bool unknown = tag.IsValid && !TagDatabase.Knows(tag);
            button.text = tag.ToString();
            button.tooltip = unknown ? "This tag is in no library. Pick another one, or add it in Tools > LazyDude > Gameplay Tags." : TagDatabase.Find(tag)?.comment;
            button.EnableInClassList("tag-field__button--unknown", unknown);
            button.EnableInClassList("tag-field__button--none", !tag.IsValid);
        }
    }

    /// <summary>Several tags as chips, with a button that opens the picker.</summary>
    public class GameplayTagContainerField : BaseField<string>
    {
        readonly SerializedProperty tags;
        readonly VisualElement chips;
        readonly string[] filter;

        /// <param name="tags">The list inside a <see cref="GameplayTagContainer"/>.</param>
        public GameplayTagContainerField(string label, SerializedProperty tags, string[] filter = null) : this(label, new VisualElement(), tags, filter) { }

        GameplayTagContainerField(string label, VisualElement chips, SerializedProperty tags, string[] filter) : base(label, chips)
        {
            this.tags = tags;
            this.chips = chips;
            this.filter = filter;
            EditorUi.Style(this);
            AddToClassList(alignedFieldUssClassName);
            chips.AddToClassList("chips");
            this.TrackPropertyValue(tags, _ => Rebuild());
            Rebuild();
        }

        void Rebuild()
        {
            chips.Clear();
            for (int i = 0; i < tags.arraySize; i++)
            {
                var tag = new GameplayTag(NameAt(i));
                var chip = EditorUi.Box("chip", new Label(tag.Name));
                var remove = EditorUi.Button("×", "Remove", () => Set(tag, false));
                remove.AddToClassList("chip__remove");
                chip.Add(remove);
                bool known = TagDatabase.Knows(tag);
                chip.EnableInClassList("chip--unknown", !known);
                chip.tooltip = known ? TagDatabase.Find(tag).comment : "This tag is in no library.";
                chips.Add(chip);
            }
            var add = new Button { text = tags.arraySize == 0 ? "+ Add tags" : "+" };
            add.clicked += () => TagPicker.PickMany(chips, tag => IndexOf(tag) >= 0, filter, Set);
            add.AddToClassList("chip__add");
            chips.Add(add);
        }

        string NameAt(int index)
        {
            string name = tags.GetArrayElementAtIndex(index).FindPropertyRelative("tagName").stringValue;
            return GameplayTag.IsValidName(name) ? name : "Invalid";
        }

        int IndexOf(GameplayTag tag)
        {
            for (int i = 0; i < tags.arraySize; i++) if (NameAt(i) == tag.Name) return i;
            return -1;
        }

        void Set(GameplayTag tag, bool there)
        {
            tags.serializedObject.Update();
            int index = IndexOf(tag);
            if (there == index >= 0) return;
            if (there)
            {
                tags.arraySize++;
                tags.GetArrayElementAtIndex(tags.arraySize - 1).FindPropertyRelative("tagName").stringValue = tag.Name;
            }
            else tags.DeleteArrayElementAtIndex(index);
            tags.serializedObject.ApplyModifiedProperties();
            Rebuild();
        }
    }

    [CustomPropertyDrawer(typeof(GameplayTag))]
    class TagDrawer : PropertyDrawer
    {
        public override VisualElement CreatePropertyGUI(SerializedProperty property)
        {
            var field = new GameplayTagField(preferredLabel, fieldInfo.GetCustomAttribute<TagFilterAttribute>()?.Parents);
            field.BindProperty(property.FindPropertyRelative("tagName"));
            return field;
        }
    }

    [CustomPropertyDrawer(typeof(GameplayTagContainer))]
    class TagContainerDrawer : PropertyDrawer
    {
        public override VisualElement CreatePropertyGUI(SerializedProperty property)
            => new GameplayTagContainerField(preferredLabel, property.FindPropertyRelative("tags"), fieldInfo.GetCustomAttribute<TagFilterAttribute>()?.Parents) { tooltip = property.tooltip };
    }

    /// <summary>A condition as one readable line that unfolds to its three lists.</summary>
    [CustomPropertyDrawer(typeof(GameplayTagQuery))]
    class TagQueryDrawer : PropertyDrawer
    {
        public override VisualElement CreatePropertyGUI(SerializedProperty property)
        {
            property = property.Copy();
            string label = preferredLabel;
            var foldout = new Foldout { tooltip = property.tooltip };
            foreach (var (name, text) in new[] { ("all", "All of"), ("any", "Any of"), ("none", "None of") }) foldout.Add(new PropertyField(property.FindPropertyRelative(name), text));
            foldout.TrackPropertyValue(property, _ => Refresh());
            Refresh();
            foldout.value = !((GameplayTagQuery)property.boxedValue).IsEmpty;
            return foldout;

            void Refresh()
            {
                var query = (GameplayTagQuery)property.boxedValue;
                foldout.text = $"{label}: {(query.IsEmpty ? "always" : query.ToString())}";
            }
        }
    }
}
