using UnityEngine;

/// <summary>
/// 表示可以被飞镖命中的对象。
/// </summary>
public interface IDartHittable2D
{
    /// <summary>
    /// 飞镖命中该对象时触发。
    /// </summary>
    void OnHitByDart(Dart2D dart, Vector2 hitPoint);
}
