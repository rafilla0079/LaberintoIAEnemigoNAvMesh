using UnityEngine;

public class FactoryFlickerLight : MonoBehaviour
{
    public enum FlickerStyle { FluorescentMalfunction, UnstableBuzz, IrregularPulse }

    [Header("Luz")]
    public Light targetLight;
    public FlickerStyle style = FlickerStyle.FluorescentMalfunction;

    [Header("Intensidad y Tiempos")]
    public float minIntensity = 0.05f;
    public float maxIntensity = 3.0f;
    [Tooltip("Probabilidad de apagarse por completo durante un parpadeo")]
    [Range(0f, 1f)]
    public float fullOffChance = 0.65f;

    [Header("Ritmo de parpadeo")]
    public float minStepTime = 0.025f;
    public float maxStepTime = 0.12f;
    [Tooltip("En modo FluorescentMalfunction, cuánto dura la fase estable encendida")]
    public float minStableTime = 1.5f;
    public float maxStableTime = 5.0f;
    [Tooltip("Cuánto dura la ráfaga de fallo")]
    public float minMalfunctionTime = 0.35f;
    public float maxMalfunctionTime = 1.4f;

    [Header("Lámpara visual opcional (Emission)")]
    public Renderer lampRenderer;
    public string emissionColorProperty = "_EmissionColor";
    public float emissionMultiplier = 1.5f;

    [Header("Sonido opcional (Zumbido / Chispa)")]
    public AudioSource audioSource;
    public AudioClip buzzLoopClip;
    public AudioClip sparkClip;
    [Range(0f, 1f)]
    public float sparkVolume = 0.4f;

    private Color baseLightColor;
    private Material lampMaterialInstance;
    private Color baseEmissionColor;

    private float nextStepTimer = 0f;
    private float phaseTimer = 0f;
    private bool inMalfunctionPhase = true;
    private float currentIntensity = 0f;

    void Start()
    {
        if (targetLight == null)
        {
            targetLight = GetComponent<Light>();
        }

        if (targetLight != null)
        {
            baseLightColor = targetLight.color;
            maxIntensity = Mathf.Max(maxIntensity, targetLight.intensity);
        }

        if (lampRenderer != null)
        {
           
            lampMaterialInstance = lampRenderer.material;
            if (lampMaterialInstance.HasProperty(emissionColorProperty))
            {
                baseEmissionColor = lampMaterialInstance.GetColor(emissionColorProperty);
                if (baseEmissionColor.maxColorComponent <= 0.01f && targetLight != null)
                {
                    baseEmissionColor = baseLightColor;
                }
            }
        }

        if (audioSource != null && buzzLoopClip != null)
        {
            audioSource.clip = buzzLoopClip;
            audioSource.loop = true;
            audioSource.Play();
        }

        phaseTimer = Random.Range(minMalfunctionTime, maxMalfunctionTime);
        ApplyIntensity(minIntensity, false);
    }

    void Update()
    {
        if (targetLight == null) return;

        switch (style)
        {
            case FlickerStyle.FluorescentMalfunction:
                UpdateFluorescentMalfunction();
                break;

            case FlickerStyle.UnstableBuzz:
                UpdateUnstableBuzz();
                break;

            case FlickerStyle.IrregularPulse:
                UpdateIrregularPulse();
                break;
        }
    }

    void UpdateFluorescentMalfunction()
    {
        phaseTimer -= Time.deltaTime;

        if (inMalfunctionPhase)
        {
            if (Time.time >= nextStepTimer)
            {
                bool turnOffCompletely = Random.value < fullOffChance;
                float nextVal = turnOffCompletely
                    ? 0f
                    : Random.Range(minIntensity, maxIntensity * 0.75f);

                ApplyIntensity(nextVal, turnOffCompletely && Random.value < 0.25f);
                nextStepTimer = Time.time + Random.Range(minStepTime, maxStepTime);
            }

            if (phaseTimer <= 0f)
            {
                inMalfunctionPhase = false;
                phaseTimer = Random.Range(minStableTime, maxStableTime);
                ApplyIntensity(maxIntensity, false);
            }
        }
        else
        {
           
            float microJitter = Mathf.Sin(Time.time * 45f) * (maxIntensity * 0.03f);
            ApplyIntensity(Mathf.Max(0f, maxIntensity + microJitter), false);

            if (phaseTimer <= 0f)
            {
                inMalfunctionPhase = true;
                phaseTimer = Random.Range(minMalfunctionTime, maxMalfunctionTime);
                nextStepTimer = Time.time;
            }
        }
    }

    void UpdateUnstableBuzz()
    {
        if (Time.time >= nextStepTimer)
        {
            bool turnOffCompletely = Random.value < fullOffChance;
            float nextVal = turnOffCompletely
                ? 0f
                : Random.Range(minIntensity, maxIntensity);

            ApplyIntensity(nextVal, turnOffCompletely && Random.value < 0.2f);
            nextStepTimer = Time.time + Random.Range(minStepTime * 0.6f, maxStepTime * 0.8f);
        }
    }

    void UpdateIrregularPulse()
    {
        if (Time.time >= nextStepTimer)
        {
            float roll = Random.value;
            float targetVal;

            if (roll < 0.25f)
                targetVal = 0f;
            else if (roll < 0.6f)
                targetVal = Random.Range(minIntensity, maxIntensity * 0.45f);
            else
                targetVal = maxIntensity;

            currentIntensity = Mathf.Lerp(currentIntensity, targetVal, 0.75f);
            ApplyIntensity(currentIntensity, false);
            nextStepTimer = Time.time + Random.Range(minStepTime * 1.5f, maxStepTime * 2.2f);
        }
    }

    void ApplyIntensity(float intensity, bool playSpark)
    {
        currentIntensity = intensity;
        targetLight.enabled = intensity > 0.01f;
        targetLight.intensity = intensity;

        if (playSpark && audioSource != null && sparkClip != null)
        {
            audioSource.PlayOneShot(sparkClip, sparkVolume);
        }

        if (lampMaterialInstance != null && lampMaterialInstance.HasProperty(emissionColorProperty))
        {
            float normalized = maxIntensity > 0.001f ? Mathf.Clamp01(intensity / maxIntensity) : 0f;
            Color finalEmission = baseEmissionColor * (normalized * emissionMultiplier);
            lampMaterialInstance.SetColor(emissionColorProperty, finalEmission);
        }
    }

    void OnDestroy()
    {
        if (lampMaterialInstance != null)
        {
            Destroy(lampMaterialInstance);
        }
    }
}