
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Põe este script no MESMO objeto do BloodSplatter.
/// Quando a Cleanup Crew transporta uma peça desmembrada (ou o corpo, se já foi
/// desmembrado) no ar, vai pingando algumas gotas de sangue que deixam manchas no chão.
/// Não depende do PickItemsScript: deteta que o objeto está a ser levado porque está
/// a mover-se, no ar e sem estar em queda livre.
/// </summary>
public class BloodDripTracker : MonoBehaviour
{
    [Header("Quando pinga")]
    [Tooltip("Altura mínima acima do chão para contar como 'transportado'")]
    [SerializeField] private float minHeightAboveFloor = 0.5f;
    [Tooltip("Velocidade mínima (m/s) para pingar")]
    [SerializeField] private float minSpeed = 0.3f;
    [Tooltip("Se cair mais depressa do que isto, é queda livre e não pinga")]
    [SerializeField] private float maxFallSpeed = 2.5f;

    [Header("Frequência")]
    [Tooltip("Distância percorrida entre cada gota (mínimo, máximo). Valores maiores = menos manchas.")]
    [SerializeField] private Vector2 distanceBetweenDrips = new Vector2(0.9f, 1.8f);

    [Header("Corpo")]
    [Tooltip("Opcional. Se vazio, procura o objeto com DetectiveWinTarget.")]
    [SerializeField] private Transform bodyRoot;

    private class State
    {
        public Vector3 last;
        public float travelled;
        public float next;
    }

    private const int BodyKey = -1;

    private readonly Dictionary<int, State> states = new Dictionary<int, State>();
    private Rigidbody[] bodyRigidbodies;
    private bool bodySearched;

    private void Update()
    {
        if (BloodSplatter.Instance == null || RoundManager.Instance == null) return;
        if (RoundManager.Instance.currentState != RoundState.CleanupPhase) return;

        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        // Peças desmembradas
        var parts = TargetObjectPickupDetector.All;
        for (int i = 0; i < parts.Count; i++)
        {
            if (parts[i] == null) continue;
            Track(parts[i].GetInstanceID(), parts[i].GetCenter(), dt);
        }

        // O corpo só pinga se já foi desmembrado (existem peças soltas)
        if (parts.Count > 0 && TryGetBodyCenter(out Vector3 bodyCenter))
            Track(BodyKey, bodyCenter, dt);
    }

    private void Track(int id, Vector3 pos, float dt)
    {
        if (!states.TryGetValue(id, out State s))
        {
            states[id] = new State { last = pos, next = RandomDistance() };
            return;
        }

        Vector3 delta = pos - s.last;
        s.last = pos;

        float speed = delta.magnitude / dt;
        float vy = delta.y / dt;

        // Parado, em queda livre ou teletransportado: não pinga
        if (speed < minSpeed || speed > 15f || vy < -maxFallSpeed) return;

        // Tem de estar no ar (a ser levado), não encostado ao chão
        if (!BloodSplatter.Instance.TryGetFloorBelow(pos, out RaycastHit hit)) return;
        if (pos.y - hit.point.y < minHeightAboveFloor) return;

        s.travelled += delta.magnitude;

        if (s.travelled >= s.next)
        {
            s.travelled = 0f;
            s.next = RandomDistance();
            BloodSplatter.Instance.Drip(pos);
        }
    }

    private float RandomDistance()
    {
        return Random.Range(distanceBetweenDrips.x, distanceBetweenDrips.y);
    }

    // O TorsoConsolidator apaga os Rigidbody dos ossos: a lista guardada deixa de servir
    private static bool AnyDestroyed(Rigidbody[] list)
    {
        foreach (var rb in list)
            if (rb == null) return true;
        return false;
    }

    private bool TryGetBodyCenter(out Vector3 center)
    {
        center = default;

        if (bodyRoot == null && !bodySearched)
        {
            bodySearched = true;
            var marker = FindFirstObjectByType<DetectiveWinTarget>();
            if (marker != null) bodyRoot = marker.transform;
        }

        if (bodyRoot == null) return false;

        if (bodyRigidbodies == null || AnyDestroyed(bodyRigidbodies))
            bodyRigidbodies = bodyRoot.GetComponentsInChildren<Rigidbody>();

        if (bodyRigidbodies.Length == 0)
        {
            center = bodyRoot.position;
            return true;
        }

        Vector3 sum = Vector3.zero;
        int n = 0;

        foreach (var rb in bodyRigidbodies)
        {
            if (rb == null) continue;
            sum += rb.worldCenterOfMass;
            n++;
        }

        if (n == 0) return false;

        center = sum / n;
        return true;
    }
}



