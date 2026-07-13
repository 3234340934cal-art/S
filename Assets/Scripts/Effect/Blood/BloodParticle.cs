﻿using UnityEngine;

/// <summary>
/// 控制飞行墨水粒子的动画、移动、碰撞落点和补墨节点激活。
/// </summary>
public class BloodParticle : MonoBehaviour
{
    #region 参数

    public Sprite[] sprites;
    public Color startColor;
    public Color endColor;

    public Vector2 velocity;
    public float existTime = 0.75f;

    #endregion

    #region 运行时状态

    SpriteRenderer spriteRenderer;
    float t = 0;
    readonly RaycastHit2D[] inkNodeHits = new RaycastHit2D[4];

    #endregion

    #region Unity 生命周期

    /// <summary>
    /// 缓存粒子渲染组件。
    /// </summary>
    void Start()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
    }

    /// <summary>
    /// 每帧更新粒子动画、移动、碰撞和生命周期。
    /// </summary>
    void Update()
    {
        t += Time.deltaTime;

        int spriteIndex = Mathf.Clamp((int)(t * sprites.Length / existTime), 0, sprites.Length - 1);
        spriteRenderer.sprite = sprites[spriteIndex];

        Color color = Color.Lerp(startColor, endColor, Mathf.Clamp01(t / existTime));
        spriteRenderer.color = color;

        velocity -= new Vector2(0, 20 * Time.deltaTime);
        float angle = Mathf.Atan2(velocity.y, velocity.x);
        transform.rotation = Quaternion.Euler(0, 0, angle * 180 / Mathf.PI);
        Vector3 movement = (Vector3)velocity * Time.deltaTime;

        if (TryActivateInkRefillNode(movement))
        {
            Destroy(gameObject);
            return;
        }

        transform.position += movement;

        RaycastHit2D raycastHit = Physics2D.Raycast(transform.position, velocity.normalized, velocity.magnitude * (1.5f * Time.deltaTime),
            LayerMask.GetMask("Ground", "Wall", "Platform"));
        if (raycastHit)
        {
            BloodParticleGenerator.Instance.GenerateBloodOnWall(raycastHit.point, raycastHit.normal);
            Destroy(gameObject);
        }

        if (t >= existTime + 0.2f)
        {
            Destroy(gameObject);
        }
    }

    #endregion

    #region 补墨节点交互

    /// <summary>
    /// 检测飞行路径上是否命中未启动的补墨节点。
    /// </summary>
    bool TryActivateInkRefillNode(Vector3 movement)
    {
        float distance = movement.magnitude;
        if (distance <= 0f)
            return false;

        ContactFilter2D filter = new ContactFilter2D();
        filter.useTriggers = true;

        int hitCount = Physics2D.Raycast(transform.position, movement.normalized, filter, inkNodeHits, distance);
        for (int i = 0; i < hitCount; i++)
        {
            InkRefillNode2D node = inkNodeHits[i].collider.GetComponentInParent<InkRefillNode2D>();
            if (node == null)
                continue;

            if (node.ActivateByInkParticle())
                return true;
        }

        return false;
    }

    #endregion
}
