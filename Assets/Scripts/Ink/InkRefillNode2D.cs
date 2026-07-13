using UnityEngine;

/// <summary>
/// 控制补墨节点的启用状态，并处理武器补墨和墨水粒子激活。
/// </summary>
[RequireComponent(typeof(BoxCollider2D))]
public sealed class InkRefillNode2D : MonoBehaviour
{
    #region 参数

    [SerializeField] bool startsActive = true;
    [SerializeField] Vector2 nodeSize = new Vector2(0.6f, 0.6f);
    [SerializeField] float refillCooldown = 0.15f;
    [SerializeField] SpriteRenderer nodeRenderer;
    [SerializeField] SpriteRenderer outlineRenderer;
    [SerializeField] Color activeColor = Color.black;
    [SerializeField] Color inactiveColor = Color.white;
    [SerializeField] Color outlineColor = Color.white;

    #endregion

    #region 运行时状态

    BoxCollider2D triggerCollider;
    bool isActive;
    float nextRefillTime;

    #endregion

    #region Unity 生命周期

    /// <summary>
    /// 初始化节点组件和启动状态。
    /// </summary>
    void Awake()
    {
        EnsureSetup();
        SetActiveState(startsActive);
    }

    /// <summary>
    /// 重置时自动补齐节点基础组件引用。
    /// </summary>
    void Reset()
    {
        EnsureSetup();
    }

    /// <summary>
    /// 在编辑器中限制参数范围，并同步预览显示。
    /// </summary>
    void OnValidate()
    {
        nodeSize = new Vector2(Mathf.Max(0.05f, nodeSize.x), Mathf.Max(0.05f, nodeSize.y));
        refillCooldown = Mathf.Max(0f, refillCooldown);
        EnsureSetup();
        ApplyVisual(startsActive);
    }

    #endregion

    #region 交互

    /// <summary>
    /// 在节点已启动时为玩家补满墨槽。
    /// </summary>
    public void TryRefill(PlayerController2D player)
    {
        if (!isActive || player == null || Time.time < nextRefillTime)
            return;

        nextRefillTime = Time.time + refillCooldown;
        player.RefillInk();
    }

    /// <summary>
    /// 被墨水粒子命中时尝试启动节点。
    /// </summary>
    public bool ActivateByInkParticle()
    {
        if (isActive)
            return false;

        SetActiveState(true);
        return true;
    }

    /// <summary>
    /// 设置节点是否处于已启动状态。
    /// </summary>
    void SetActiveState(bool value)
    {
        isActive = value;
        ApplyVisual(isActive);
    }

    #endregion

    #region 组件和显示

    /// <summary>
    /// 自动缓存节点所需的碰撞体和渲染组件。
    /// </summary>
    void EnsureSetup()
    {
        triggerCollider = GetComponent<BoxCollider2D>();
        if (triggerCollider != null)
        {
            triggerCollider.isTrigger = true;
            triggerCollider.size = nodeSize;
            triggerCollider.offset = Vector2.zero;
        }

        if (nodeRenderer == null)
            nodeRenderer = transform.Find("Sprite")?.GetComponent<SpriteRenderer>() ?? GetComponentInChildren<SpriteRenderer>();

        if (outlineRenderer == null)
            outlineRenderer = transform.Find("Outline")?.GetComponent<SpriteRenderer>();
    }

    /// <summary>
    /// 根据节点状态刷新主体和描边颜色。
    /// </summary>
    void ApplyVisual(bool active)
    {
        if (nodeRenderer != null)
            nodeRenderer.color = active ? activeColor : inactiveColor;

        if (outlineRenderer != null)
            outlineRenderer.color = outlineColor;
    }

    #endregion
}
