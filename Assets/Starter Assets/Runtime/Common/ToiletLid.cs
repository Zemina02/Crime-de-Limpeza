using Mirror;
using UnityEngine;

// O servidor move a tampa (e decide se está obstruída); os clientes copiam a rotação.
public class ToiletLid : NetworkBehaviour
{
    public float rotationSpeed = 120f;

    [Header("Colisões")]
    [Tooltip("A tampa pára se houver uma parte do corpo (ou outro objeto com física) no caminho")]
    public bool blockWhenObstructed = true;
    [Tooltip("Profundidade (em metros) de sobreposição a partir da qual a tampa pára")]
    public float tolerance = 0.004f;

    private const float ClientSmoothing = 20f;

    [SyncVar] private Quaternion syncedRotation;

    private bool isOpen;      // só usado no servidor
    private SafeMover mover;  // só existe no servidor

    public override void OnStartServer()
    {
        // Abre -90 graus no eixo X, como antes
        mover = new SafeMover(transform, Vector3.zero, new Vector3(-90f, 0f, 0f),
                              rotationSpeed, 0f, blockWhenObstructed, tolerance);
        syncedRotation = transform.localRotation;

        if (blockWhenObstructed && GetComponentsInChildren<Collider>().Length == 0)
            Debug.LogWarning("ToiletLid: a tampa não tem Collider (use um Box Collider), " +
                             "por isso não consegue detetar obstruções.", this);
    }

    public override void OnStartClient()
    {
        // Quem entra a meio vê logo o estado atual.
        if (!isServer)
            transform.localRotation = syncedRotation;
    }

    private void Update()
    {
        if (isServer)
        {
            mover.Step(isOpen, Time.deltaTime);
            syncedRotation = transform.localRotation;
        }
        else if (isClient)
        {
            transform.localRotation = Quaternion.Slerp(transform.localRotation, syncedRotation,
                                                       ClientSmoothing * Time.deltaTime);
        }
    }

    public void ToggleLid() => CmdToggle();

    [Command(requiresAuthority = false)]
    private void CmdToggle(NetworkConnectionToClient sender = null)
    {
        if (InteractionRange.IsNear(sender, transform))
            isOpen = !isOpen;
    }
}


/*using UnityEngine;

public class ToiletLid : MonoBehaviour
{
    public float rotationSpeed = 120f;

    [Header("Colisões")]
    [Tooltip("A tampa pára se houver uma parte do corpo (ou outro objeto com física) no caminho")]
    public bool blockWhenObstructed = true;
    [Tooltip("Profundidade (em metros) de sobreposição a partir da qual a tampa pára")]
    public float tolerance = 0.004f;

    private bool isOpen = false;
    private SafeMover mover;

    void Start()
    {
        // Abre -90 graus no eixo X, como antes
        mover = new SafeMover(transform, Vector3.zero, new Vector3(-90f, 0f, 0f),
                              rotationSpeed, 0f, blockWhenObstructed, tolerance);

        if (blockWhenObstructed && GetComponentsInChildren<Collider>().Length == 0)
            Debug.LogWarning("ToiletLid: a tampa não tem Collider (use um Box Collider), " +
                             "por isso não consegue detetar obstruções.", this);
    }

    void Update()
    {
        mover.Step(isOpen, Time.deltaTime);
    }

    public void ToggleLid()
    {
        isOpen = !isOpen;
    }
}*/

