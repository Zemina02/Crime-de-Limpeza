using UnityEngine;
using UnityEngine.InputSystem;

public class FlashlightToggle : MonoBehaviour
{
    [Header("Lanterna")]
    [SerializeField] private Light flashlight;
    [SerializeField] private bool startOn = false;
    [SerializeField] private Behaviour controllerToCheck;

    private void Start()
    {
        if (flashlight != null)
            flashlight.enabled = startOn;
    }

    private void Update()
    {
        if (Keyboard.current == null || flashlight == null) return;

        // Se foi atribuído um controlador e ele está desativado, ignora o input
        if (controllerToCheck != null && !controllerToCheck.enabled) return;

        if (Keyboard.current.zKey.wasPressedThisFrame)
        {
            flashlight.enabled = !flashlight.enabled;
            GameAudioManager.PlayFlashlightToggle(flashlight.enabled);
        }
    }
   
}
