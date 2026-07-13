using System.Collections.Generic;
using UnityEngine;

public sealed class EnemyPatrolRoute2D : MonoBehaviour
{
    [SerializeField] List<Vector2> localPoints = new List<Vector2>
    {
        new Vector2(-2f, 0f),
        new Vector2(2f, 0f)
    };

    [Min(0f)]
    [SerializeField] float waitSeconds = 0.75f;

    public int PointCount => localPoints.Count;
    public float WaitSeconds => waitSeconds;

    public Vector2 GetWorldPoint(int index)
    {
        index = Mathf.Clamp(index, 0, localPoints.Count - 1);
        return transform.TransformPoint(localPoints[index]);
    }

    public void SetWorldPoint(int index, Vector2 worldPoint)
    {
        if (index < 0 || index >= localPoints.Count)
            return;

        localPoints[index] = transform.InverseTransformPoint(worldPoint);
    }

    public void AddPoint(Vector2 localPoint)
    {
        localPoints.Add(localPoint);
    }

    public void RemoveLastPoint()
    {
        if (localPoints.Count <= 2)
            return;

        localPoints.RemoveAt(localPoints.Count - 1);
    }

    void Reset()
    {
        localPoints = new List<Vector2>
        {
            new Vector2(-2f, 0f),
            new Vector2(2f, 0f)
        };
        waitSeconds = 0.75f;
    }

    void OnValidate()
    {
        waitSeconds = Mathf.Max(0f, waitSeconds);

        if (localPoints == null)
            localPoints = new List<Vector2>();

        while (localPoints.Count < 2)
            localPoints.Add(localPoints.Count == 0 ? new Vector2(-2f, 0f) : new Vector2(2f, 0f));
    }

    void OnDrawGizmos()
    {
        if (localPoints == null || localPoints.Count == 0)
            return;

        Gizmos.color = new Color(0.2f, 0.7f, 1f, 1f);

        for (int i = 0; i < localPoints.Count; i++)
        {
            Vector3 worldPoint = transform.TransformPoint(localPoints[i]);
            Gizmos.DrawSphere(worldPoint, 0.08f);

            if (i < localPoints.Count - 1)
            {
                Vector3 nextWorldPoint = transform.TransformPoint(localPoints[i + 1]);
                Gizmos.DrawLine(worldPoint, nextWorldPoint);
            }
        }
    }
}
