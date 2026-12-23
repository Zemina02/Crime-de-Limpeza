using System.Text;
using Mirror;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace StarterAssets
{
// Na raiz do prefab do lobby. O botão "Sair" é um MenuButton com a ação GoBack.
public class LobbyMenu : MonoBehaviour
{
    [SerializeField] private TMP_Text DetectiveListText;
    [SerializeField] private TMP_Text CleanTeamListText;

    [SerializeField] private Button DetectiveTeamJoinButton;
    [SerializeField] private Button CleanTeamJoinButton;

    [SerializeField] private Button readyButton;
    [SerializeField] private Button startButton;
    [Tooltip("Um botão por mapa, pela mesma ordem da lista 'Maps' do LobbyNetworkManager. Cada um com um TMP_Text filho.")]
    [SerializeField] private Button[] voteButtons;

    private readonly StringBuilder Cleancrewtext = new StringBuilder();
    private readonly StringBuilder DetectiveText = new StringBuilder();
    private MainMenuManager menu;

    public void Initialize(MainMenuManager manager)
    {
        menu = manager;

        DetectiveTeamJoinButton.onClick.AddListener(() => UpdateTeamButtons(0));
        CleanTeamJoinButton.onClick.AddListener(() => UpdateTeamButtons(1));

        readyButton.onClick.AddListener(ToggleReady);
        startButton.onClick.AddListener(() => LobbyNetworkManager.Instance.StartGame());

        for (int i = 0; i < voteButtons.Length; i++)
        {
            int mapIndex = i; // cópia local, para o lambda não usar sempre o último valor de i
            voteButtons[i].onClick.AddListener(() => Vote(mapIndex));
        }
    }

    private void Update()
    {
        // O host fechou o servidor ou a ligação caiu
        if (!NetworkClient.active)
        {
            menu.GoBack();
            return;
        }

        UpdatePlayerList();
        UpdateVoteButtons();

        startButton.gameObject.SetActive(NetworkServer.active); // só o host
        startButton.interactable = LobbyNetworkManager.Instance.CanStart();
    }

    private void UpdatePlayerList()
    {
        Cleancrewtext.Clear();
        DetectiveText.Clear();
        foreach (LobbyPlayer player in LobbyPlayer.All)
        {
            var text = player.team == 0 ? DetectiveText : Cleancrewtext;
            text.Append($"Jogador {player.playerName} (#{player.number})")
                .Append(player.isLocalPlayer ? " (tu)" : "")
                .AppendLine(player.ready ? " - pronto" : " - à espera");
        }
        DetectiveListText.text = DetectiveText.ToString();
        CleanTeamListText.text = Cleancrewtext.ToString();
    }

    private void UpdateTeamButtons(int team)
    {
        foreach (LobbyPlayer player in LobbyPlayer.All)
        {
            if (!player.isLocalPlayer) 
                continue;

            player.CmdSetTeam(team);
            return;
        }
    }

    private void UpdateVoteButtons()
    {
        var maps = LobbyNetworkManager.Instance.Maps;
        int[] counts = new int[maps.Count];
        int myVote = -1;

        foreach (LobbyPlayer player in LobbyPlayer.All)
        {
            if (player.vote >= 0 && player.vote < counts.Length) counts[player.vote]++;
            if (player.isLocalPlayer) myVote = player.vote;
        }

        for (int i = 0; i < voteButtons.Length && i < maps.Count; i++)
        {
            string mark = i == myVote ? "  ✓" : "";
            voteButtons[i].GetComponentInChildren<TMP_Text>().text = $"{maps[i].displayName} ({counts[i]}){mark}";
        }
    }

    private void Vote(int mapIndex)
    {
        foreach (LobbyPlayer player in LobbyPlayer.All)
        {
            if (!player.isLocalPlayer) continue;

            // Voltar a clicar no mapa já escolhido retira o voto
            player.CmdVote(player.vote == mapIndex ? -1 : mapIndex);
            return;
        }
    }

    private void ToggleReady()
    {
        foreach (LobbyPlayer player in LobbyPlayer.All)
            if (player.isLocalPlayer) player.CmdSetReady(!player.ready);
    }
}
}
