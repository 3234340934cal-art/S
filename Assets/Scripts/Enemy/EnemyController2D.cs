using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 控制敌人的巡逻、警惕、追逐、视野显示和背后刺杀交互。
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(BoxCollider2D))]
[RequireComponent(typeof(EnemyPatrolRoute2D))]
public sealed class EnemyController2D : MonoBehaviour
{
    enum EnemyState
    {
        Patrol,
        Alert,
        Chase,
        ReturnToPatrol
    }

    [Header("References")]
    [SerializeField] EnemyPatrolRoute2D patrolRoute;
    [SerializeField] Transform visualRoot;
    [SerializeField] MeshFilter visionMeshFilter;
    [SerializeField] MeshRenderer visionMeshRenderer;

    [Header("State Indicator")]
    [SerializeField] SpriteRenderer stateIndicatorRenderer;
    [SerializeField] Color idleStateColor = Color.green;
    [SerializeField] Color alertStateColor = Color.yellow;
    [SerializeField] Color chaseStateColor = Color.red;

    [Header("Movement")]
    [SerializeField] float patrolSpeed = 2f;
    [SerializeField] float chaseSpeed = 4.5f;
    [SerializeField] float pointReachDistance = 0.08f;
    [SerializeField] float obstacleStopDistance = 0.2f;

    [Header("Patrol Look Back")]
    [SerializeField] bool enablePatrolLookBack = true;
    [SerializeField] float patrolLookBackDuration = 0.5f;
    [SerializeField] Vector2 patrolLookBackIntervalRange = new Vector2(3f, 4f);

    [Header("Alert")]
    [SerializeField] float alertMoveSpeed = 2.75f;
    [SerializeField] float alertWaitSeconds = 3f;

    [Header("Vision")]
    [SerializeField] Vector2 visionOriginLocal = new Vector2(0f, 0.8f);
    [Min(0.1f)]
    [SerializeField] float visionDistance = 5f;
    [Range(1f, 180f)]
    [SerializeField] float visionAngle = 70f;
    [Range(4, 64)]
    [SerializeField] int visionSegments = 28;
    [SerializeField] Color visionColor = new Color(1f, 0.85f, 0.15f, 0.25f);
    [SerializeField] LayerMask playerMask;
    [SerializeField] LayerMask sightObstacleMask;
    [SerializeField] LayerMask movementObstacleMask;

    [Header("Assassination")]
    [SerializeField] GameObject assassinationPrompt;
    [SerializeField] string assassinationBinding = "<Keyboard>/e";
    [SerializeField] float assassinationRange = 1.1f;
    [SerializeField] float assassinationVerticalRange = 1.25f;

    InputAction assassinationAction;
    Rigidbody2D rb;
    BoxCollider2D bodyCollider;
    Mesh visionMesh;
    Transform chaseTarget;
    PlayerController2D assassinationPlayer;
    Vector2[] patrolWorldPoints;
    EnemyState state;
    Vector2 alertSourcePosition;
    int patrolTargetIndex = 1;
    int facingSign = 1;
    float waitTimer;
    float patrolLookBackTimer;
    float patrolLookBackRemaining;
    int patrolLookBackOriginalFacing = 1;
    bool alertReachedSource;
    bool isDead;
    bool isPatrolLookingBack;

    void Awake()
    {
        CacheComponents();
        ApplyDefaultMasksIfNeeded();
        CachePatrolWorldPoints();
        EnsureVisionMesh();
        CreateAssassinationAction();
        ApplyStateIndicator();
        SetAssassinationPromptVisible(false);
        ScheduleNextPatrolLookBack();
    }

    /// <summary>
    /// 启用敌人的刺杀交互输入。
    /// </summary>
    void OnEnable()
    {
        if (assassinationAction == null)
            CreateAssassinationAction();

        assassinationAction.Enable();
    }

    /// <summary>
    /// 禁用敌人的刺杀交互输入并隐藏提示。
    /// </summary>
    void OnDisable()
    {
        if (assassinationAction != null)
            assassinationAction.Disable();

        SetAssassinationPromptVisible(false);
    }

