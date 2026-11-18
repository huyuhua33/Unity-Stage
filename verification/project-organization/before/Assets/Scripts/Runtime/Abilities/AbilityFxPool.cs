using System;
using System.Collections.Generic;
using UnityEngine;

namespace OverMyDeadBody.Abilities
{
    // Authored in AbilityFx.prefab. Each actor instantiates one independent pool.
    public sealed class AbilityFxPool : MonoBehaviour
    {
        public const int RingCapacity = 8, GhostCapacity = 8, ParticleCapacity = 384;
        [SerializeField] private ParticleSystem sparks;
        [SerializeField] private TrailRenderer ribbon;
        [SerializeField] private LineRenderer[] pulses = new LineRenderer[RingCapacity];
        [SerializeField] private SpriteRenderer[] afterimages = new SpriteRenderer[GhostCapacity];
        public ParticleSystem Sparks => sparks;
        public TrailRenderer Ribbon => ribbon;
        public IReadOnlyList<LineRenderer> Pulses => pulses;
        public IReadOnlyList<SpriteRenderer> Afterimages => afterimages;
        public bool IsValid
        {
            get
            {
                if (sparks == null || ribbon == null || pulses.Length != RingCapacity || afterimages.Length != GhostCapacity) return false;
                foreach (LineRenderer pulse in pulses) if (pulse == null) return false;
                foreach (SpriteRenderer image in afterimages) if (image == null) return false;
                return true;
            }
        }
        public void Bind(AbilityFxProfile profile, SpriteRenderer actor)
        {
            if (!IsValid) throw new InvalidOperationException("AbilityFx prefab has missing pool references.");
            int layer = actor != null ? actor.sortingLayerID : 0;
            int order = actor != null ? actor.sortingOrder : 15;
            sparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var renderer = sparks.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = profile.ParticleMaterial;
            renderer.sortingLayerID = layer;
            renderer.sortingOrder = order + 2;
            ribbon.sharedMaterial = profile.RibbonMaterial;
            ribbon.sortingLayerID = layer;
            ribbon.sortingOrder = order - 1;
            ribbon.emitting = false;
            ribbon.Clear();
            foreach (LineRenderer pulse in pulses)
            {
                pulse.sharedMaterial = profile.RibbonMaterial;
                pulse.sortingLayerID = layer;
                pulse.sortingOrder = order + 1;
                pulse.enabled = false;
            }
            foreach (SpriteRenderer image in afterimages)
            {
                if (actor != null) image.sharedMaterial = actor.sharedMaterial;
                image.sortingLayerID = layer;
                image.sortingOrder = order - 2;
                image.enabled = false;
            }
        }
    }
}
