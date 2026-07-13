using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(EnemyPatrolRoute2D))]
public sealed class EnemyPatrolRoute2DEditor : Editor
{
    EnemyPatrolRoute2D Route => (EnemyPatrolRoute2D)target;

    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        EditorGUILayout.Space();

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Add Patrol Point"))
                AddPatrolPoint();

            using (new EditorGUI.DisabledScope(Route.PointCount <= 2))
            {
                if (GUILayout.Button("Remove Last Point"))
                    RemoveLastPoint();
            }
        }
    }

    void OnSceneGUI()
    {
        EnemyPatrolRoute2D route = Route;

        for (int i = 0; i < route.PointCount; i++)
        {
            Vector3 worldPoint = route.GetWorldPoint(i);

            Handles.color = new Color(0.2f, 0.7f, 1f, 1f);
            Handles.SphereHandleCap(0, worldPoint, Quaternion.identity, HandleUtility.GetHandleSize(worldPoint) * 0.12f, EventType.Repaint);
            Handles.Label(worldPoint + Vector3.up * HandleUtility.GetHandleSize(worldPoint) * 0.18f, $"Patrol {i}");

            EditorGUI.BeginChangeCheck();
            Vector3 editedWorldPoint = Handles.PositionHandle(worldPoint, Quaternion.identity);

            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(route, "Move Patrol Point");
                route.SetWorldPoint(i, editedWorldPoint);
                EditorUtility.SetDirty(route);
            }

            if (i < route.PointCount - 1)
            {
                Vector3 nextWorldPoint = route.GetWorldPoint(i + 1);
                Handles.DrawAAPolyLine(4f, worldPoint, nextWorldPoint);
            }
        }
    }

    void AddPatrolPoint()
    {
        EnemyPatrolRoute2D route = Route;
        Undo.RecordObject(route, "Add Patrol Point");

        Vector2 newLocalPoint = Vector2.right * 2f;

        if (route.PointCount >= 2)
        {
            Vector2 lastPoint = route.transform.InverseTransformPoint(route.GetWorldPoint(route.PointCount - 1));
            Vector2 previousPoint = route.transform.InverseTransformPoint(route.GetWorldPoint(route.PointCount - 2));
            Vector2 step = lastPoint - previousPoint;

            if (step.sqrMagnitude < 0.01f)
                step = Vector2.right;

            newLocalPoint = lastPoint + step;
        }

        route.AddPoint(newLocalPoint);
        EditorUtility.SetDirty(route);
    }

    void RemoveLastPoint()
    {
        EnemyPatrolRoute2D route = Route;
        Undo.RecordObject(route, "Remove Patrol Point");
        route.RemoveLastPoint();
        EditorUtility.SetDirty(route);
    }
}
