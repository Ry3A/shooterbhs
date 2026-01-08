using System.Collections;
using UnityEngine;
using UnityEngine.AI;
using InfimaGames.LowPolyShooterPack;

[RequireComponent(typeof(NavMeshAgent))]
public class EnemyAI : MonoBehaviour
{
    private enum State { Patrol, Chase, Shoot, Dead }

    [Header("References")]
    [SerializeField] private Transform eyes;
    [SerializeField] private Weapon weapon;               
    [SerializeField] private Health health;

    [Header("Target")]
    [SerializeField] private Transform player;            

    [Header("Vision")]
    [SerializeField] private float viewDistance = 20f;
    [SerializeField] private float viewAngle = 90f;
    [SerializeField] private LayerMask visionBlockMask;   
    [SerializeField] private LayerMask playerMask;        

    [Header("Combat")]
    [SerializeField] private float chaseSpeed = 3.5f;
    [SerializeField] private float shootDistance = 15f;
    [SerializeField] private float rotateToTargetSpeed = 10f;

    [Header("Reload (simple)")]
    [SerializeField] private float reloadSeconds = 1.8f;

    [Header("Patrol")]
    [SerializeField] private Transform[] patrolPoints;
    [SerializeField] private float patrolSpeed = 2.0f;
    [SerializeField] private float pointReachDistance = 0.6f;

    private NavMeshAgent agent;
    private State state;

    private int patrolIndex;
    private float nextFireTime;
    private bool reloading;

    private Vector3 lastKnownPlayerPos;
    private bool hadSightRecently;

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();

        if (health == null) health = GetComponent<Health>();
        if (player == null)
        {
            var go = GameObject.FindGameObjectWithTag("Player");
            if (go != null) player = go.transform;
        }

        health.onDeath.AddListener(OnDeath);

        state = State.Patrol;
    }

    private void Update()
    {
        if (state == State.Dead) return;
        if (player == null) return;

        bool canSeePlayer = CanSeePlayer(out bool blockedByCover);

        switch (state)
        {
            case State.Patrol:
                PatrolTick();

                if (canSeePlayer)
                {
                    lastKnownPlayerPos = player.position;
                    hadSightRecently = true;
                    EnterChase();
                }
                break;

            case State.Chase:
                agent.SetDestination(player.position);

                // Если игрок виден — обновляем последнюю позицию
                if (canSeePlayer)
                {
                    lastKnownPlayerPos = player.position;

                    // если достаточно близко — можно стрелять
                    if (Vector3.Distance(transform.position, player.position) <= shootDistance)
                        EnterShoot();
                }
                else
                {
                    // ТЗ: "преследуют пока между ними и игроком не будет укрытия, после чего открывают огонь"
                    // То есть: потеряли прямую видимость (скорее всего укрытие) → переходим в стрельбу по последней позиции
                    if (blockedByCover && hadSightRecently)
                        EnterShoot();
                    else
                        agent.SetDestination(lastKnownPlayerPos);
                }
                break;

            case State.Shoot:
                // В стрельбе стоим (или можно подойти к lastKnownPlayerPos)
                agent.SetDestination(transform.position);

                RotateTowards(lastKnownPlayerPos);

                TryShoot();

                // Если снова увидели игрока — обновляем lastKnown и можно продолжать давить
                if (canSeePlayer)
                {
                    lastKnownPlayerPos = player.position;

                    // если игрок убежал далеко — снова в chase
                    if (Vector3.Distance(transform.position, player.position) > shootDistance * 1.2f)
                        EnterChase();
                }
                else
                {
                    // если вообще давно не видим — вернёмся в патруль (можно сделать таймер)
                    if (Vector3.Distance(transform.position, lastKnownPlayerPos) > shootDistance)
                        EnterChase();
                }
                break;
        }
    }

    private void PatrolTick()
    {
        agent.speed = patrolSpeed;

        if (patrolPoints == null || patrolPoints.Length == 0)
            return;

        var targetPoint = patrolPoints[patrolIndex];
        agent.SetDestination(targetPoint.position);

        if (Vector3.Distance(transform.position, targetPoint.position) <= pointReachDistance)
            patrolIndex = (patrolIndex + 1) % patrolPoints.Length;
    }

    private void EnterChase()
    {
        state = State.Chase;
        agent.isStopped = false;
        agent.speed = chaseSpeed;
    }

    private void EnterShoot()
    {
        state = State.Shoot;
        agent.isStopped = true;
    }

    private void TryShoot()
    {
        if (weapon == null) return;

        // простая перезарядка
        if (!weapon.HasAmmunition())
        {
            if (!reloading)
                StartCoroutine(ReloadRoutine());
            return;
        }

        float rate = weapon.GetRateOfFire();
        float fireDelay = rate > 0 ? (1f / rate) : 0.2f;

        if (Time.time < nextFireTime) return;

        Vector3 aimPoint = player.position + Vector3.up * 1.0f;
        weapon.FireAt(aimPoint);

        nextFireTime = Time.time + fireDelay;
    }

    private IEnumerator ReloadRoutine()
    {
        reloading = true;

        // можно дернуть анимацию оружия, но у тебя Reload() не заполняет магазин
        weapon.Reload();

        yield return new WaitForSeconds(reloadSeconds);

        // В Weapon.FillAmmunition(0) = заполнить магазин полностью
        weapon.FillAmmunition(0);
        weapon.FillAmmunition(9999); // бесконечный запас для врага
        reloading = false;
    }

    private bool CanSeePlayer(out bool blockedByCover)
    {
        blockedByCover = false;

        Vector3 origin = eyes != null ? eyes.position : transform.position + Vector3.up * 1.6f;
        Vector3 toPlayer = (player.position + Vector3.up * 1.0f) - origin;

        float dist = toPlayer.magnitude;
        if (dist > viewDistance) return false;

        // угол обзора
        Vector3 dir = toPlayer / dist;
        float angle = Vector3.Angle((eyes != null ? eyes.forward : transform.forward), dir);
        if (angle > viewAngle * 0.5f) return false;

        // проверка препятствий
        if (Physics.Raycast(origin, dir, out RaycastHit hit, dist, visionBlockMask, QueryTriggerInteraction.Ignore))
        {
            // если луч упёрся НЕ в игрока — значит заблокировано (укрытие/стена)
            blockedByCover = true;
            return false;
        }

        return true;
    }

    private void RotateTowards(Vector3 worldPos)
    {
        Vector3 dir = (worldPos - transform.position);
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.001f) return;

        Quaternion targetRot = Quaternion.LookRotation(dir);
        transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Time.deltaTime * rotateToTargetSpeed);
    }

    private void OnDeath()
    {
        state = State.Dead;

        agent.isStopped = true;
        agent.enabled = false;

        // чтобы больше не мешал
        foreach (var col in GetComponentsInChildren<Collider>())
            col.enabled = false;

        // сделать невидимым
        foreach (var r in GetComponentsInChildren<Renderer>())
            r.enabled = false;

        // опционально: отключить аниматор
        var anim = GetComponent<Animator>();
        if (anim != null) anim.enabled = false;

        // опционально: выключить оружие
        // if (weapon != null) weapon.gameObject.SetActive(false);
    }

}