    /// <summary>
    /// 释放敌人的刺杀交互输入。
    /// </summary>
    void OnDestroy()
    {
        if (assassinationAction != null)
            assassinationAction.Dispose();
    }

    void Reset()
    {
        CacheComponents();

        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.gravityScale = 0f;
        rb.freezeRotation = true;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;

        bodyCollider.size = new Vector2(0.8f, 1.6f);
        bodyCollider.offset = new Vector2(0f, 0.8f);

        patrolSpeed = 2f;
        chaseSpeed = 4.5f;
        pointReachDistance = 0.08f;
        obstacleStopDistance = 0.2f;
        enablePatrolLookBack = true;
        patrolLookBackDuration = 0.5f;
        patrolLookBackIntervalRange = new Vector2(3f, 4f);
        visionOriginLocal = new Vector2(0f, 0.8f);
        visionDistance = 5f;
        visionAngle = 70f;
        visionSegments = 28;
        visionColor = new Color(1f, 0.85f, 0.15f, 0.25f);
        idleStateColor = Color.green;
        alertStateColor = Color.yellow;
        chaseStateColor = Color.red;
        alertMoveSpeed = 2.75f;
        alertWaitSeconds = 3f;
        assassinationRange = 1.1f;
        assassinationVerticalRange = 1.25f;

        ApplyDefaultMasksIfNeeded();
        ApplyStateIndicator();
        SetAssassinationPromptVisible(false);
    }

    void OnValidate()
    {
        CacheComponents();
        patrolSpeed = Mathf.Max(0f, patrolSpeed);
        chaseSpeed = Mathf.Max(0f, chaseSpeed);
        alertMoveSpeed = Mathf.Max(0f, alertMoveSpeed);
        alertWaitSeconds = Mathf.Max(0f, alertWaitSeconds);
        patrolLookBackDuration = Mathf.Max(0f, patrolLookBackDuration);
        patrolLookBackIntervalRange.x = Mathf.Max(0f, patrolLookBackIntervalRange.x);
        patrolLookBackIntervalRange.y = Mathf.Max(patrolLookBackIntervalRange.x, patrolLookBackIntervalRange.y);
        pointReachDistance = Mathf.Max(0.01f, pointReachDistance);
        obstacleStopDistance = Mathf.Max(0f, obstacleStopDistance);
        visionDistance = Mathf.Max(0.1f, visionDistance);
        visionSegments = Mathf.Clamp(visionSegments, 4, 64);
        assassinationRange = Mathf.Max(0.01f, assassinationRange);
        assassinationVerticalRange = Mathf.Max(0.01f, assassinationVerticalRange);
        ApplyStateIndicator();
    }

    void Update()
    {
        if (isDead)
            return;

        Transform visiblePlayer = FindVisiblePlayer();

        if (visiblePlayer != null)
        {
            chaseTarget = visiblePlayer;
            SetState(EnemyState.Chase);
            waitTimer = 0f;
        }
        else if (state == EnemyState.Chase)
        {
            BeginReturnToPatrol();
        }

        UpdateAssassinationInteraction();
        UpdateVisionMesh();
    }

    void FixedUpdate()
    {
        if (isDead)
            return;

        switch (state)
        {
            case EnemyState.Patrol:
                TickPatrol();
                break;
            case EnemyState.Alert:
                TickAlert();
                break;
            case EnemyState.Chase:
                TickChase();
                break;
            case EnemyState.ReturnToPatrol:
                TickReturnToPatrol();
                break;
        }
    }

    /// <summary>
    /// 敌人在追逐状态下碰到玩家时杀死玩家。
    /// </summary>
    void OnCollisionEnter2D(Collision2D collision)
    {
        TryKillPlayerOnTouch(collision.collider);
        TryKillPlayerOnTouch(collision.otherCollider);
    }

    /// <summary>
    /// 敌人在追逐状态下持续接触玩家时杀死玩家。
    /// </summary>
    void OnCollisionStay2D(Collision2D collision)
    {
        TryKillPlayerOnTouch(collision.collider);
        TryKillPlayerOnTouch(collision.otherCollider);
    }

