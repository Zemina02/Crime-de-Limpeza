using UnityEngine;
using System.Collections.Generic;

public class MainMenuManager : MonoBehaviour
{
    [Header("Menu Prefabs")]
    [SerializeField] private GameObject mainMenu;
    [SerializeField] private GameObject howToPlayMenu;
    [SerializeField] private GameObject joinMenu;
    [SerializeField] private GameObject lobbyMenu;

    [Header("Menu Container")]
    [SerializeField] private Transform menuContainer;

    // Keeps track of menu navigation
    private Stack<GameObject> menuHistory = new Stack<GameObject>();

    private void Awake()
    {
        // Start with the main menu
        OpenMenu(mainMenu);
    }

    // Opens a new menu
    public void OpenMenu(GameObject menuPrefab)
    {
        if (menuContainer == null)
        {
            Debug.LogError("Menu container is not assigned! POE NA SCENE O MENUBOX");
            return;
        }

        if (menuPrefab == null)
        {
            Debug.LogError("MenuPrefab is NULL!");
            return;
        }

        if (menuHistory.Count > 0)
            menuHistory.Peek().SetActive(false);

        GameObject newMenu = Instantiate(menuPrefab, menuContainer, false);

        foreach (MenuButton button in newMenu.GetComponentsInChildren<MenuButton>(true))
            button.Initialize(this);

        if (newMenu.TryGetComponent(out JoinMenu join)) join.Initialize(this);
        if (newMenu.TryGetComponent(out LobbyMenu lobby)) lobby.Initialize(this);

        menuHistory.Push(newMenu);
    }

    public void GoBack()
    {
        // Don't go back if we're already at the main menu
        if (menuHistory.Count <= 1)
            return;

        // Sair de um menu também desliga a rede (se estiver ligada)
        LobbyNetworkManager.Instance.Leave();

        // Remove current menu (desativado já, para não correr mais Updates)
        GameObject currentMenu = menuHistory.Pop();
        currentMenu.SetActive(false);
        Destroy(currentMenu);

        // Reactivate previous menu
        menuHistory.Peek().SetActive(true);
    }

    public void LoadHowToPlay() => OpenMenu(howToPlayMenu);
    public void LoadJoinMenu() => OpenMenu(joinMenu);
    public void OpenLobby() => OpenMenu(lobbyMenu);

    // Cria o servidor e abre o lobby, onde se vota o mapa
    public void HostGame()
    {
        LobbyNetworkManager.Instance.CreateServer();
        OpenLobby();
    }

    public void QuitGame()
    {
        Application.Quit();
        Debug.Log("Game Closed");
    }
}
