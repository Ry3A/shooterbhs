using UnityEngine;
using UnityEngine.Events;

public class Health : MonoBehaviour, IDamageable
{
    [Header("Health")]
    [SerializeField] private float maxHealth = 100f;

    // Лучше скрыть от редактирования, чтобы в префабе не ставили 0 случайно
    [SerializeField, Tooltip("Только для просмотра")]
    private float currentHealth;

    [Header("Death")]
    public UnityEvent onDeath;

    public bool IsDead => currentHealth <= 0f;

    private void Awake()
    {
        currentHealth = maxHealth;
    }

    public void TakeDamage(float amount, Vector3 hitPoint, Vector3 hitNormal, GameObject instigator)
    {
        if (IsDead) return;

        currentHealth = Mathf.Max(currentHealth - amount, 0f);

        if (currentHealth <= 0f)
            onDeath?.Invoke();
    }

    public void HealFull() => currentHealth = maxHealth;
}
