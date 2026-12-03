using UnityEngine;
using UnityEngine.SceneManagement;

namespace Sandwright.View
{
    public sealed class BootLoader : MonoBehaviour
    {
        void Awake()
        {
            Screen.autorotateToPortrait = false;
            Screen.autorotateToPortraitUpsideDown = false;
            Screen.autorotateToLandscapeLeft = true;
            Screen.autorotateToLandscapeRight = true;
            Screen.orientation = ScreenOrientation.LandscapeLeft;
            SceneManager.LoadScene("Lot");
        }
    }
}
