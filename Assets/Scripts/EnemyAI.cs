using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent))]
[RequireComponent(typeof(AudioSource))]
public class EnemyAI : MonoBehaviour
{
    public enum State { Patrol, Investigate, Chase, Attack }

    [Header("Referencias")]
    public Transform player;
    public Animator animator;
    public string speedParameterName = "Speed";
    public string attackTriggerName = "Attack";
    public LayerMask obstacleMask = ~0;

    [Header("Ataque y Daño")]
    public float attackRange = 2.0f;
    public float attackCooldown = 1.6f;
    [Tooltip("Delay opcional para aplicar el daño ")]
    public float hitDelay = 0.35f;
    [Tooltip("Porcentaje de vida máxima que quita cada golpe (ej. 25 = 25%).")]
    [Range(1f, 100f)]
    public float damagePercent = 25f;
    public AudioClip attackClip;

    [Header("Parpadeo de Pantalla por Cercanía")]
    [Tooltip("CanvasGroup de una Image a pantalla completa (ej. negro o rojo oscuro) para parpadear al acercarse.")]
    public CanvasGroup screenFlickerGroup;
    [Tooltip("Distancia a la que empieza el parpadeo en pantalla.")]
    public float flickerDistance = 8f;
    [Tooltip("Opacidad máxima del parpadeo cuando el enemigo está encima.")]
    [Range(0f, 1f)]
    public float maxFlickerAlpha = 0.75f;
    [Tooltip("Velocidad del parpadeo de terror.")]
    public float flickerSpeed = 26f;

    [Header("Velocidades")]
    public float patrolSpeed = 2.5f;
    public float investigateSpeed = 3.5f;
    public float chaseSpeed = 5.2f;

    [Header("Vista y Oído")]
    public float viewDistance = 16f;
    [Range(10f, 180f)]
    public float viewAngle = 110f;
    public float eyeHeight = 1.4f;
    public float hearingRadiusMoving = 9f;
    public float hearingRadiusStill = 2.5f;

    [Header("Patrulla y Memoria")]
    public float patrolRadius = 12f;
    public float waitAtPointTime = 1.5f;
    public float loseSightGraceTime = 3f;

    [Header("Animación")]
    public float speedDampTime = 0.1f;

    [Header("Sonidos (Simple)")]
    public AudioClip cryingClip;          // Llanto de payaso en Idle
    public AudioClip stepClip;            // Paso de terror
    public AudioClip laughClip;           // Risa de payaso
    public float walkStepInterval = 0.55f;
    public float runStepInterval = 0.30f;
    public float laughInterval = 7f;
    [Range(0f, 1f)]
    public float volume = 0.8f;

    private NavMeshAgent agent;
    private AudioSource audioSource;
    private CharacterController playerController;
    private PlayerHealth playerHealth;
    private State currentState = State.Patrol;

    private Vector3 lastKnownPlayerPos;
    private float waitTimer = 0f;
    private float timeSinceLastDetected = 999f;
    private float attackCooldownTimer = 0f;
    private float pendingHitTimer = -1f;
    private float stepTimer = 0f;
    private float laughTimer = 3f;
    private float flickerSeed;

    private int speedParamHash;
    private int attackTriggerHash;
    private bool hasValidSpeedParam = false;
    private bool hasValidAttackTrigger = false;

    void Start()
    {
        agent = GetComponent<NavMeshAgent>();
        audioSource = GetComponent<AudioSource>();
        audioSource.spatialBlend = 1f; // Sonido 3D
        flickerSeed = Random.Range(0f, 100f);

        if (screenFlickerGroup != null)
        {
            screenFlickerGroup.alpha = 0f;
            screenFlickerGroup.blocksRaycasts = false;
            screenFlickerGroup.interactable = false;
        }

        if (animator == null)
            animator = GetComponentInChildren<Animator>();

        SetupAnimatorParameters();

        if (player == null)
        {
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p != null) player = p.transform;
        }

