using Unity.Cinemachine;
using UnityEngine;

/// <summary>
/// 根据当前 Cinemachine 相机边界控制房间黑色遮罩的显隐。
/// </summary>
public sealed class RoomShadow2D : MonoBehaviour
{
    #region 参数

    [Header("Room Camera Bounds")]
    [SerializeField] Collider2D roomCameraBoundary;
    [SerializeField] Collider2D[] peekCameraBoundaries;

    [Header("Shadow")]
    [SerializeField] GameObject shadowRoot;
    [SerializeField] Renderer[] shadowRenderers;
    [SerializeField] bool enableShadowWhenRoomHidden = true;

    [Header("Cinemachine")]
    [SerializeField] CinemachineConfiner2D targetConfiner;
    [SerializeField] CinemachineBrain targetBrain;
    [SerializeField] bool useActiveCameraConfiner = true;
    [SerializeField] bool roomHiddenWhenNoConfiner = true;
    [SerializeField] bool logMissingConfinerWarning = true;

    #endregion

    #region 运行时状态

    bool isShadowVisible;
    bool missingConfinerWarningLogged;

    #endregion

    #region Unity 生命周期

    /// <summary>
    /// 自动补齐房间阴影需要的引用。
    /// </summary>
    void Reset()
    {
        CacheComponents();
        RefreshShadowState(true);
    }

    /// <summary>
    /// 初始化房间遮罩显示状态。
    /// </summary>
    void Awake()
    {
        CacheComponents();
        RefreshShadowState(true);
    }

    /// <summary>
    /// 在相机和门完成本帧更新后刷新遮罩显隐。
    /// </summary>
    void LateUpdate()
    {
        RefreshShadowState(false);
    }

    /// <summary>
    /// 在编辑器中自动补齐引用。
    /// </summary>
    void OnValidate()
    {
        CacheComponents();
    }

    #endregion

    #region 遮罩刷新

    /// <summary>
    /// 根据当前相机边界判断是否需要显示房间遮罩。
    /// </summary>
    void RefreshShadowState(bool force)
    {
        bool shouldShowShadow = !IsRoomVisibleByCurrentCameraBoundary();

        if (!enableShadowWhenRoomHidden)
            shouldShowShadow = !shouldShowShadow;

        SetShadowVisible(shouldShowShadow, force);
    }

    /// <summary>
    /// 设置房间遮罩的显示状态。
    /// </summary>
    void SetShadowVisible(bool shouldShow, bool force)
    {
        if (!force && isShadowVisible == shouldShow)
            return;

        isShadowVisible = shouldShow;

        if (shadowRoot != null && shadowRoot != gameObject)
            shadowRoot.SetActive(shouldShow);

        if (shadowRenderers == null)
            return;

        for (int i = 0; i < shadowRenderers.Length; i++)
        {
            if (shadowRenderers[i] != null)
                shadowRenderers[i].enabled = shouldShow;
        }
    }

    /// <summary>
    /// 判断当前相机边界是否能看见这个房间。
    /// </summary>
    bool IsRoomVisibleByCurrentCameraBoundary()
    {
        CinemachineConfiner2D confiner = ResolveTargetConfiner();
        if (confiner == null)
        {
            LogMissingConfinerWarning();
            return !roomHiddenWhenNoConfiner;
        }

        Collider2D currentBoundary = confiner.BoundingShape2D;
        if (currentBoundary == null)
            return !roomHiddenWhenNoConfiner;

        return IsVisibleBoundary(currentBoundary);
    }

    /// <summary>
    /// 判断指定相机边界是否属于本房间或本房间的窥视范围。
    /// </summary>
    bool IsVisibleBoundary(Collider2D boundary)
    {
        if (boundary == null)
            return false;

        if (roomCameraBoundary != null && boundary == roomCameraBoundary)
            return true;

        if (peekCameraBoundaries == null)
            return false;

        for (int i = 0; i < peekCameraBoundaries.Length; i++)
        {
            if (peekCameraBoundaries[i] != null && boundary == peekCameraBoundaries[i])
                return true;
        }

        return false;
    }

    #endregion

    #region 相机边界读取

    /// <summary>
    /// 获取当前用于限制相机边界的 CinemachineConfiner2D。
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
    /// 从当前激活的 Cinemachine 相机上获取 Confiner2D。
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
    /// 只输出一次缺失 Confiner 的警告，避免每帧刷屏。
    /// </summary>
    void LogMissingConfinerWarning()
    {
        if (!logMissingConfinerWarning || missingConfinerWarningLogged)
            return;

        missingConfinerWarningLogged = true;
        Debug.LogWarning($"{nameof(RoomShadow2D)} 找不到可用的 CinemachineConfiner2D。", this);
    }

    #endregion

    #region 组件缓存

    /// <summary>
    /// 自动缓存房间边界和遮罩渲染器。
    /// </summary>
    void CacheComponents()
    {
        if (roomCameraBoundary == null)
            roomCameraBoundary = GetComponent<PolygonCollider2D>();

        if (shadowRoot == null)
        {
            Transform shadowTransform = transform.Find("Shadow") ?? transform.Find("RoomShadow");
            if (shadowTransform != null)
                shadowRoot = shadowTransform.gameObject;
        }

        if ((shadowRenderers == null || shadowRenderers.Length == 0) && shadowRoot != null)
        {
            shadowRenderers = shadowRoot.GetComponentsInChildren<Renderer>(true);
        }
    }

    #endregion
}
