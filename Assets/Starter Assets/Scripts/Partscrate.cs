using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Põe este script num objeto filho do caixote, com um Box Collider que cubra
/// o INTERIOR do caixote (fica automaticamente como Trigger).
/// As peças e o corpo só contam como apanhados quando estão dentro desta zona.
/// </summary>
[RequireComponent(typeof(Collider))]
public class PartsCrate : MonoBehaviour
{
    public static readonly List<PartsCrate> All = new List<PartsCrate>();

    private Collider zone;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => All.Clear();

    private void Awake()
    {
        zone = GetComponent<Collider>();
        zone.isTrigger = true; // a zona não bloqueia nada
    }

    private void OnEnable()
    {
        if (!All.Contains(this)) All.Add(this);
    }

    private void OnDisable()
    {
        All.Remove(this);
    }

    public bool Contains(Vector3 point)
    {
        if (zone == null) zone = GetComponent<Collider>();

        Vector3 closest = zone.ClosestPoint(point);
        return (closest - point).sqrMagnitude < 0.0001f;
    }
}
