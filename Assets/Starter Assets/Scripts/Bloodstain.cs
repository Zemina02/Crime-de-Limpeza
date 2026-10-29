using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Criada automaticamente pelo BloodSplatter. Guarda quanta "sujidade" resta
/// e vai ficando transparente à medida que a vassoura a limpa.
/// </summary>
public class BloodStain : MonoBehaviour
{
    // Todas as manchas atualmente na cena
    public static readonly List<BloodStain> All = new List<BloodStain>();

    private SpriteRenderer sr;
    private float baseAlpha = 1f;
    private float health = 1f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => All.Clear();

    private void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        if (sr != null) baseAlpha = sr.color.a;
    }

    private void OnEnable()
    {
        All.Add(this);
    }

    private void OnDisable()
    {
        All.Remove(this);
    }

    /// <summary>Reduz a mancha. Quando chega a zero, desaparece.</summary>
    public void Clean(float amount)
    {
        if (health <= 0f) return;

        health -= amount;

        if (health <= 0f)
        {
            Destroy(gameObject);
            return;
        }

        if (sr != null)
        {
            Color c = sr.color;
            c.a = baseAlpha * Mathf.Clamp01(health);
            sr.color = c;
        }
    }
}
