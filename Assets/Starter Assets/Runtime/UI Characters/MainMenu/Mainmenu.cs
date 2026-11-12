
using UnityEngine;
using UnityEngine.SceneManagement;

public class MainMenuManager : MonoBehaviour
{
    public GameObject mainMenu;
    public GameObject mapChoiceMenu;
    public GameObject gobackButton;

    public void Awake()
    {
        // Inicialmente, exibir apenas o menu principal
        mainMenu.SetActive(true);
        mapChoiceMenu.SetActive(false);
        gobackButton.SetActive(false);
    }
    public void Loadmap1()
    {
        SceneManager.LoadScene("House_final");
    }

    public void Loadmap2()
    {
        SceneManager.LoadScene("House_Backyard");
    }
    public void QuitGame()
    {
        Application.Quit();
        Debug.Log("Game Closed");
    }

    public void LoadMapchoice()
    {
        mainMenu.SetActive(false);
        mapChoiceMenu.SetActive(true);
        gobackButton.SetActive(true);
    }

    public void GoBack()
    {
        mainMenu.SetActive(true);
        mapChoiceMenu.SetActive(false);
        gobackButton.SetActive(false);
    }
}
