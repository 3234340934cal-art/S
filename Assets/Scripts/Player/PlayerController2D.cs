using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 控制玩家的移动、跳跃、潜墨、攻击和墨量数据。
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(BoxCollider2D))]
public sealed class PlayerController2D : MonoBehaviour
{
    #region 移动参数

    [Header("Movement")]
    [SerializeField] float moveSpeed = 6f;
    [SerializeField] float inkSubmergeMoveSpeed = 8f;
    [SerializeField] float inkWallClimbSpeed = 4f;
    [SerializeField] float acceleration = 70f;
    [SerializeField] bool faceMovementDirection = true;

    #endregion

    #region 跳跃参数

    [Header("Jump")]
    [SerializeField] float jumpSpeed = 11f;
    [SerializeField] float platformDropDownVelocity = -2f;
    [SerializeField] LayerMask jumpSurfaceMask;
    [SerializeField] Vector2 groundCheckOffset = new Vector2(0f, -0.04f);
    [SerializeField] Vector2 groundCheckSize = new Vector2(0.63f, 0.08f);

    #endregion

    #region 潜墨参数

    [Header("Ink Submerge")]
    [SerializeField] Transform visualRoot;
    [Range(0.05f, 1f)]
    [SerializeField] float inkSubmergeHeightMultiplier = 0.1f;
    [Range(0.05f, 1f)]
    [SerializeField] float inkSubmergeVisualHeightMultiplier = 0.1f;

    #endregion

    #region 检测参数

    [Header("Ink Detection")]
    [SerializeField] Vector2 groundInkCheckOffset = new Vector2(0f, -0.04f);
    [SerializeField] Vector2 groundInkCheckSize = new Vector2(0.63f, 0.08f);
    [SerializeField] Vector2 wallInkCheckOffset = new Vector2(0.39f, 0.1f);
    [SerializeField] Vector2 wallInkCheckSize = new Vector2(0.08f, 0.5f);

    #endregion

    #region 攻击与墨量参数

    [Header("Weapon")]
    [SerializeField] PlayerWeapon2D weapon;

    [Header("Dart")]
    [SerializeField] GameObject dartPrefab;
    [SerializeField] SpriteRenderer aimRayRenderer;
    [SerializeField] float aimRayLength = 8f;
    [SerializeField] float aimRayThickness = 0.04f;
    [SerializeField] LayerMask aimObstacleMask;

    [Header("Landing Noise")]
    [SerializeField] float landingNoiseMinFallHeight = 2.5f;
    [SerializeField] float landingNoiseRadius = 5f;
    [SerializeField] GameObject landingSoundWavePrefab;

    [Header("Ink Meter")]
    [SerializeField] float maxInk = 100f;
    [SerializeField] float attackInkCost = 10f;
    [SerializeField] PlayerInkMeterUI inkMeterUi;

    public Transform attackPoint;

    #endregion

    #region 对外状态

    /// <summary>
    /// 当前横向移动输入，供门等交互对象判断玩家是否持续推向某个方向。
    /// </summary>
    public float MoveInput => moveInput;
    public bool IsSubmergedInInk => isSubmergedInInk;
    public float CurrentInk => currentInk;
    public float InkNormalized => maxInk > 0f ? currentInk / maxInk : 0f;

    #endregion

    #region 组件缓存

    Rigidbody2D rb;
    BoxCollider2D bodyCollider;
    SpriteRenderer visualRenderer;
    InputAction moveAction;
    InputAction jumpAction;
    InputAction submergeAction;
    InputAction attackAction;
    InputAction aimDartAction;

    #endregion

    #region 基础状态缓存

    Vector2 standingColliderSize;
    Vector2 standingColliderOffset;
    Vector3 standingVisualScale;
    Vector3 standingVisualPosition;
    float standingGravityScale;

    #endregion

    #region 运行时状态

    float currentInk;
    float moveInput;
    bool jumpQueued;
    bool submergedJumpQueued;
    bool submergeHeld;
    bool isSubmergedInInk;
    bool isAttachedToInkWall;
    bool isAimingDart;
    bool wasOnLandingSurface;
    bool enemyCollisionIgnored;
    bool preferGroundInkAtWallBase;
    bool hasRespawnPoint;
    float timeScaleBeforeAim = 1f;
    float highestAirborneY;
    int facingDirection = 1;
    int inkWallDirection;
    Vector2 currentDartDirection = Vector2.right;
    Vector3 respawnPosition;
    Transform[] facingChildren;
    float[] facingChildBaseLocalX;
    float[] facingChildBaseScaleX;
    readonly Collider2D[] groundCheckHits = new Collider2D[8];
    readonly Collider2D[] inkCheckHits = new Collider2D[8];

    #endregion

    #region Unity 生命周期

