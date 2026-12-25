using UnityEditor;
using UnityEngine;

namespace ChainRush.EnvironmentPrototype.Editor
{
    [CustomEditor(typeof(GroundRoadAuthoring))]
    public sealed class GroundRoadAuthoringEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            EditorGUILayout.HelpBox("Земля и дорога пересчитываются только по кнопке. " +
                "Точки дороги редактируются штатным инструментом Unity Splines. " +
                "Размер повтора текстур задаётся в метрах. Вдоль дороги повторы идут по её длине. " +
                "Пересборка сохраняет меши и материалы; текстуры не запекаются.", MessageType.Info);
            DrawDefaultInspector();
            var data = (GroundRoadAuthoring)target;
            EditorGUILayout.Space();
            if (GUILayout.Button("Выбрать кривую дороги", GUILayout.Height(28)) && data.road)
                Selection.activeGameObject = data.road.gameObject;
            if (GUILayout.Button("Пересобрать землю и дорогу", GUILayout.Height(34)))
                GroundRoadBaker.Bake(data);
        }

        [MenuItem("Tools/Environment Prototype/Select Ground Settings")]
        static void SelectGround()
        {
            var data = Object.FindFirstObjectByType<GroundRoadAuthoring>();
            if (data) Selection.activeGameObject = data.gameObject;
        }

        [MenuItem("Tools/Environment Prototype/Rebuild Ground and Road")]
        static void BakeActive()
        {
            var data = Object.FindFirstObjectByType<GroundRoadAuthoring>();
            if (data) GroundRoadBaker.Bake(data);
        }
    }
}
