using PowerCutCrew.Core;
using TMPro;
using UnityEngine;

namespace PowerCutCrew.Cables
{
    /// <summary>The small tag by an outlet that says what the cable on it can carry ("5A", "10A", "20A"), in the colour of its tier. Always facing the camera.</summary>
    public class CableReelTag : MonoBehaviour
    {
        [SerializeField] private TMP_Text _text;
        [SerializeField] private int _outlet;

        private int _shownAmps = -1;
        private int _shownTier = -1;

        private void Update()
        {
            IUpgradeLevels levels = UpgradeLevels.Current;
            int tier = levels != null ? levels.CableTier(_outlet) : 0;
            int amps = Mathf.RoundToInt(CableNet.RatingOf(_outlet, tier));
            if (amps != _shownAmps || tier != _shownTier)
            {
                _shownAmps = amps;
                _shownTier = tier;
                CableTuning t = CableTuning.Instance;
                _text.text = amps + "A";
                _text.color = t.TierColors[Mathf.Clamp(tier, 0, t.TierColors.Length - 1)];
                if (tier >= 2) { _text.color = new Color32(0xDD, 0xDD, 0xE8, 0xFF); }   // black cable: a readable tag on the dark reel
            }
        }

        private void LateUpdate()
        {
            Camera cam = Camera.main;
            if (cam != null) { transform.rotation = Quaternion.LookRotation(transform.position - cam.transform.position); }
        }
    }
}