    /// <summary>
    /// 敌人触发器在追逐状态下碰到玩家时杀死玩家。
    /// </summary>
    void OnTriggerEnter2D(Collider2D other)
    {
        TryKillPlayerOnTouch(other);
    }

    /// <summary>
    /// 敌人触发器在追逐状态下持续接触玩家时杀死玩家。
    /// </summary>
    void OnTriggerStay2D(Collider2D other)
    {
        TryKillPlayerOnTouch(other);
    }

    void CacheComponents()
    {
        rb = GetComponent<Rigidbody2D>();
        bodyCollider = GetComponent<BoxCollider2D>();
        patrolRoute = patrolRoute != null ? patrolRoute : GetComponent<EnemyPatrolRoute2D>();

        if (visualRoot == null)
        {
            SpriteRenderer spriteRenderer = GetComponentInChildren<SpriteRenderer>();
            if (spriteRenderer != null)
                visualRoot = spriteRenderer.transform;
        }

        if (visionMeshFilter == null)
        {
            Transform visionTransform = transform.Find("VisionCone");
            if (visionTransform != null)
                visionMeshFilter = visionTransform.GetComponent<MeshFilter>();
        }

        if (visionMeshRenderer == null && visionMeshFilter != null)
            visionMeshRenderer = visionMeshFilter.GetComponent<MeshRenderer>();

        if (stateIndicatorRenderer == null)
        {
            Transform indicatorTransform = transform.Find("StateIndicator");
            if (indicatorTransform != null)
                stateIndicatorRenderer = indicatorTransform.GetComponent<SpriteRenderer>();
        }

        if (assassinationPrompt == null)
        {
            Transform promptTransform = transform.Find("AssassinationPrompt");
            if (promptTransform != null)
                assassinationPrompt = promptTransform.gameObject;
        }
    }

    void ApplyDefaultMasksIfNeeded()
    {
        if (playerMask == 0)
            playerMask = LayerMaskDefault.Character;

        if (sightObstacleMask == 0)
            sightObstacleMask = LayerMaskPreset.SightObstacle;

        if (movementObstacleMask == 0)
            movementObstacleMask = LayerMask.GetMask("Wall");
    }

    void TickPatrol()
    {
        if (TickPatrolLookBack())
            return;

        if (PatrolPointCount == 0)
            return;

        if (waitTimer > 0f)
        {
            waitTimer -= Time.fixedDeltaTime;
            return;
        }

        Vector2 destination = GetPatrolWorldPoint(patrolTargetIndex);
        MoveTowards(destination, patrolSpeed, false);

        if (Vector2.Distance(rb.position, destination) <= pointReachDistance)
        {
            waitTimer = patrolRoute.WaitSeconds;
            patrolTargetIndex = (patrolTargetIndex + 1) % PatrolPointCount;
        }
    }

    /// <summary>
    /// 在警惕状态下移动到声源位置并停留观察。
    /// </summary>
    void TickAlert()
    {
        if (!alertReachedSource)
        {
            Vector2 destination = new Vector2(alertSourcePosition.x, rb.position.y);
            Vector2 direction = destination - rb.position;

            if (direction.sqrMagnitude <= pointReachDistance * pointReachDistance)
            {
                BeginAlertWait();
                return;
            }

            if (HasMovementObstacle(direction.normalized))
            {
                BeginAlertWait();
                return;
            }

            MoveTowards(destination, alertMoveSpeed, true);

            if (Vector2.Distance(rb.position, destination) <= pointReachDistance)
                BeginAlertWait();

            return;
        }

        if (waitTimer > 0f)
        {
            waitTimer -= Time.fixedDeltaTime;
            return;
        }

        BeginReturnToPatrol();
    }

    void TickChase()
    {
        if (chaseTarget == null)
        {
            BeginReturnToPatrol();
            return;
        }

        Vector2 destination = new Vector2(chaseTarget.position.x, rb.position.y);
        Vector2 direction = destination - rb.position;

        if (direction.sqrMagnitude <= pointReachDistance * pointReachDistance)
            return;

        if (HasMovementObstacle(direction.normalized))
        {
            BeginReturnToPatrol();
            return;
        }

        MoveTowards(destination, chaseSpeed, true);
    }

