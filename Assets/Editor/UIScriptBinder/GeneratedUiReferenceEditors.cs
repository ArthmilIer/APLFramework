using System;
using System.Collections.Generic;
using System.Reflection;
using APLFramework.Common.UI;
using UnityEditor;
using UnityEngine;

namespace APLFramework.Common.ZEditor
{
    [CustomEditor(typeof(BaseUI), true)]
    [CanEditMultipleObjects]
    internal sealed class BaseUiGeneratedReferenceEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            GeneratedUiReferenceInspector.Draw(serializedObject, target, typeof(BaseUI));
        }
    }

    [CustomEditor(typeof(UIBaseItem), true)]
    [CanEditMultipleObjects]
    internal sealed class UiBaseItemGeneratedReferenceEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            GeneratedUiReferenceInspector.Draw(serializedObject, target, typeof(UIBaseItem));
        }
    }

    internal static class GeneratedUiReferenceInspector
    {
        private const BindingFlags FieldFlags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        private static readonly Dictionary<string, bool> FoldoutStates = new Dictionary<string, bool>();

        public static void Draw(SerializedObject serializedObject, UnityEngine.Object targetObject, Type rootType)
        {
            serializedObject.UpdateIfRequiredOrScript();

            DrawScriptField(serializedObject);

            Type inspectedType = targetObject.GetType();
            List<SerializedProperty> baseProperties = new List<SerializedProperty>();
            Dictionary<string, List<SerializedProperty>> generatedGroups = new Dictionary<string, List<SerializedProperty>>();
            List<string> generatedGroupOrder = new List<string>();

            SerializedProperty iterator = serializedObject.GetIterator();
            bool enterChildren = true;
            while (iterator.NextVisible(enterChildren))
            {
                enterChildren = false;
                if (iterator.propertyPath == "m_Script")
                {
                    continue;
                }

                SerializedProperty property = iterator.Copy();
                FieldInfo fieldInfo = GetFieldInfo(inspectedType, property.name);
                if (IsGeneratedReferenceField(fieldInfo, inspectedType, rootType))
                {
                    string groupName = ObjectNames.NicifyVariableName(fieldInfo.FieldType.Name);
                    if (!generatedGroups.TryGetValue(groupName, out List<SerializedProperty> properties))
                    {
                        properties = new List<SerializedProperty>();
                        generatedGroups.Add(groupName, properties);
                        generatedGroupOrder.Add(groupName);
                    }

                    properties.Add(property);
                }
                else
                {
                    baseProperties.Add(property);
                }
            }

            DrawProperties(baseProperties);
            DrawGeneratedGroups(serializedObject, generatedGroups, generatedGroupOrder, inspectedType);

            serializedObject.ApplyModifiedProperties();
        }

        private static void DrawScriptField(SerializedObject serializedObject)
        {
            using (new EditorGUI.DisabledScope(true))
            {
                SerializedProperty scriptProperty = serializedObject.FindProperty("m_Script");
                if (scriptProperty != null)
                {
                    EditorGUILayout.PropertyField(scriptProperty);
                }
            }
        }

        private static void DrawProperties(List<SerializedProperty> properties)
        {
            for (int i = 0; i < properties.Count; i++)
            {
                EditorGUILayout.PropertyField(properties[i], true);
            }
        }

        private static void DrawGeneratedGroups(SerializedObject serializedObject, Dictionary<string, List<SerializedProperty>> generatedGroups, List<string> generatedGroupOrder, Type inspectedType)
        {
            if (generatedGroupOrder.Count == 0)
            {
                return;
            }

            EditorGUILayout.Space();
            string rootFoldoutKey = inspectedType.FullName + ".GeneratedReferences";
            bool showGeneratedReferences = GetFoldout(rootFoldoutKey, true);
            showGeneratedReferences = EditorGUILayout.Foldout(showGeneratedReferences, $"Generated References ({CountProperties(generatedGroups)})", true);
            FoldoutStates[rootFoldoutKey] = showGeneratedReferences;
            if (!showGeneratedReferences)
            {
                return;
            }

            using (new EditorGUI.IndentLevelScope())
            {
                for (int i = 0; i < generatedGroupOrder.Count; i++)
                {
                    string groupName = generatedGroupOrder[i];
                    string groupKey = inspectedType.FullName + "." + groupName;
                    bool showGroup = GetFoldout(groupKey, true);
                    List<SerializedProperty> properties = generatedGroups[groupName];
                    showGroup = EditorGUILayout.Foldout(showGroup, $"{groupName} ({properties.Count})", true);
                    FoldoutStates[groupKey] = showGroup;
                    if (!showGroup)
                    {
                        continue;
                    }

                    using (new EditorGUI.IndentLevelScope())
                    {
                        for (int propertyIndex = 0; propertyIndex < properties.Count; propertyIndex++)
                        {
                            SerializedProperty property = serializedObject.FindProperty(properties[propertyIndex].propertyPath);
                            if (property != null)
                            {
                                EditorGUILayout.PropertyField(property, true);
                            }
                        }
                    }
                }
            }
        }

        private static FieldInfo GetFieldInfo(Type inspectedType, string fieldName)
        {
            Type currentType = inspectedType;
            while (currentType != null)
            {
                FieldInfo fieldInfo = currentType.GetField(fieldName, FieldFlags);
                if (fieldInfo != null)
                {
                    return fieldInfo;
                }

                currentType = currentType.BaseType;
            }

            return null;
        }

        private static bool IsGeneratedReferenceField(FieldInfo fieldInfo, Type inspectedType, Type rootType)
        {
            if (fieldInfo == null)
            {
                return false;
            }

            if (fieldInfo.DeclaringType != inspectedType)
            {
                return false;
            }

            if (!typeof(UnityEngine.Object).IsAssignableFrom(fieldInfo.FieldType))
            {
                return false;
            }

            if (inspectedType == rootType)
            {
                return false;
            }

            return true;
        }

        private static bool GetFoldout(string key, bool defaultValue)
        {
            if (FoldoutStates.TryGetValue(key, out bool value))
            {
                return value;
            }

            FoldoutStates.Add(key, defaultValue);
            return defaultValue;
        }

        private static int CountProperties(Dictionary<string, List<SerializedProperty>> generatedGroups)
        {
            int count = 0;
            foreach (KeyValuePair<string, List<SerializedProperty>> pair in generatedGroups)
            {
                count += pair.Value.Count;
            }

            return count;
        }
    }
}