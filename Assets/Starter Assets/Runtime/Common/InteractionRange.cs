using Mirror;
using StarterAssets;
using UnityEngine;

// Validação no servidor: o jogador que pede a interação tem de estar perto do objeto.
public static class InteractionRange
{
    private const float MaxDistance = 5f;

    public static bool IsNear(NetworkConnectionToClient sender, Transform target)
    {
        if (sender == null || sender.identity == null)
        {
            Debug.LogWarning($"Interação recusada em {target.name}: ligação sem jogador.", target);
            return false;
        }

        // A raiz do jogador pode ficar parada se quem anda for um filho,
        // por isso usa-se o objeto que tem o PlayerInteraction.
        var interaction = sender.identity.GetComponentInChildren<PlayerInteraction>(true);
        Vector3 player = interaction != null
            ? interaction.transform.position
            : sender.identity.transform.position;

        float distance = Vector3.Distance(player, target.position);

        // Usa os colliders, porque o pivô de um móvel grande pode estar longe.
        foreach (Collider c in target.GetComponentsInChildren<Collider>())
            distance = Mathf.Min(distance, Vector3.Distance(player, c.bounds.ClosestPoint(player)));

        bool near = distance <= MaxDistance;
        Debug.Log($"Interação em {target.name}: distância {distance:F1} m, " +
                  (near ? "aceite." : "recusada."), target);
        return near;
    }
}