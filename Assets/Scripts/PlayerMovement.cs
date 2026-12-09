using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class PlayerMovement : MonoBehaviour
{
    [Header("Movimiento")]
    public float speed = 6f;
    public float gravity = -9.81f;

    [Header("Cámara / Ratón")]
    public Transform cameraTransform;
    public float mouseSensitivity = 0.15f;

    [Header("Animación por script (Respiración y Caminar)")]
    public bool enableProceduralAnimation = true;
    public float breathingSpeed = 2f;
    public float breathingAmount = 0.02f;
    public float walkBobSpeed = 10f;
    public float walkBobHorizontal = 0.04f;
    public float walkBobVertical = 0.05f;
    public float animationSmoothness = 10f;

    private CharacterController controller;
    private float verticalVelocity;
    private float xRotation = 0f;

    private Vector3 cameraBaseLocalPos;
    private float animTimer = 0f;

    void Start()
    {
        controller = GetComponent<CharacterController>();

        if (cameraTransform == null && Camera.main != null)
        {
            cameraTransform = Camera.main.transform;
        }

        if (cameraTransform != null)
        {
            cameraBaseLocalPos = cameraTransform.localPosition;
        }

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    void Update()
    {
        LookAround();
        Move();
        AnimateCamera();
    }

    void LookAround()
    {
        if (cameraTransform == null || Mouse.current == null) return;

        Vector2 mouseDelta = Mouse.current.delta.ReadValue() * mouseSensitivity;

        // Arriba / abajo en la cámara
        xRotation -= mouseDelta.y;
        xRotation = Mathf.Clamp(xRotation, -80f, 80f);
        cameraTransform.localRotation = Quaternion.Euler(xRotation, 0f, 0f);

        // Izquierda / derecha en el cuerpo del jugador (la cámara sigue al ser hija)
        transform.Rotate(Vector3.up * mouseDelta.x);
    }

    void Move()
    {
        if (Keyboard.current == null) return;

        float moveX = 0f;
        float moveZ = 0f;

        if (Keyboard.current.aKey.isPressed || Keyboard.current.leftArrowKey.isPressed) moveX -= 1f;
        if (Keyboard.current.dKey.isPressed || Keyboard.current.rightArrowKey.isPressed) moveX += 1f;
        if (Keyboard.current.wKey.isPressed || Keyboard.current.upArrowKey.isPressed) moveZ += 1f;
        if (Keyboard.current.sKey.isPressed || Keyboard.current.downArrowKey.isPressed) moveZ -= 1f;

        Vector3 moveDirection = transform.right * moveX + transform.forward * moveZ;
        moveDirection = Vector3.ClampMagnitude(moveDirection, 1f);

        if (controller.isGrounded && verticalVelocity < 0f)
        {
            verticalVelocity = -2f;
        }
        verticalVelocity += gravity * Time.deltaTime;

        Vector3 finalVelocity = moveDirection * speed;
        finalVelocity.y = verticalVelocity;

        controller.Move(finalVelocity * Time.deltaTime);
    }

    void AnimateCamera()
    {
        if (!enableProceduralAnimation || cameraTransform == null) return;

        // Comprobamos si el jugador se está desplazando horizontalmente
        Vector2 horizontalVel = new Vector2(controller.velocity.x, controller.velocity.z);
        bool isMoving = controller.isGrounded && horizontalVel.magnitude > 0.2f;

        Vector3 targetOffset = Vector3.zero;

        if (isMoving)
        {
            animTimer += Time.deltaTime * walkBobSpeed;
            float bobX = Mathf.Cos(animTimer * 0.5f) * walkBobHorizontal;
            float bobY = Mathf.Abs(Mathf.Sin(animTimer)) * walkBobVertical;
            targetOffset = new Vector3(bobX, bobY, 0f);
        }
        else
        {
            // Respiración suave cuando estás quieto
            animTimer += Time.deltaTime * breathingSpeed;
            float breathY = Mathf.Sin(animTimer) * breathingAmount;
            targetOffset = new Vector3(0f, breathY, 0f);
        }

        Vector3 desiredLocalPos = cameraBaseLocalPos + targetOffset;
        cameraTransform.localPosition = Vector3.Lerp(
            cameraTransform.localPosition,
            desiredLocalPos,
            Time.deltaTime * animationSmoothness
        );
    }
}