using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent))]
public class EnemyAttack : MonoBehaviour
{
    [Header("Ataque")]
    public Transform player;
    public float attackRange = 1.8f;
    public float attackCooldown = 1.0f;

    [Header("Animación de embestida opcional")]
    public Transform visualModel;
    public float lungeSpeed = 14f;

    private NavMeshAgent agent;
    private float nextAttackTime = 0f;
    private bool hasKilledPlayer = false;

    void Start()
    {
        agent = GetComponent<NavMeshAgent>();

        if (player == null)
        {
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p != null) player = p.transform;
        }
    }

    void Update()
    {
        if (hasKilledPlayer || player == null) return;

        PlayerHealth playerHealth = player.GetComponent<PlayerHealth>();
        if (playerHealth != null && playerHealth.IsDead)
        {
            hasKilledPlayer = true;
            if (agent != null) agent.isStopped = true;
            return;
        }

        float dist = Vector3.Distance(transform.position, player.position);

        if (dist <= attackRange && Time.time >= nextAttackTime)
        {
            nextAttackTime = Time.time + attackCooldown;
            AttackPlayer(playerHealth);
        }
    }

    private void AttackPlayer(PlayerHealth playerHealth)
    {
        hasKilledPlayer = true;

        if (agent != null)
        {
            agent.isStopped = true;
            agent.velocity = Vector3.zero;
        }

       
        Vector3 lookDir = player.position - transform.position;
        lookDir.y = 0f;
        if (lookDir.sqrMagnitude > 0.001f)
        {
            transform.rotation = Quaternion.LookRotation(lookDir);
        }

        if (visualModel != null)
        {
            visualModel.localRotation = Quaternion.Euler(25f, 0f, 0f);
        }

        if (playerHealth != null)
        {
            playerHealth.Die();
        }
    }

  
    private void OnCollisionEnter(Collision collision)
    {
        if (hasKilledPlayer) return;

        if (collision.transform == player || collision.transform.IsChildOf(player))
        {
            PlayerHealth playerHealth = player.GetComponent<PlayerHealth>();
            AttackPlayer(playerHealth);
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (hasKilledPlayer) return;

        if (other.transform == player || other.transform.IsChildOf(player))
        {
            PlayerHealth playerHealth = player.GetComponent<PlayerHealth>();
            AttackPlayer(playerHealth);
        }
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.magenta;
        Gizmos.DrawWireSphere(transform.position, attackRange);
    }
}