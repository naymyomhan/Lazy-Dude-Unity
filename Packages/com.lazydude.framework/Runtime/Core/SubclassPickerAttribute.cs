using System;
using UnityEngine;

namespace LazyDude
{
    /// <summary>
    /// Put next to [SerializeReference]: the Inspector then offers every class that fits the field, so data can hold
    /// your own kinds of things.
    /// </summary>
    [AttributeUsage(AttributeTargets.Field)]
    public sealed class SubclassPickerAttribute : PropertyAttribute { }
}
