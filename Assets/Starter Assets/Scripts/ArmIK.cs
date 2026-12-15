using UnityEngine;

/// <summary>
/// Ajudas partilhadas pelo FlashlightArmController e pelo BroomArmController.
/// IK analítico de dois ossos (ombro -> cotovelo -> mão) feito por código: só usa posições
/// dos ossos, por isso funciona com qualquer esqueleto (não precisa de Humanoid nem de IK Pass).
/// </summary>
public static class ArmIK
{
    /// <summary>
    /// Leva a mão para targetPos (com o cotovelo para o lado de polePos), com um peso de 0 a 1.
    /// Com peso 0 o resultado é a pose da animação, por isso a transição é contínua.
    /// </summary>
    public static void Apply(Transform upper, Transform mid, Transform hand, float weight,
                             Vector3 targetPos, Vector3 polePos, bool matchRotation, Quaternion targetRotation)
    {
        if (upper == null || mid == null || hand == null) return;

        float w = weight * weight * (3f - 2f * weight); // suaviza o início e o fim

        Vector3 blendedTarget = Vector3.Lerp(hand.position, targetPos, w);
        Vector3 blendedPole = Vector3.Lerp(mid.position, polePos, w);

        SolveTwoBone(upper, mid, hand, blendedTarget, blendedPole);

        if (matchRotation)
            hand.rotation = Quaternion.Slerp(hand.rotation, targetRotation, w);
    }

    public static void SolveTwoBone(Transform upper, Transform mid, Transform end, Vector3 target, Vector3 pole)
    {
        Vector3 a = upper.position;
        Vector3 b = mid.position;
        Vector3 c = end.position;

        float l1 = (b - a).magnitude;
        float l2 = (c - b).magnitude;
        if (l1 < 1e-4f || l2 < 1e-4f) return;

        Vector3 at = target - a;
        float d = at.magnitude;
        if (d < 1e-4f) return;

        Vector3 dir = at / d;

        float maxReach = l1 + l2 - 0.001f;
        float minReach = Mathf.Abs(l1 - l2) + 0.001f;
        float dc = Mathf.Clamp(d, minReach, maxReach);

        // Ângulo no ombro (lei dos cossenos)
        float cosA = Mathf.Clamp((l1 * l1 + dc * dc - l2 * l2) / (2f * l1 * dc), -1f, 1f);
        float sinA = Mathf.Sqrt(1f - cosA * cosA);

        // O cotovelo fica do lado do "pole"
        Vector3 toPole = pole - a;
        Vector3 perp = toPole - dir * Vector3.Dot(toPole, dir);

        if (perp.sqrMagnitude < 1e-6f)
        {
            perp = Vector3.Cross(dir, Vector3.up);
            if (perp.sqrMagnitude < 1e-6f) perp = Vector3.Cross(dir, Vector3.right);
        }
        perp.Normalize();

        Vector3 elbow = a + dir * (l1 * cosA) + perp * (l1 * sinA);
        Vector3 hand = a + dir * dc;

        upper.rotation = Quaternion.FromToRotation(b - a, elbow - a) * upper.rotation;
        mid.rotation = Quaternion.FromToRotation(end.position - mid.position, hand - mid.position) * mid.rotation;
    }

    // ---------------- PROCURAR OSSOS / OBJETOS ----------------

    /// <summary>Procura primeiro em 'primary' e depois em 'fallbackRoot'. Aceita 'mixamorig:RightHand'.</summary>
    public static Transform FindBone(Transform primary, Transform fallbackRoot, string boneName)
    {
        Transform t = FindIn(primary, boneName);
        return t != null ? t : FindIn(fallbackRoot, boneName);
    }

    public static Transform FindIn(Transform root, string boneName)
    {
        if (root == null) return null;

        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
        {
            if (t.name == boneName || t.name.EndsWith(":" + boneName))
                return t;
        }
        return null;
    }

    public static Transform FindCameraRoot(Transform root)
    {
        if (root == null) return null;

        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
        {
            string n = t.name.ToLower();
            if (n == "cameraroot" || n == "playercameraroot")
                return t;
        }
        return null;
    }

    public static Vector3 Mirror(Vector3 v, bool mirror)
    {
        return mirror ? new Vector3(-v.x, v.y, v.z) : v;
    }
}