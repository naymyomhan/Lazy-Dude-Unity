using LazyDude.EditorTools;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

namespace LazyDude.AI.EditorTools
{
    /// <summary>One way in which a combo goes on, read as a sentence: this attack, after that one, so often, while the target is there.</summary>
    [CustomPropertyDrawer(typeof(FollowUpAttack))]
    class FollowUpAttackDrawer : PropertyDrawer
    {
        public override VisualElement CreatePropertyGUI(SerializedProperty property)
        {
            PropertyField Field(string name, string label) => new PropertyField(property.FindPropertyRelative(name), label);
            var box = EditorUi.Box("section",
                Field(nameof(FollowUpAttack.attack), "Goes On With"), Field(nameof(FollowUpAttack.after), "After"),
                Field(nameof(ComboBranch.chance), "Chance (%)"), Field(nameof(ComboBranch.from), "Target From (m)"), Field(nameof(ComboBranch.range), "To (m)"),
                Field(nameof(ComboBranch.sides), "Target Is"),
                new CardList(property.FindPropertyRelative(nameof(ComboBranch.conditions)), "Condition", typeof(StateCondition)));
            EditorUi.Style(box);
            return box;
        }
    }
}