    void TickReturnToPatrol()
    {
        if (PatrolPointCount == 0)
        {
            SetState(EnemyState.Patrol);
            return;
        }

        Vector2 destination = GetPatrolWorldPoint(patrolTargetIndex);
        MoveTowards(destination, patrolSpeed, false);

        if (Vector2.Distance(rb.position, destination) <= pointReachDistance)
        {
            waitTimer = patrolRoute.WaitSeconds;
            patrolTargetIndex = (patrolTargetIndex + 1) % PatrolPointCount;
            SetState(EnemyState.Patrol);
        }
    }

    void BeginReturnToPatrol()
    {
        chaseTarget = null;
        patrolTargetIndex = GetNearestPatrolPointIndex();
        SetState(EnemyState.ReturnToPatrol);
        waitTimer = 0f;
    }

    /// <summary>
    /// 接收声音事件，巡逻和警惕状态下会前往声源位置查看。
    /// </summary>
    public void HearSound(Vector2 soundPosition, float soundRadius)
    {
        if (state != EnemyState.Patrol && state != EnemyState.Alert)
            return;

        if (Vector2.Distance(rb.position, soundPosition) > soundRadius)
            return;

        chaseTarget = null;
        alertSourcePosition = soundPosition;
        alertReachedSource = false;
        waitTimer = 0f;

        float directionToSound = soundPosition.x - rb.position.x;
        if (Mathf.Abs(directionToSound) > 0.001f)
            SetFacing(directionToSound > 0f ? 1 : -1);

        SetState(EnemyState.Alert);
    }

    /// <summary>
    /// 开始在当前警惕位置停留观察。
    /// </summary>
    void BeginAlertWait()
    {
        alertReachedSource = true;
        waitTimer = alertWaitSeconds;

        float directionToSource = alertSourcePosition.x - rb.position.x;
        if (Mathf.Abs(directionToSource) > 0.001f)
            SetFacing(directionToSource > 0f ? 1 : -1);
    }

    /// <summary>
    /// 切换敌人状态，并同步头顶状态标识颜色。
    /// </summary>
    void SetState(EnemyState nextState)
    {
        if (state == nextState)
            return;

        if (nextState != EnemyState.Patrol)
            CancelPatrolLookBack(false);

        state = nextState;

        if (state == EnemyState.Patrol)
            ScheduleNextPatrolLookBack();

        ApplyStateIndicator();
    }

    /// <summary>
    /// 根据敌人当前状态刷新头顶标识颜色。
    /// </summary>
    void ApplyStateIndicator()
    {
        if (stateIndicatorRenderer == null)
            return;

        switch (state)
        {
            case EnemyState.Chase:
                stateIndicatorRenderer.color = chaseStateColor;
                break;
            case EnemyState.Alert:
                stateIndicatorRenderer.color = alertStateColor;
                break;
            default:
                stateIndicatorRenderer.color = idleStateColor;
                break;
        }
    }

    #region 巡逻回头观察

    /// <summary>
    /// 更新巡逻状态下的随机回头观察计时。
    /// </summary>
    bool TickPatrolLookBack()
    {
        if (!enablePatrolLookBack || patrolLookBackDuration <= 0f)
            return false;

        if (isPatrolLookingBack)
        {
            patrolLookBackRemaining -= Time.fixedDeltaTime;

            if (patrolLookBackRemaining <= 0f)
                EndPatrolLookBack();

            return true;
        }

        patrolLookBackTimer -= Time.fixedDeltaTime;

        if (patrolLookBackTimer > 0f)
            return false;

        BeginPatrolLookBack();
        return isPatrolLookingBack;
    }

    /// <summary>
    /// 开始巡逻回头观察，临时翻转敌人的朝向和视野。
    /// </summary>
    void BeginPatrolLookBack()
    {
        patrolLookBackOriginalFacing = facingSign;
        isPatrolLookingBack = true;
        patrolLookBackRemaining = patrolLookBackDuration;
        SetFacing(-patrolLookBackOriginalFacing);
    }

