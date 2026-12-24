using LazyDude.Abilities;
using LazyDude.Saving;
using UnityEngine;

namespace LazyDude.Samples
{
    /// <summary>
    /// Breaks when it is hit. Its <see cref="SavedObject"/> remembers that it is gone, so it needs no code for saving.
    /// </summary>
    [RequireComponent(typeof(SavedObject))]
    public class ArenaPot : MonoBehaviour, IHittable
    {
        [SerializeField, Required] ParticleSystem shards;
        [SerializeField] OneShotSound sound = new OneShotSound();

        public bool TakeHit(in Blow blow)
        {
            OneShot.Play(shards, transform.position + Vector3.up * 0.3f, Quaternion.identity);
            sound.Play(transform.position);
            Destroy(gameObject);
            return true;
        }
    }
}
