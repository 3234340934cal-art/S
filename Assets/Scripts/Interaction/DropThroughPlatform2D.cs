using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 允许玩家从单向平台上主动下落，并在短暂忽略碰撞后自动恢复。
/// </summary>
[RequireComponent(typeof(Collider2D))]
public sealed class DropThroughPlatform2D : MonoBehaviour
{
    #region 参数

    [Header("Drop Through")]
    [SerializeField] Collider2D platformCollider;
    [SerializeField] float ignoreDuration = 0.35f;

    #endregion

    #region 运行时状态

    readonly Dictionary<Collider2D, Coroutine> ignoreRoutines = new Dictionary<Collider2D, Coroutine>();

    #endregion

    #region Unity 生命周期

    /// <summary>
    /// 自动缓存平台碰撞体。
    /// </summary>
    void Reset()
    {
        CacheComponents();
    }

    /// <summary>
    /// 初始化平台碰撞体引用。
    /// </summary>
    void Awake()
    {
        CacheComponents();
    }

    /// <summary>
    /// 在编辑器中限制忽略碰撞时间。
    /// </summary>
    void OnValidate()
    {
        ignoreDuration = Mathf.Max(0.05f, ignoreDuration);
        CacheComponents();
    }

    /// <summary>
    /// 禁用平台时恢复所有临时忽略的碰撞。
    /// </summary>
    void OnDisable()
    {
        foreach (Collider2D playerCollider in ignoreRoutines.Keys)
        {
            if (playerCollider != null && platformCollider != null)
                Physics2D.IgnoreCollision(playerCollider, platformCollider, false);
        }

        ignoreRoutines.Clear();
    }

    #endregion

    #region 下落控制

    /// <summary>
    /// 让指定玩家碰撞体短暂穿过当前平台。
    /// </summary>
    public bool TryDropThrough(Collider2D playerCollider)
    {
        if (playerCollider == null || platformCollider == null)
            return false;

        if (ignoreRoutines.TryGetValue(playerCollider, out Coroutine runningRoutine))
            StopCoroutine(runningRoutine);

        ignoreRoutines[playerCollider] = StartCoroutine(IgnoreCollisionRoutine(playerCollider));
        return true;
    }

    /// <summary>
    /// 临时忽略玩家与平台的碰撞，并在持续时间结束后恢复。
    /// </summary>
    IEnumerator IgnoreCollisionRoutine(Collider2D playerCollider)
    {
        Physics2D.IgnoreCollision(playerCollider, platformCollider, true);

        yield return new WaitForSeconds(ignoreDuration);

        if (playerCollider != null && platformCollider != null)
            Physics2D.IgnoreCollision(playerCollider, platformCollider, false);

        ignoreRoutines.Remove(playerCollider);
    }

    #endregion

    #region 组件缓存

    /// <summary>
    /// 缓存当前平台使用的 Collider2D。
    /// </summary>
    void CacheComponents()
    {
        if (platformCollider == null)
            platformCollider = GetComponent<Collider2D>();
    }

    #endregion
}
