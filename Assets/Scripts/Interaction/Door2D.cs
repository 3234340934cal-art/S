using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 控制可交互门的开关状态、交互提示、实体阻挡和敌人视野遮挡。
/// </summary>
public sealed class Door2D : MonoBehaviour
{
    #region 门状态参数

    [Header("State")]
    [SerializeField] bool startsOpen;

    #endregion

    #region 交互参数

    [Header("Interaction")]
    [SerializeField] Collider2D interactionTrigger;
    [SerializeField] GameObject interactionPrompt;
    [SerializeField] string interactBinding = "<Keyboard>/e";

    #endregion

    #region 阻挡参数

    [Header("Block")]
    [SerializeField] Collider2D solidCollider;
    [SerializeField] bool forceClosedDoorToWallLayer = true;
    [SerializeField] string closedDoorLayerName = "Wall";

    #endregion

    #region 表现组件

    [Header("Visual")]
    [SerializeField] GameObject closedVisual;
    [SerializeField] GameObject openVisual;
    [SerializeField] Animator doorAnimator;
    [SerializeField] string isOpenAnimatorParameter = "IsOpen";

    #endregion

    #region 窥视参数

    [Header("Peek Camera")]
    [SerializeField] PolygonCollider2D leftPeekBoundary;
    [SerializeField] PolygonCollider2D rightPeekBoundary;
    [SerializeField] CinemachineConfiner2D targetConfiner;
    [SerializeField] CinemachineBrain targetBrain;
    [SerializeField] bool useActiveCameraConfiner = true;
    [SerializeField] float peekInputThreshold = 0.5f;
    [SerializeField] bool forcePeekBoundariesTrigger = true;
    [SerializeField] bool logMissingPeekWarning = true;

    [Header("Peek Camera Size")]
    [SerializeField] bool overrideLeftPeekOrthographicSize;
    [SerializeField, Min(0.01f)] float leftPeekOrthographicSize = 7f;
    [SerializeField] bool overrideRightPeekOrthographicSize;
    [SerializeField, Min(0.01f)] float rightPeekOrthographicSize = 7f;

    #endregion

    #region 对外状态

    public bool IsOpen => isOpen;
    public bool HasPlayerInRange => playerInRange;

    #endregion

    #region 运行时状态

    InputAction interactAction;
    PlayerController2D nearbyPlayer;
    CinemachineConfiner2D activePeekConfiner;
    CinemachineCamera activePeekCamera;
    Collider2D previousCameraBoundary;
    Collider2D activePeekBoundary;
    float previousCameraOrthographicSize;
    bool isOpen;
    bool playerInRange;
    bool missingPeekWarningLogged;
    bool hasPreviousCameraOrthographicSize;
    int originalSolidLayer = -1;
    int closedDoorLayer = -1;

    #endregion

    #region Unity 生命周期

    /// <summary>
    /// 自动补齐门的常用组件引用。
    /// </summary>
    void Reset()
    {
        CacheComponents();
        ApplyColliderSettings();
        SetPromptVisible(false);
    }

    /// <summary>
    /// 初始化组件引用、输入和门的初始状态。
    /// </summary>
    void Awake()
    {
        CacheComponents();
        ApplyColliderSettings();
        EnsureInteractionForwarder();
        CreateInputAction();

        isOpen = startsOpen;
        ApplyDoorState();
    }

    /// <summary>
    /// 启用门交互输入。
    /// </summary>
    void OnEnable()
    {
        if (interactAction == null)
            CreateInputAction();

        interactAction.Enable();
        SetPromptVisible(playerInRange);
    }

    /// <summary>
    /// 禁用门交互输入并隐藏提示。
    /// </summary>
    void OnDisable()
    {
        RestorePeekCameraBoundary();

        if (interactAction != null)
            interactAction.Disable();

        SetPromptVisible(false);
    }

    /// <summary>
    /// 释放门交互输入资源。
    /// </summary>
    void OnDestroy()
    {
        RestorePeekCameraBoundary();

        if (interactAction != null)
            interactAction.Dispose();
    }

