using Mirror;
using UnityEngine;

// O servidor decide e move as portas; os clientes copiam o estado.
public class CabinetDoor : NetworkBehaviour
{
    public enum Mode
    {
        Disappear, // as portas desaparecem ao abrir (como antes)
        Animate    // as portas rodam e/ou deslizam
    }

    public GameObject door1;
    public GameObject door2;

    [Header("Modo")]
    public Mode mode = Mode.Disappear;

    [Header("Animação (só no modo Animate)")]
    [Tooltip("Rotação ao abrir (graus, nos eixos locais da porta). A porta roda em torno do seu pivô.")]
    public Vector3 door1OpenEuler = new Vector3(0f, -100f, 0f);
    [Tooltip("Deslize ao abrir (metros, nos eixos locais da porta). Para gavetas: por exemplo (0, 0, 0.35).")]
    public Vector3 door1OpenOffset = Vector3.zero;
    public Vector3 door2OpenEuler = new Vector3(0f, 100f, 0f);
    public Vector3 door2OpenOffset = Vector3.zero;
    public float rotationSpeed = 120f;
    public float slideSpeed = 0.6f;

    [Header("Colisões")]
    [Tooltip("Impede fechar/mover a porta se houver uma parte do corpo (ou outro objeto com física) no caminho. " +
             "Funciona com Mesh Collider sem Convex.")]
    public bool blockWhenObstructed = true;
    [Tooltip("Profundidade (em metros) de sobreposição a partir da qual a porta pára")]
    public float tolerance = 0.004f;

    const float ClientSmoothing = 20f;

    [SyncVar(hook = nameof(OnOpenChanged))] bool open;

    // Pose atual das portas no servidor (modo Animate)
    [SyncVar] Vector3 position1;
    [SyncVar] Vector3 position2;
    [SyncVar] Quaternion rotation1;
    [SyncVar] Quaternion rotation2;

    SafeMover mover1; // só existem no servidor
    SafeMover mover2;

    public override void OnStartServer()
    {
        if (mode != Mode.Animate) return;

        mover1 = CreateMover(door1, door1OpenOffset, door1OpenEuler);
        mover2 = CreateMover(door2, door2OpenOffset, door2OpenEuler);
        PublishPoses();
    }

    public override void OnStartClient()
    {
        if (mode == Mode.Disappear)
        {
            ApplyVisibility();
        }
        else if (!isServer)
        {
            // Quem entra a meio vê logo o estado atual
            FollowPose(door1, position1, rotation1, 1f);
            FollowPose(door2, position2, rotation2, 1f);
        }
    }

    SafeMover CreateMover(GameObject door, Vector3 offset, Vector3 euler)
    {
        if (door == null) return null;

        return new SafeMover(door.transform, offset, euler,
                             rotationSpeed, slideSpeed, blockWhenObstructed, tolerance);
    }

    void Update()
    {
        if (mode != Mode.Animate) return;

        if (isServer)
        {
            float dt = Time.deltaTime;
            if (mover1 != null) mover1.Step(open, dt);
            if (mover2 != null) mover2.Step(open, dt);
            PublishPoses();
        }
        else if (isClient)
        {
            float t = ClientSmoothing * Time.deltaTime;
            FollowPose(door1, position1, rotation1, t);
            FollowPose(door2, position2, rotation2, t);
        }
    }

    // O Mirror só envia quando o valor muda
    void PublishPoses()
    {
        if (door1 != null)
        {
            position1 = door1.transform.localPosition;
            rotation1 = door1.transform.localRotation;
        }

        if (door2 != null)
        {
            position2 = door2.transform.localPosition;
            rotation2 = door2.transform.localRotation;
        }
    }

    static void FollowPose(GameObject door, Vector3 position, Quaternion rotation, float t)
    {
        if (door == null) return;

        Transform d = door.transform;
        d.localPosition = Vector3.Lerp(d.localPosition, position, t);
        d.localRotation = Quaternion.Slerp(d.localRotation, rotation, t);
    }