    /// <summary>
    /// 结束巡逻回头观察，并恢复开始前的朝向。
    /// </summary>
    void EndPatrolLookBack()
    {
        if (!isPatrolLookingBack)
            return;

        isPatrolLookingBack = false;
        patrolLookBackRemaining = 0f;
        SetFacing(patrolLookBackOriginalFacing);
        ScheduleNextPatrolLookBack();
    }

    /// <summary>
    /// 状态被打断时取消巡逻回头观察，可选择是否恢复原朝向。
    /// </summary>
    void CancelPatrolLookBack(bool restoreFacing)
    {
        if (isPatrolLookingBack && restoreFacing)
            SetFacing(patrolLookBackOriginalFacing);

        isPatrolLookingBack = false;
        patrolLookBackRemaining = 0f;
    }

    /// <summary>
    /// 随机安排下一次巡逻回头观察的触发时间。
    /// </summary>
    void ScheduleNextPatrolLookBack()
    {
        float minInterval = Mathf.Max(0f, patrolLookBackIntervalRange.x);
        float maxInterval = Mathf.Max(minInterval, patrolLookBackIntervalRange.y);
        patrolLookBackTimer = Random.Range(minInterval, maxInterval);
    }

    #endregion

    #region 刺杀

    /// <summary>
    /// 更新玩家背后刺杀提示，并处理刺杀输入。
    /// </summary>
    void UpdateAssassinationInteraction()
    {
        assassinationPlayer = FindAssassinationPlayer();
        bool canAssassinate = CanBeAssassinatedBy(assassinationPlayer);
        SetAssassinationPromptVisible(canAssassinate);

        if (canAssassinate && assassinationAction != null && assassinationAction.WasPressedThisFrame())
            Assassinate(assassinationPlayer);
    }

    /// <summary>
    /// 查找当前可尝试刺杀该敌人的玩家。
    /// </summary>
    PlayerController2D FindAssassinationPlayer()
    {
        Collider2D[] hits = Physics2D.OverlapCircleAll(transform.position, assassinationRange, playerMask);
        PlayerController2D nearestPlayer = null;
        float nearestDistance = float.MaxValue;

        for (int i = 0; i < hits.Length; i++)
        {
            PlayerController2D player = hits[i] != null ? hits[i].GetComponentInParent<PlayerController2D>() : null;
            if (player == null)
                continue;

            float distance = Vector2.SqrMagnitude(player.transform.position - transform.position);
            if (distance < nearestDistance)
            {
                nearestDistance = distance;
                nearestPlayer = player;
            }
        }

        return nearestPlayer;
    }

    /// <summary>
    /// 判断指定玩家是否处于敌人背后且可执行刺杀。
    /// </summary>
    bool CanBeAssassinatedBy(PlayerController2D player)
    {
        if (isDead || player == null || state == EnemyState.Chase)
            return false;

        Vector2 toPlayer = player.transform.position - transform.position;

        if (Mathf.Abs(toPlayer.x) > assassinationRange || Mathf.Abs(toPlayer.y) > assassinationVerticalRange)
            return false;

        if (Mathf.Abs(toPlayer.x) <= 0.05f)
            return false;

        return facingSign >= 0 ? toPlayer.x < 0f : toPlayer.x > 0f;
    }

    /// <summary>
    /// 执行玩家对该敌人的刺杀。
    /// </summary>
    void Assassinate(PlayerController2D assassin)
    {
        if (!CanBeAssassinatedBy(assassin))
            return;

        Die();
    }

    /// <summary>
    /// 杀死敌人并移除该敌人物体。
    /// </summary>
    public void Die()
    {
        if (isDead)
            return;

        isDead = true;
        SetAssassinationPromptVisible(false);
        Destroy(gameObject);
    }

    /// <summary>
    /// 创建刺杀交互使用的输入动作。
    /// </summary>
    void CreateAssassinationAction()
    {
        if (assassinationAction != null)
            return;

        assassinationAction = new InputAction("EnemyAssassination", InputActionType.Button);
        assassinationAction.AddBinding(string.IsNullOrWhiteSpace(assassinationBinding) ? "<Keyboard>/e" : assassinationBinding);
    }

    /// <summary>
    /// 控制刺杀提示显示状态。
    /// </summary>
    void SetAssassinationPromptVisible(bool shouldShow)
    {
        if (assassinationPrompt != null)
            assassinationPrompt.SetActive(shouldShow);
    }

