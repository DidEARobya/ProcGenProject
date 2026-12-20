using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Serialization;

public class PauseMenu : MonoBehaviour
{
    [FormerlySerializedAs("resumeButton")]
    [SerializeField]
    public Button ResumeButton;
    [FormerlySerializedAs("quitButton")]
    [SerializeField]
    public Button QuitButton;

    public void ResumeGame()
    {
        gameObject.SetActive(false);
        Cursor.lockState = CursorLockMode.Locked;
        Time.timeScale = 1.0f;
    }

    public void QuitGame()
    {
        Destroy(WorldSettings.Instance.gameObject);
        SceneManager.LoadScene(0);
    }
}
