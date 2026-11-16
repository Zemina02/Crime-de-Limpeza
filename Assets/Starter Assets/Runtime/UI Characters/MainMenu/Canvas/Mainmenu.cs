
using UnityEngine;
using UnityEngine.SceneManagement;
using System.Collections.Generic;

public class MainMenuManager : MonoBehaviour
{
    [Header("Menu Prefabs")]
    [SerializeField] private GameObject mainMenu;
    [SerializeField] private GameObject mapChoiceMenu;
    [SerializeField] private GameObject howToPlayMenu;

    [Header("Menu Container")]
    [SerializeField] private Transform menuContainer;

    // Keeps track of menu navigation
    private Stack<GameObject> menuHistory = new Stack<GameObject>();

    private void Awake()
    {
        if (menuContainer == null)
        {
            Debug.LogError("Menu container is not assigned! POE NA SCENE O MENUBOX");
            return;
        }
        // Start with the main menu
        GameObject menu = Instantiate(
            mainMenu,
            menuContainer,
            false
        );
        MenuButton[] buttons =
        menu.GetComponentsInChildren<MenuButton>(true);

        foreach (MenuButton button in buttons)
        {
            button.Initialize(this);
        }



        menuHistory.Push(menu);
    }

    // Opens a new menu
    public void OpenMenu(GameObject menuPrefab)
{
    Debug.Log("Opening menu...");

    if (menuContainer == null)
    {
        Debug.LogError("MenuContainer is NULL!");
        return;
    }

    if (menuPrefab == null)
    {
        Debug.LogError("MenuPrefab is NULL!");
        return;
    }

    if (menuHistory.Count > 0)
    {
        menuHistory.Peek().SetActive(false);
    }

    GameObject newMenu = Instantiate(
        menuPrefab,
        menuContainer,
        false
    );

        MenuButton[] buttons =
        newMenu.GetComponentsInChildren<MenuButton>(true);

        foreach (MenuButton button in buttons)
        {
            button.Initialize(this);
        }

        menuHistory.Push(newMenu);

}
    public void GoBack()
    {
        // Don't go back if we're already at the main menu
        if (menuHistory.Count <= 1)
            return;

        // Remove current menu
        GameObject currentMenu = menuHistory.Pop();
        Destroy(currentMenu);

        // Reactivate previous menu
        GameObject previousMenu = menuHistory.Peek();
        previousMenu.SetActive(true);
    }


    public void LoadMapChoice()
    {
        OpenMenu(mapChoiceMenu);
    }

    public void LoadHowToPlay()
    {
        OpenMenu(howToPlayMenu);
    }

    public void LoadMap1()
    {
        SceneManager.LoadScene("House_final");
    }

    public void LoadMap2()
    {
        SceneManager.LoadScene("House_Backyard");
    }

    public void QuitGame()
    {
        Application.Quit();
        Debug.Log("Game Closed");
    }
}