        if (player != null)
        {
            playerController = player.GetComponent<CharacterController>();
            playerHealth = player.GetComponent<PlayerHealth>();
            if (playerHealth == null)
                playerHealth = player.GetComponentInParent<PlayerHealth>();
        }

        PickNewPatrolPoint();
    }

    void SetupAnimatorParameters()
    {
        hasValidSpeedParam = false;
        hasValidAttackTrigger = false;

        if (animator == null || animator.runtimeAnimatorController == null) return;

        string[] speedCandidates = { speedParameterName, "Speed", "speed" };
        foreach (string paramName in speedCandidates)
        {
            if (string.IsNullOrWhiteSpace(paramName)) continue;
            foreach (AnimatorControllerParameter param in animator.parameters)
            {
                if (param.name == paramName && param.type == AnimatorControllerParameterType.Float)
                {
                    speedParameterName = paramName;
                    speedParamHash = Animator.StringToHash(paramName);
                    hasValidSpeedParam = true;
                    break;
                }
            }
            if (hasValidSpeedParam) break;
        }

        if (!string.IsNullOrWhiteSpace(attackTriggerName))
        {
            foreach (AnimatorControllerParameter param in animator.parameters)
            {
                if (param.name == attackTriggerName && param.type == AnimatorControllerParameterType.Trigger)
                {
                    attackTriggerHash = Animator.StringToHash(attackTriggerName);
                    hasValidAttackTrigger = true;
                    break;
                }
            }
        }
    }

    void Update()
    {
        if (attackCooldownTimer > 0f)
            attackCooldownTimer -= Time.deltaTime;

        ProcessPendingHit();

        if (player == null)
        {
            ResetScreenFlicker();
            AnimateEnemy();
            HandleSimpleAudio();
            return;
        }

        UpdateScreenFlickerByProximity();

        State prevState = currentState;
        float distToPlayer = Vector3.Distance(transform.position, player.position);
        bool canSee = CanSeePlayer();
        bool canHear = CanHearPlayer();

        if (canSee)
        {
            lastKnownPlayerPos = player.position;
            timeSinceLastDetected = 0f;
            currentState = (distToPlayer <= attackRange) ? State.Attack : State.Chase;
        }
        else if (distToPlayer <= attackRange && currentState == State.Chase)
        {
            lastKnownPlayerPos = player.position;
            timeSinceLastDetected = 0f;
            currentState = State.Attack;
        }
        else if (canHear)
        {
            lastKnownPlayerPos = player.position;
            timeSinceLastDetected = 0f;
            currentState = (distToPlayer <= hearingRadiusMoving * 0.6f) ? State.Chase : State.Investigate;
        }
        else
        {
            timeSinceLastDetected += Time.deltaTime;
            if (currentState == State.Attack && distToPlayer > attackRange * 1.15f)
            {
                currentState = State.Chase;
            }
        }

    
        if (currentState == State.Chase && prevState != State.Chase && prevState != State.Attack && laughClip != null)
        {
            audioSource.PlayOneShot(laughClip, volume);
            laughTimer = laughInterval;
        }

        switch (currentState)
        {
            case State.Patrol: UpdatePatrol(); break;
            case State.Investigate: UpdateInvestigate(); break;
            case State.Chase: UpdateChase(canSee); break;
            case State.Attack: UpdateAttack(distToPlayer, canSee); break;
        }

        AnimateEnemy();
        HandleSimpleAudio();
    }

    void UpdateAttack(float distToPlayer, bool canSeeNow)
    {
        if (agent.isOnNavMesh)
        {
            agent.isStopped = true;
            agent.ResetPath();
        }

        FaceTargetFlat(player.position);

        if (attackCooldownTimer <= 0f && (playerHealth == null || !playerHealth.IsDead))
        {
            attackCooldownTimer = attackCooldown;

            if (hasValidAttackTrigger)
                animator.SetTrigger(attackTriggerHash);

            if (attackClip != null)
                audioSource.PlayOneShot(attackClip, volume);

            pendingHitTimer = Mathf.Max(0f, hitDelay);
        }

    
        if (distToPlayer > attackRange * 1.15f)
        {
            if (agent.isOnNavMesh)
                agent.isStopped = false;

            currentState = canSeeNow ? State.Chase : State.Investigate;
        }
    }

    void ProcessPendingHit()
    {
        if (pendingHitTimer < 0f) return;

        pendingHitTimer -= Time.deltaTime;
        if (pendingHitTimer <= 0f)
        {
            pendingHitTimer = -1f;
            TryApplyDamageToPlayer();
        }
    }

    void TryApplyDamageToPlayer()
    {
        if (player == null) return;

        float dist = Vector3.Distance(transform.position, player.position);
        if (dist > attackRange * 1.35f) return;

        Vector3 origin = transform.position + Vector3.up * eyeHeight;
        Vector3 target = player.position + Vector3.up * 1.0f;
        Vector3 dir = target - origin;
        if (Physics.Raycast(origin, dir.normalized, out RaycastHit hit, dist, obstacleMask, QueryTriggerInteraction.Ignore))
        {
            if (hit.transform != player && !hit.transform.IsChildOf(player))
                return;
        }

        if (playerHealth != null)
        {
            playerHealth.TakeDamagePercent(damagePercent);
        }
    }

    void FaceTargetFlat(Vector3 worldPos)
    {
        Vector3 dir = worldPos - transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude > 0.0001f)
        {
            Quaternion targetRot = Quaternion.LookRotation(dir.normalized);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Time.deltaTime * 10f);
        }
    }

    void UpdateScreenFlickerByProximity()
    {
        if (screenFlickerGroup == null || player == null || flickerDistance <= 0.01f)
            return;

        float dist = Vector3.Distance(transform.position, player.position);
        if (dist >= flickerDistance)
        {
            screenFlickerGroup.alpha = Mathf.MoveTowards(screenFlickerGroup.alpha, 0f, Time.deltaTime * 6f);
            return;
        }

        float proximity = 1f - Mathf.Clamp01(dist / flickerDistance);
        float t = Time.time * flickerSpeed;

        float noise = Mathf.PerlinNoise(flickerSeed, t);
        float spike = Mathf.Pow(noise, 2.2f);
        float targetAlpha = spike * proximity * maxFlickerAlpha;

        screenFlickerGroup.alpha = Mathf.Lerp(screenFlickerGroup.alpha, targetAlpha, Time.deltaTime * 22f);
    }

    void ResetScreenFlicker()
    {
        if (screenFlickerGroup != null)
        {
            screenFlickerGroup.alpha = 0f;
        }
    }

    bool CanSeePlayer()
    {
        Vector3 eyePos = transform.position + Vector3.up * eyeHeight;
        Vector3 targetPos = player.position + Vector3.up * 1.0f;
        Vector3 dir = targetPos - eyePos;
        if (dir.magnitude > viewDistance) return false;

        Vector3 flatDir = new Vector3(dir.x, 0f, dir.z).normalized;
        if (Vector3.Angle(transform.forward, flatDir) > viewAngle * 0.5f) return false;

        if (Physics.Raycast(eyePos, dir.normalized, out RaycastHit hit, viewDistance, obstacleMask, QueryTriggerInteraction.Ignore))
        {
            return hit.transform == player || hit.transform.IsChildOf(player);
        }
        return false;
    }

    bool CanHearPlayer()
    {
        float dist = Vector3.Distance(transform.position, player.position);
        bool moving = false;
        if (playerController != null)
        {
            Vector2 v = new Vector2(playerController.velocity.x, playerController.velocity.z);
            moving = v.magnitude > 0.25f;
        }
        return dist <= (moving ? hearingRadiusMoving : hearingRadiusStill);
    }

    void UpdatePatrol()
    {
        if (agent.isOnNavMesh) agent.isStopped = false;
        agent.speed = patrolSpeed;
        if (!agent.pathPending && agent.remainingDistance <= agent.stoppingDistance + 0.2f)
        {
            waitTimer += Time.deltaTime;
            if (waitTimer >= waitAtPointTime)
            {
                waitTimer = 0f;
                PickNewPatrolPoint();
            }
        }
    }

    void UpdateInvestigate()
    {
        if (agent.isOnNavMesh) agent.isStopped = false;
        agent.speed = investigateSpeed;
        agent.SetDestination(lastKnownPlayerPos);
        if (!agent.pathPending && agent.remainingDistance <= agent.stoppingDistance + 0.3f)
        {
            waitTimer += Time.deltaTime;
            if (waitTimer >= waitAtPointTime)
            {
                waitTimer = 0f;
                currentState = State.Patrol;
                PickNewPatrolPoint();
            }
        }
    }

    void UpdateChase(bool canSeeNow)
    {
        if (agent.isOnNavMesh) agent.isStopped = false;
        agent.speed = chaseSpeed;
        agent.SetDestination(lastKnownPlayerPos);
        if (!canSeeNow && timeSinceLastDetected > loseSightGraceTime)
        {
            if (!agent.pathPending && agent.remainingDistance <= agent.stoppingDistance + 0.4f)
            {
                currentState = State.Patrol;
                PickNewPatrolPoint();
            }
        }
    }

    void PickNewPatrolPoint()
    {
        if (agent == null || !agent.isOnNavMesh) return;
        for (int i = 0; i < 10; i++)
        {
            Vector3 rand = Random.insideUnitSphere * patrolRadius;
            rand.y = 0f;
            if (NavMesh.SamplePosition(transform.position + rand, out NavMeshHit hit, 3f, NavMesh.AllAreas))
            {
                agent.SetDestination(hit.position);
                return;
            }
        }
    }

    void AnimateEnemy()
    {
        if (animator == null || agent == null || !hasValidSpeedParam) return;
        float speed = (agent.isOnNavMesh && !agent.isStopped) ? agent.velocity.magnitude : 0f;
        animator.SetFloat(speedParamHash, speed, speedDampTime, Time.deltaTime);
    }

    void HandleSimpleAudio()
    {
        if (audioSource == null || agent == null) return;

        float speed = (agent.isOnNavMesh && !agent.isStopped) ? agent.velocity.magnitude : 0f;
        bool isMoving = speed > 0.2f;
        bool isRunning = currentState == State.Chase && isMoving;

        
        if (!isMoving && currentState != State.Attack && cryingClip != null)
        {
            if (!audioSource.isPlaying || audioSource.clip != cryingClip)
            {
                audioSource.clip = cryingClip;
                audioSource.loop = true;
                audioSource.volume = volume;
                audioSource.Play();
            }
        }
        else if ((isMoving || currentState == State.Attack) && audioSource.loop && audioSource.clip == cryingClip)
        {
            audioSource.loop = false;
            audioSource.Stop();
        }

        // 2. Pasos al caminar o correr
        if (isMoving && stepClip != null)
        {
            stepTimer -= Time.deltaTime;
            if (stepTimer <= 0f)
            {
                audioSource.PlayOneShot(stepClip, volume);
                stepTimer = isRunning ? runStepInterval : walkStepInterval;
            }
        }
        else
        {
            stepTimer = 0f;
        }

        // 3. Risa periódica general
        if (laughClip != null)
        {
            laughTimer -= Time.deltaTime;
            if (laughTimer <= 0f)
            {
                audioSource.PlayOneShot(laughClip, volume);
                laughTimer = laughInterval;
            }
        }
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, hearingRadiusMoving);

        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, flickerDistance);

        Gizmos.color = new Color(1f, 0.4f, 0f);
        Gizmos.DrawWireSphere(transform.position, attackRange);

        Gizmos.color = Color.red;
        Vector3 eyePos = transform.position + Vector3.up * eyeHeight;
        Vector3 leftDir = Quaternion.Euler(0f, -viewAngle * 0.5f, 0f) * transform.forward;
        Vector3 rightDir = Quaternion.Euler(0f, viewAngle * 0.5f, 0f) * transform.forward;
        Gizmos.DrawRay(eyePos, leftDir * viewDistance);
        Gizmos.DrawRay(eyePos, rightDir * viewDistance);
    }
}