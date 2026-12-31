using Mirror;
using UnityEngine;

/// <summary>
/// Põe na RAIZ do corpo, junto do NetworkIdentity.
/// O servidor simula a física e envia a pose dos ossos; os clientes só a copiam.
/// </summary>
public class NetworkRagdollSync : NetworkBehaviour
{
    [SerializeField] private float sendInterval = 0.05f;
    [SerializeField] private float smoothing = 20f;

    private Transform[] bones;
    private Vector3[] positions;
    private Quaternion[] rotations;
    private float nextSend, nextFullSend;
    private bool received;

    private void Awake()
    {
        // Guardados no início: continuam válidos depois de o TorsoConsolidator juntar o corpo
        Rigidbody[] rbs = GetComponentsInChildren<Rigidbody>(true);
        bones = new Transform[rbs.Length];
        for (int i = 0; i < rbs.Length; i++)
            bones[i] = rbs[i].transform;

        positions = new Vector3[bones.Length];
        rotations = new Quaternion[bones.Length];
    }

    public override void OnStartClient()
    {
        if (isServer) return; // o host já tem a física

        foreach (Transform bone in bones)
            if (bone.TryGetComponent(out Rigidbody rb))
                rb.isKinematic = true;
    }

    [ServerCallback]
    private void FixedUpdate()
    {
        if (Time.time < nextSend) return;
        nextSend = Time.time + sendInterval;

        bool changed = false;
        for (int i = 0; i < bones.Length; i++)
        {
            if ((bones[i].position - positions[i]).sqrMagnitude > 0.0001f ||
                Quaternion.Angle(bones[i].rotation, rotations[i]) > 1f)
                changed = true;
        }

        // Mesmo parado, reenvia 1x por segundo (clientes que entram tarde, pacotes perdidos)
        if (!changed && Time.time < nextFullSend) return;
        nextFullSend = Time.time + 1f;

        for (int i = 0; i < bones.Length; i++)
        {
            positions[i] = bones[i].position;
            rotations[i] = bones[i].rotation;
        }

        RpcPose(positions, rotations);
    }

    [ClientRpc(channel = Channels.Unreliable)]
    private void RpcPose(Vector3[] newPositions, Quaternion[] newRotations)
    {
        if (isServer || newPositions.Length != bones.Length) return;

        positions = newPositions;
        rotations = newRotations;
        received = true;
    }

    private void LateUpdate()
    {
        if (isServer || !received) return;

        float t = 1f - Mathf.Exp(-smoothing * Time.deltaTime);

        // Ordem da hierarquia: os pais são movidos antes dos filhos
        for (int i = 0; i < bones.Length; i++)
        {
            bones[i].SetPositionAndRotation(
                Vector3.Lerp(bones[i].position, positions[i], t),
                Quaternion.Slerp(bones[i].rotation, rotations[i], t));
        }
    }
}