    #endregion

    #region 追逐击杀

    /// <summary>
    /// 如果敌人正在追逐，触碰玩家会让玩家死亡并让敌人返回巡逻。
    /// </summary>
    void TryKillPlayerOnTouch(Collider2D other)
    {
        if (isDead || state != EnemyState.Chase || other == null)
            return;

        PlayerController2D player = other.GetComponentInParent<PlayerController2D>();
        if (player == null)
            return;

        player.Die();
        BeginReturnToPatrol();
    }

    #endregion

    void MoveTowards(Vector2 destination, float speed, bool horizontalOnly)
    {
        Vector2 current = rb.position;
        Vector2 target = horizontalOnly ? new Vector2(destination.x, current.y) : destination;
        Vector2 next = Vector2.MoveTowards(current, target, speed * Time.fixedDeltaTime);
        Vector2 movement = next - current;

        if (Mathf.Abs(movement.x) > 0.001f)
            SetFacing(movement.x > 0f ? 1 : -1);

        rb.MovePosition(next);
    }

    int PatrolPointCount => patrolWorldPoints != null ? patrolWorldPoints.Length : 0;

    Vector2 GetPatrolWorldPoint(int index)
    {
        if (PatrolPointCount == 0)
            return rb.position;

        index = Mathf.Clamp(index, 0, PatrolPointCount - 1);
        return patrolWorldPoints[index];
    }

    void CachePatrolWorldPoints()
    {
        if (patrolRoute == null || patrolRoute.PointCount == 0)
        {
            patrolWorldPoints = new Vector2[0];
            return;
        }

        patrolWorldPoints = new Vector2[patrolRoute.PointCount];

        for (int i = 0; i < patrolRoute.PointCount; i++)
            patrolWorldPoints[i] = patrolRoute.GetWorldPoint(i);

        patrolTargetIndex = Mathf.Clamp(patrolTargetIndex, 0, patrolWorldPoints.Length - 1);
    }

    Transform FindVisiblePlayer()
    {
        Vector2 origin = GetVisionOriginWorld();
        Collider2D[] hits = Physics2D.OverlapCircleAll(origin, visionDistance, playerMask);

        Transform bestTarget = null;
        float bestDistance = float.MaxValue;

        for (int i = 0; i < hits.Length; i++)
        {
            Collider2D hit = hits[i];
            if (hit == null)
                continue;

            PlayerController2D player = hit.GetComponentInParent<PlayerController2D>();
            if (player != null && player.IsSubmergedInInk)
                continue;

            Vector2 targetPoint = hit.bounds.center;
            Vector2 toTarget = targetPoint - origin;
            float distance = toTarget.magnitude;

            if (distance <= 0.001f || distance > visionDistance)
                continue;

            float angleToTarget = Vector2.Angle(GetFacingDirection(), toTarget);
            if (angleToTarget > visionAngle * 0.5f)
                continue;

            RaycastHit2D obstacleHit = Physics2D.Raycast(origin, toTarget.normalized, distance, sightObstacleMask);
            if (obstacleHit.collider != null)
                continue;

            if (distance < bestDistance)
            {
                bestDistance = distance;
                bestTarget = hit.transform;
            }
        }

        return bestTarget;
    }

    bool HasMovementObstacle(Vector2 direction)
    {
        if (movementObstacleMask == 0 || bodyCollider == null)
            return false;

        Bounds bounds = bodyCollider.bounds;
        RaycastHit2D hit = Physics2D.BoxCast(bounds.center, bounds.size * 0.9f, 0f, direction, obstacleStopDistance, movementObstacleMask);
        return hit.collider != null;
    }

    int GetNearestPatrolPointIndex()
    {
        if (PatrolPointCount == 0)
            return 0;

        int nearestIndex = 0;
        float nearestDistance = float.MaxValue;

        for (int i = 0; i < PatrolPointCount; i++)
        {
            float distance = Vector2.SqrMagnitude(rb.position - GetPatrolWorldPoint(i));
            if (distance < nearestDistance)
            {
                nearestDistance = distance;
                nearestIndex = i;
            }
        }

        return nearestIndex;
    }