    /// <summary>
    /// 每帧检测玩家是否按下交互键。
    /// </summary>
    void Update()
    {
        if (playerInRange && interactAction != null && interactAction.WasPressedThisFrame())
            ToggleDoor();

        UpdatePeekCameraBoundary();
    }

    /// <summary>
    /// 在编辑器中同步门的碰撞配置。
    /// </summary>
    void OnValidate()
    {
        CacheComponents();
        ApplyColliderSettings();
    }

    #endregion

    #region 交互检测

    /// <summary>
    /// 玩家进入门的交互范围时显示提示。
    /// </summary>
    void OnTriggerEnter2D(Collider2D other)
    {
        HandlePlayerEnter(other);
    }

    /// <summary>
    /// 玩家离开门的交互范围时隐藏提示。
    /// </summary>
    void OnTriggerExit2D(Collider2D other)
    {
        HandlePlayerExit(other);
    }

    /// <summary>
    /// 处理玩家进入交互范围。
    /// </summary>
    public void HandlePlayerEnter(Collider2D other)
    {
        PlayerController2D player = GetPlayer(other);
        if (player == null)
            return;

        nearbyPlayer = player;
        playerInRange = true;
        SetPromptVisible(true);
    }

    /// <summary>
    /// 处理玩家离开交互范围。
    /// </summary>
    public void HandlePlayerExit(Collider2D other)
    {
        PlayerController2D player = GetPlayer(other);
        if (player == null)
            return;

        if (nearbyPlayer != null && nearbyPlayer != player)
            return;

        nearbyPlayer = null;
        playerInRange = false;
        SetPromptVisible(false);
        RestorePeekCameraBoundary();
    }

    /// <summary>
    /// 判断进入触发器的对象是否为玩家。
    /// </summary>
    bool IsPlayer(Collider2D other)
    {
        return GetPlayer(other) != null;
    }

    /// <summary>
    /// 获取进入触发器的玩家控制器。
    /// </summary>
    PlayerController2D GetPlayer(Collider2D other)
    {
        return other != null ? other.GetComponentInParent<PlayerController2D>() : null;
    }

    #endregion

    #region 门状态

    /// <summary>
    /// 切换门的开关状态。
    /// </summary>
    public void ToggleDoor()
    {
        SetOpen(!isOpen);
    }

    /// <summary>
    /// 设置门是否开启。
    /// </summary>
    public void SetOpen(bool shouldOpen)
    {
        if (isOpen == shouldOpen)
            return;

        isOpen = shouldOpen;
        ApplyDoorState();
    }

    /// <summary>
    /// 把门状态应用到碰撞体、视觉对象和动画器。
    /// </summary>
    void ApplyDoorState()
    {
        if (isOpen)
            RestorePeekCameraBoundary();

        ApplySolidColliderState();
        ApplyVisualState();
        SetPromptVisible(playerInRange);
    }

    #endregion

    #region 窥视相机

    /// <summary>
    /// 根据玩家所在方向和持续移动输入更新窥视相机边界。
    /// </summary>
    void UpdatePeekCameraBoundary()
    {
        if (isOpen || !playerInRange || nearbyPlayer == null)
        {
            RestorePeekCameraBoundary();
            return;
        }

        float moveInput = nearbyPlayer.MoveInput;
        float playerSide = nearbyPlayer.transform.position.x - transform.position.x;

        if (playerSide < 0f && moveInput > peekInputThreshold)
        {
            ApplyPeekCameraBoundary(rightPeekBoundary, overrideRightPeekOrthographicSize, rightPeekOrthographicSize);
            return;
        }

        if (playerSide > 0f && moveInput < -peekInputThreshold)
        {
            ApplyPeekCameraBoundary(leftPeekBoundary, overrideLeftPeekOrthographicSize, leftPeekOrthographicSize);
            return;
        }

        RestorePeekCameraBoundary();
    }

