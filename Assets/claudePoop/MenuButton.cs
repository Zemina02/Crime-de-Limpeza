using UnityEngine;
using UnityEngine.UI;

public class MenuButton : MonoBehaviour
{
    // Os valores antigos mantêm a ordem para não alterar os botões já configurados no Inspector.
    public enum ButtonAction
    {
        OpenMapChoice, // já não é usada (a votação é no lobby)
        OpenHowToPlay,
        GoBack,
        LoadMap1,      // já não é usada
        LoadMap2,      // já não é usada
        QuitGame,
        OpenJoin,
        HostGame       // nova
    }

    public ButtonAction action;

    private MainMenuManager manager;

    public void Initialize(MainMenuManager menuManager)
    {
        manager = menuManager;

        Button button = GetComponent<Button>();
        button.onClick.RemoveAllListeners();
        button.onClick.AddListener(ExecuteAction);
    }

    private void ExecuteAction()
    {
        if (manager == null)
        {
            Debug.LogError("MainMenuManager is missing!");
            return;
        }

        switch (action)
        {
            case ButtonAction.OpenHowToPlay: manager.LoadHowToPlay(); break;
            case ButtonAction.GoBack: manager.GoBack(); break;
            case ButtonAction.QuitGame: manager.QuitGame(); break;
            case ButtonAction.OpenJoin: manager.LoadJoinMenu(); break;
            case ButtonAction.HostGame: manager.HostGame(); break;

            case ButtonAction.OpenMapChoice:
            case ButtonAction.LoadMap1:
            case ButtonAction.LoadMap2:
                Debug.LogWarning("Esta ação já não é usada: troca o botão para HostGame.");
                break;
        }
    }
}
