using LazyDude.Animation;
using UnityEngine;

namespace LazyDude.Tests
{
    /// <summary>The attack of a game, for the tests of new attacks.</summary>
    class AttackSample : ScriptableObject
    {
        public MontageAsset montage;
        public string section = "";
        public float damage = 1f;
    }
}
