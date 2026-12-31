
using UnityEngine;

/// <summary>
/// Põe este script no MESMO objeto que tem o CharacterController do DETETIVE.
/// (O OnControllerColliderHit só é chamado no objeto que tem o CharacterController.)
/// Quando o detetive toca numa peça desmembrada ou no corpo, mostra a vitória.
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class DetectiveContactDetector : MonoBehaviour
{
    private void OnControllerColliderHit(ControllerColliderHit hit)
    {
        if (RoundManager.Instance == null) return;
        if (RoundManager.Instance.currentState != RoundState.DetectivePhase) return;

        Collider other = hit.collider;
        if (other == null) return;

        bool isPart = other.GetComponentInParent<TargetObjectPickupDetector>() != null;
        bool isBody = other.GetComponentInParent<DetectiveWinTarget>() != null;

        if (isPart || isBody)
            RoundManager.Instance.DetectiveFoundObject();
    }
}