    /// <summary>
    /// 把指定窥视边界和正交尺寸临时应用到当前 Cinemachine 相机。
    /// </summary>
    void ApplyPeekCameraBoundary(Collider2D peekBoundary, bool shouldOverrideOrthographicSize, float targetOrthographicSize)
    {
        if (peekBoundary == null)
        {
            LogMissingPeekWarning("没有配置对应方向的窥视边框。");
            RestorePeekCameraBoundary();
            return;
        }

        CinemachineConfiner2D confiner = ResolveTargetConfiner();
        if (confiner == null)
        {
            LogMissingPeekWarning("找不到可用的 CinemachineConfiner2D。");
            RestorePeekCameraBoundary();
            return;
        }

        CinemachineCamera camera = ResolveTargetCinemachineCamera(confiner);

        if (activePeekConfiner == confiner && activePeekBoundary == peekBoundary)
        {
            ApplyPeekOrthographicSize(camera, shouldOverrideOrthographicSize, targetOrthographicSize);
            return;
        }

        if (activePeekConfiner != null && activePeekConfiner != confiner)
            RestorePeekCameraBoundary();

        if (activePeekConfiner == null)
        {
            previousCameraBoundary = confiner.BoundingShape2D;
            StorePreviousCameraOrthographicSize(camera);
        }

        activePeekConfiner = confiner;
        activePeekCamera = camera;
        activePeekBoundary = peekBoundary;
        confiner.BoundingShape2D = peekBoundary;
        confiner.InvalidateBoundingShapeCache();
        ApplyPeekOrthographicSize(camera, shouldOverrideOrthographicSize, targetOrthographicSize);
    }

    /// <summary>
    /// 恢复进入窥视前的相机边界和正交尺寸。
    /// </summary>
    void RestorePeekCameraBoundary()
    {
        if (activePeekConfiner != null && activePeekBoundary != null && activePeekConfiner.BoundingShape2D == activePeekBoundary)
        {
            activePeekConfiner.BoundingShape2D = previousCameraBoundary;
            activePeekConfiner.InvalidateBoundingShapeCache();
        }

        RestorePreviousCameraOrthographicSize();

        activePeekConfiner = null;
        activePeekCamera = null;
        activePeekBoundary = null;
        previousCameraBoundary = null;
        hasPreviousCameraOrthographicSize = false;
    }

    /// <summary>
    /// 记录进入窥视前的正交尺寸，方便退出窥视时恢复。
    /// </summary>
    void StorePreviousCameraOrthographicSize(CinemachineCamera camera)
    {
        if (camera == null)
            return;

        previousCameraOrthographicSize = camera.Lens.OrthographicSize;
        hasPreviousCameraOrthographicSize = true;
    }

    /// <summary>
    /// 按窥视框配置应用相机正交尺寸。
    /// </summary>
    void ApplyPeekOrthographicSize(CinemachineCamera camera, bool shouldOverrideOrthographicSize, float targetOrthographicSize)
    {
        if (!shouldOverrideOrthographicSize || camera == null)
            return;

        LensSettings lens = camera.Lens;
        float targetSize = Mathf.Max(0.01f, targetOrthographicSize);

        if (Mathf.Approximately(lens.OrthographicSize, targetSize))
            return;

        lens.OrthographicSize = targetSize;
        camera.Lens = lens;
    }

    /// <summary>
    /// 把相机正交尺寸恢复为进入窥视前的值。
    /// </summary>
    void RestorePreviousCameraOrthographicSize()
    {
        if (!hasPreviousCameraOrthographicSize || activePeekCamera == null)
            return;

        LensSettings lens = activePeekCamera.Lens;
        lens.OrthographicSize = previousCameraOrthographicSize;
        activePeekCamera.Lens = lens;
    }

    /// <summary>
    /// 获取当前需要被调整正交尺寸的 CinemachineCamera。
    /// </summary>
    CinemachineCamera ResolveTargetCinemachineCamera(CinemachineConfiner2D confiner)
    {
        if (confiner != null)
        {
            CinemachineCamera confinerCamera = confiner.GetComponent<CinemachineCamera>();
            if (confinerCamera != null)
                return confinerCamera;
        }

        CinemachineBrain brain = ResolveTargetBrain();
        if (brain == null || brain.ActiveVirtualCamera == null)
            return null;

        if (brain.ActiveVirtualCamera is not Component activeCameraComponent)
            return null;

        return activeCameraComponent.GetComponent<CinemachineCamera>();
    }

