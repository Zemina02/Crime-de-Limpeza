using UnityEngine;
using UnityEngine.UI;

namespace StarterAssets
{
public class MenuButton : MonoBehaviour
{
    // Os valores antigos mantêm a ordem para não alterar os botões já configurados no Inspector.
    public enum ButtonAction
    {
        OpenHowToPlay,
        GoBack,
        QuitGame,
        OpenJoin,
        HostGame,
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
            case ButtonAction.OpenHowToPlay: manager.LoadHowToPlay(); break;
            case ButtonAction.GoBack: manager.GoBack(); break;
            case ButtonAction.QuitGame: manager.QuitGame(); break;
            case ButtonAction.OpenJoin: manager.LoadJoinMenu(); break;
                Debug.LogWarning("Esta ação já não é usada: troca o botão para HostGame.");
                break;
        }
    }
}
}