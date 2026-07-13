using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;

/// <summary>
/// 管理相机区域触发器，并在重叠区域中延迟切换 Cinemachine Confiner2D 边界。
/// </summary>
[RequireComponent(typeof(PolygonCollider2D))]
public sealed class CameraZoneManager : MonoBehaviour
{
    #region 全局区域状态

    static readonly List<CameraZoneManager> occupiedZones = new();
    static CameraZoneManager activeZone;
    static CinemachineConfiner2D lastAppliedConfiner;
    static Collider2D lastAppliedZoneBoundary;

    #endregion

    #region 参数

    [Header("Cinemachine")]
    [SerializeField] CinemachineConfiner2D targetConfiner;
    [SerializeField] CinemachineBrain targetBrain;
    [SerializeField] bool useActiveCameraConfiner = true;

    [Header("Zone")]
    [SerializeField] bool forceTrigger = true;
    [SerializeField] bool logMissingConfinerWarning = true;

    [Header("Camera Size")]
    [SerializeField] bool overrideOrthographicSize;
    [SerializeField, Min(0.01f)] float orthographicSize = 7f;

    #endregion

    #region 组件缓存

    PolygonCollider2D zoneCollider;
    readonly HashSet<Collider2D> playerCollidersInside = new();

    #endregion

    #region Unity 生命周期

    /// <summary>
    /// 进入新场景前清理静态区域状态，避免关闭 Domain Reload 时残留旧引用。
    /// </summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void ResetStaticState()
    {
        occupiedZones.Clear();
        activeZone = null;
        lastAppliedConfiner = null;
        lastAppliedZoneBoundary = null;
    }

    /// <summary>
    /// 自动补齐相机区域需要的组件引用。
    /// </summary>
    void Reset()
    {
        CacheComponents();
        ApplyColliderSettings();
    }

    /// <summary>
    /// 初始化组件缓存和触发器设置。
    /// </summary>
    void Awake()
    {
        CacheComponents();
        ApplyColliderSettings();
    }

    /// <summary>
    /// 在编辑器中保持 PolygonCollider2D 为触发器。
    /// </summary>
    void OnValidate()
    {
        CacheComponents();
        ApplyColliderSettings();
    }

    /// <summary>
    /// 区域禁用时移除自己的占用状态，避免继续阻止其他区域接管相机边界。
    /// </summary>
    void OnDisable()
    {
        ClearZonePresence();
    }

    #endregion

    #region 触发检测

    /// <summary>
    /// 玩家进入区域时记录候选区域，只有没有当前区域时才立即接管。
    /// </summary>
    void OnTriggerEnter2D(Collider2D other)
    {
        RegisterPlayerCollider(other);
    }

    /// <summary>
    /// 玩家停留在区域内时补登状态，用于处理脚本启用时玩家已经在触发器内的情况。
    /// </summary>
    void OnTriggerStay2D(Collider2D other)
    {
        RegisterPlayerCollider(other);
    }

    /// <summary>
    /// 玩家完全离开当前锁定区域后，再从仍然包含玩家的区域中选择下一个边界。
    /// </summary>
    void OnTriggerExit2D(Collider2D other)
    {
        UnregisterPlayerCollider(other);
    }

    /// <summary>
    /// 当前区域等待外部临时边界恢复时，持续尝试补应用边界。
    /// </summary>
    void LateUpdate()
    {
        if (activeZone == this && IsPlayerInside)
            TryApplyCurrentZoneAsConfiner();
    }

    /// <summary>
    /// 登记进入区域的玩家碰撞体。
    /// </summary>
    void RegisterPlayerCollider(Collider2D other)
    {
        if (!IsPlayer(other))
            return;

        bool wasInside = IsPlayerInside;
        playerCollidersInside.Add(other);

        if (wasInside)
            return;

        RegisterOccupiedZone(this);

        if (!IsActiveZoneValid())
            ActivateZone(this);
    }

    /// <summary>
    /// 注销离开区域的玩家碰撞体。
    /// </summary>
    void UnregisterPlayerCollider(Collider2D other)
    {
        if (!IsPlayer(other))
            return;

        if (!playerCollidersInside.Remove(other) || IsPlayerInside)
            return;

        UnregisterOccupiedZone(this);

        if (activeZone != this)
            return;

        activeZone = null;
        ActivateBestOccupiedZone();
    }

    /// <summary>
    /// 判断进入触发器的对象是否为玩家。
    /// </summary>
    bool IsPlayer(Collider2D other)
    {
        return other != null && other.GetComponentInParent<PlayerController2D>() != null;
    }

    /// <summary>
    /// 判断玩家是否仍有任意碰撞体停留在本区域内。
    /// </summary>
    bool IsPlayerInside => playerCollidersInside.Count > 0;

    #endregion

    #region 相机边界切换

    /// <summary>
    /// 把当前区域的 PolygonCollider2D 强制应用为 CinemachineConfiner2D 的边界。
    /// </summary>
    public void ApplyCurrentZoneAsConfiner()
    {
        CacheComponents();

        if (zoneCollider == null)
            return;

        CinemachineConfiner2D confiner = ResolveTargetConfiner();
        if (confiner == null)
        {
            LogMissingConfinerWarning();
            return;
        }

        activeZone = this;
        ApplyZoneToConfiner(confiner);
    }

    /// <summary>
    /// 在没有外部临时边界覆盖时，把当前区域应用为相机边界。
    /// </summary>
    bool TryApplyCurrentZoneAsConfiner()
    {
        CacheComponents();

        if (zoneCollider == null)
            return false;

        CinemachineConfiner2D confiner = ResolveTargetConfiner();
        if (confiner == null)
        {
            LogMissingConfinerWarning();
            return false;
        }

        if (IsConfinerTemporarilyOverridden(confiner))
            return false;

        ApplyZoneToConfiner(confiner);
        return true;
    }

