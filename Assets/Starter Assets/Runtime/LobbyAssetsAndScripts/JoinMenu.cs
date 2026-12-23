using System.Collections.Generic;
using Mirror;
using Mirror.Discovery;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StarterAssets
{
// Na raiz do prefab "Juntar". O botão "Voltar" é um MenuButton com a ação GoBack.
public class JoinMenu : MonoBehaviour
{
    [SerializeField] private TMP_InputField nameInput;
    [SerializeField] private Button searchButton;
    [SerializeField] private Button hostButton;

    [SerializeField] private Transform serverList;      // com Vertical Layout Group
    [SerializeField] private Button serverButtonPrefab; // botão com TMP_Text, sem MenuButton
    [SerializeField] private TMP_Text statusText;

    private readonly Dictionary<long, Button> servers = new Dictionary<long, Button>();
    private MainMenuManager menu;
    private bool connecting;

    public void Initialize(MainMenuManager manager)
    {
        menu = manager;
        searchButton.onClick.AddListener(Search);
        hostButton.onClick.AddListener(HostGame);

        LobbyNetworkManager.Instance.Discovery.OnServerFound.AddListener(OnServerFound);
        statusText.text = "";
    }

    private void OnDestroy()
    {
        if (NetworkManager.singleton != null)
            LobbyNetworkManager.Instance.Discovery.OnServerFound.RemoveListener(OnServerFound);
    }


    //mais tarde pode ser util para guardar extra definiçoes graficas ou de controlo do jogador, como sensibilidade do rato, etc.
    public void SavePlayerName()
    {
        string playerName = nameInput.text.Trim();

        if (string.IsNullOrEmpty(playerName))
            playerName = "Player";

        PlayerPrefs.SetString("PlayerName", playerName);
        PlayerPrefs.Save();

        Debug.Log("Nome guardado: " + PlayerPrefs.GetString("PlayerName"));
    }

    private void Update()
    {
        if (!connecting) return;

        if (NetworkClient.isConnected)
        {
            SetConnecting(false);
            statusText.text = "";
            menu.OpenLobby();
        }
        else if (!NetworkClient.active)
        {
            SetConnecting(false);
            statusText.text = "Não foi possível ligar.";
        }
    }

    public void HostGame()
    {
        SavePlayerName();

        LobbyNetworkManager.Instance.CreateServer();

        menu.OpenLobby();
    }

    private void Search()
    {
        ClearServers();
        statusText.text = "A procurar servidores...";
        LobbyNetworkManager.Instance.Discovery.StartDiscovery();
    }

    private void OnServerFound(ServerResponse server)
    {
        if (!isActiveAndEnabled || servers.ContainsKey(server.serverId)) return;

        Button button = Instantiate(serverButtonPrefab, serverList);
        button.GetComponentInChildren<TMP_Text>().text = $"Servidor em {server.EndPoint.Address}";
        button.onClick.AddListener(() =>
        {
            SavePlayerName();
            LobbyNetworkManager.Instance.JoinDiscovered(server.uri);
            BeginConnecting();
        });
        servers.Add(server.serverId, button);
        statusText.text = "Escolhe um servidor.";
    }

    private void BeginConnecting()
    {
        ClearServers();
        SetConnecting(true);
        statusText.text = "A ligar...";
    }

    private void SetConnecting(bool value)
    {
        connecting = value;
        searchButton.interactable = !value;
    }

    private void ClearServers()
    {
        foreach (Button button in servers.Values) Destroy(button.gameObject);
        servers.Clear();
    }
}
}