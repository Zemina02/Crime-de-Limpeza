using System.Reflection;
using UnityEngine;
using UnityEngine.InputSystem;
using StarterAssets;

public class PickupReleaseGuard : MonoBehaviour
{
    private const bool DebugLog = true;

    private static readonly FieldInfo TargetField =
        typeof(PickItemsScript).GetField(
            "targetRb",
            BindingFlags.Instance | BindingFlags.NonPublic
        );

    private PickItemsScript[] pickers = new PickItemsScript[0];
    private float nextRefresh;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        if (FindFirstObjectByType<PickupReleaseGuard>() != null)
            return;

        GameObject go = new GameObject("PickupReleaseGuard");
        DontDestroyOnLoad(go);
        go.AddComponent<PickupReleaseGuard>();
    }

    private void Update()
    {
        if (TargetField == null)
        {
            Debug.LogError(
                "PickupReleaseGuard: não encontrei o campo targetRb em PickItemsScript.",
                this
            );
            enabled = false;
            return;
        }

        if (Time.unscaledTime >= nextRefresh)
        {
            nextRefresh = Time.unscaledTime + 0.5f;
            pickers = FindObjectsByType<PickItemsScript>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None
            );
        }

        bool mousePressed =
            Mouse.current != null &&
            Mouse.current.leftButton.isPressed;

        foreach (PickItemsScript picker in pickers)
        {
            if (picker == null)
                continue;

            Rigidbody held = TargetField.GetValue(picker) as Rigidbody;
            if (held == null)
                continue;

            StarterAssetsInputs inputs =
                picker.GetComponent<StarterAssetsInputs>();

            if (!picker.isActiveAndEnabled ||
                (inputs != null && !inputs.enabled))
            {
                Release(picker, inputs, held, "o jogador deixou de estar ativo");
                continue;
            }

            if (!mousePressed)
                Release(picker, inputs, held, "o botão do rato foi largado");
        }
    }

    private void Release(
        PickItemsScript picker,
        StarterAssetsInputs inputs,
        Rigidbody held,
        string reason
    )
    {
        string heldName = held != null ? held.name : "?";

        picker.ReleaseObject();
        ClearUse(inputs);

        if (DebugLog)
        {
            Debug.Log(
                "PickupReleaseGuard: larguei '" + heldName + "' (" + reason + ").",
                picker
            );
        }
    }

    private static void ClearUse(StarterAssetsInputs inputs)
    {
        if (inputs != null)
            inputs.UseInput(false);
    }
}



/*using System.Reflection;
using UnityEngine;
using UnityEngine.InputSystem;
using StarterAssets;

/// <summary>
/// Instala-se SOZINHO ao abrir o jogo (não é preciso pôr em nenhum objeto) e NÃO altera o PickItemsScript.
///
/// PROBLEMA: às vezes, depois de largar o botão esquerdo do rato, a peça continua "agarrada".
/// Acontece porque o código que larga a peça está dentro do PickUpItems(), e este só é chamado
/// enquanto o botão está premido (por exemplo, quando o agarrar passa pelo PlayerInventory do detetive).
/// Se o botão é largado e o PickUpItems() deixa de ser chamado, o 'targetRb' fica guardado e a peça
/// nunca é largada.
///
/// SOLUÇÃO: este vigia verifica os PickItemsScript a cada frame. Se um deles continua a segurar uma peça e o
/// botão esquerdo do rato já não está premido (ou o jogador deixou de estar ativo), larga a peça nesse
/// mesmo frame. É a mesma condição que o PickItemsScript usa para largar; só que corre sempre.
/// </summary>
public class PickupReleaseGuard : MonoBehaviour
{
    private const bool DebugLog = true;

    private static readonly FieldInfo TargetField =
        typeof(PickItemsScript).GetField("targetRb", BindingFlags.Instance | BindingFlags.NonPublic);

    private static readonly MethodInfo ReleaseMethod =
        typeof(PickItemsScript).GetMethod("ReleaseObject", BindingFlags.Instance | BindingFlags.NonPublic);

    private PickItemsScript[] pickers = new PickItemsScript[0];
    private float nextRefresh;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        if (FindFirstObjectByType<PickupReleaseGuard>() != null) return;

        GameObject go = new GameObject("PickupReleaseGuard");
        DontDestroyOnLoad(go);
        go.AddComponent<PickupReleaseGuard>();
    }

    private void Update()
    {
        if (TargetField == null) return;

        if (Time.unscaledTime >= nextRefresh)
        {
            nextRefresh = Time.unscaledTime + 0.5f;
            pickers = FindObjectsByType<PickItemsScript>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        }

        bool pressed = Mouse.current != null && Mouse.current.leftButton.isPressed;

        foreach (PickItemsScript p in pickers)
        {
            if (p == null) continue;

            Rigidbody held = TargetField.GetValue(p) as Rigidbody;
            if (held == null) continue;

            StarterAssetsInputs inputs = p.GetComponent<StarterAssetsInputs>();

            // O jogador deixou de estar ativo (ex.: mudança de fase) com uma peça na mão
            if (!p.isActiveAndEnabled || (inputs != null && !inputs.enabled))
            {
                Release(p, inputs, held, "o jogador deixou de estar ativo");
                continue;
            }

            // O botão já não está premido mas a peça continua agarrada: larga no mesmo frame
            if (!pressed)
                Release(p, inputs, held, "o botão já não estava premido");
        }
    }

    private void Release(PickItemsScript p, StarterAssetsInputs inputs, Rigidbody held, string reason)
    {
        if (ReleaseMethod != null) ReleaseMethod.Invoke(p, null);
        else TargetField.SetValue(p, null);

        ClearUse(inputs);

        if (DebugLog)
            Debug.Log("PickupReleaseGuard: larguei '" + (held != null ? held.name : "?") + "' (" + reason + ").", p);
    }

    // Se o 'use' ficou preso a true, o PickItemsScript voltaria logo a agarrar a peça
    private static void ClearUse(StarterAssetsInputs inputs)
    {
        if (inputs == null) return;

        FieldInfo f = typeof(StarterAssetsInputs).GetField("use", BindingFlags.Instance | BindingFlags.Public);
        if (f != null && f.FieldType == typeof(bool))
        {
            f.SetValue(inputs, false);
            return;
        }

        PropertyInfo prop = typeof(StarterAssetsInputs).GetProperty("use", BindingFlags.Instance | BindingFlags.Public);
        if (prop != null && prop.CanWrite && prop.PropertyType == typeof(bool))
            prop.SetValue(inputs, false);
    }
}*/