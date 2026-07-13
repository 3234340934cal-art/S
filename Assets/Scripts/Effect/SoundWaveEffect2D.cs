using UnityEngine;

/// <summary>
/// 控制白色声波圆环扩散效果，用于显示声音影响范围。
/// </summary>
public sealed class SoundWaveEffect2D : MonoBehaviour
{
    #region 参数

    [Header("Wave")]
    [SerializeField] LineRenderer lineRenderer;
    [SerializeField] float duration = 0.45f;
    [SerializeField] float lineWidth = 0.04f;
    [SerializeField] int segments = 64;
    [SerializeField] Color waveColor = new Color(1f, 1f, 1f, 0.85f);

    #endregion

    #region 运行时状态

    float targetRadius = 1f;
    float elapsedTime;

    #endregion

    #region Unity 生命周期

    /// <summary>
    /// 初始化声波组件。
    /// </summary>
    void Awake()
    {
        CacheComponents();
        ConfigureLineRenderer();
    }

    /// <summary>
    /// 在编辑器中限制声波参数范围。
    /// </summary>
    void OnValidate()
    {
        duration = Mathf.Max(0.01f, duration);
        lineWidth = Mathf.Max(0.001f, lineWidth);
        segments = Mathf.Clamp(segments, 12, 128);
    }

    /// <summary>
    /// 每帧扩散声波并逐渐淡出。
    /// </summary>
    void Update()
    {
        elapsedTime += Time.deltaTime;
        float progress = Mathf.Clamp01(elapsedTime / duration);
        float currentRadius = Mathf.Lerp(0f, targetRadius, progress);
        float alpha = 1f - progress;

        DrawCircle(currentRadius, alpha);

        if (progress >= 1f)
            Destroy(gameObject);
    }

    #endregion

    #region 播放控制

    /// <summary>
    /// 按指定声音半径播放声波效果。
    /// </summary>
    public void Play(float radius)
    {
        targetRadius = Mathf.Max(0.01f, radius);
        elapsedTime = 0f;

        CacheComponents();
        ConfigureLineRenderer();
        DrawCircle(0f, 1f);
    }

    #endregion

    #region 绘制

    /// <summary>
    /// 按当前半径绘制圆形声波线。
    /// </summary>
    void DrawCircle(float radius, float alpha)
    {
        if (lineRenderer == null)
            return;

        Color color = waveColor;
        color.a *= alpha;
        lineRenderer.startColor = color;
        lineRenderer.endColor = color;

        int pointCount = segments + 1;
        lineRenderer.positionCount = pointCount;

        for (int i = 0; i < pointCount; i++)
        {
            float angle = (Mathf.PI * 2f * i) / segments;
            Vector3 point = new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, 0f);
            lineRenderer.SetPosition(i, point);
        }
    }

    #endregion

    #region 组件缓存

    /// <summary>
    /// 缓存或创建声波使用的 LineRenderer。
    /// </summary>
    void CacheComponents()
    {
        if (lineRenderer == null)
            lineRenderer = GetComponent<LineRenderer>();

        if (lineRenderer == null)
            lineRenderer = gameObject.AddComponent<LineRenderer>();
    }

    /// <summary>
    /// 配置 LineRenderer 的基础显示参数。
    /// </summary>
    void ConfigureLineRenderer()
    {
        if (lineRenderer == null)
            return;

        lineRenderer.useWorldSpace = false;
        lineRenderer.loop = false;
        lineRenderer.widthMultiplier = lineWidth;
        lineRenderer.sortingOrder = 35;

        if (lineRenderer.sharedMaterial == null)
        {
            Shader shader = Shader.Find("Sprites/Default");
            if (shader != null)
                lineRenderer.sharedMaterial = new Material(shader);
        }
    }

    #endregion
}
