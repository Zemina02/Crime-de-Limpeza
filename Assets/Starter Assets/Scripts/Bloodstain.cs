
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

    /// <summary>True se um detetive já viu esta mancha.</summary>
    public bool Discovered { get; private set; }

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

    /// <summary>
    /// True se o ponto (no mundo) está por cima da parte VISÍVEL da mancha (usa a transparência
    /// do sprite). 'leeway' é uma folga em metros à volta do ponto.
    /// </summary>
    public bool ContainsWorldPoint(Vector3 worldPoint, float leeway = 0.03f)
    {
        if (sr == null || sr.sprite == null) return false;

        Texture2D tex = sr.sprite.texture;
        Vector3 local = transform.InverseTransformPoint(worldPoint);

        float scale = Mathf.Max(0.01f, transform.lossyScale.x);
        float l = leeway / scale;

        // O sprite ocupa 1x1 unidade no espaço local, centrado
        return Visible(tex, local.x, local.y)
            || (l > 0f && (Visible(tex, local.x + l, local.y) || Visible(tex, local.x - l, local.y) ||
                           Visible(tex, local.x, local.y + l) || Visible(tex, local.x, local.y - l)));
    }

    private static bool Visible(Texture2D tex, float x, float y)
    {
        if (Mathf.Abs(x) > 0.5f || Mathf.Abs(y) > 0.5f) return false;
        return tex.GetPixelBilinear(x + 0.5f, y + 0.5f).a >= 0.35f;
    }

    /// <summary>Marca a mancha como descoberta e muda-lhe a cor (mantém a opacidade).</summary>
    public void MarkDiscovered(Color tint)
    {
        if (Discovered) return;
        Discovered = true;

        if (sr != null)
        {
            Color c = sr.color;
            sr.color = new Color(tint.r, tint.g, tint.b, c.a);
        }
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

    // Disparado em qualquer limpeza (mesmo de manchas que não dão pontos).
    // Usado pela vassoura para ficar suja.
    public static event System.Action<float> OnCleanedAny;

    /// <summary>False nas manchas deixadas pela vassoura suja (evita ganhar pontos a limpar o que se sujou).</summary>
    public bool GivesPoints = true;

    /// <summary>Até este instante (Time.time) a mancha não pode ser limpa.</summary>
    public float CleanableAfter;

    /// <summary>True se um detetive já viu esta mancha.</summary>
    public bool Discovered { get; private set; }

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

    /// <summary>Marca a mancha como descoberta e muda-lhe a cor (mantém a opacidade).</summary>
    public void MarkDiscovered(Color tint)
    {
        if (Discovered) return;
        Discovered = true;

        if (sr != null)
        {
            Color c = sr.color;
            sr.color = new Color(tint.r, tint.g, tint.b, c.a);
        }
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
}*/

<<<<<<< Updated upstream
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
=======


>>>>>>> Stashed changes
