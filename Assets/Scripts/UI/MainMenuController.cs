using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;
using AshenCrown.Core;
using AshenCrown.Audio;

namespace AshenCrown.UI
{
    /// <summary>
    /// Логика главного меню игры Ashen Crown.
    /// </summary>
    public class MainMenuController : MonoBehaviour
    {
        public GameObject guidePanel;
        public TextMeshProUGUI titleText;

        void Start()
        {
            Time.timeScale = 1f;
            if (guidePanel != null) guidePanel.SetActive(false);

            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.PlayMenuMusic();
            }
        }

        public void OnPlayClicked()
        {
            AudioManager.Instance?.PlayMenuConfirm();
            var session = GameSession.EnsureExists();
            session.ResetNewGame();
            SceneManager.LoadScene("Loc1_AshenWoods");
        }

        public void OnToggleGuideClicked()
        {
            AudioManager.Instance?.PlayMenuCursor();
            if (guidePanel != null)
            {
                guidePanel.SetActive(!guidePanel.activeSelf);
            }
        }

        public void OnQuitClicked()
        {
            Application.Quit();
        }
    }
}
