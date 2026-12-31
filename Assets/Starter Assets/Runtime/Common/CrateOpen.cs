using Mirror;
using UnityEngine;

public class CrateOpen : NetworkBehaviour
{
    public GameObject topFace;

    [SyncVar(hook = nameof(OnOpenChanged))]
    private bool open;

    public override void OnStartClient() => Apply();

    // Chamado pelo PlayerInteraction no cliente.
    public void ToggleCrate() => CmdToggle();

    [Command(requiresAuthority = false)]
    private void CmdToggle(NetworkConnectionToClient sender = null)
    {
        if (!InteractionRange.IsNear(sender, transform))
            return;

        open = !open;
        Apply();
    }

    private void OnOpenChanged(bool oldValue, bool newValue) => Apply();

    private void Apply()
    {
        if (topFace != null)
            topFace.SetActive(!open);
    }
}


/*using UnityEngine;

public class CrateOpen : MonoBehaviour
{
    public GameObject topFace;

    private bool open = false;

    public void ToggleCrate()
    {
        open = !open;

        topFace.SetActive(!open);
    }
}*/
