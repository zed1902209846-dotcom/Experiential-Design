using UnityEngine;
using UnityEngine.SceneManagement;

namespace SolarSystemAR
{
    public class MainMenuController : MonoBehaviour
    {
        private bool opening;

        public void StartExploration()
        {
            if (opening) return;
            var menu = GetComponent<MainMenuPresentation>();
            opening = true;
            menu.SetOpening(true);
            Time.timeScale = 1f;
            try
            {
                if (SceneManager.LoadSceneAsync(SceneNavigator.Scan) != null) return;
            }
            catch (System.Exception error)
            {
                Debug.LogException(error, this);
            }
            opening = false;
            menu.SetOpening(false);
        }
    }
}
