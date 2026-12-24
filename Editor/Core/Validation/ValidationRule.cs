using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace LazyDude.EditorTools
{
    /// <summary>
    /// A rule of Data Validation. Derive from it anywhere in an editor assembly and it is used; it needs a constructor
    /// without parameters. For a check that belongs to one component or asset, implement <see cref="IValidated"/> there.
    /// </summary>
    public abstract class ValidationRule
    {
        /// <summary>Looks at a whole component, GameObject or asset. One sentence per mistake, saying what to do.</summary>
        public virtual IEnumerable<string> Check(Object target) { yield break; }
        /// <summary>Looks at one field; null when it is right.</summary>
        public virtual string Check(SerializedProperty field) => null;
    }

    /// <summary>One mistake.</summary>
    public class ValidationProblem
    {
        /// <summary>Path of the asset or scene.</summary>
        public string Path { get; internal set; }
        /// <summary>The object inside it, for example "Body/Hand (Weapon)"; empty for an asset of its own.</summary>
        public string Place { get; internal set; }
        /// <summary>What is wrong and what to do.</summary>
        public string Text { get; internal set; }
        /// <summary>The object, while it is loaded.</summary>
        public Object Target { get; internal set; }

        /// <summary>All of it in one line.</summary>
        public override string ToString() => $"{Path}{(Place == "" ? "" : " > " + Place)}: {Text}";
    }
}