/*using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Põe este script no MESMO objeto do BloodSplatter.
/// Quando a Cleanup Crew transporta uma peça desmembrada (ou o corpo, se já foi
/// desmembrado) no ar, vai pingando algumas gotas de sangue que deixam manchas no chão.
/// Não depende do PickItemsScript: deteta que o objeto está a ser levado porque está
/// a mover-se, no ar e sem estar em queda livre.
/// </summary>
public class BloodDripTracker : MonoBehaviour
{
    [Header("Quando pinga")]
    [Tooltip("Altura mínima acima do chão para contar como 'transportado'")]
    [SerializeField] private float minHeightAboveFloor = 0.5f;
    [Tooltip("Velocidade mínima (m/s) para pingar")]
    [SerializeField] private float minSpeed = 0.3f;
    [Tooltip("Se cair mais depressa do que isto, é queda livre e não pinga")]
    [SerializeField] private float maxFallSpeed = 2.5f;

    [Header("Frequência")]
    [Tooltip("Distância percorrida entre cada gota (mínimo, máximo). Valores maiores = menos manchas.")]
    [SerializeField] private Vector2 distanceBetweenDrips = new Vector2(0.9f, 1.8f);

    [Header("Corpo")]
    [Tooltip("Opcional. Se vazio, procura o objeto com DetectiveWinTarget.")]
    [SerializeField] private Transform bodyRoot;

    private class State
    {
        public Vector3 last;
        public float travelled;
        public float next;
    }

    private const int BodyKey = -1;

    private readonly Dictionary<int, State> states = new Dictionary<int, State>();
    private Rigidbody[] bodyRigidbodies;
    private bool bodySearched;

    private void Update()
    {
        if (BloodSplatter.Instance == null || RoundManager.Instance == null) return;
        if (RoundManager.Instance.currentState != RoundState.CleanupPhase) return;

        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        // Peças desmembradas
        var parts = TargetObjectPickupDetector.All;
        for (int i = 0; i < parts.Count; i++)
        {
            if (parts[i] == null) continue;
            Track(parts[i].GetInstanceID(), parts[i].GetCenter(), dt);
        }

        // O corpo só pinga se já foi desmembrado (existem peças soltas)
        if (parts.Count > 0 && TryGetBodyCenter(out Vector3 bodyCenter))
            Track(BodyKey, bodyCenter, dt);
    }

    private void Track(int id, Vector3 pos, float dt)
    {
        if (!states.TryGetValue(id, out State s))
        {
            states[id] = new State { last = pos, next = RandomDistance() };
            return;
        }

        Vector3 delta = pos - s.last;
        s.last = pos;

        float speed = delta.magnitude / dt;
        float vy = delta.y / dt;

        // Parado, em queda livre ou teletransportado: não pinga
        if (speed < minSpeed || speed > 15f || vy < -maxFallSpeed) return;

        // Tem de estar no ar (a ser levado), não encostado ao chão
        if (!BloodSplatter.Instance.TryGetFloorBelow(pos, out RaycastHit hit)) return;
        if (pos.y - hit.point.y < minHeightAboveFloor) return;

        s.travelled += delta.magnitude;

        if (s.travelled >= s.next)
        {
            s.travelled = 0f;
            s.next = RandomDistance();
            BloodSplatter.Instance.Drip(pos);
        }
    }

    private float RandomDistance()
    {
        return Random.Range(distanceBetweenDrips.x, distanceBetweenDrips.y);
    }

    // O TorsoConsolidator apaga os Rigidbody dos ossos: a lista guardada deixa de servir
    private static bool AnyDestroyed(Rigidbody[] list)
    {
        foreach (var rb in list)
            if (rb == null) return true;
        return false;
    }

    private bool TryGetBodyCenter(out Vector3 center)
    {
        center = default;

        if (bodyRoot == null && !bodySearched)
        {
            bodySearched = true;
            var marker = FindFirstObjectByType<DetectiveWinTarget>();
            if (marker != null) bodyRoot = marker.transform;
        }

        if (bodyRoot == null) return false;

        if (bodyRigidbodies == null || AnyDestroyed(bodyRigidbodies))
            bodyRigidbodies = bodyRoot.GetComponentsInChildren<Rigidbody>();

        if (bodyRigidbodies.Length == 0)
        {
            center = bodyRoot.position;
            return true;
        }

        Vector3 sum = Vector3.zero;
        int n = 0;

        foreach (var rb in bodyRigidbodies)
        {
            if (rb == null) continue;
            sum += rb.worldCenterOfMass;
            n++;
        }

        if (n == 0) return false;

        center = sum / n;
        return true;
    }
}*/



