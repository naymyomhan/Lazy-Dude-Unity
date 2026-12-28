using System;
using System.Collections.Generic;
using UnityEngine;

namespace LazyDude.Tests
{
    /// <summary>An asset for the tests of the Data Catalog.</summary>
    class CatalogSample : ScriptableObject, IValidated
    {
        [Serializable] public class Group { public float angle = 1f, depth = 2f; }

        public float power = 1f;
        public int count;
        public Group guard = new Group();
        public List<Group> hits = new List<Group>();
        public CatalogSample next, other;
        public string mistake = "";
        [NonSerialized] public int validated;

        void OnValidate() => validated++;
        public void Validate(List<string> problems) { if (mistake != "") problems.Add(mistake); }
    }
}
