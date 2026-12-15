
using UnityEngine;

public class canvas : MonoBehaviour
{
    public GameObject timerText;
    public GameObject partsCounter;

    void Start()
    {
        // Obter os RectTransforms
        RectTransform timerRect = timerText.GetComponent<RectTransform>();
        RectTransform partsRect = partsCounter.GetComponent<RectTransform>();

        // TIMER - Centro superior do Canvas
        timerRect.anchorMin = new Vector2(0.5f, 0.9f);
        timerRect.anchorMax = new Vector2(0.5f, 0.9f);
        timerRect.pivot = new Vector2(0.5f, 0.5f);
        timerRect.anchoredPosition = Vector2.zero;

        // PARTS COUNTER - Canto superior esquerdo
        partsRect.anchorMin = new Vector2(0f, 1f);
        partsRect.anchorMax = new Vector2(0f, 1f);
        partsRect.pivot = new Vector2(0f, 1f);
        partsRect.anchoredPosition = new Vector2(20f, -20f);
    }
}
