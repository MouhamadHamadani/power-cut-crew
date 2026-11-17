using UnityEngine;

namespace PowerCutCrew.Core
{
    /// <summary>Keeps a sprite facing the camera (the soft halo round a lit lamp).</summary>
    public class Billboard : MonoBehaviour
    {
        private void LateUpdate()
        {
            Camera cam = Camera.main;
            if (cam != null) { transform.rotation = cam.transform.rotation; }
        }
    }
}
