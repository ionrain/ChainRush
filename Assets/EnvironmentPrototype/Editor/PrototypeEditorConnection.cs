using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace ChainRush.EnvironmentPrototype.Editor
{
    public static class PrototypeEditorConnection
    {
        [MenuItem("Tools/Environment Prototype/Connect This Editor %#k")]
        public static void Connect()
        {
            // Explicit setup command: give this Editor a dedicated port, retaining token auth.
            var type = AppDomain.CurrentDomain.GetAssemblies()
                .Select(a => a.GetType("Unity.Pipeline.Editor.EditorPipelineManager"))
                .First(t => t != null);
            var settings = (ScriptableObject)type.GetMethod("Load").Invoke(null, null);
            if (settings == null)
            {
                settings = ScriptableObject.CreateInstance(type);
                AssetDatabase.CreateAsset(settings,
                    "Assets/EnvironmentPrototype/Editor/EditorConnection.asset");
            }
            var serialized = new SerializedObject(settings);
            serialized.FindProperty("m_Port").intValue = 7824;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
            type.GetMethod("RestartServer").Invoke(settings, null);
        }
    }
}
