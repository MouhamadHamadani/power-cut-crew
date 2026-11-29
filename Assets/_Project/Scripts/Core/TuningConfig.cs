using UnityEngine;

namespace PowerCutCrew.Core
{
    /// <summary>
    /// Base class for every tuning asset. All tunable numbers live in config assets, never in code.
    /// Pattern:
    /// <code>
    /// [CreateAssetMenu(menuName = "Power Cut Crew/Config/Generator", fileName = "GeneratorConfig")]
    /// public class GeneratorConfig : TuningConfig
    /// {
    ///     public float MaxAmps = 30f;
    /// }
    /// </code>
    /// </summary>
    public abstract class TuningConfig : ScriptableObject
    {
        /// <summary>
        /// The code defaults, used when the asset is missing from Resources. Every tunable must live in an asset the owner can edit (run Power Cut Crew > Setup > Tuning assets),
        /// so a missing one is logged: once per type.
        /// </summary>
        protected static T Fallback<T>() where T : TuningConfig
        {
            Debug.LogWarning($"[Tuning] {typeof(T).Name} has no asset in Resources: using the code defaults (run Power Cut Crew > Setup > Tuning assets)");
            return CreateInstance<T>();
        }
    }
}
