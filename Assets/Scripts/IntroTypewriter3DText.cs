using System.Collections;
using TMPro;
using UnityEngine;

public class IntroTypewriter3DText : MonoBehaviour
{
    [Header("Referencia Texto 3D")]
    [Tooltip("Arrastra aquí un componente TextMeshPro (3D), no TextMeshProUGUI.")]
    public TMP_Text text3D;
    [Tooltip("Si se activa, el texto 3D mirará hacia la cámara principal cada frame.")]
    public bool faceMainCamera = true;

    [Header("Texto y Velocidad")]
    [TextArea]
    public string message = "Cuidado con el payaso";
    [Tooltip("Segundos entre cada letra")]
    public float charDelay = 0.07f;
    [Tooltip("Segundos que se queda visible tras terminar de escribir")]
    public float holdAfterTyping = 1.8f;
    [Tooltip("Duración al desvanecerse (0 para ocultar de golpe)")]
    public float fadeOutDuration = 0.6f;

    [Header("Sonido opcional al escribir")]
    public AudioSource audioSource;
    public AudioClip typeTickClip;
    [Range(0f, 1f)]
    public float tickVolume = 0.35f;

    private Camera cam;

    private void Awake()
    {
        if (text3D == null)
        {
            text3D = GetComponent<TMP_Text>();
        }
    }

    private void Start()
    {
        if (Camera.main != null)
        {
            cam = Camera.main;
        }

        if (text3D != null)
        {
            StartCoroutine(TypeRoutine());
        }
    }

    private void LateUpdate()
    {
        if (!faceMainCamera || text3D == null) return;

        if (cam == null && Camera.main != null)
        {
            cam = Camera.main;
        }

        if (cam != null)
        {
            Vector3 lookDir = text3D.transform.position - cam.transform.position;
            if (lookDir.sqrMagnitude > 0.0001f)
            {
                text3D.transform.rotation = Quaternion.LookRotation(lookDir);
            }
        }
    }

    private IEnumerator TypeRoutine()
    {
        text3D.text = string.Empty;
        SetTextAlpha(1f);

        foreach (char c in message)
        {
            text3D.text += c;

            if (!char.IsWhiteSpace(c) && audioSource != null && typeTickClip != null)
            {
                audioSource.PlayOneShot(typeTickClip, tickVolume);
            }

            yield return new WaitForSeconds(charDelay);
        }

        if (holdAfterTyping > 0f)
        {
            yield return new WaitForSeconds(holdAfterTyping);
        }

        if (fadeOutDuration > 0f)
        {
            float elapsed = 0f;
            while (elapsed < fadeOutDuration)
            {
                elapsed += Time.deltaTime;
                float alpha = 1f - Mathf.Clamp01(elapsed / fadeOutDuration);
                SetTextAlpha(alpha);
                yield return null;
            }
            SetTextAlpha(0f);
        }

        text3D.gameObject.SetActive(false);
    }

    private void SetTextAlpha(float alpha)
    {
        if (text3D == null) return;
        Color col = text3D.color;
        col.a = alpha;
        text3D.color = col;
    }
}