using UnityEngine;

/// <summary>
/// 管理存档点激活状态，并在玩家经过时更新玩家重生位置。
/// </summary>
[RequireComponent(typeof(Collider2D))]
public sealed class Checkpoint2D : MonoBehaviour
{
    #region 参数

    [Header("State")]
    [SerializeField] bool startsActive;

    [Header("References")]
    [SerializeField] Transform respawnPoint;
    [SerializeField] GameObject inactiveVisual;
    [SerializeField] GameObject activeVisual;

    #endregion

    #region 运行时状态

    Collider2D triggerCollider;
    bool isActive;

    #endregion

    #region Unity 生命周期

    /// <summary>
    /// 自动配置存档点默认组件。
    /// </summary>
    void Reset()
    {
        CacheComponents();
        ConfigureTrigger();
    }

    /// <summary>
    /// 初始化存档点状态。
    /// </summary>
    void Awake()
    {
        CacheComponents();
        ConfigureTrigger();
        SetActiveState(startsActive);
    }

    /// <summary>
    /// 在编辑器中保持触发器配置。
    /// </summary>
    void OnValidate()
    {
        CacheComponents();
        ConfigureTrigger();

        if (!Application.isPlaying)
            SetVisualState(startsActive);
    }

    /// <summary>
    /// 玩家经过存档点时激活并记录重生点。
    /// </summary>
    void OnTriggerEnter2D(Collider2D other)
    {
        PlayerController2D player = other != null ? other.GetComponentInParent<PlayerController2D>() : null;
        if (player == null)
            return;

        Activate(player);
    }

    #endregion

    #region 激活

    /// <summary>
    /// 激活该存档点，并把玩家重生位置设置到这里。
    /// </summary>
    void Activate(PlayerController2D player)
    {
        player.SetRespawnPoint(GetRespawnPosition());
        SetActiveState(true);
    }

    /// <summary>
    /// 切换存档点激活状态。
    /// </summary>
    void SetActiveState(bool shouldActivate)
    {
        isActive = shouldActivate;
        SetVisualState(isActive);
    }

    /// <summary>
    /// 根据激活状态切换存档点表现。
    /// </summary>
    void SetVisualState(bool shouldShowActive)
    {
        if (inactiveVisual != null)
            inactiveVisual.SetActive(!shouldShowActive);

        if (activeVisual != null)
            activeVisual.SetActive(shouldShowActive);
    }

    /// <summary>
    /// 获取玩家死亡后应该回到的位置。
    /// </summary>
    Vector3 GetRespawnPosition()
    {
        return respawnPoint != null ? respawnPoint.position : transform.position;
    }

    #endregion

    #region 组件缓存

    /// <summary>
    /// 缓存存档点触发器。
    /// </summary>
    void CacheComponents()
    {
        if (triggerCollider == null)
            triggerCollider = GetComponent<Collider2D>();
    }

    /// <summary>
    /// 确保存档点碰撞器为 Trigger。
    /// </summary>
    void ConfigureTrigger()
    {
        if (triggerCollider != null)
            triggerCollider.isTrigger = true;
    }

    #endregion
}
