

using UnityEngine;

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
    [Tooltip("Impede fechar/mover a porta se houver uma parte do corpo (ou outro objeto com física) no caminho")]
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
    }

    bool IsBlockedWhenClosing()
    {
        return IsDoorObstructed(door1) || IsDoorObstructed(door2);
    }

    bool IsDoorObstructed(GameObject door)
    {
        if (door == null) return false;

        // Liga a porta só para testar (no mesmo frame, antes da física) e volta a desligar se estiver bloqueada
        bool wasActive = door.activeSelf;
        if (!wasActive) door.SetActive(true);

        Collider[] cols = door.GetComponentsInChildren<Collider>();
        float radius = ObstructionCheck.SearchRadius(door.transform, cols, 0f);
        float pen = ObstructionCheck.MaxPenetration(door.transform, cols,
                                                    door.transform.position, door.transform.rotation, radius);

        if (!wasActive) door.SetActive(false);

        return pen > tolerance;
    }
}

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