    /// <summary>
    /// 获取需要切换窥视边界的 CinemachineConfiner2D。
    /// </summary>
    CinemachineConfiner2D ResolveTargetConfiner()
    {
        if (useActiveCameraConfiner)
        {
            CinemachineConfiner2D activeConfiner = GetActiveCameraConfiner();
            if (activeConfiner != null)
                return activeConfiner;
        }

        if (targetConfiner != null)
            return targetConfiner;

        targetConfiner = FindFirstObjectByType<CinemachineConfiner2D>();
        return targetConfiner;
    }

    /// <summary>
    /// 从当前激活的 Cinemachine 相机上查找 Confiner2D。
    /// </summary>
    CinemachineConfiner2D GetActiveCameraConfiner()
    {
        CinemachineBrain brain = ResolveTargetBrain();
        if (brain == null || brain.ActiveVirtualCamera == null)
            return null;

        if (brain.ActiveVirtualCamera is not Component activeCameraComponent)
            return null;

        return activeCameraComponent.GetComponent<CinemachineConfiner2D>();
    }

    /// <summary>
    /// 获取当前控制主相机的 CinemachineBrain。
    /// </summary>
    CinemachineBrain ResolveTargetBrain()
    {
        if (targetBrain != null)
            return targetBrain;

        Camera mainCamera = Camera.main;
        if (mainCamera != null)
            targetBrain = mainCamera.GetComponent<CinemachineBrain>();

        if (targetBrain == null)
            targetBrain = FindFirstObjectByType<CinemachineBrain>();

        return targetBrain;
    }

    /// <summary>
    /// 输出一次窥视配置缺失提示，避免每帧刷日志。
    /// </summary>
    void LogMissingPeekWarning(string message)
    {
        if (!logMissingPeekWarning || missingPeekWarningLogged)
            return;

        missingPeekWarningLogged = true;
        Debug.LogWarning($"{nameof(Door2D)} {message}", this);
    }

    #endregion

    #region 碰撞与遮挡

    /// <summary>
    /// 缓存门需要的碰撞体、动画器和图层。
    /// </summary>
    void CacheComponents()
    {
        if (solidCollider == null || interactionTrigger == null)
        {
            Collider2D[] colliders = GetComponentsInChildren<Collider2D>(true);

            for (int i = 0; i < colliders.Length; i++)
            {
                Collider2D collider = colliders[i];
                if (collider == null)
                    continue;

                if (solidCollider == null && !collider.isTrigger)
                    solidCollider = collider;

                if (interactionTrigger == null && collider.isTrigger && !IsPeekBoundaryCollider(collider))
                    interactionTrigger = collider;
            }
        }

        if (interactionTrigger == null)
        {
            Collider2D ownCollider = GetComponent<Collider2D>();
            if (ownCollider != null && ownCollider != solidCollider && ownCollider.isTrigger)
                interactionTrigger = ownCollider;
        }

        if (doorAnimator == null)
            doorAnimator = GetComponentInChildren<Animator>();

        CachePeekBoundaries();

        if (solidCollider != null && originalSolidLayer < 0)
            originalSolidLayer = solidCollider.gameObject.layer;

        closedDoorLayer = LayerMask.NameToLayer(closedDoorLayerName);
    }

    /// <summary>
    /// 给子物体上的交互触发器补充事件转发组件。
    /// </summary>
    void EnsureInteractionForwarder()
    {
        if (interactionTrigger == null || interactionTrigger.gameObject == gameObject)
            return;

        DoorInteractionTrigger2D forwarder = interactionTrigger.GetComponent<DoorInteractionTrigger2D>();
        if (forwarder == null)
            forwarder = interactionTrigger.gameObject.AddComponent<DoorInteractionTrigger2D>();

        forwarder.Initialize(this);
    }

