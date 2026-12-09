using System.Collections;
using UnityEngine;

[RequireComponent(typeof(Collider))]
public class ClownJumpScareTrigger : MonoBehaviour
{
    [Header("Detección del Jugador")]
    public string playerTag = "Player";
    public bool triggerOnce = true;

    [Header("Modelo 3D del Payaso y Posición")]
    [Tooltip("Modelo 3D ya en escena (se activará y moverá). Si lo dejas vacío y pones Prefab, instanciará el Prefab.")]
    public GameObject clownObject;
    public GameObject clownPrefab;
    [Tooltip("Objeto vacío en escena para elegir exactamente dónde y hacia dónde mira el payaso.")]
    public Transform clownSpawnPoint;
    [Tooltip("Opcional: si se deja vacío, usa la posición de este mismo trigger.")]
    public Vector3 fallbackPositionOffset = new Vector3(0f, 0f, 3f);

    [Header("Temblor de Cámara (Terror)")]
    [Tooltip("Arrastra el objeto de la cámara o un hijo 'CameraShakeHolder' encima de la cámara.")]
    public Transform cameraTarget;
    public float shakeDuration = 0.75f;
    public float shakeMagnitude = 0.22f;
    public float shakeFrequency = 28f;
    [Tooltip("Rotación extra de pánico/sacudida en grados.")]
    public float rotationShakeStrength = 4.5f;

    [Header("Audio y Comportamiento")]
    public AudioSource audioSource;
    public AudioClip scareClip;
    [Range(0f, 1f)]
    public float scareVolume = 1f;
    [Tooltip("Si es mayor que 0, oculta/desactiva el payaso tras esos segundos. 0 = se queda visible.")]
    public float hideClownAfterSeconds = 0f;

    private bool hasTriggered = false;
    private Coroutine shakeCoroutine;

    private void Reset()
    {
        Collider col = GetComponent<Collider>();
        if (col != null)
        {
            col.isTrigger = true;
        }
    }

    private void Awake()
    {
        if (cameraTarget == null && Camera.main != null)
        {
            cameraTarget = Camera.main.transform;
        }

        if (clownObject != null && !triggerOnce)
        {
            clownObject.SetActive(false);
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (triggerOnce && hasTriggered) return;
        if (!IsPlayer(other)) return;

        hasTriggered = true;
        SpawnClownAtPosition();
        PlayScareSound();
        TriggerCameraShake();

        if (hideClownAfterSeconds > 0f)
        {
            StartCoroutine(HideClownRoutine(hideClownAfterSeconds));
        }
    }

    private bool IsPlayer(Collider other)
    {
        if (other.CompareTag(playerTag)) return true;
        if (other.transform.root != null && other.transform.root.CompareTag(playerTag)) return true;
        return false;
    }

    private void SpawnClownAtPosition()
    {
        Vector3 targetPos;
        Quaternion targetRot;

        if (clownSpawnPoint != null)
        {
            targetPos = clownSpawnPoint.position;
            targetRot = clownSpawnPoint.rotation;
        }
        else
        {
            targetPos = transform.position + fallbackPositionOffset;
            targetRot = Quaternion.LookRotation(-transform.forward, Vector3.up);
        }

        if (clownObject != null)
        {
            clownObject.transform.SetPositionAndRotation(targetPos, targetRot);
            clownObject.SetActive(true);
        }
        else if (clownPrefab != null)
        {
            clownObject = Instantiate(clownPrefab, targetPos, targetRot);
            clownObject.SetActive(true);
        }
    }

    private void PlayScareSound()
    {
        if (scareClip == null) return;

        if (audioSource != null)
        {
            audioSource.PlayOneShot(scareClip, scareVolume);
        }
        else if (cameraTarget != null)
        {
            AudioSource.PlayClipAtPoint(scareClip, cameraTarget.position, scareVolume);
        }
    }

    public void TriggerCameraShake()
    {
        if (cameraTarget == null) return;

        if (shakeCoroutine != null)
        {
            StopCoroutine(shakeCoroutine);
        }
        shakeCoroutine = StartCoroutine(CameraShakeRoutine());
    }

    private IEnumerator CameraShakeRoutine()
    {
        Vector3 originalLocalPos = cameraTarget.localPosition;
        Quaternion originalLocalRot = cameraTarget.localRotation;

        float elapsed = 0f;
        float seedX = Random.Range(0f, 100f);
        float seedY = Random.Range(0f, 100f);

        while (elapsed < shakeDuration)
        {
            elapsed += Time.deltaTime;
            float normalized = Mathf.Clamp01(elapsed / shakeDuration);
           
            float damper = 1f - Mathf.SmoothStep(0f, 1f, normalized);

            float t = Time.time * shakeFrequency;
            float nx = (Mathf.PerlinNoise(seedX, t) * 2f - 1f) * shakeMagnitude * damper;
            float ny = (Mathf.PerlinNoise(seedY, t * 1.15f) * 2f - 1f) * shakeMagnitude * damper;
            float nz = Random.Range(-1f, 1f) * shakeMagnitude * 0.4f * damper;

            cameraTarget.localPosition = originalLocalPos + new Vector3(nx, ny, nz);

            float roll = (Mathf.PerlinNoise(seedX + 20f, t * 1.3f) * 2f - 1f) * rotationShakeStrength * damper;
            float pitch = (Mathf.PerlinNoise(seedY + 35f, t * 0.9f) * 2f - 1f) * rotationShakeStrength * 0.5f * damper;
            cameraTarget.localRotation = originalLocalRot * Quaternion.Euler(pitch, 0f, roll);

            yield return null;
        }

        cameraTarget.localPosition = originalLocalPos;
        cameraTarget.localRotation = originalLocalRot;
        shakeCoroutine = null;
    }

    private IEnumerator HideClownRoutine(float delay)
    {
        yield return new WaitForSeconds(delay);
        if (clownObject != null)
        {
            clownObject.SetActive(false);
        }
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = new Color(1f, 0.15f, 0.15f, 0.35f);
        Collider col = GetComponent<Collider>();
        if (col is BoxCollider box)
        {
            Matrix4x4 prev = Gizmos.matrix;
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawCube(box.center, box.size);
            Gizmos.matrix = prev;
        }

        Vector3 spawnPos = clownSpawnPoint != null ? clownSpawnPoint.position : (transform.position + fallbackPositionOffset);
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(spawnPos, 0.45f);
        Gizmos.DrawLine(transform.position, spawnPos);
    }
}