    /// <summary>
    /// 初始化组件缓存、默认状态、朝向、墨量和输入。
    /// </summary>
    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        bodyCollider = GetComponent<BoxCollider2D>();
        weapon = weapon != null ? weapon : GetComponentInChildren<PlayerWeapon2D>();
        CacheDartAimComponents();
        inkMeterUi = inkMeterUi != null ? inkMeterUi : FindFirstObjectByType<PlayerInkMeterUI>();

        standingColliderSize = bodyCollider.size;
        standingColliderOffset = bodyCollider.offset;
        standingGravityScale = rb.gravityScale;
        CacheVisualState();
        InitializeFacing();
        InitializeInkMeter();
        InitializeLandingNoiseState();
        ApplyDefaultJumpSurfaceMaskIfNeeded();
        InitializeRespawnPoint();

        CreateInputActions();
    }

    /// <summary>
    /// 启用玩家输入。
    /// </summary>
    void OnEnable()
    {
        moveAction.Enable();
        jumpAction.Enable();
        submergeAction.Enable();
        attackAction.Enable();
        aimDartAction.Enable();
    }

    /// <summary>
    /// 禁用玩家输入，并退出潜墨状态。
    /// </summary>
    void OnDisable()
    {
        moveAction.Disable();
        jumpAction.Disable();
        submergeAction.Disable();
        attackAction.Disable();
        aimDartAction.Disable();

        CancelDartAim();
        SetSubmergedInInk(false);
    }

    /// <summary>
    /// 每帧读取输入并更新玩家状态。
    /// </summary>
    void Update()
    {
        moveInput = moveAction.ReadValue<float>();
        submergeHeld = submergeAction.IsPressed();

        UpdateDartAimInput();

        if (isAimingDart)
            return;

        if (jumpAction.WasPressedThisFrame())
        {
            jumpQueued = true;
            submergedJumpQueued = isSubmergedInInk;
        }

        if (attackAction.WasPressedThisFrame())
            Attack();

        bool droppedThroughPlatform = submergeAction.WasPressedThisFrame() && TryDropThroughCurrentPlatform();

        if (!droppedThroughPlatform)
            UpdateInkSubmergeState();

        UpdateFacing();
    }

    /// <summary>
    /// 在物理帧中执行移动和跳跃。
    /// </summary>
    void FixedUpdate()
    {
        Move();
        TryJump();
        UpdateLandingNoise();
    }

    /// <summary>
    /// 重置组件默认物理参数。
    /// </summary>
    void Reset()
    {
        rb = GetComponent<Rigidbody2D>();
        bodyCollider = GetComponent<BoxCollider2D>();

        rb.gravityScale = 3f;
        rb.freezeRotation = true;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

        bodyCollider.size = new Vector2(0.7f, 1.8f);
        bodyCollider.offset = new Vector2(0f, 0.9f);
    }

    /// <summary>
    /// 在编辑器中限制可调参数的有效范围。
    /// </summary>
    void OnValidate()
    {
        maxInk = Mathf.Max(1f, maxInk);
        attackInkCost = Mathf.Max(0f, attackInkCost);
        platformDropDownVelocity = Mathf.Min(-0.01f, platformDropDownVelocity);
        aimRayLength = Mathf.Max(0.1f, aimRayLength);
        aimRayThickness = Mathf.Max(0.005f, aimRayThickness);
        landingNoiseMinFallHeight = Mathf.Max(0f, landingNoiseMinFallHeight);
        landingNoiseRadius = Mathf.Max(0f, landingNoiseRadius);
        groundCheckSize = new Vector2(Mathf.Max(0.01f, groundCheckSize.x), Mathf.Max(0.01f, groundCheckSize.y));
        groundInkCheckSize = new Vector2(Mathf.Max(0.01f, groundInkCheckSize.x), Mathf.Max(0.01f, groundInkCheckSize.y));
        wallInkCheckSize = new Vector2(Mathf.Max(0.01f, wallInkCheckSize.x), Mathf.Max(0.01f, wallInkCheckSize.y));
        ApplyDefaultAimObstacleMaskIfNeeded();
    }

    #endregion

    #region 输入

    /// <summary>
    /// 创建玩家使用的 Input System 输入动作。
    /// </summary>
    void CreateInputActions()
    {
        moveAction = new InputAction("Move", InputActionType.Value, expectedControlType: "Axis");
        moveAction.AddCompositeBinding("1DAxis")
            .With("Negative", "<Keyboard>/a")
            .With("Positive", "<Keyboard>/d");

        jumpAction = new InputAction("Jump", InputActionType.Button);
        jumpAction.AddBinding("<Keyboard>/space");

        submergeAction = new InputAction("InkSubmerge", InputActionType.Button);
        submergeAction.AddBinding("<Keyboard>/s");

        attackAction = new InputAction("Attack", InputActionType.Button);
        attackAction.AddBinding("<Mouse>/leftButton");

        aimDartAction = new InputAction("AimDart", InputActionType.Button);
        aimDartAction.AddBinding("<Mouse>/rightButton");
    }

    #endregion

    #region 死亡与重生

    /// <summary>
    /// 初始化玩家默认重生点为出生位置。
    /// </summary>
    void InitializeRespawnPoint()
    {
        respawnPosition = transform.position;
        hasRespawnPoint = true;
    }

    /// <summary>
    /// 将玩家的重生点设置为指定世界位置。
    /// </summary>
    public void SetRespawnPoint(Vector3 worldPosition)
    {
        respawnPosition = worldPosition;
        hasRespawnPoint = true;
    }

    /// <summary>
    /// 处理玩家死亡，并回到最近激活的存档点。
    /// </summary>
    public void Die()
    {
        Respawn();
    }

    /// <summary>
    /// 将玩家重置到当前重生点，并清理特殊移动和攻击状态。
    /// </summary>
    void Respawn()
    {
        if (!hasRespawnPoint)
            InitializeRespawnPoint();

        CancelDartAim();
        SetSubmergedInInk(false);

        jumpQueued = false;
        submergedJumpQueued = false;
        preferGroundInkAtWallBase = false;

        Vector3 targetPosition = respawnPosition;
        targetPosition.z = transform.position.z;
        transform.position = targetPosition;

        if (rb != null)
        {
            rb.position = (Vector2)targetPosition;
            rb.linearVelocity = Vector2.zero;
            rb.angularVelocity = 0f;
            rb.gravityScale = standingGravityScale;
        }

        InitializeLandingNoiseState();
    }

    #endregion

    #region 墨量

    /// <summary>
    /// 初始化玩家墨槽。
    /// </summary>
    void InitializeInkMeter()
    {
        currentInk = maxInk;
        RefreshInkUi();
    }

    /// <summary>
    /// 尝试消耗指定数量墨水。
    /// </summary>
    bool TrySpendInk(float amount)
    {
        if (currentInk <= 0f)
            return false;

        currentInk = Mathf.Max(0f, currentInk - amount);
        RefreshInkUi();
        return true;
    }

    /// <summary>
    /// 检查当前墨量是否足够支付指定消耗。
    /// </summary>
    bool HasEnoughInk(float amount)
    {
        return amount <= 0f || currentInk >= amount;
    }

    /// <summary>
    /// 仅在墨量足够时消耗指定数量墨水。
    /// </summary>
    bool TrySpendInkIfEnough(float amount)
    {
        if (!HasEnoughInk(amount))
            return false;

        currentInk = Mathf.Max(0f, currentInk - amount);
        RefreshInkUi();
        return true;
    }

    /// <summary>
    /// 刷新墨槽 UI。
    /// </summary>
    void RefreshInkUi()
    {
        if (inkMeterUi != null)
            inkMeterUi.SetInk(InkNormalized);
    }

    /// <summary>
    /// 将玩家墨槽补满。
    /// </summary>
    public void RefillInk()
    {
        currentInk = maxInk;
        RefreshInkUi();
    }

    #endregion

    #region 攻击

    /// <summary>
    /// 执行一次玩家攻击。
    /// </summary>
    void Attack()
    {
        if (weapon != null)
            weapon.PlaySwing(this);

        if (!TrySpendInk(attackInkCost))
            return;

        GenerateAttackInk();
    }

    /// <summary>
    /// 生成玩家攻击产生的墨水效果。
    /// </summary>
    void GenerateAttackInk()
    {
        Transform spawnPoint = attackPoint != null ? attackPoint : transform;

        for (int i = 0; i < 1; i++)
        {
            BloodParticleGenerator.Instance.GenerateBloodOnBackground(spawnPoint.position, facingDirection);
        }

        for (int j = 0; j < 10; j++)
        {
            BloodParticleGenerator.Instance.GenerateBloodParticle(
                spawnPoint.position + new Vector3(0f, 0f, -1f),
                new Vector2(Random.Range(0f, 7.5f), Random.Range(1f, 5f)),
                facingDirection);
        }
    }

    #endregion

    #region 飞镖瞄准

    /// <summary>
    /// 处理右键瞄准输入。
    /// </summary>
    void UpdateDartAimInput()
    {
        if (aimDartAction.WasPressedThisFrame())
            BeginDartAim();

        if (!isAimingDart)
            return;

        UpdateDartAim();

        if (aimDartAction.WasReleasedThisFrame() || !aimDartAction.IsPressed())
            ReleaseDartAim();
    }

    /// <summary>
    /// 开始瞄准飞镖，并暂停游戏时间。
    /// </summary>
    void BeginDartAim()
    {
        if (isAimingDart)
            return;

        if (!HasEnoughInk(attackInkCost))
            return;

        isAimingDart = true;
        timeScaleBeforeAim = Time.timeScale;
        Time.timeScale = 0f;
        SetAimRayVisible(true);
        UpdateDartAim();
    }

    /// <summary>
    /// 按鼠标位置实时刷新飞镖瞄准方向和射线显示。
    /// </summary>
    void UpdateDartAim()
    {
        Transform originTransform = attackPoint != null ? attackPoint : transform;
        Vector3 origin = originTransform.position;
        currentDartDirection = GetDartAimDirection(origin);
        UpdateAimRayVisual(origin, currentDartDirection);
    }

    /// <summary>
    /// 松开右键时恢复时间，并沿当前射线方向发射飞镖。
    /// </summary>
    void ReleaseDartAim()
    {
        Transform originTransform = attackPoint != null ? attackPoint : transform;
        Vector3 origin = originTransform.position;
        Vector2 launchDirection = currentDartDirection.sqrMagnitude > 0f ? currentDartDirection.normalized : Vector2.right * facingDirection;

        EndDartAim();

        if (!TrySpendInkIfEnough(attackInkCost))
            return;

        FireDart(origin, launchDirection);
    }

    /// <summary>
    /// 取消飞镖瞄准并恢复时间。
    /// </summary>
    void CancelDartAim()
    {
        if (!isAimingDart)
            return;

        EndDartAim();
    }

    /// <summary>
    /// 结束瞄准状态，隐藏射线并恢复暂停前的时间倍率。
    /// </summary>
    void EndDartAim()
    {
        isAimingDart = false;
        Time.timeScale = timeScaleBeforeAim;
        SetAimRayVisible(false);
    }

    /// <summary>
    /// 实例化飞镖并传入发射方向。
    /// </summary>
    void FireDart(Vector3 origin, Vector2 direction)
    {
        if (dartPrefab == null)
            return;

        GameObject dartObject = Instantiate(dartPrefab, origin, Quaternion.identity);
        Dart2D dart = dartObject.GetComponent<Dart2D>();

        if (dart != null)
            dart.Launch(direction);
    }

    /// <summary>
    /// 根据鼠标屏幕位置计算从攻击点指向鼠标的世界方向。
    /// </summary>
    Vector2 GetDartAimDirection(Vector3 origin)
    {
        Camera mainCamera = Camera.main;
        Mouse mouse = Mouse.current;

        if (mainCamera == null || mouse == null)
            return new Vector2(facingDirection, 0f);

        Vector3 mouseScreenPosition = mouse.position.ReadValue();
        mouseScreenPosition.z = Mathf.Abs(mainCamera.transform.position.z - origin.z);
        Vector3 mouseWorldPosition = mainCamera.ScreenToWorldPoint(mouseScreenPosition);
        Vector2 direction = mouseWorldPosition - origin;

        if (direction.sqrMagnitude <= 0.0001f)
            return new Vector2(facingDirection, 0f);

        return direction.normalized;
    }

    /// <summary>
    /// 更新瞄准射线的长度、位置和旋转。
    /// </summary>
    void UpdateAimRayVisual(Vector3 origin, Vector2 direction)
    {
        if (aimRayRenderer == null)
            return;

        float rayLength = aimRayLength;
        RaycastHit2D hit = Physics2D.Raycast(origin, direction, aimRayLength, aimObstacleMask);

        if (hit.collider != null)
            rayLength = hit.distance;

        Transform rayTransform = aimRayRenderer.transform;
        rayTransform.position = origin + (Vector3)(direction * rayLength * 0.5f);
        rayTransform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
        rayTransform.localScale = new Vector3(rayLength, aimRayThickness, 1f);
    }

    /// <summary>
    /// 设置瞄准射线是否显示。
    /// </summary>
    void SetAimRayVisible(bool shouldShow)
    {
        if (aimRayRenderer != null)
            aimRayRenderer.enabled = shouldShow;
    }

    /// <summary>
    /// 自动缓存瞄准射线组件。
    /// </summary>
    void CacheDartAimComponents()
    {
        if (aimRayRenderer == null)
        {
            Transform aimRayTransform = transform.Find("AimRay");
            if (aimRayTransform != null)
                aimRayRenderer = aimRayTransform.GetComponent<SpriteRenderer>();
        }

        SetAimRayVisible(false);
        ApplyDefaultAimObstacleMaskIfNeeded();
    }

    /// <summary>
    /// 在未配置瞄准遮挡层时默认检测地面、墙和平台。
    /// </summary>
    void ApplyDefaultAimObstacleMaskIfNeeded()
    {
        if (aimObstacleMask.value == 0)
            aimObstacleMask = LayerMask.GetMask("Ground", "Wall", "Platform");
    }

    #endregion

    #region 落地声响

    /// <summary>
    /// 初始化落地声音检测状态。
    /// </summary>
    void InitializeLandingNoiseState()
    {
        wasOnLandingSurface = IsOnLandingNoiseSurface();
        highestAirborneY = transform.position.y;
    }

    /// <summary>
    /// 检测玩家从足够高度落地，并在落地时发出声音。
    /// </summary>
    void UpdateLandingNoise()
    {
        bool isOnLandingSurface = IsOnLandingNoiseSurface();
        float currentY = transform.position.y;

        if (!isOnLandingSurface)
        {
            highestAirborneY = wasOnLandingSurface ? currentY : Mathf.Max(highestAirborneY, currentY);
            wasOnLandingSurface = false;
            return;
        }

        if (!wasOnLandingSurface)
        {
            float fallHeight = Mathf.Max(0f, highestAirborneY - currentY);
            if (ShouldSubmergeSilentlyOnLanding())
            {
                EnterGroundInk();
                wasOnLandingSurface = true;
                highestAirborneY = currentY;
                return;
            }

            if (fallHeight >= landingNoiseMinFallHeight)
                EmitLandingNoise();
        }

        wasOnLandingSurface = true;
        highestAirborneY = currentY;
    }

    /// <summary>
    /// 向范围内敌人广播落地声音，并生成声波效果。
    /// </summary>
    void EmitLandingNoise()
    {
        if (landingNoiseRadius <= 0f)
            return;

        Vector3 soundPosition = transform.position;
        EnemyController2D[] enemies = FindObjectsByType<EnemyController2D>(FindObjectsSortMode.None);

        for (int i = 0; i < enemies.Length; i++)
        {
            if (enemies[i] != null)
                enemies[i].HearSound(soundPosition, landingNoiseRadius);
        }

        SpawnLandingSoundWave(soundPosition);
    }

    /// <summary>
    /// 判断落地瞬间是否应该直接潜墨，并跳过落地声响。
    /// </summary>
    bool ShouldSubmergeSilentlyOnLanding()
    {
        bool wantsSubmerge = submergeAction != null ? submergeAction.IsPressed() : submergeHeld;
        return wantsSubmerge && HasInkBelow() && GetStandingDropThroughPlatform() == null;
    }

    /// <summary>
    /// 生成白色声波范围显示。
    /// </summary>
    void SpawnLandingSoundWave(Vector3 soundPosition)
    {
        if (landingSoundWavePrefab == null)
            return;

        GameObject waveObject = Instantiate(landingSoundWavePrefab, soundPosition + new Vector3(0f, 0f, -0.5f), Quaternion.identity);
        SoundWaveEffect2D waveEffect = waveObject.GetComponent<SoundWaveEffect2D>();

        if (waveEffect != null)
            waveEffect.Play(landingNoiseRadius);
    }

    /// <summary>
    /// 检测玩家是否站在会触发落地声音的地面或平台上。
    /// </summary>
    bool IsOnLandingNoiseSurface()
    {
        return Physics2D.OverlapBox(GetGroundCheckCenter(), groundCheckSize, 0f, LayerMaskDefault.GroundAndPlatform) != null;
    }

    #endregion

    #region 移动

    /// <summary>
    /// 根据当前状态执行水平移动或墙面潜墨移动。
    /// </summary>
    void Move()
    {
        if (isAttachedToInkWall)
        {
            MoveOnInkWall();
            return;
        }

        float currentSpeed = isSubmergedInInk ? inkSubmergeMoveSpeed : moveSpeed;
        float targetVelocityX = moveInput * currentSpeed;
        Vector2 velocity = rb.linearVelocity;
        velocity.x = Mathf.MoveTowards(velocity.x, targetVelocityX, acceleration * Time.fixedDeltaTime);
        rb.linearVelocity = velocity;
    }

    /// <summary>
    /// 在墙面潜墨状态下沿墙上下移动。
    /// </summary>
    void MoveOnInkWall()
    {
        Vector2 velocity = rb.linearVelocity;
        velocity.x = 0f;

        float targetVelocityY = moveInput * inkWallClimbSpeed;
        velocity.y = Mathf.MoveTowards(velocity.y, targetVelocityY, acceleration * Time.fixedDeltaTime);
        rb.linearVelocity = velocity;
    }

    /// <summary>
    /// 在允许跳跃时执行跳跃。
    /// </summary>
    void TryJump()
    {
        if (!jumpQueued)
            return;

        bool canGroundJump = IsGrounded();
        bool canSubmergedJump = isSubmergedInInk || submergedJumpQueued;

        jumpQueued = false;
        submergedJumpQueued = false;

        if (!canGroundJump && !canSubmergedJump)
            return;

        if (canSubmergedJump)
            SetSubmergedInInk(false);

        Vector2 velocity = rb.linearVelocity;
        velocity.y = jumpSpeed;
        rb.linearVelocity = velocity;
    }

    #endregion

    #region 单向平台下落

    /// <summary>
    /// 尝试从脚下的单向平台向下穿过。
    /// </summary>
    bool TryDropThroughCurrentPlatform()
    {
        if (bodyCollider == null)
            return false;

        DropThroughPlatform2D platform = GetStandingDropThroughPlatform();
        if (platform == null)
            return false;

        if (isSubmergedInInk)
            SetSubmergedInInk(false);

        if (!platform.TryDropThrough(bodyCollider))
            return false;

        preferGroundInkAtWallBase = false;

        Vector2 velocity = rb.linearVelocity;
        velocity.y = Mathf.Min(velocity.y, platformDropDownVelocity);
        rb.linearVelocity = velocity;

        return true;
    }

    /// <summary>
    /// 获取玩家脚下正在接触的可下落平台。
    /// </summary>
    DropThroughPlatform2D GetStandingDropThroughPlatform()
    {
        ContactFilter2D filter = new ContactFilter2D();
        filter.SetLayerMask(LayerMask.GetMask("Platform"));
        filter.useLayerMask = true;
        filter.useTriggers = false;

        int hitCount = Physics2D.OverlapBox(GetGroundCheckCenter(), groundCheckSize, 0f, filter, groundCheckHits);

        for (int i = 0; i < hitCount; i++)
        {
            Collider2D hit = groundCheckHits[i];
            if (hit == null)
                continue;

            DropThroughPlatform2D platform = hit.GetComponentInParent<DropThroughPlatform2D>();
            if (platform != null)
                return platform;
        }

        return null;
    }

    #endregion

    #region 潜墨状态

    /// <summary>
    /// 根据潜墨输入、地面检测和墨水检测更新潜墨状态。
    /// </summary>
    void UpdateInkSubmergeState()
    {
        if (GetStandingDropThroughPlatform() != null)
        {
            preferGroundInkAtWallBase = false;

            if (isSubmergedInInk)
                SetSubmergedInInk(false);

            return;
        }

        bool hasInkBelow = HasInkBelow();
        int wallInkDirection = GetWallInkDirection();
        bool isGrounded = IsGrounded() || hasInkBelow;
        bool isMovingDownOnInkWall = moveInput < -0.01f;
        bool isJumpingUp = !isAttachedToInkWall && rb.linearVelocity.y > 0.05f;

        if (isJumpingUp && submergeHeld)
        {
            preferGroundInkAtWallBase = false;

            if (isSubmergedInInk)
                SetSubmergedInInk(false);

            return;
        }

        if (!hasInkBelow || !submergeHeld || jumpQueued || moveInput > 0.01f)
            preferGroundInkAtWallBase = false;

        if (isAttachedToInkWall && hasInkBelow && submergeHeld && !jumpQueued && isMovingDownOnInkWall)
        {
            preferGroundInkAtWallBase = true;
            EnterGroundInk();
            return;
        }

        if (!isGrounded || !submergeHeld || jumpQueued)
        {
            if (wallInkDirection != 0 && submergeHeld && !jumpQueued)
            {
                EnterInkWall(wallInkDirection);
                return;
            }

            if (isSubmergedInInk)
                SetSubmergedInInk(false);

            return;
        }

        if (wallInkDirection != 0 && !preferGroundInkAtWallBase)
        {
            EnterInkWall(wallInkDirection);
            return;
        }

        if (isAttachedToInkWall)
            SetInkWallAttached(false, 0);

        if (hasInkBelow)
        {
            EnterGroundInk();
            return;
        }

        if (isSubmergedInInk)
            SetSubmergedInInk(false);
    }

    /// <summary>
    /// 切换玩家是否处于潜墨状态。
    /// </summary>
    void SetSubmergedInInk(bool shouldSubmerge)
    {
        isSubmergedInInk = shouldSubmerge;

        if (!shouldSubmerge)
        {
            SetInkWallAttached(false, 0);
            bodyCollider.size = standingColliderSize;
            bodyCollider.offset = standingColliderOffset;
            ApplyVisualHeight(1f);
            SetEnemyCollisionIgnored(false);
            return;
        }

        SetBodyHeight(inkSubmergeHeightMultiplier);
        ApplyVisualHeight(inkSubmergeVisualHeightMultiplier);
        SetEnemyCollisionIgnored(true);
    }

    /// <summary>
    /// 进入墙面潜墨附着状态。
    /// </summary>
    void EnterInkWall(int wallDirection)
    {
        preferGroundInkAtWallBase = false;

        if (!isSubmergedInInk)
            SetSubmergedInInk(true);

        if (!isAttachedToInkWall || inkWallDirection != wallDirection)
            SetInkWallAttached(true, wallDirection);
    }

    /// <summary>
    /// 进入地面潜墨状态。
    /// </summary>
    void EnterGroundInk()
    {
        if (isAttachedToInkWall)
            SetInkWallAttached(false, 0);

        if (!isSubmergedInInk)
            SetSubmergedInInk(true);
    }

    /// <summary>
    /// 切换墙面潜墨附着状态，并处理重力。
    /// </summary>
    void SetInkWallAttached(bool shouldAttach, int wallDirection)
    {
        isAttachedToInkWall = shouldAttach;
        inkWallDirection = shouldAttach ? wallDirection : 0;

        if (rb == null)
            return;

        if (!shouldAttach)
        {
            rb.gravityScale = standingGravityScale;
            return;
        }

        rb.gravityScale = 0f;

        Vector2 velocity = rb.linearVelocity;
        velocity.x = 0f;
        velocity.y = 0f;
        rb.linearVelocity = velocity;
    }

    /// <summary>
    /// 按高度倍率调整玩家碰撞体高度。
    /// </summary>
    void SetBodyHeight(float heightMultiplier)
    {
        float targetHeight = standingColliderSize.y * heightMultiplier;
        float heightDifference = standingColliderSize.y - targetHeight;

        bodyCollider.size = new Vector2(standingColliderSize.x, targetHeight);
        bodyCollider.offset = standingColliderOffset - new Vector2(0f, heightDifference * 0.5f);
    }

    #endregion

    #region 视觉高度与朝向

    /// <summary>
    /// 缓存玩家视觉根节点的初始缩放和位置。
    /// </summary>
    void CacheVisualState()
    {
        if (visualRoot == null)
        {
            visualRenderer = GetComponentInChildren<SpriteRenderer>();
            if (visualRenderer != null)
                visualRoot = visualRenderer.transform;
        }
        else
        {
            visualRenderer = visualRoot.GetComponent<SpriteRenderer>();
        }

        if (visualRoot == null)
            return;

        standingVisualScale = visualRoot.localScale;
        standingVisualPosition = visualRoot.localPosition;
    }

    /// <summary>
    /// 初始化玩家朝向，并把根物体缩放恢复为正值。
    /// </summary>
    void InitializeFacing()
    {
        facingDirection = transform.localScale.x < 0f ? -1 : 1;
        CacheFacingChildren(false);

        Vector3 scale = transform.localScale;
        scale.x = Mathf.Abs(scale.x);
        transform.localScale = scale;

        ApplyFacingToChildren();
    }

    /// <summary>
    /// 缓存所有直接子物体的初始位置和缩放，用于转身镜像。
    /// </summary>
    void CacheFacingChildren(bool recoverFromCurrentFacing)
    {
        int childCount = transform.childCount;
        facingChildren = new Transform[childCount];
        facingChildBaseLocalX = new float[childCount];
        facingChildBaseScaleX = new float[childCount];

        for (int i = 0; i < childCount; i++)
        {
            Transform child = transform.GetChild(i);
            facingChildren[i] = child;
            facingChildBaseLocalX[i] = recoverFromCurrentFacing ? child.localPosition.x * facingDirection : child.localPosition.x;
            facingChildBaseScaleX[i] = recoverFromCurrentFacing ? child.localScale.x * facingDirection : child.localScale.x;
        }
    }

    /// <summary>
    /// 按高度倍率调整玩家视觉高度，并保持脚底位置稳定。
    /// </summary>
    void ApplyVisualHeight(float heightMultiplier)
    {
        if (visualRoot == null)
        {
            ApplyFacingToChildren();
            return;
        }

        if (Mathf.Approximately(heightMultiplier, 1f))
        {
            visualRoot.localScale = standingVisualScale;
            visualRoot.localPosition = standingVisualPosition;
            ApplyFacingToChildren();
            return;
        }

        Vector3 heightScale = standingVisualScale;
        heightScale.y = standingVisualScale.y * heightMultiplier;

        float localSpriteHeight = visualRenderer != null && visualRenderer.sprite != null
            ? visualRenderer.sprite.bounds.size.y
            : 1f;
        float visualHeightDifference = (standingVisualScale.y - heightScale.y) * localSpriteHeight;

        visualRoot.localScale = heightScale;
        visualRoot.localPosition = standingVisualPosition - new Vector3(0f, visualHeightDifference * 0.5f, 0f);
        ApplyFacingToChildren();
    }

    /// <summary>
    /// 根据移动输入更新玩家朝向。
    /// </summary>
    void UpdateFacing()
    {
        if (isAttachedToInkWall)
            return;

        if (!faceMovementDirection || Mathf.Approximately(moveInput, 0f))
            return;

        SetFacingDirection(moveInput > 0f ? 1 : -1);
    }

    /// <summary>
    /// 设置玩家当前朝向。
    /// </summary>
    void SetFacingDirection(int direction)
    {
        if (direction == 0)
            return;

        facingDirection = direction > 0 ? 1 : -1;
        ApplyFacingToChildren();
    }

    /// <summary>
    /// 把当前朝向应用到所有直接子物体。
    /// </summary>
    void ApplyFacingToChildren()
    {
        if (facingChildren == null || facingChildren.Length != transform.childCount)
            CacheFacingChildren(true);

        for (int i = 0; i < facingChildren.Length; i++)
        {
            Transform child = facingChildren[i];
            if (child == null)
                continue;

            Vector3 position = child.localPosition;
            position.x = facingChildBaseLocalX[i] * facingDirection;
            child.localPosition = position;

            Vector3 scale = child.localScale;
            scale.x = facingChildBaseScaleX[i] * facingDirection;
            child.localScale = scale;
        }
    }

    #endregion

    #region 环境检测

    /// <summary>
    /// 检测玩家脚下是否有可站立地形。
    /// </summary>
    bool IsGrounded()
    {
        ApplyDefaultJumpSurfaceMaskIfNeeded();
        return Physics2D.OverlapBox(GetGroundCheckCenter(), groundCheckSize, 0f, jumpSurfaceMask) != null;
    }

    /// <summary>
    /// 在未配置跳跃检测层时默认允许在地面、墙和单向平台上跳跃。
    /// </summary>
    void ApplyDefaultJumpSurfaceMaskIfNeeded()
    {
        if (jumpSurfaceMask.value == 0)
            jumpSurfaceMask = LayerMask.GetMask("Ground", "Wall", "Platform");
    }

    /// <summary>
    /// 检测玩家脚下是否有墨水触发器。
    /// </summary>
    bool HasInkBelow()
    {
        Vector2 checkCenter = GetGroundInkCheckCenter();

        ContactFilter2D filter = new ContactFilter2D();
        filter.SetLayerMask(LayerMaskDefault.Ink);
        filter.useLayerMask = true;
        filter.useTriggers = true;

        return Physics2D.OverlapBox(checkCenter, groundInkCheckSize, 0f, filter, inkCheckHits) > 0;
    }

    /// <summary>
    /// 获取玩家左右两侧优先命中的墙面墨水方向。
    /// </summary>
    int GetWallInkDirection()
    {
        int preferredDirection = facingDirection;

        if (HasInkAtSide(preferredDirection))
            return preferredDirection;

        int oppositeDirection = -preferredDirection;
        if (HasInkAtSide(oppositeDirection))
            return oppositeDirection;

        return 0;
    }

    /// <summary>
    /// 检测指定方向是否存在墙面墨水。
    /// </summary>
    bool HasInkAtSide(int direction)
    {
        Vector2 checkCenter = GetWallInkCheckCenter(direction);

        ContactFilter2D filter = new ContactFilter2D();
        filter.SetLayerMask(LayerMaskDefault.Ink);
        filter.useLayerMask = true;
        filter.useTriggers = true;

        return Physics2D.OverlapBox(checkCenter, wallInkCheckSize, 0f, filter, inkCheckHits) > 0;
    }

    /// <summary>
    /// 获取脚下墨水检测框中心。
    /// </summary>
    Vector2 GetGroundInkCheckCenter()
    {
        return (Vector2)transform.position + groundInkCheckOffset;
    }

    /// <summary>
    /// 获取普通地面检测框中心。
    /// </summary>
    Vector2 GetGroundCheckCenter()
    {
        return (Vector2)transform.position + groundCheckOffset;
    }

    /// <summary>
    /// 获取指定方向的墙面墨水检测框中心。
    /// </summary>
    Vector2 GetWallInkCheckCenter(int direction)
    {
        return (Vector2)transform.position + new Vector2(Mathf.Abs(wallInkCheckOffset.x) * direction, wallInkCheckOffset.y);
    }

    #endregion

    #region 敌人碰撞

    /// <summary>
    /// 设置潜墨状态下是否忽略与敌人的碰撞。
    /// </summary>
    void SetEnemyCollisionIgnored(bool shouldIgnore)
    {
        if (bodyCollider == null)
            return;

        if (enemyCollisionIgnored == shouldIgnore)
            return;

        enemyCollisionIgnored = shouldIgnore;

        EnemyController2D[] enemies = FindObjectsByType<EnemyController2D>(FindObjectsSortMode.None);

        for (int i = 0; i < enemies.Length; i++)
        {
            Collider2D[] enemyColliders = enemies[i].GetComponentsInChildren<Collider2D>();

            for (int j = 0; j < enemyColliders.Length; j++)
            {
                if (enemyColliders[j] != null)
                    Physics2D.IgnoreCollision(bodyCollider, enemyColliders[j], shouldIgnore);
            }
        }
    }

    #endregion

    #region 编辑器辅助

    /// <summary>
    /// 在场景视图中显示玩家地面和墨水检测范围。
    /// </summary>
    void OnDrawGizmosSelected()
    {
        BoxCollider2D colliderToDraw = bodyCollider != null ? bodyCollider : GetComponent<BoxCollider2D>();

        if (colliderToDraw == null)
            return;

        Gizmos.color = Color.yellow;
        Gizmos.DrawWireCube(GetGroundCheckCenter(), groundCheckSize);

        Gizmos.color = Color.cyan;
        Gizmos.DrawWireCube(GetGroundInkCheckCenter(), groundInkCheckSize);

        Gizmos.color = Color.magenta;
        Gizmos.DrawWireCube(GetWallInkCheckCenter(1), wallInkCheckSize);
        Gizmos.DrawWireCube(GetWallInkCheckCenter(-1), wallInkCheckSize);

        Gizmos.color = Color.white;
        Gizmos.DrawWireSphere(transform.position, landingNoiseRadius);
    }

    #endregion
}