    /// <summary>
    /// 把当前区域写入指定 Confiner，并刷新 Cinemachine 边界缓存。
    /// </summary>
    void ApplyZoneToConfiner(CinemachineConfiner2D confiner)
    {
        if (confiner.BoundingShape2D == zoneCollider)
        {
            ApplyOrthographicSize(confiner);
            lastAppliedConfiner = confiner;
            lastAppliedZoneBoundary = zoneCollider;
            return;
        }

        confiner.BoundingShape2D = zoneCollider;
        confiner.InvalidateBoundingShapeCache();
        ApplyOrthographicSize(confiner);

        lastAppliedConfiner = confiner;
        lastAppliedZoneBoundary = zoneCollider;
    }

    /// <summary>
    /// 按区域配置同步当前 Cinemachine 相机的正交尺寸。
    /// </summary>
    void ApplyOrthographicSize(CinemachineConfiner2D confiner)
    {
        if (!overrideOrthographicSize)
            return;

        CinemachineCamera camera = ResolveTargetCinemachineCamera(confiner);
        if (camera == null)
            return;

        LensSettings lens = camera.Lens;
        float targetSize = Mathf.Max(0.01f, orthographicSize);

        if (Mathf.Approximately(lens.OrthographicSize, targetSize))
            return;

        lens.OrthographicSize = targetSize;
        camera.Lens = lens;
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
    /// 判断 Confiner 是否正被门窥视等临时逻辑占用。
    /// </summary>
    bool IsConfinerTemporarilyOverridden(CinemachineConfiner2D confiner)
    {
        if (confiner == null || lastAppliedConfiner != confiner || lastAppliedZoneBoundary == null)
            return false;

        Collider2D currentBoundary = confiner.BoundingShape2D;
        return currentBoundary != null && currentBoundary != zoneCollider && currentBoundary != lastAppliedZoneBoundary;
    }

    /// <summary>
    /// 获取需要切换边界的 CinemachineConfiner2D。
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
    /// 从当前 CinemachineBrain 激活的虚拟相机上查找 Confiner2D。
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
    /// 获取场景中控制当前相机的 CinemachineBrain。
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

    #endregion

    #region 区域选择

    /// <summary>
    /// 把区域登记为玩家当前所在的候选区域。
    /// </summary>
    static void RegisterOccupiedZone(CameraZoneManager zone)
    {
        if (zone == null)
            return;

        occupiedZones.Remove(zone);
        occupiedZones.Add(zone);
    }

    /// <summary>
    /// 移除玩家已经离开的候选区域。
    /// </summary>
    static void UnregisterOccupiedZone(CameraZoneManager zone)
    {
        if (zone == null)
            return;

        occupiedZones.Remove(zone);
    }

    /// <summary>
    /// 设置新的逻辑激活区域，并在允许时立即应用相机边界。
    /// </summary>
    static void ActivateZone(CameraZoneManager zone)
    {
        if (zone == null)
            return;

        activeZone = zone;
        zone.TryApplyCurrentZoneAsConfiner();
    }

    /// <summary>
    /// 从仍然包含玩家的候选区域中选择最新进入的区域接管相机边界。
    /// </summary>
    static void ActivateBestOccupiedZone()
    {
        CameraZoneManager nextZone = FindBestOccupiedZone();
        if (nextZone != null)
            ActivateZone(nextZone);
    }

    /// <summary>
    /// 查找最新进入且仍有效的候选区域。
    /// </summary>
    static CameraZoneManager FindBestOccupiedZone()
    {
        for (int i = occupiedZones.Count - 1; i >= 0; i--)
        {
            CameraZoneManager zone = occupiedZones[i];
            if (zone != null && zone.isActiveAndEnabled && zone.IsPlayerInside)
                return zone;

            occupiedZones.RemoveAt(i);
        }

        return null;
    }

    /// <summary>
    /// 判断当前锁定的区域是否仍然有效。
    /// </summary>
    static bool IsActiveZoneValid()
    {
        return activeZone != null && activeZone.isActiveAndEnabled && activeZone.IsPlayerInside;
    }

    /// <summary>
    /// 清理本区域的玩家停留记录，并在必要时让其他候选区域接管。
    /// </summary>
    void ClearZonePresence()
    {
        bool wasInside = IsPlayerInside;
        playerCollidersInside.Clear();

        if (!wasInside)
            return;

        UnregisterOccupiedZone(this);

        if (activeZone != this)
            return;

        activeZone = null;
        ActivateBestOccupiedZone();
    }

    /// <summary>
    /// 输出缺少 Confiner 时的警告。
    /// </summary>
    void LogMissingConfinerWarning()
    {
        if (logMissingConfinerWarning)
            Debug.LogWarning($"{nameof(CameraZoneManager)} 找不到可用的 CinemachineConfiner2D。", this);
    }

    #endregion

    #region 组件配置

    /// <summary>
    /// 缓存区域 PolygonCollider2D。
    /// </summary>
    void CacheComponents()
    {
        if (zoneCollider == null)
            zoneCollider = GetComponent<PolygonCollider2D>();
    }

    /// <summary>
    /// 根据配置把区域碰撞器设置为触发器。
    /// </summary>
    void ApplyColliderSettings()
    {
        if (forceTrigger && zoneCollider != null)
            zoneCollider.isTrigger = true;
    }

    #endregion
}
