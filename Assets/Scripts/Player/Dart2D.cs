using UnityEngine;

/// <summary>
/// 控制飞镖发射后的飞行，并在命中墙面、地面或飞镖可命中物时销毁。
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
public sealed class Dart2D : MonoBehaviour
{
    #region 参数

    [Header("Movement")]
    [SerializeField] Rigidbody2D rb;
    [SerializeField] float speed = 16f;
    [SerializeField] float lifeTime = 4f;

    [Header("Hit")]
    [SerializeField] LayerMask hitMask;

    #endregion

    #region 运行时状态

    Vector2 flyDirection = Vector2.right;
    Vector3 previousPosition;
    readonly RaycastHit2D[] hittableHits = new RaycastHit2D[8];
    bool hasHit;

    #endregion

    #region Unity 生命周期

    /// <summary>
    /// 自动缓存飞镖刚体并设置默认碰撞层。
    /// </summary>
    void Reset()
    {
        CacheComponents();
        ApplyDefaultHitMaskIfNeeded();
    }

    /// <summary>
    /// 初始化飞镖缓存。
    /// </summary>
    void Awake()
    {
        CacheComponents();
        ApplyDefaultHitMaskIfNeeded();
        previousPosition = transform.position;
    }

    /// <summary>
    /// 按存活时间自动销毁飞镖。
    /// </summary>
    void Update()
    {
        lifeTime -= Time.deltaTime;

        if (lifeTime <= 0f)
            Destroy(gameObject);
    }

    /// <summary>
    /// 用射线补充检测高速飞镖的命中，避免穿过薄墙。
    /// </summary>
    void FixedUpdate()
    {
        if (hasHit)
            return;

        Vector3 currentPosition = transform.position;
        Vector2 movement = currentPosition - previousPosition;

        if (movement.sqrMagnitude > 0f)
        {
            if (TryHitDartHittableAlongPath(previousPosition, movement))
                return;

            RaycastHit2D hit = Physics2D.Raycast(previousPosition, movement.normalized, movement.magnitude, hitMask);
            if (hit.collider != null)
            {
                DestroyDart();
                return;
            }
        }

        previousPosition = currentPosition;
    }

    /// <summary>
    /// 碰到可命中的触发器时销毁飞镖。
    /// </summary>
    void OnTriggerEnter2D(Collider2D other)
    {
        if (hasHit)
            return;

        if (TryHitDartHittable(other, transform.position))
            return;

        if (IsInHitMask(other.gameObject.layer))
        {
            int facingDirection= rb.linearVelocity.x > 0 ? 1 : -1;
            for (int i = 0; i < 1; i++)
            {
                BloodParticleGenerator.Instance.GenerateBloodOnBackground(transform.position, facingDirection);
            }

            for (int j = 0; j < 10; j++)
            {
                BloodParticleGenerator.Instance.GenerateBloodParticle(
                transform.position + new Vector3(0f, 0f, -1f),
                new Vector2(Random.Range(0f, 7.5f), Random.Range(1f, 5f)),
                facingDirection);
            }
            DestroyDart();
        }
    }

    /// <summary>
    /// 碰到可命中的实体碰撞时销毁飞镖。
    /// </summary>
    void OnCollisionEnter2D(Collision2D collision)
    {
        if (hasHit)
            return;

        if (IsInHitMask(collision.gameObject.layer))
            DestroyDart();
    }

    #endregion

    #region 发射

    /// <summary>
    /// 按指定方向发射飞镖。
    /// </summary>
    public void Launch(Vector2 direction)
    {
        if (direction.sqrMagnitude <= 0f)
            direction = Vector2.right;

        flyDirection = direction.normalized;
        previousPosition = transform.position;
        transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(flyDirection.y, flyDirection.x) * Mathf.Rad2Deg);

        if (rb != null)
            rb.linearVelocity = flyDirection * speed;
    }

    #endregion

    #region 命中判断

    /// <summary>
    /// 沿飞行路径检测可被飞镖命中的触发器，避免高速飞镖穿透机关。
    /// </summary>
    bool TryHitDartHittableAlongPath(Vector3 startPosition, Vector2 movement)
    {
        ContactFilter2D filter = new ContactFilter2D();
        filter.useTriggers = true;
        filter.useLayerMask = false;

        int hitCount = Physics2D.Raycast(startPosition, movement.normalized, filter, hittableHits, movement.magnitude);

        for (int i = 0; i < hitCount; i++)
        {
            Collider2D hitCollider = hittableHits[i].collider;
            if (hitCollider == null)
                continue;

            if (hitCollider.transform.IsChildOf(transform))
                continue;

            if (TryHitDartHittable(hitCollider, hittableHits[i].point))
                return true;
        }

        return false;
    }

    /// <summary>
    /// 尝试触发飞镖可命中对象，并在命中后销毁飞镖。
    /// </summary>
    bool TryHitDartHittable(Collider2D hitCollider, Vector2 hitPoint)
    {
        IDartHittable2D hittable = FindDartHittable(hitCollider);
        if (hittable == null)
            return false;

        hittable.OnHitByDart(this, hitPoint);
        DestroyDart();
        return true;
    }

    /// <summary>
    /// 从碰撞体及其父级中查找飞镖可命中对象。
    /// </summary>
    IDartHittable2D FindDartHittable(Collider2D hitCollider)
    {
        MonoBehaviour[] behaviours = hitCollider.GetComponentsInParent<MonoBehaviour>();

        for (int i = 0; i < behaviours.Length; i++)
        {
            if (behaviours[i] is IDartHittable2D hittable)
                return hittable;
        }

        return null;
    }

    /// <summary>
    /// 判断指定层级是否属于飞镖命中层。
    /// </summary>
    bool IsInHitMask(int layer)
    {
        return (hitMask.value & (1 << layer)) != 0;
    }

    /// <summary>
    /// 标记飞镖已命中并销毁自身。
    /// </summary>
    void DestroyDart()
    {
        if (hasHit)
            return;

        hasHit = true;
        Destroy(gameObject);
    }

    /// <summary>
    /// 在未配置命中层时默认命中地面和墙，不命中单向平台。
    /// </summary>
    void ApplyDefaultHitMaskIfNeeded()
    {
        if (hitMask.value == 0)
            hitMask = LayerMask.GetMask("Ground", "Wall");
    }

    #endregion

    #region 组件缓存

    /// <summary>
    /// 缓存飞镖使用的 Rigidbody2D。
    /// </summary>
    void CacheComponents()
    {
        if (rb == null)
            rb = GetComponent<Rigidbody2D>();
    }

    #endregion
}
