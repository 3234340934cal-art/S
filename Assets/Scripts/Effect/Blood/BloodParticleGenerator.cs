using UnityEngine;

/// <summary>
/// 统一负责生成背景墨迹、墙面墨迹和飞行墨水粒子。
/// </summary>
public class BloodParticleGenerator : Singleton<BloodParticleGenerator>
{
    #region 参数

    public GameObject bloodOnBackground;
    public GameObject bloodOnWall;
    public GameObject bloodParticle;

    public Sprite[] bloodsOnBackground;
    public Sprite[] bloodsOnWall;

    #endregion

    #region Unity 生命周期

    /// <summary>
    /// 初始化单例，并让生成器保持在场景根节点。
    /// </summary>
    protected override void Awake()
    {
        base.Awake();
        transform.parent = null;
    }

    #endregion

    #region 墨迹生成

    /// <summary>
    /// 在背景上生成一块随机化的墨迹。
    /// </summary>
    public void GenerateBloodOnBackground(Vector3 position, int facingDirection)
    {
        position += new Vector3(Random.Range(-0.2f, 0.2f), Random.Range(-0.5f, 0.5f), 0f) * 3f;
        float angle = Random.Range(-20f, 20f);
        Vector2 size = new Vector2(Random.Range(0.8f, 1.2f), Random.Range(0.8f, 1.2f));

        GameObject blood = Instantiate(bloodOnBackground, position + new Vector3(0, 0, -0.6f), Quaternion.Euler(0, 0, angle), transform);
        if (facingDirection == -1) size.x *= -1;
        blood.transform.localScale = new Vector3(size.x, size.y, 1f);

        Sprite sprite = bloodsOnBackground[Random.Range(0, bloodsOnBackground.Length)];
        blood.GetComponent<SpriteRenderer>().sprite = sprite;
    }

    /// <summary>
    /// 在墙面或地形表面生成一块按法线旋转的墨迹。
    /// </summary>
    public void GenerateBloodOnWall(Vector3 position, Vector2 normal)
    {
        float angle = Mathf.Atan2(normal.y, normal.x) * 180 / Mathf.PI - 90;

        GameObject blood = Instantiate(bloodOnWall, position + new Vector3(0, 0, -0.6f), Quaternion.Euler(0, 0, angle), transform);

        Sprite sprite = bloodsOnWall[Random.Range(0, bloodsOnWall.Length)];
        blood.GetComponent<SpriteRenderer>().sprite = sprite;
    }

    /// <summary>
    /// 生成一个带初始速度的飞行墨水粒子。
    /// </summary>
    public void GenerateBloodParticle(Vector3 position, Vector2 velocity, int facingDirection)
    {
        float angle = Mathf.Atan2(velocity.y, velocity.x) * 180 / Mathf.PI;
        if (facingDirection == -1) velocity.x *= -1;

        GameObject blood = Instantiate(bloodParticle, position, Quaternion.Euler(0, 0, angle), transform);
        BloodParticle particle = blood.GetComponent<BloodParticle>();
        particle.velocity = velocity;
    }

    #endregion
}