    /// <summary>
    /// 确保交互范围和实体阻挡使用正确的触发器设置。
    /// </summary>
    void ApplyColliderSettings()
    {
        if (interactionTrigger != null)
            interactionTrigger.isTrigger = true;

        if (solidCollider != null)
            solidCollider.isTrigger = false;

        if (forcePeekBoundariesTrigger)
        {
            if (leftPeekBoundary != null)
                leftPeekBoundary.isTrigger = true;

            if (rightPeekBoundary != null)
                rightPeekBoundary.isTrigger = true;
        }
    }

    /// <summary>
    /// 根据门开关状态启用或禁用实体阻挡。
    /// </summary>
    void ApplySolidColliderState()
    {
        if (solidCollider == null)
            return;

        if (forceClosedDoorToWallLayer && closedDoorLayer >= 0)
            solidCollider.gameObject.layer = isOpen && originalSolidLayer >= 0 ? originalSolidLayer : closedDoorLayer;

        solidCollider.enabled = !isOpen;
    }

    #endregion

    #region 碰撞体分类

    /// <summary>
    /// 判断碰撞体是否为门的窥视相机边界。
    /// </summary>
    bool IsPeekBoundaryCollider(Collider2D collider)
    {
        if (collider == null)
            return false;

        return collider == leftPeekBoundary
            || collider == rightPeekBoundary
            || collider.gameObject.name.Contains("Peek");
    }

    #endregion

    #region 交互输入与提示

    /// <summary>
    /// 创建门交互使用的输入动作。
    /// </summary>
    void CreateInputAction()
    {
        if (interactAction != null)
            return;

        interactAction = new InputAction("DoorInteract", InputActionType.Button);
        interactAction.AddBinding(string.IsNullOrWhiteSpace(interactBinding) ? "<Keyboard>/e" : interactBinding);
    }

    /// <summary>
    /// 控制门交互提示的显示状态。
    /// </summary>
    void SetPromptVisible(bool shouldShow)
    {
        if (interactionPrompt != null)
            interactionPrompt.SetActive(shouldShow);
    }

    #endregion

    #region 表现状态

    /// <summary>
    /// 根据门状态切换外部配置好的表现组件。
    /// </summary>
    void ApplyVisualState()
    {
        if (closedVisual != null)
            closedVisual.SetActive(!isOpen);

        if (openVisual != null)
            openVisual.SetActive(isOpen);

        if (doorAnimator != null && !string.IsNullOrEmpty(isOpenAnimatorParameter))
            doorAnimator.SetBool(isOpenAnimatorParameter, isOpen);
    }

    #endregion

    #region 窥视边界配置

    /// <summary>
    /// 按子物体名称自动查找左右窥视 PolygonCollider2D。
    /// </summary>
    void CachePeekBoundaries()
    {
        if (leftPeekBoundary != null && rightPeekBoundary != null)
            return;

        PolygonCollider2D[] polygonColliders = GetComponentsInChildren<PolygonCollider2D>(true);

        for (int i = 0; i < polygonColliders.Length; i++)
        {
            PolygonCollider2D polygonCollider = polygonColliders[i];
            string objectName = polygonCollider.gameObject.name;

            if (leftPeekBoundary == null && objectName.Contains("Left"))
                leftPeekBoundary = polygonCollider;

            if (rightPeekBoundary == null && objectName.Contains("Right"))
                rightPeekBoundary = polygonCollider;
        }
    }

    #endregion
}

/// <summary>
/// 把子物体交互触发器收到的玩家进出事件转发给门控制器。
/// </summary>
sealed class DoorInteractionTrigger2D : MonoBehaviour
{
    #region 参数

    [SerializeField] Door2D owner;

    #endregion

    #region 初始化

    /// <summary>
    /// 设置接收触发器事件的门控制器。
    /// </summary>
    public void Initialize(Door2D door)
    {
        owner = door;
    }

    #endregion

    #region 触发器转发

    /// <summary>
    /// 转发玩家进入交互范围事件。
    /// </summary>
    void OnTriggerEnter2D(Collider2D other)
    {
        if (owner != null)
            owner.HandlePlayerEnter(other);
    }

    /// <summary>
    /// 转发玩家离开交互范围事件。
    /// </summary>
    void OnTriggerExit2D(Collider2D other)
    {
        if (owner != null)
            owner.HandlePlayerExit(other);
    }

    #endregion
}
