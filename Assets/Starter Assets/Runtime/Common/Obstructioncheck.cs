
using UnityEngine;

/// <summary>
/// Testes de sobreposição com a FORMA REAL dos colliders, por consultas à física (Overlap...).
/// Funcionam com Mesh Collider SEM Convex (portas, tampas, móveis): o Mesh pode ser o objeto
/// que é consultado. Só a forma que é "encolhida" tem de ser Box, Sphere ou Capsule (as peças
/// do corpo são).
/// </summary>
public static class ShapeQuery
{
    private static readonly Vector3 One = Vector3.one;

    /// <summary>
    /// Devolve os colliders que se sobrepõem a 'c' com a forma de 'c' ENCOLHIDA em 'skin' metros
    /// (assim, só sobreposições mais fundas do que 'skin' contam; encostar não conta).
    /// Só funciona para Box, Sphere e Capsule; para outros tipos devolve 0.
    /// </summary>
    public static int OverlapShrunk(Collider c, float skin, Collider[] results)
    {
        Transform t = c.transform;
        Vector3 s = t.lossyScale;
        Vector3 abs = new Vector3(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z));

        if (c is BoxCollider box)
        {
            Vector3 half = Vector3.Scale(box.size * 0.5f, abs) - One * skin;
            half = Vector3.Max(half, One * 0.001f);
            return Physics.OverlapBoxNonAlloc(t.TransformPoint(box.center), half, results, t.rotation,
                                              ~0, QueryTriggerInteraction.Ignore);
        }

        if (c is SphereCollider sphere)
        {
            float r = Mathf.Max(0.001f, sphere.radius * Mathf.Max(abs.x, Mathf.Max(abs.y, abs.z)) - skin);
            return Physics.OverlapSphereNonAlloc(t.TransformPoint(sphere.center), r, results,
                                                 ~0, QueryTriggerInteraction.Ignore);
        }

        if (c is CapsuleCollider cap)
        {
            int dir = cap.direction; // 0 = X, 1 = Y, 2 = Z
            Vector3 axisLocal = dir == 0 ? Vector3.right : dir == 1 ? Vector3.up : Vector3.forward;
            float along = dir == 0 ? abs.x : dir == 1 ? abs.y : abs.z;
            float across = dir == 0 ? Mathf.Max(abs.y, abs.z)
                         : dir == 1 ? Mathf.Max(abs.x, abs.z)
                                    : Mathf.Max(abs.x, abs.y);

            float radius = cap.radius * across;
            float height = Mathf.Max(cap.height * along, radius * 2f);

            Vector3 center = t.TransformPoint(cap.center);
            Vector3 half = t.TransformDirection(axisLocal).normalized * (height * 0.5f - radius);

            return Physics.OverlapCapsuleNonAlloc(center + half, center - half, Mathf.Max(0.001f, radius - skin),
                                                  results, ~0, QueryTriggerInteraction.Ignore);
        }

        return 0;
    }
}

/// <summary>
/// Verifica se um objeto que se move (tampa, porta, gaveta) está a sobrepor um corpo com física
/// (partes do corpo, balde, etc.). Usa a malha REAL do objeto, mesmo sem Convex.
/// </summary>
public static class ObstructionCheck
{
    private static readonly Collider[] candidates = new Collider[64];
    private static readonly Collider[] hits = new Collider[64];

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
    /// True se algum corpo com física (peça, balde...) sobrepõe o objeto 'mover' mais do que 'tolerance'
    /// metros, na pose ATUAL do objeto. Funciona com Mesh Collider sem Convex.
    /// </summary>
    public static bool MoverOverlapsBodies(Transform mover, float searchRadius, float tolerance)
    {
        int n = Physics.OverlapSphereNonAlloc(mover.position, searchRadius, candidates, ~0,
                                              QueryTriggerInteraction.Ignore);

        for (int i = 0; i < n; i++)
        {
            Collider other = candidates[i];

            if (other == null || !other.enabled || other.isTrigger) continue;
            if (other.transform.IsChildOf(mover)) continue;

            Rigidbody rb = other.attachedRigidbody;
            if (rb == null || rb.isKinematic) continue; // só corpos com física

            // A forma do corpo, encolhida, é testada contra a malha real do objeto
            int m = ShapeQuery.OverlapShrunk(other, tolerance, hits);

            for (int j = 0; j < m; j++)
            {
                if (hits[j] != null && hits[j].transform.IsChildOf(mover))
                    return true;
            }
        }

        return false;
    }
}

/// <summary>
/// Move um objeto entre a pose fechada e a aberta (rotação e/ou deslize) e PÁRA quando há um
/// corpo com física no caminho. A pose seguinte é aplicada, testada com a malha real e, se houver
/// sobreposição, desfeita no mesmo frame (nada chega a ser visto a atravessar).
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

        // Aplica a pose seguinte
        t.localPosition = nextPos;
        t.localRotation = nextRot;

        if (!check || cols.Length == 0) return;

        Physics.SyncTransforms();
        if (!ObstructionCheck.MoverOverlapsBodies(t, searchRadius, tolerance))
            return; // caminho livre

        // Há uma peça no caminho: desfaz o movimento
        t.localPosition = curPos;
        t.localRotation = curRot;
        Physics.SyncTransforms();

        // Se já estava sobreposta (presa de antes), deixa ABRIR para ela se libertar; fechar continua bloqueado
        if (open && ObstructionCheck.MoverOverlapsBodies(t, searchRadius, tolerance))
        {
            t.localPosition = nextPos;
            t.localRotation = nextRot;
            Physics.SyncTransforms();
        }
    }
}