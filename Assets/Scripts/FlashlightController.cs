using UnityEngine;
using UnityEngine.InputSystem;

public class FlashlightController : MonoBehaviour
{
    [Header("Linterna")]
    public Light flashlightLight;
    public bool startOn = true;

    [Header("Suavizado de luz por script")]
    public bool generateSoftCookie = true;
    [Range(64, 512)]
    public int cookieResolution = 256;
    [Range(0.2f, 0.95f)]
    public float softFalloffStart = 0.25f;
    [Range(1f, 5f)]
    public float falloffExponent = 2.2f;
    public float baseSpotAngle = 65f;

    [Header("Parpadeo ocasional")]
    public bool enableFlicker = true;
    public float minTimeBetweenFlickers = 4f;
    public float maxTimeBetweenFlickers = 10f;
    public float flickerBurstDuration = 0.3f;
    public float minFlickerInterval = 0.03f;
    public float maxFlickerInterval = 0.09f;
    [Range(0f, 1f)]
    public float dimIntensityMultiplier = 0.25f;
    public float flickerAngleJitter = 2.5f;

    [Header("Opcional: Sonido de clic")]
    public AudioSource audioSource;
    public AudioClip toggleSound;

    private float baseIntensity;
    private bool isManualOff = false;
    private Texture2D runtimeCookie;

    private float nextBurstTimer = 0f;
    private float burstEndTimer = 0f;
    private float nextToggleFlickerTimer = 0f;
    private bool isDimmed = false;

    void Start()
    {
        if (flashlightLight == null)
        {
            flashlightLight = GetComponent<Light>();
        }

        if (flashlightLight != null)
        {
            baseIntensity = flashlightLight.intensity;
            flashlightLight.spotAngle = baseSpotAngle;

            if (generateSoftCookie && flashlightLight.cookie == null)
            {
                runtimeCookie = CreateSoftRadialCookie(cookieResolution, softFalloffStart, falloffExponent);
                flashlightLight.cookie = runtimeCookie;
            }

            isManualOff = !startOn;
            flashlightLight.enabled = startOn;
        }

        ScheduleNextBurst();
    }

    void Update()
    {
        if (Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame)
        {
            ToggleFlashlight();
        }

        UpdateFlicker();
    }

    public void ToggleFlashlight()
    {
        if (flashlightLight == null) return;

        isManualOff = !isManualOff;
        isDimmed = false;
        flashlightLight.intensity = baseIntensity;
        flashlightLight.spotAngle = baseSpotAngle;
        flashlightLight.enabled = !isManualOff;

        if (audioSource != null && toggleSound != null)
        {
            audioSource.PlayOneShot(toggleSound);
        }
    }

    void UpdateFlicker()
    {
        if (!enableFlicker || flashlightLight == null || isManualOff)
        {
            return;
        }

        if (Time.time < nextBurstTimer)
        {
            if (!flashlightLight.enabled || isDimmed)
            {
                RestoreFullLight();
            }
            return;
        }

        if (Time.time >= burstEndTimer)
        {
            RestoreFullLight();
            ScheduleNextBurst();
            return;
        }

        if (Time.time >= nextToggleFlickerTimer)
        {
            isDimmed = !isDimmed;

            if (isDimmed)
            {
                flashlightLight.spotAngle = baseSpotAngle + Random.Range(-flickerAngleJitter, flickerAngleJitter);

                if (Random.value < 0.35f)
                {
                    flashlightLight.enabled = false;
                }
                else
                {
                    flashlightLight.enabled = true;
                    flashlightLight.intensity = baseIntensity * dimIntensityMultiplier;
                }
            }
            else
            {
                flashlightLight.enabled = true;
                flashlightLight.intensity = baseIntensity;
                flashlightLight.spotAngle = baseSpotAngle;
            }

            nextToggleFlickerTimer = Time.time + Random.Range(minFlickerInterval, maxFlickerInterval);
        }
    }

    void RestoreFullLight()
    {
        isDimmed = false;
        if (flashlightLight != null)
        {
            flashlightLight.enabled = true;
            flashlightLight.intensity = baseIntensity;
            flashlightLight.spotAngle = baseSpotAngle;
        }
    }

    void ScheduleNextBurst()
    {
        float delay = Random.Range(minTimeBetweenFlickers, maxTimeBetweenFlickers);
        nextBurstTimer = Time.time + delay;
        burstEndTimer = nextBurstTimer + flickerBurstDuration;
        nextToggleFlickerTimer = nextBurstTimer;
    }

    private Texture2D CreateSoftRadialCookie(int size, float falloffStart, float exponent)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        float half = (size - 1) * 0.5f;
        Color[] pixels = new Color[size * size];

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x - half) / half;
                float dy = (y - half) / half;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);

                float value = 0f;
                if (dist < 1f)
                {
                    float t = Mathf.InverseLerp(1f, Mathf.Clamp(falloffStart, 0.05f, 0.9f), dist);
                    value = Mathf.Pow(Mathf.SmoothStep(0f, 1f, t), exponent);
                }

               
                pixels[y * size + x] = new Color(value, value, value, value);
            }
        }

        tex.SetPixels(pixels);
        tex.Apply();
        return tex;
    }

    void OnDestroy()
    {
        if (runtimeCookie != null)
        {
            Destroy(runtimeCookie);
        }
    }
}