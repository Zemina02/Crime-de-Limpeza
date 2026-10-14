using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerInteraction : MonoBehaviour
{
    public Camera playerCamera;
    public float interactionDistance = 3f;

    void Update()
    {
        if (Keyboard.current.eKey.wasPressedThisFrame)
        {
            Ray ray = playerCamera.ViewportPointToRay(
                new Vector3(0.5f, 0.5f, 0));

            if (Physics.Raycast(ray, out RaycastHit hit, interactionDistance))
            {
                CabinetDoor cabinet =
                    hit.collider.GetComponentInParent<CabinetDoor>();

                if (cabinet != null)
                {
                    cabinet.ToggleDoor();
                }
                ToiletLid lid =
                    hit.collider.GetComponentInParent<ToiletLid>();

                if (lid != null)
                {
                    lid.ToggleLid();
                }
            }
        }
    }
}