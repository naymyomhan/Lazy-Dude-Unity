using System;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace LazyDude.EditorTools
{
    /// <summary>
    /// An array as a stack of open cards, with one button to add. For short lists whose entries should be readable
    /// without unfolding each of them.
    /// </summary>
    public class CardList : VisualElement
    {
        readonly SerializedProperty array;
        readonly string addText;
        readonly Type baseType;
        readonly Func<SerializedProperty, VisualElement> make;
        readonly VisualElement cards = new VisualElement();
        int shown = -1;

        /// <param name="array">The array or list.</param>
        /// <param name="addText">Text of the button that adds an entry.</param>
        /// <param name="baseType">For [SerializeReference] arrays: the class that entries derive from.</param>
        /// <param name="make">Builds the content of an entry; null uses the entry's own drawer.</param>
        public CardList(SerializedProperty array, string addText, Type baseType = null, Func<SerializedProperty, VisualElement> make = null)
        {
            (this.array, this.addText, this.baseType, this.make) = (array.Copy(), addText, baseType, make);
            EditorUi.Style(this);
            AddToClassList("cards");
            Add(cards);
            Button add = null;
            add = EditorUi.Button("+ " + addText, null, () => AddEntry(add));
            add.AddToClassList("cards__add");
            Add(add);
            this.TrackPropertyValue(array, _ => { if (shown != this.array.arraySize) Rebuild(); });
            Rebuild();
        }

        void Rebuild()
        {
            cards.Clear();
            shown = array.arraySize;
            for (int i = 0; i < shown; i++)
            {
                int index = i;
                var element = array.GetArrayElementAtIndex(i);
                var content = make == null ? new PropertyField(element, "") : make(element);
                content.AddToClassList("card__content");
                Button more = null;
                more = EditorUi.IconButton("_Menu", "Move, duplicate or remove", () => Menu(index).DropDown(more.worldBound));
                more.AddToClassList("card__more");
                cards.Add(EditorUi.Box("card", content, more));
            }
            cards.Bind(array.serializedObject);
        }

        void AddEntry(VisualElement at)
        {
            if (baseType == null) { Change(() => { array.arraySize++; Reset(array.GetArrayElementAtIndex(array.arraySize - 1)); }); return; }
            var menu = new GenericMenu();
            foreach (var type in SubclassPicker.TypesFor(baseType))
                menu.AddItem(new GUIContent(SubclassPicker.NameOf(type, baseType)), false, () => Change(() =>
                {
                    array.arraySize++;
                    array.GetArrayElementAtIndex(array.arraySize - 1).managedReferenceValue = Activator.CreateInstance(type);
                }));
            if (menu.GetItemCount() == 0) menu.AddDisabledItem(new GUIContent($"No class derives from {baseType.Name} yet"));
            menu.DropDown(at.worldBound);
        }

        // Unity fills a new entry with a copy of the last one; a new one should be new.
        static void Reset(SerializedProperty element)
        {
            if (element.propertyType != SerializedPropertyType.Generic) return;
            var type = element.boxedValue?.GetType();
            if (type != null && type.GetConstructor(Type.EmptyTypes) != null) element.boxedValue = Activator.CreateInstance(type);
        }

        GenericMenu Menu(int index)
        {
            var menu = new GenericMenu();
            Item("Move Up", index > 0, () => array.MoveArrayElement(index, index - 1));
            Item("Move Down", index < array.arraySize - 1, () => array.MoveArrayElement(index, index + 1));
            Item("Duplicate", true, () => array.GetArrayElementAtIndex(index).DuplicateCommand());
            menu.AddSeparator("");
            Item("Remove", true, () => array.DeleteArrayElementAtIndex(index));
            return menu;

            void Item(string text, bool enabled, Action action)
            {
                if (enabled) menu.AddItem(new GUIContent(text), false, () => Change(action));
                else menu.AddDisabledItem(new GUIContent(text));
            }
        }

        void Change(Action change)
        {
            array.serializedObject.Update();
            change();
            array.serializedObject.ApplyModifiedProperties();
            Rebuild();
        }
    }
}
