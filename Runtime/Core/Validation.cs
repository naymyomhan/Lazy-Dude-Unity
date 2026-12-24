using System.Collections.Generic;
using UnityEngine;

namespace LazyDude
{
    /// <summary>A field that must be set. The Inspector marks it, and Data Validation reports it, while it is empty.</summary>
    [System.AttributeUsage(System.AttributeTargets.Field)]
    public sealed class RequiredAttribute : PropertyAttribute { }

    /// <summary>A component or asset that knows when its settings make no sense. Data Validation asks it.</summary>
    public interface IValidated
    {
        /// <summary>Adds one sentence per mistake that says what to do.</summary>
        void Validate(List<string> problems);
    }
}
