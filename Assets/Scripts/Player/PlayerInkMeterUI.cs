using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 根据玩家墨量比例刷新墨槽 UI 的填充显示。
/// </summary>
public sealed class PlayerInkMeterUI : MonoBehaviour
{
    #region 参数

    enum FillDisplayMode
    {
        RectWidth,
        ImageFilled
    }

    [SerializeField] Image fillImage;
    [SerializeField] FillDisplayMode displayMode = FillDisplayMode.RectWidth;
    [SerializeField] Image.FillMethod imageFillMethod = Image.FillMethod.Horizontal;
    [SerializeField] int imageFillOrigin;

    #endregion

    #region 组件缓存

    RectTransform fillRect;

    #endregion

    #region Unity 生命周期

    /// <summary>
    /// 自动补齐同物体上的填充图片引用。
    /// </summary>
    void Reset()
    {
        fillImage = GetComponent<Image>();
        CacheComponents();
        ConfigureFillDisplay();
    }

    /// <summary>
    /// 初始化墨槽填充组件。
    /// </summary>
    void Awake()
    {
        CacheComponents();
        ConfigureFillDisplay();
        SetInk(fillImage != null ? fillImage.fillAmount : 1f);
    }

    /// <summary>
    /// 在编辑器改动参数时同步填充显示配置。
    /// </summary>
    void OnValidate()
    {
        CacheComponents();
        ConfigureFillDisplay();
    }

    #endregion

    #region UI 刷新

    /// <summary>
    /// 缓存填充图片和矩形组件。
    /// </summary>
    void CacheComponents()
    {
        if (fillImage == null)
            fillImage = GetComponent<Image>();

        fillRect = fillImage != null ? fillImage.rectTransform : GetComponent<RectTransform>();
    }

    /// <summary>
    /// 根据填充模式配置 UI 图片。
    /// </summary>
    void ConfigureFillDisplay()
    {
        if (fillImage == null)
            return;

        if (displayMode == FillDisplayMode.ImageFilled)
        {
            fillImage.type = Image.Type.Filled;
            fillImage.fillMethod = imageFillMethod;
            fillImage.fillOrigin = imageFillOrigin;
            return;
        }

        fillImage.type = Image.Type.Simple;
        fillImage.fillAmount = 1f;
    }

    /// <summary>
    /// 按归一化墨量刷新填充条。
    /// </summary>
    public void SetInk(float normalizedInk)
    {
        float clampedInk = Mathf.Clamp01(normalizedInk);

        CacheComponents();

        if (fillImage == null && fillRect == null)
            return;

        if (displayMode == FillDisplayMode.ImageFilled)
        {
            if (fillImage == null)
                return;

            fillImage.fillAmount = clampedInk;
            return;
        }

        if (fillRect == null)
            return;

        fillRect.anchorMin = new Vector2(0f, 0f);
        fillRect.anchorMax = new Vector2(clampedInk, 1f);
        fillRect.offsetMin = Vector2.zero;
        fillRect.offsetMax = Vector2.zero;
    }

    #endregion
}
