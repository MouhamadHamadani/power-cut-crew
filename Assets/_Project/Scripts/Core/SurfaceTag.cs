using UnityEngine;

namespace PowerCutCrew.Core
{
    public enum SurfaceKind { Concrete = 0, Asphalt = 1, Metal = 2, Wood = 3, Dirt = 4 }

    /// <summary>What a piece of ground is made of (footstep sounds). Ground without a tag counts as concrete.</summary>
    public class SurfaceTag : MonoBehaviour
    {
        public SurfaceKind Kind = SurfaceKind.Concrete;
    }
}