    // Chamado pelo PlayerInteraction no cliente
    public void ToggleDoor() => CmdToggle();

    [Command(requiresAuthority = false)]
    void CmdToggle(NetworkConnectionToClient sender = null)
    {
        if (!InteractionRange.IsNear(sender, transform)) return;

        bool wantOpen = !open;

        // Modo Disappear: não deixa fechar se tiver algo lá dentro
        if (mode == Mode.Disappear && !wantOpen && blockWhenObstructed && IsBlockedWhenClosing())
        {
            Debug.Log("CabinetDoor: há algo no caminho, a porta não fecha.", this);
            return;
        }

        open = wantOpen;
        if (mode == Mode.Disappear) ApplyVisibility();

        RpcPlaySound(IsDrawer(), open);
    }

    // Som por RPC, para não tocar a quem entra depois
    [ClientRpc]
    void RpcPlaySound(bool drawer, bool isOpening)
    {
        GameAudioManager.PlayStorageInteraction(drawer, isOpening);
    }

    void OnOpenChanged(bool oldValue, bool newValue)
    {
        if (mode == Mode.Disappear) ApplyVisibility();
    }

    void ApplyVisibility()
    {
        if (door1 != null) door1.SetActive(!open);
        if (door2 != null) door2.SetActive(!open);
    }

    bool IsDrawer()
    {
        if (mode == Mode.Animate &&
            (door1OpenOffset.sqrMagnitude > 0.0001f || door2OpenOffset.sqrMagnitude > 0.0001f))
            return true;

        string doorNames = ((door1 != null ? door1.name : "") + " " +
                            (door2 != null ? door2.name : "")).ToLowerInvariant();
        if (doorNames.Contains("drawer") || doorNames.Contains("gaveta"))
            return true;

        Transform parent = transform;
        while (parent != null)
        {
            string objectName = parent.name.ToLowerInvariant();
            if (objectName.Contains("drawer") || objectName.Contains("gaveta"))
                return true;

            parent = parent.parent;
        }

        return false;
    }

    bool IsBlockedWhenClosing()
    {
        return IsDoorObstructed(door1) || IsDoorObstructed(door2);
    }

    bool IsDoorObstructed(GameObject door)
    {
        if (door == null) return false;

        // Liga a porta só para testar (no mesmo frame, antes da física) e volta a desligar
        bool wasActive = door.activeSelf;
        if (!wasActive) door.SetActive(true);

        Physics.SyncTransforms();

        Collider[] cols = door.GetComponentsInChildren<Collider>();
        float radius = ObstructionCheck.SearchRadius(door.transform, cols, 0f);
        bool blocked = ObstructionCheck.MoverOverlapsBodies(door.transform, radius, tolerance);

        if (!wasActive) door.SetActive(false);

        return blocked;
    }
}


