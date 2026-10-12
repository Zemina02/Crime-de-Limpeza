
using UnityEngine;

public class HiddenObject : MonoBehaviour
{
    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Detective"))
        {
            RoundManager.Instance.DetectiveFoundObject();
        }
    }
}