/*using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Põe este script no MESMO objeto do BloodSplatter.
/// Quando a Cleanup Crew transporta uma peça desmembrada (ou o corpo, se já foi
/// desmembrado) no ar, vai pingando algumas gotas de sangue que deixam manchas no chão.
/// Não depende do PickItemsScript: deteta que o objeto está a ser levado porque está
/// a mover-se, no ar e sem estar em queda livre.
/// </summary>
public class BloodDripTracker : MonoBehaviour
{
    [Header("Quando pinga")]
    [Tooltip("Altura mínima acima do chão para contar como 'transportado'")]
    [SerializeField] private float minHeightAboveFloor = 0.5f;
    [Tooltip("Velocidade mínima (m/s) para pingar")]
    [SerializeField] private float minSpeed = 0.3f;
    [Tooltip("Se cair mais depressa do que isto, é queda livre e não pinga")]
    [SerializeField] private float maxFallSpeed = 2.5f;

    [Header("Frequência")]
    [Tooltip("Distância percorrida entre cada gota (mínimo, máximo). Valores maiores = menos manchas.")]
    [SerializeField] private Vector2 distanceBetweenDrips = new Vector2(0.9f, 1.8f);

    [Header("Corpo")]
    [Tooltip("Opcional. Se vazio, procura o objeto com DetectiveWinTarget.")]
    [SerializeField] private Transform bodyRoot;

    private class State
    {
        public Vector3 last;
        public float travelled;
        public float next;
    }

    private const int BodyKey = -1;

    private readonly Dictionary<int, State> states = new Dictionary<int, State>();
    private Rigidbody[] bodyRigidbodies;
    private bool bodySearched;

    private void Update()
    {
        if (BloodSplatter.Instance == null || RoundManager.Instance == null) return;
        if (RoundManager.Instance.currentState != RoundState.CleanupPhase) return;

        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        // Peças desmembradas
        var parts = TargetObjectPickupDetector.All;
        for (int i = 0; i < parts.Count; i++)
        {
            if (parts[i] == null) continue;
            Track(parts[i].GetInstanceID(), parts[i].GetCenter(), dt);
        }

        // O corpo só pinga se já foi desmembrado (existem peças soltas)
        if (parts.Count > 0 && TryGetBodyCenter(out Vector3 bodyCenter))
            Track(BodyKey, bodyCenter, dt);
    }

    private void Track(int id, Vector3 pos, float dt)
    {
        if (!states.TryGetValue(id, out State s))
        {
            states[id] = new State { last = pos, next = RandomDistance() };
            return;
        }

        Vector3 delta = pos - s.last;
        s.last = pos;

        float speed = delta.magnitude / dt;
        float vy = delta.y / dt;

        // Parado, em queda livre ou teletransportado: não pinga
        if (speed < minSpeed || speed > 15f || vy < -maxFallSpeed) return;

        // Tem de estar no ar (a ser levado), não encostado ao chão
        if (!BloodSplatter.Instance.TryGetFloorBelow(pos, out RaycastHit hit)) return;
        if (pos.y - hit.point.y < minHeightAboveFloor) return;

        s.travelled += delta.magnitude;

        if (s.travelled >= s.next)
        {
            s.travelled = 0f;
            s.next = RandomDistance();
            BloodSplatter.Instance.Drip(pos);
        }
    }

    private float RandomDistance()
    {
        return Random.Range(distanceBetweenDrips.x, distanceBetweenDrips.y);
    }

    private bool TryGetBodyCenter(out Vector3 center)
    {
        center = default;

        if (bodyRoot == null && !bodySearched)
        {
            bodySearched = true;
            var marker = FindFirstObjectByType<DetectiveWinTarget>();
            if (marker != null) bodyRoot = marker.transform;
        }

        if (bodyRoot == null) return false;

        if (bodyRigidbodies == null)
            bodyRigidbodies = bodyRoot.GetComponentsInChildren<Rigidbody>();

        if (bodyRigidbodies.Length == 0)
        {
            center = bodyRoot.position;
            return true;
        }

        Vector3 sum = Vector3.zero;
        int n = 0;

        foreach (var rb in bodyRigidbodies)
        {
            if (rb == null) continue;
            sum += rb.worldCenterOfMass;
            n++;
        }

        if (n == 0) return false;

        center = sum / n;
        return true;
    }
}*/


