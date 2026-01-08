using UnityEngine;

public class PlayerDeathHandler : MonoBehaviour
{
    [SerializeField] private MonoBehaviour[] disableOnDeath;

    public void OnPlayerDeath()
    {
        foreach (var c in disableOnDeath)
            if (c != null) c.enabled = false;

        // можно ещё отключить CharacterController/оружие/камера-скрипт
        Debug.Log("Player died!");
    }
}
