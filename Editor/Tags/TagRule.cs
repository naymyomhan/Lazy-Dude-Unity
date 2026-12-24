using LazyDude.EditorTools;
using UnityEditor;

namespace LazyDude.Tags.EditorTools
{
    /// <summary>Finds tags that nobody declares, for example after one was deleted.</summary>
    class TagRule : ValidationRule
    {
        public override string Check(SerializedProperty field)
        {
            if (field.type != nameof(GameplayTag) || field.propertyType != SerializedPropertyType.Generic || field.isArray) return null;
            string name = field.FindPropertyRelative("tagName").stringValue;
            if (name == "") return null;
            if (!GameplayTag.IsValidName(name)) return $"'{name}' is not a tag name.";
            return TagDatabase.Knows(new GameplayTag(name)) ? null : $"the tag '{name}' is not in a tag library or in code. Add it in Tools > LazyDude > Gameplay Tags, or choose another one.";
        }
    }
}
