using UnityEngine;

/// <summary>
/// Verifica se um objeto que se move (tampa, porta, gaveta) ia atravessar um corpo com física
/// (partes do corpo, balde, etc.), testando a pose seguinte ANTES de se mover.
/// </summary>
public static class ObstructionCheck
{
    private static readonly Collider[] buffer = new Collider[64];
    private static bool warnedMesh;

    /// <summary>Raio de procura à volta do objeto (inclui o espaço que ele varre ao mover-se).</summary>
    public static float SearchRadius(Transform mover, Collider[] cols, float extra)
    {
        float r = 0f;
        foreach (Collider c in cols)
        {
            if (c == null) continue;
            Bounds b = c.bounds;
            r = Mathf.Max(r, (b.center - mover.position).magnitude + b.extents.magnitude);
        }
        return r + extra + 0.15f;
    }

    /// <summary>
    /// Maior profundidade de penetração entre os colliders do objeto (na pose indicada) e
    /// os corpos dinâmicos à volta. 0 = sem sobreposição.
    /// </summary>
    public static float MaxPenetration(Transform mover, Collider[] myColliders,
                                       Vector3 worldPos, Quaternion worldRot, float searchRadius)
    {
        int count = Physics.OverlapSphereNonAlloc(mover.position, searchRadius, buffer, ~0,
                                                  QueryTriggerInteraction.Ignore);
        if (count == 0) return 0f;

        Matrix4x4 proposed = Matrix4x4.TRS(worldPos, worldRot, mover.lossyScale);
        Quaternion deltaRot = worldRot * Quaternion.Inverse(mover.rotation);
        float max = 0f;

        foreach (Collider mine in myColliders)
        {
            if (mine == null || !mine.enabled || mine.isTrigger) continue;

            if (mine is MeshCollider mc && !mc.convex)
            {
                if (!warnedMesh)
                {
                    warnedMesh = true;
                    Debug.LogWarning("ObstructionCheck: '" + mine.name + "' tem um Mesh Collider sem Convex. " +
                                     "Usa um Box Collider (ou marca Convex) para detetar obstruções.");
                }
                continue;
            }

            Vector3 minePos = proposed.MultiplyPoint3x4(mover.InverseTransformPoint(mine.transform.position));
            Quaternion mineRot = deltaRot * mine.transform.rotation;

            for (int i = 0; i < count; i++)
            {
                Collider other = buffer[i];
                if (other == null || other.isTrigger || !other.enabled) continue;
                if (other.transform.IsChildOf(mover)) continue;

                Rigidbody rb = other.attachedRigidbody;
                if (rb == null || rb.isKinematic) continue; // só corpos com física

                if (Physics.ComputePenetration(mine, minePos, mineRot,
                                               other, other.transform.position, other.transform.rotation,
                                               out Vector3 dir, out float dist))
                {
                    if (dist > max) max = dist;
                }
            }
        }

        return max;
    }
}

/// <summary>
/// Move um objeto entre a pose fechada e a aberta (rotação e/ou deslize) e PÁRA quando há um
/// corpo com física no caminho. Se o objeto já estiver sobreposto, deixa-o afastar-se.
/// </summary>
public class SafeMover
{
    private readonly Transform t;
    private readonly Collider[] cols;
    private readonly Vector3 closedPos, openPos;
    private readonly Quaternion closedRot, openRot;
    private readonly float rotSpeed, moveSpeed, searchRadius, tolerance;
    private readonly bool check;

    public SafeMover(Transform t, Vector3 openLocalOffset, Vector3 openLocalEuler,
                     float rotSpeed, float moveSpeed, bool checkObstruction, float tolerance)
    {
        this.t = t;
        this.rotSpeed = rotSpeed;
        this.moveSpeed = moveSpeed;
        this.tolerance = tolerance;
        check = checkObstruction;

        closedPos = t.localPosition;
        closedRot = t.localRotation;
        openPos = closedPos + closedRot * openLocalOffset;
        openRot = closedRot * Quaternion.Euler(openLocalEuler);

        cols = t.GetComponentsInChildren<Collider>();
        searchRadius = ObstructionCheck.SearchRadius(t, cols, (openPos - closedPos).magnitude);
    }

    public void Step(bool open, float dt)
    {
        Vector3 targetPos = open ? openPos : closedPos;
        Quaternion targetRot = open ? openRot : closedRot;

        Vector3 curPos = t.localPosition;
        Quaternion curRot = t.localRotation;

        Vector3 nextPos = Vector3.MoveTowards(curPos, targetPos, moveSpeed * dt);
        Quaternion nextRot = Quaternion.RotateTowards(curRot, targetRot, rotSpeed * dt);

        // Já chegou
        if ((nextPos - curPos).sqrMagnitude < 1e-10f && Quaternion.Angle(nextRot, curRot) < 0.001f)
            return;

        if (check && cols.Length > 0)
        {
            WorldPose(nextPos, nextRot, out Vector3 nextWorldPos, out Quaternion nextWorldRot);
            float next = ObstructionCheck.MaxPenetration(t, cols, nextWorldPos, nextWorldRot, searchRadius);

            if (next > tolerance)
            {
                WorldPose(curPos, curRot, out Vector3 curWorldPos, out Quaternion curWorldRot);
                float cur = ObstructionCheck.MaxPenetration(t, cols, curWorldPos, curWorldRot, searchRadius);

                // Bloqueia se o movimento mantém ou aumenta a sobreposição
                if (next >= cur - 0.0005f) return;
            }
        }

        t.localPosition = nextPos;
        t.localRotation = nextRot;
    }

    private void WorldPose(Vector3 localPos, Quaternion localRot, out Vector3 worldPos, out Quaternion worldRot)
    {
        Transform p = t.parent;
        worldPos = p != null ? p.TransformPoint(localPos) : localPos;
        worldRot = p != null ? p.rotation * localRot : localRot;
    }
}