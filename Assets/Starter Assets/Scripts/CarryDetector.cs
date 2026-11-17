using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using StarterAssets;

/// <summary>
/// Descobre que Rigidbody está a ser levado por cada PickItemsScript / DronePickup,
/// lendo o campo privado 'targetRb' (assim não é preciso mexer nesses scripts). Só LÊ.
/// </summary>
public static class CarryDetector
{
    private static readonly FieldInfo PickField =
        typeof(PickItemsScript).GetField("targetRb", BindingFlags.Instance | BindingFlags.NonPublic);

    private static readonly FieldInfo DroneField =
        typeof(DronePickup).GetField("targetRb", BindingFlags.Instance | BindingFlags.NonPublic);

    private static PickItemsScript[] pickers = new PickItemsScript[0];
    private static DronePickup[] drones = new DronePickup[0];
    private static readonly HashSet<Rigidbody> held = new HashSet<Rigidbody>();

    private static float nextRefresh;
    private static int lastFrame = -1;
    private static bool warned;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        pickers = new PickItemsScript[0];
        drones = new DronePickup[0];
        held.Clear();
        nextRefresh = 0f;
        lastFrame = -1;
    }

    public static bool IsHeld(Rigidbody rb)
    {
        if (rb == null) return false;

        if (lastFrame != Time.frameCount)
        {
            lastFrame = Time.frameCount;
            Refresh();
        }

        return held.Contains(rb);
    }

    private static void Refresh()
    {
        if (Time.unscaledTime >= nextRefresh)
        {
            nextRefresh = Time.unscaledTime + 1f;
            pickers = Object.FindObjectsByType<PickItemsScript>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            drones = Object.FindObjectsByType<DronePickup>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        }

        held.Clear();

        if ((PickField == null || DroneField == null) && !warned)
        {
            warned = true;
            Debug.LogWarning("CarryDetector: não encontrei o campo 'targetRb' no PickItemsScript/DronePickup. " +
                             "Se o renomeaste, atualiza o CarryDetector.");
        }

        if (PickField != null)
        {
            foreach (var p in pickers)
            {
                if (p == null) continue;
                if (PickField.GetValue(p) is Rigidbody rb && rb != null) held.Add(rb);
            }
        }

        if (DroneField != null)
        {
            foreach (var d in drones)
            {
                if (d == null) continue;
                if (DroneField.GetValue(d) is Rigidbody rb && rb != null) held.Add(rb);
            }
        }
    }
}