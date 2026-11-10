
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

    // Disparado sempre que a vassoura limpa uma parte da mancha.
    // O valor é a fração de UMA mancha que foi limpa (0 a 1).
    public static event System.Action<float> OnCleaned;

    // Disparado em qualquer limpeza (mesmo de manchas que não dão pontos).
    // Usado pela vassoura para ficar suja.
    public static event System.Action<float> OnCleanedAny;

    /// <summary>False nas manchas deixadas pela vassoura suja (evita ganhar pontos a limpar o que se sujou).</summary>
    public bool GivesPoints = true;

    /// <summary>Até este instante (Time.time) a mancha não pode ser limpa.</summary>
    public float CleanableAfter;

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
        if (Time.time < CleanableAfter) return;

        float cleaned = Mathf.Min(amount, health);
        health -= amount;
        OnCleanedAny?.Invoke(cleaned);
        if (GivesPoints) OnCleaned?.Invoke(cleaned);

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

/*using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Criada automaticamente pelo BloodSplatter. Guarda quanta "sujidade" resta
/// e vai ficando transparente à medida que a vassoura a limpa.
/// </summary>
public class BloodStain : MonoBehaviour
{
    // Todas as manchas atualmente na cena
    public static readonly List<BloodStain> All = new List<BloodStain>();

    // Disparado sempre que a vassoura limpa uma parte da mancha.
    // O valor é a fração de UMA mancha que foi limpa (0 a 1).
    public static event System.Action<float> OnCleaned;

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

        float cleaned = Mathf.Min(amount, health);
        health -= amount;
        OnCleaned?.Invoke(cleaned);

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
}*/

/*using System.Collections.Generic;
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
*/