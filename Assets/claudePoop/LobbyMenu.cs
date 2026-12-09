using System.Text;
using Mirror;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Na raiz do prefab do lobby. O botão "Sair" é um MenuButton com a ação GoBack.
public class LobbyMenu : MonoBehaviour
{
    [SerializeField] private TMP_Text playerListText;
    [SerializeField] private Button readyButton;
    [SerializeField] private Button startButton;

    private readonly StringBuilder text = new StringBuilder();
    private MainMenuManager menu;

    public void Initialize(MainMenuManager manager)
    {
        menu = manager;
        readyButton.onClick.AddListener(ToggleReady);
        startButton.onClick.AddListener(() => LobbyNetworkManager.Instance.StartGame());
    }

    private void Update()
    {
        // O host fechou o servidor ou a ligação caiu
        if (!NetworkClient.active)
        {
            menu.GoBack();
            return;
        }

        text.Clear();
        foreach (LobbyPlayer player in LobbyPlayer.All)
        {
            if (text.Length == 0) text.AppendLine($"Mapa: {player.mapName}");
            text.Append($"Jogador {player.number}")
                .Append(player.isLocalPlayer ? " (tu)" : "")
                .AppendLine(player.ready ? " - pronto" : " - à espera");
        }
        playerListText.text = text.ToString();

        startButton.gameObject.SetActive(NetworkServer.active); // só o host
        startButton.interactable = LobbyNetworkManager.Instance.CanStart();
    }

    private void ToggleReady()
    {
        foreach (LobbyPlayer player in LobbyPlayer.All)
            if (player.isLocalPlayer) player.CmdSetReady(!player.ready);
    }
}
