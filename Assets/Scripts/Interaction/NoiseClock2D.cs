using UnityEngine;

/// <summary>
/// 可被飞镖命中的钟，命中后发出声音吸引巡逻敌人。
/// </summary>
[RequireComponent(typeof(Collider2D))]
public sealed class NoiseClock2D : MonoBehaviour, IDartHittable2D
{
    #region 参数

    [Header("Sound")]
    [SerializeField] float soundRadius = 6f;
    [SerializeField] float triggerCooldown = 0.5f;
    [SerializeField] Transform soundOrigin;
    [SerializeField] GameObject soundWavePrefab;

    #endregion

    #region 运行时状态

    Collider2D triggerCollider;
    float nextTriggerTime;

    #endregion

    #region Unity 生命周期

    /// <summary>
    /// 自动配置钟的触发器。
    /// </summary>
    void Reset()
    {
        CacheComponents();
        ConfigureTrigger();
    }

    /// <summary>
    /// 初始化钟的组件缓存。
    /// </summary>
    void Awake()
    {
        CacheComponents();
        ConfigureTrigger();
    }

    /// <summary>
    /// 在编辑器中限制声音参数范围。
    /// </summary>
    void OnValidate()
    {
        soundRadius = Mathf.Max(0f, soundRadius);
        triggerCooldown = Mathf.Max(0f, triggerCooldown);
        CacheComponents();
        ConfigureTrigger();
    }

    /// <summary>
    /// 绘制钟发出的声音范围。
    /// </summary>
    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.white;
        Gizmos.DrawWireSphere(GetSoundPosition(), soundRadius);
    }

    #endregion

    #region 飞镖命中

    /// <summary>
    /// 飞镖命中钟时发出声音。
    /// </summary>
    public void OnHitByDart(Dart2D dart, Vector2 hitPoint)
    {
        if (Time.time < nextTriggerTime)
            return;

        nextTriggerTime = Time.time + triggerCooldown;
        EmitSound();
    }

    #endregion

    #region 声音

    /// <summary>
    /// 发出声音，通知范围内巡逻敌人进入警惕状态。
    /// </summary>
    void EmitSound()
    {
        if (soundRadius <= 0f)
            return;

        Vector3 soundPosition = GetSoundPosition();
        EnemyController2D[] enemies = FindObjectsByType<EnemyController2D>(FindObjectsSortMode.None);

        for (int i = 0; i < enemies.Length; i++)
        {
            if (enemies[i] != null)
                enemies[i].HearSound(soundPosition, soundRadius);
        }

        SpawnSoundWave(soundPosition);
    }

    /// <summary>
    /// 生成白色声波范围显示。
    /// </summary>
    void SpawnSoundWave(Vector3 soundPosition)
    {
        if (soundWavePrefab == null)
            return;

        GameObject waveObject = Instantiate(soundWavePrefab, soundPosition + new Vector3(0f, 0f, -0.5f), Quaternion.identity);
        SoundWaveEffect2D waveEffect = waveObject.GetComponent<SoundWaveEffect2D>();

        if (waveEffect != null)
            waveEffect.Play(soundRadius);
    }

    /// <summary>
    /// 获取钟发声的位置。
    /// </summary>
    Vector3 GetSoundPosition()
    {
        return soundOrigin != null ? soundOrigin.position : transform.position;
    }

    #endregion

    #region 组件缓存

    /// <summary>
    /// 缓存钟使用的 Collider2D。
    /// </summary>
    void CacheComponents()
    {
        if (triggerCollider == null)
            triggerCollider = GetComponent<Collider2D>();
    }

    /// <summary>
    /// 确保钟的碰撞器是 Trigger。
    /// </summary>
    void ConfigureTrigger()
    {
        if (triggerCollider != null)
            triggerCollider.isTrigger = true;
    }

    #endregion
}