/*using UnityEngine;

public class CabinetDoor : MonoBehaviour
{
    public enum Mode
    {
        Disappear, // as portas desaparecem ao abrir (como antes)
        Animate    // as portas rodam e/ou deslizam
    }

    public GameObject door1;
    public GameObject door2;

    [Header("Modo")]
    public Mode mode = Mode.Disappear;

    [Header("Animação (só no modo Animate)")]
    [Tooltip("Rotação ao abrir (graus, nos eixos locais da porta). A porta roda em torno do seu pivô.")]
    public Vector3 door1OpenEuler = new Vector3(0f, -100f, 0f);
    [Tooltip("Deslize ao abrir (metros, nos eixos locais da porta). Para gavetas: por exemplo (0, 0, 0.35).")]
    public Vector3 door1OpenOffset = Vector3.zero;
    public Vector3 door2OpenEuler = new Vector3(0f, 100f, 0f);
    public Vector3 door2OpenOffset = Vector3.zero;
    public float rotationSpeed = 120f;
    public float slideSpeed = 0.6f;

    [Header("Colisões")]
    [Tooltip("Impede fechar/mover a porta se houver uma parte do corpo (ou outro objeto com física) no caminho. " +
             "Funciona com Mesh Collider sem Convex.")]
    public bool blockWhenObstructed = true;
    [Tooltip("Profundidade (em metros) de sobreposição a partir da qual a porta pára")]
    public float tolerance = 0.004f;

    bool open = false;
    SafeMover mover1;
    SafeMover mover2;

    void Start()
    {
        if (mode != Mode.Animate) return;

        if (door1 != null)
            mover1 = new SafeMover(door1.transform, door1OpenOffset, door1OpenEuler,
                                   rotationSpeed, slideSpeed, blockWhenObstructed, tolerance);

        if (door2 != null)
            mover2 = new SafeMover(door2.transform, door2OpenOffset, door2OpenEuler,
                                   rotationSpeed, slideSpeed, blockWhenObstructed, tolerance);
    }

    void Update()
    {
        if (mode != Mode.Animate) return;

        float dt = Time.deltaTime;
        if (mover1 != null) mover1.Step(open, dt);
        if (mover2 != null) mover2.Step(open, dt);
    }

    public void ToggleDoor()
    {
        bool wantOpen = !open;

        if (mode == Mode.Animate)
        {
            open = wantOpen;
            GameAudioManager.PlayStorageInteraction(IsDrawer(), open);
            return;
        }

        // Modo Disappear: ao fechar, as portas reaparecem. Não deixa fechar se tiver algo lá dentro.
        if (!wantOpen && blockWhenObstructed && IsBlockedWhenClosing())
        {
            Debug.Log("CabinetDoor: há algo no caminho, a porta não fecha.", this);
            return;
        }

        open = wantOpen;

        if (door1 != null) door1.SetActive(!open);
        if (door2 != null) door2.SetActive(!open);
        GameAudioManager.PlayStorageInteraction(IsDrawer(), open);
    }

    bool IsDrawer()
    {
        if (mode == Mode.Animate &&
            (door1OpenOffset.sqrMagnitude > 0.0001f || door2OpenOffset.sqrMagnitude > 0.0001f))
            return true;

        string doorNames = ((door1 != null ? door1.name : "") + " " +
                            (door2 != null ? door2.name : "")).ToLowerInvariant();
        if (doorNames.Contains("drawer") || doorNames.Contains("gaveta"))
            return true;

        Transform parent = transform;
        while (parent != null)
        {
            string objectName = parent.name.ToLowerInvariant();
            if (objectName.Contains("drawer") || objectName.Contains("gaveta"))
                return true;

            parent = parent.parent;
        }

        return false;
    }

    bool IsBlockedWhenClosing()
    {
        return IsDoorObstructed(door1) || IsDoorObstructed(door2);
    }

    bool IsDoorObstructed(GameObject door)
    {
        if (door == null) return false;

        // Liga a porta só para testar (no mesmo frame, antes da física) e volta a desligar
        bool wasActive = door.activeSelf;
        if (!wasActive) door.SetActive(true);

        Physics.SyncTransforms();

        Collider[] cols = door.GetComponentsInChildren<Collider>();
        float radius = ObstructionCheck.SearchRadius(door.transform, cols, 0f);
        bool blocked = ObstructionCheck.MoverOverlapsBodies(door.transform, radius, tolerance);

        if (!wasActive) door.SetActive(false);

        return blocked;
    }
}*/

/*using UnityEngine;

public class CabinetDoor : MonoBehaviour
{
    public GameObject door1;
    public GameObject door2;

    bool open = false;

    public void ToggleDoor()
    {
        open = !open;

        if (door1 != null)
        {
            door1.SetActive(!open);
        }

        if (door2 != null)
        {
            door2.SetActive(!open);
        }
    }
}*/