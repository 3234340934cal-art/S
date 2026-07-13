using System.Collections;
using UnityEngine;

/// <summary>
/// 控制玩家武器的挥动表现，并在挥动期间检测可交互目标。
/// </summary>
public sealed class PlayerWeapon2D : MonoBehaviour
{
    #region 参数

    [Header("Swing")]
    [SerializeField] float restAngle = -35f;
    [SerializeField] float swingAngle = 85f;
    [SerializeField] float swingDuration = 0.12f;

    [Header("Hit Detection")]
    [SerializeField] float hitRadius = 0.35f;

    #endregion

    #region 运行时状态

    PlayerController2D owner;
    Coroutine swingRoutine;
    readonly Collider2D[] hitResults = new Collider2D[12];

    #endregion

    #region Unity 生命周期

    /// <summary>
    /// 初始化武器默认角度。
    /// </summary>
    void Awake()
    {
        SetWeaponAngle(restAngle);
    }

    /// <summary>
    /// 在编辑器中限制可调参数的有效范围。
    /// </summary>
    void OnValidate()
    {
        swingDuration = Mathf.Max(0.01f, swingDuration);
        hitRadius = Mathf.Max(0.01f, hitRadius);
    }

    #endregion

    #region 挥动

    /// <summary>
    /// 播放一次武器挥动，并记录本次攻击所属玩家。
    /// </summary>
    public void PlaySwing(PlayerController2D attackOwner)
    {
        owner = attackOwner;

        if (swingRoutine != null)
            StopCoroutine(swingRoutine);

        swingRoutine = StartCoroutine(SwingRoutine());
    }

    /// <summary>
    /// 执行武器前挥和回收的完整动画流程。
    /// </summary>
    IEnumerator SwingRoutine()
    {
        float halfDuration = swingDuration * 0.5f;

        yield return RotateWeapon(restAngle, restAngle + swingAngle, halfDuration);
        yield return RotateWeapon(restAngle + swingAngle, restAngle, halfDuration);

        SetWeaponAngle(restAngle);
        swingRoutine = null;
    }

    /// <summary>
    /// 在指定时间内插值旋转武器，并持续检测命中。
    /// </summary>
    IEnumerator RotateWeapon(float fromAngle, float toAngle, float duration)
    {
        float timer = 0f;

        while (timer < duration)
        {
            timer += Time.deltaTime;
            float t = Mathf.Clamp01(timer / duration);
            SetWeaponAngle(Mathf.Lerp(fromAngle, toAngle, t));
            CheckWeaponHits();
            yield return null;
        }
    }

    /// <summary>
    /// 设置武器当前的本地旋转角度。
    /// </summary>
    void SetWeaponAngle(float angle)
    {
        transform.localRotation = Quaternion.Euler(0f, 0f, angle);
    }

    #endregion

    #region 命中检测

    /// <summary>
    /// 检测武器命中范围内的补墨节点。
    /// </summary>
    void CheckWeaponHits()
    {
        if (owner == null)
            return;

        ContactFilter2D filter = new ContactFilter2D();
        filter.useTriggers = true;

        int hitCount = Physics2D.OverlapCircle(transform.position, hitRadius, filter, hitResults);

        for (int i = 0; i < hitCount; i++)
        {
            Collider2D hit = hitResults[i];
            if (hit == null)
                continue;

            InkRefillNode2D refillNode = hit.GetComponentInParent<InkRefillNode2D>();
            if (refillNode != null)
                refillNode.TryRefill(owner);
        }
    }

    #endregion

    #region 编辑器辅助

    /// <summary>
    /// 在场景视图中显示武器命中范围。
    /// </summary>
    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.white;
        Gizmos.DrawWireSphere(transform.position, hitRadius);
    }

    #endregion
}