/*using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Põe este script no MESMO objeto do BloodSplatter.
/// Quando a Cleanup Crew transporta uma peça desmembrada (ou o corpo, se já foi
/// desmembrado) no ar, vai pingando algumas gotas de sangue que deixam manchas no chão.
/// Não depende do PickItemsScript: deteta que o objeto está a ser levado porque está
/// a mover-se, no ar e sem estar em queda livre.
/// </summary>
public class BloodDripTracker : MonoBehaviour
{
    [Header("Quando pinga")]
    [Tooltip("Altura mínima acima do chão para contar como 'transportado'")]
    [SerializeField] private float minHeightAboveFloor = 0.5f;
    [Tooltip("Velocidade mínima (m/s) para pingar")]
    [SerializeField] private float minSpeed = 0.3f;
    [Tooltip("Se cair mais depressa do que isto, é queda livre e não pinga")]
    [SerializeField] private float maxFallSpeed = 2.5f;

    [Header("Frequência")]
    [Tooltip("Distância percorrida entre cada gota (mínimo, máximo). Valores maiores = menos manchas.")]
    [SerializeField] private Vector2 distanceBetweenDrips = new Vector2(0.9f, 1.8f);

    [Header("Corpo")]
    [Tooltip("Opcional. Se vazio, procura o objeto com DetectiveWinTarget.")]
    [SerializeField] private Transform bodyRoot;

    private class State
    {
        public Vector3 last;
        public float travelled;
        public float next;
    }

    private const int BodyKey = -1;

    private readonly Dictionary<int, State> states = new Dictionary<int, State>();
    private Rigidbody[] bodyRigidbodies;
    private bool bodySearched;

    private void Update()
    {
        if (BloodSplatter.Instance == null || RoundManager.Instance == null) return;
        if (RoundManager.Instance.currentState != RoundState.CleanupPhase) return;

        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        // Peças desmembradas
        var parts = TargetObjectPickupDetector.All;
        for (int i = 0; i < parts.Count; i++)
        {
            if (parts[i] == null) continue;
            Track(parts[i].GetInstanceID(), parts[i].GetCenter(), dt);
        }

        // O corpo só pinga se já foi desmembrado (existem peças soltas)
        if (parts.Count > 0 && TryGetBodyCenter(out Vector3 bodyCenter))
            Track(BodyKey, bodyCenter, dt);
    }

    private void Track(int id, Vector3 pos, float dt)
    {
        if (!states.TryGetValue(id, out State s))
        {
            states[id] = new State { last = pos, next = RandomDistance() };
            return;
        }

        Vector3 delta = pos - s.last;
        s.last = pos;

        float speed = delta.magnitude / dt;
        float vy = delta.y / dt;

        // Parado, em queda livre ou teletransportado: não pinga
        if (speed < minSpeed || speed > 15f || vy < -maxFallSpeed) return;

        // Tem de estar no ar (a ser levado), não encostado ao chão
        if (!BloodSplatter.Instance.TryGetFloorBelow(pos, out RaycastHit hit)) return;
        if (pos.y - hit.point.y < minHeightAboveFloor) return;

        s.travelled += delta.magnitude;

        if (s.travelled >= s.next)
        {
            s.travelled = 0f;
            s.next = RandomDistance();
            BloodSplatter.Instance.Drip(pos);
        }
    }

    private float RandomDistance()
    {
        return Random.Range(distanceBetweenDrips.x, distanceBetweenDrips.y);
    }

    private bool TryGetBodyCenter(out Vector3 center)
    {
        center = default;

        if (bodyRoot == null && !bodySearched)
        {
            bodySearched = true;
            var marker = FindFirstObjectByType<DetectiveWinTarget>();
            if (marker != null) bodyRoot = marker.transform;
        }

        if (bodyRoot == null) return false;

        if (bodyRigidbodies == null)
            bodyRigidbodies = bodyRoot.GetComponentsInChildren<Rigidbody>();

        if (bodyRigidbodies.Length == 0)
        {
            center = bodyRoot.position;
            return true;
        }

        Vector3 sum = Vector3.zero;
        int n = 0;

        foreach (var rb in bodyRigidbodies)
        {
            if (rb == null) continue;
            sum += rb.worldCenterOfMass;
            n++;
        }

        if (n == 0) return false;

        center = sum / n;
        return true;
    }
}
*/