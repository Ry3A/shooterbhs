using UnityEngine;
using UnityEngine.SceneManagement;

public class PlayerRespawnOnDeath : MonoBehaviour
{
    [SerializeField] private Health health;

    private void Awake()
    {
        if (health == null) health = GetComponent<Health>();
        health.onDeath.AddListener(OnDeath);
    }

    private void OnDeath()
    {
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }
}
