using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class PlayerHealth : MonoBehaviour
{
    [Header("Salud y Barra de Vida")]
    public float maxHealth = 100f;
    public float currentHealth;
    [Tooltip("Image de la barra con Image Type = Filled.")]
    public Image healthBarFill;
    public float fillSmoothSpeed = 10f;
    public Gradient healthColorGradient;

    [Header("Reinicio del nivel")]
    public float restartDelay = 1.2f;
    public bool unlockCursorOnDeath = false;

    [Header("Sonido opcional al morir")]
    public AudioSource audioSource;
    public AudioClip deathSound;

    private bool isDead = false;

    public bool IsDead => isDead;
    public float HealthNormalized => maxHealth > 0f ? Mathf.Clamp01(currentHealth / maxHealth) : 0f;

    void Awake()
    {
        currentHealth = maxHealth;
        UpdateHealthUI(instant: true);
    }

    void Update()
    {
        UpdateHealthUI(instant: false);
    }

    public void TakeDamagePercent(float percent)
    {
        if (isDead) return;
        float amount = maxHealth * (Mathf.Clamp(percent, 0f, 100f) / 100f);
        TakeDamage(amount);
    }

    public void TakeDamage(float amount)
    {
        if (isDead || amount <= 0f) return;

        currentHealth = Mathf.Max(0f, currentHealth - amount);
        UpdateHealthUI(instant: false);

        if (currentHealth <= 0f)
        {
            Die();
        }
    }

    public void Heal(float amount)
    {
        if (isDead || amount <= 0f) return;
        currentHealth = Mathf.Min(maxHealth, currentHealth + amount);
    }

    public void Die()
    {
        if (isDead) return;
        isDead = true;
        currentHealth = 0f;
        UpdateHealthUI(instant: true);

        PlayerMovement movement = GetComponent<PlayerMovement>();
        if (movement != null)
        {
            movement.enabled = false;
        }

        if (unlockCursorOnDeath)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        if (audioSource != null && deathSound != null)
        {
            audioSource.PlayOneShot(deathSound);
        }

        StartCoroutine(RestartLevelRoutine());
    }

    private void UpdateHealthUI(bool instant)
    {
        if (healthBarFill == null) return;

        float target = HealthNormalized;
        healthBarFill.fillAmount = instant
            ? target
            : Mathf.MoveTowards(healthBarFill.fillAmount, target, Time.deltaTime * fillSmoothSpeed);

        if (healthColorGradient != null && healthColorGradient.colorKeys.Length > 0)
        {
            healthBarFill.color = healthColorGradient.Evaluate(healthBarFill.fillAmount);
        }
    }

    private IEnumerator RestartLevelRoutine()
    {
        yield return new WaitForSeconds(restartDelay);

        Scene currentScene = SceneManager.GetActiveScene();
        SceneManager.LoadScene(currentScene.buildIndex);
    }
}