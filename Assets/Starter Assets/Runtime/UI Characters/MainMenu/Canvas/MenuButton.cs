
using UnityEngine;
using UnityEngine.UI;

public class MenuButton : MonoBehaviour
{
    public enum ButtonAction
    {
        OpenMapChoice,
        OpenHowToPlay,
        GoBack,
        LoadMap1,
        LoadMap2,
        QuitGame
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
        GameAudioManager.PlayUiClick();

        if (manager == null)
        {
            Debug.LogError("MainMenuManager is missing!");
            return;
        }

        switch (action)
        {
            case ButtonAction.OpenMapChoice:
                manager.LoadMapChoice();
                break;

            case ButtonAction.OpenHowToPlay:
                manager.LoadHowToPlay();
                break;

            case ButtonAction.GoBack:
                manager.GoBack();
                break;

            case ButtonAction.LoadMap1:
                manager.LoadMap1();
                break;

            case ButtonAction.LoadMap2:
                manager.LoadMap2();
                break;

            case ButtonAction.QuitGame:
                manager.QuitGame();
                break;
        }
    }
}