    Vector2 GetVisionOriginWorld()
    {
        return transform.TransformPoint(visionOriginLocal);
    }

    Vector2 GetFacingDirection()
    {
        return facingSign >= 0 ? Vector2.right : Vector2.left;
    }

    void SetFacing(int sign)
    {
        facingSign = sign >= 0 ? 1 : -1;

        if (visualRoot == null)
            return;

        Vector3 scale = visualRoot.localScale;
        scale.x = Mathf.Abs(scale.x) * facingSign;
        visualRoot.localScale = scale;
    }

    void EnsureVisionMesh()
    {
        if (visionMeshFilter == null && Application.isPlaying)
        {
            GameObject visionObject = new GameObject("VisionCone");
            visionObject.transform.SetParent(transform, false);
            visionMeshFilter = visionObject.AddComponent<MeshFilter>();
            visionMeshRenderer = visionObject.AddComponent<MeshRenderer>();
        }

        if (visionMeshFilter == null)
            return;

        if (visionMesh == null)
        {
            visionMesh = new Mesh
            {
                name = "Enemy Vision Cone"
            };
            visionMeshFilter.sharedMesh = visionMesh;
        }
        else if (visionMeshFilter.sharedMesh == null)
        {
            visionMeshFilter.sharedMesh = visionMesh;
        }

        if (visionMeshRenderer != null && visionMeshRenderer.sharedMaterial == null)
        {
            Shader shader = Shader.Find("Sprites/Default");
            visionMeshRenderer.sharedMaterial = new Material(shader)
            {
                color = visionColor
            };
        }

        if (visionMeshRenderer != null)
        {
            visionMeshRenderer.sortingOrder = 5;
            visionMeshRenderer.sharedMaterial.color = visionColor;
        }
    }

    void UpdateVisionMesh()
    {
        EnsureVisionMesh();

        if (visionMesh == null)
            return;

        int vertexCount = visionSegments + 2;
        Vector3[] vertices = new Vector3[vertexCount];
        int[] triangles = new int[visionSegments * 3];

        vertices[0] = visionOriginLocal;

        float startAngle = (facingSign >= 0 ? 0f : 180f) - visionAngle * 0.5f;
        float angleStep = visionAngle / visionSegments;

        for (int i = 0; i <= visionSegments; i++)
        {
            float angle = (startAngle + angleStep * i) * Mathf.Deg2Rad;
            Vector3 direction = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
            vertices[i + 1] = (Vector3)visionOriginLocal + direction * visionDistance;

            if (i < visionSegments)
            {
                int triangleIndex = i * 3;
                triangles[triangleIndex] = 0;
                triangles[triangleIndex + 1] = i + 1;
                triangles[triangleIndex + 2] = i + 2;
            }
        }

        visionMesh.Clear();
        visionMesh.vertices = vertices;
        visionMesh.triangles = triangles;
        visionMesh.RecalculateBounds();
    }

    void OnDrawGizmosSelected()
    {
        Vector2 origin = transform.TransformPoint(visionOriginLocal);
        Vector2 forward = Application.isPlaying ? GetFacingDirection() : Vector2.right;
        Vector2 left = (Vector2)(Quaternion.Euler(0f, 0f, -visionAngle * 0.5f) * (Vector3)forward);
        Vector2 right = (Vector2)(Quaternion.Euler(0f, 0f, visionAngle * 0.5f) * (Vector3)forward);

        Gizmos.color = new Color(1f, 0.85f, 0.15f, 0.75f);
        Gizmos.DrawLine(origin, origin + left * visionDistance);
        Gizmos.DrawLine(origin, origin + right * visionDistance);
        Gizmos.DrawWireSphere(origin, visionDistance);

        Vector3 assassinationCenter = transform.position - (Vector3)GetFacingDirection() * (assassinationRange * 0.5f);
        Vector3 assassinationSize = new Vector3(assassinationRange, assassinationVerticalRange * 2f, 0f);
        Gizmos.color = new Color(1f, 1f, 1f, 0.75f);
        Gizmos.DrawWireCube(assassinationCenter, assassinationSize);
    }
}
