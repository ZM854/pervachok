using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

/// <summary>Показывает состояние монстра и его маршрут во время игры.</summary>
[CustomEditor(typeof(LevelMonsterBehaviour))]
public sealed class LevelMonsterBehaviourEditor : Editor
{
    public override bool RequiresConstantRepaint() => EditorApplication.isPlaying;

    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        if (!EditorApplication.isPlaying)
            return;

        var monster = (LevelMonsterBehaviour)target;
        var agent = monster.GetComponent<NavMeshAgent>();
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Поведение в Play Mode", EditorStyles.boldLabel);
        using (new EditorGUI.DisabledScope(true))
        {
            EditorGUILayout.TextField("Состояние", monster.CurrentState.ToString());
            if (monster.LastHeardNoise is { } heard)
            {
                EditorGUILayout.TextField("Последний сигнал", heard.Noise.Kind.ToString());
                EditorGUILayout.Vector3Field("Позиция источника", heard.Noise.Position);
                EditorGUILayout.FloatField("Акустическое расстояние, м", heard.Distance);
            }
            else
            {
                EditorGUILayout.TextField("Последний сигнал", "—");
            }

            if (agent.isOnNavMesh && (agent.pathPending || agent.hasPath))
                EditorGUILayout.Vector3Field("Цель маршрута", agent.destination);
            else
                EditorGUILayout.TextField("Цель маршрута", "—");
        }
    }
}
