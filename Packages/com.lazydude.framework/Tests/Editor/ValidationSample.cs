using System;
using System.Collections.Generic;
using UnityEngine;

namespace LazyDude.Tests
{
    /// <summary>An asset with every kind of mistake.</summary>
    class ValidationSample : ScriptableObject, IValidated
    {
        [Serializable] public class Part { [Required] public string name = ""; }

        [Required] public Transform target;
        public Material reference;
        public Part[] parts = Array.Empty<Part>();
        public string mistake = "";

        public void Validate(List<string> problems) { if (mistake != "") problems.Add(mistake); }
    }
}
