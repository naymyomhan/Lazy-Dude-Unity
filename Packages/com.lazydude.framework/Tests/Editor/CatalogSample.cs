using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace LazyDude.Tests
{
    /// <summary>An asset for the tests of the Data Catalog.</summary>
    class CatalogSample : ScriptableObject, IValidated
    {
        [Serializable] public class Group { public float angle = 1f, depth = 2f; }
        [Serializable] public class Choice { public Object what; [SerializeReference] public Choice again; }

        public float power = 1f;
        public int count;
        public Group guard = new Group();
        public List<Group> hits = new List<Group>();
        public CatalogSample next, other;
        // Ways to name another asset; hidden, since the tests of the pages count what is shown.
        [HideInInspector] public Material look;
        [HideInInspector] public Texture2D picture;
        [HideInInspector] public Object any;
        [HideInInspector] public List<Object> many = new List<Object>();
        [HideInInspector, SerializeReference] public Choice choice;
        public string mistake = "";
        [NonSerialized] public int validated;

        void OnValidate() => validated++;
        public void Validate(List<string> problems) { if (mistake != "") problems.Add(mistake); }
    }
}
