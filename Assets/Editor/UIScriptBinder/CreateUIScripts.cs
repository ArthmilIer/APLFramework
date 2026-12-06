using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using APLFramework.Common.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace APLFramework.Common.ZEditor
{
    public class CreateUIScripts : Editor
    {
        private static string uiCommonNamespace = "APLFramework.Common.UI";
        //TODO 读包名
        private static string uiNamespace = $"CircleFarm.Game.UI";

        // private const string TEMP_PATH = "C:\\Users\\w\\UITemp";
        private const string TEMP_PATH = "Assets/Editor/UITemp";
        private const string BINDING_FILE = "ui_bindings.json";

        private const string fitteredPrefix = "UICom";

        private const string uiBaseName = "BaseUI";
        private const string uiScriptRootFolder = "Scripts/ZGame/UI";
        private const string uiItemFolderName = "UItem";
        private const int maxBindingRetryCount = 10;

        private static int pendingBindingRetryCount;
        private static bool bindingRetryScheduled;

        [Serializable]
        private class UIControlData
        {
            public string fieldName;
            public string componentType;
            public string hierarchyPath;
        }

        [Serializable]
        private class UIBindingConfig
        {
            public int prefabInstanceID;
            public string className;
            public string rootHierarchyPath;
            public bool preserveExistingUIBaseItemComponent;
            public bool deleteNestedUIBaseItemNodes;
            public List<UIControlData> uiControls = new List<UIControlData>();
        }

        [Serializable]
        private class UIBindingBatchConfig
        {
            public List<UIBindingConfig> bindings = new List<UIBindingConfig>();
        }

        private class NestedScriptTask
        {
            public Transform root;
            public string baseClassName;
            public string rootHierarchyPath;
        }

        private class PendingBindingEntry
        {
            public UIBindingConfig config;
            public string prefabAssetPath;
            public int depth;
        }

        [MenuItem("GameObject/UI/UITool/CreateBaseUIScripts")]
        public static void CreateBaseUIScripts()
        {
            CreateSelectedUIScript("BaseUI");
        }

        [MenuItem("GameObject/UI/UITool/CreateUIBaseItemScripts")]
        public static void CreateUIBaseItemScripts()
        {
            CreateSelectedUIScript("UIBaseItem");
        }

        public static void CreateSelectedUIScript(string baseClassName)
        {
            GameObject prefab = Selection.activeGameObject;
            if (!prefab)
            {
                return;
            }

            CreateUIScriptsForTarget(prefab, baseClassName);
        }

        private static void CreateUIScriptsForTarget(GameObject prefab, string baseClassName)
        {
            if (!prefab)
            {
                return;
            }

            if (!Directory.Exists(TEMP_PATH))
            {
                Directory.CreateDirectory(TEMP_PATH);
            }

            UIBindingBatchConfig batchConfig = new UIBindingBatchConfig();
            HashSet<int> visitedInstanceIds = new HashSet<int>();
            bool explicitUIBaseItemGeneration = string.Equals(baseClassName, nameof(UIBaseItem), StringComparison.Ordinal);
            CreateUIScriptsRecursive(prefab, baseClassName, batchConfig, visitedInstanceIds, string.Empty, explicitUIBaseItemGeneration);
            // 这里先把“待绑定信息”落到临时 json，后续脚本刷新完成后再回到 OnScriptReload 执行真正的组件挂载与 prefab 保存。
            string configPath = Path.Combine(TEMP_PATH, BINDING_FILE);
            File.WriteAllText(configPath, JsonUtility.ToJson(batchConfig, true));

            // Refresh 会触发新生成脚本的导入/编译；真正的绑定逻辑不在这里直接做，而是在脚本重载后继续执行。
            AssetDatabase.Refresh();
        }

        private static void CreateUIScriptsRecursive(GameObject prefab, string baseClassName, UIBindingBatchConfig batchConfig, HashSet<int> visitedInstanceIds, string rootHierarchyPath, bool explicitUIBaseItemGeneration = false)
        {
            if (!prefab)
            {
                return;
            }

            int instanceId = prefab.GetInstanceID();
            if (!visitedInstanceIds.Add(instanceId))
            {
                return;
            }

            string className = prefab.name;
            bool isUIBaseItemScript = string.Equals(baseClassName, nameof(UIBaseItem), StringComparison.Ordinal);
            bool preserveExistingUIBaseItemComponent = isUIBaseItemScript && !explicitUIBaseItemGeneration && HasExistingUIBaseItemLogic(prefab);
            if (preserveExistingUIBaseItemComponent)
            {
                Debug.Log($"跳过已存在的 UIBaseItem 脚本生成: {className}");
                return;
            }

            UIBindingConfig config = new UIBindingConfig()
            {
                prefabInstanceID = instanceId,
                className = prefab.name,
                rootHierarchyPath = rootHierarchyPath,
                preserveExistingUIBaseItemComponent = preserveExistingUIBaseItemComponent,
                deleteNestedUIBaseItemNodes = explicitUIBaseItemGeneration,
                uiControls = new List<UIControlData>()
            };

            List<NestedScriptTask> nestedItemRoots = new List<NestedScriptTask>();
            StringBuilder scriptSb = new StringBuilder();
            scriptSb.AppendLine("using UnityEngine;");
            scriptSb.AppendLine("using UnityEngine.UI;");
            scriptSb.AppendLine("using TMPro;");
            scriptSb.AppendLine($"using {uiNamespace};");
            scriptSb.AppendLine($"using {uiCommonNamespace};");
            scriptSb.AppendLine();
            scriptSb.AppendLine("namespace " + uiNamespace);
            scriptSb.AppendLine("{");
            scriptSb.AppendLine($"\tpublic partial class {className} : {baseClassName}");
            scriptSb.AppendLine("\t{");

            GenerateControlDataForRoot(prefab, scriptSb, config.uiControls);
            ProcessHierarchy(prefab.transform, "", scriptSb, config.uiControls, nestedItemRoots);
            scriptSb.AppendLine("\t}");
            scriptSb.AppendLine("}");
            Debug.Log($"result script: {scriptSb.ToString()}");

            string dirPath = GetScriptOutputDirectory(baseClassName, className);
            if (!Directory.Exists(dirPath))
            {
                Debug.Log($"path isn't Exist create: {dirPath}");
                Directory.CreateDirectory(dirPath);
            }

            string path = Path.Combine(dirPath, $"{className}.cs");
            File.WriteAllText(path, scriptSb.ToString());

            // 当前 prefab 自己的绑定信息先入队，等所有生成脚本可用后统一处理。
            batchConfig.bindings.Add(config);

            // 遇到 UICom 或 UIBaseItem 时会继续为子节点生成独立派生脚本，后面它们也会各自保存到自己的 prefab 上。
            for (int i = 0; i < nestedItemRoots.Count; i++)
            {
                string childRootHierarchyPath = CombineHierarchyPath(rootHierarchyPath, nestedItemRoots[i].rootHierarchyPath);
                CreateUIScriptsRecursive(nestedItemRoots[i].root.gameObject, nestedItemRoots[i].baseClassName, batchConfig, visitedInstanceIds, childRootHierarchyPath, explicitUIBaseItemGeneration);
            }
        }

        private static bool HasExistingUIBaseItemLogic(GameObject target)
        {
            if (!target)
            {
                return false;
            }

            Type generatedType = Type.GetType($"{uiNamespace}.{target.name}, Assembly-CSharp");
            if (generatedType != null && typeof(UIBaseItem).IsAssignableFrom(generatedType))
            {
                return true;
            }

            UIBaseItem existingItem = target.GetComponent<UIBaseItem>();
            if (existingItem != null && existingItem.GetType() != typeof(UIBaseItem))
            {
                return true;
            }

            string scriptPath = Path.Combine(GetScriptOutputDirectory(nameof(UIBaseItem), target.name), $"{target.name}.cs");
            return File.Exists(scriptPath);
        }

        private static void GenerateControlDataForRoot(GameObject root, StringBuilder scriptSb, List<UIControlData> controls)
        {
            // string rootFieldName = "root";
            // scriptSb.AppendLine($"\t[SerializeField]");
            // scriptSb.AppendLine($"\tprivate {baseClassName} {rootFieldName};");
            //
            // controls.Add(new UIControlData
            // {
            //     fieldName = rootFieldName,
            //     componentType = $"{typeof(UIBaseItem).FullName}, {typeof(UIBaseItem).Assembly.GetName().Name}",
            //     hierarchyPath = root.name
            // });

            //检查根节点是否有符合命名规则的控件
            var (varName, type) = ParseControlName(root.name);
            if (!string.IsNullOrEmpty(varName))
            {
                scriptSb.AppendLine($"\t\t[SerializeField]");
                scriptSb.AppendLine($"\t\tprivate {type.Split(",")[0]} {varName};");

                controls.Add(new UIControlData
                {
                    fieldName = varName,
                    componentType = type,
                    hierarchyPath = root.name
                });
            }
        }

        private static string CombineHierarchyPath(string parentPath, string childPath)
        {
            if (string.IsNullOrEmpty(parentPath))
            {
                return childPath;
            }

            if (string.IsNullOrEmpty(childPath))
            {
                return parentPath;
            }

            return $"{parentPath}/{childPath}";
        }

        private static void ProcessHierarchy(Transform current, string path, StringBuilder scriptSb, List<UIControlData> controls, List<NestedScriptTask> nestedItemRoots)
        {
            foreach (Transform child in current)
            {
                string childPath = string.IsNullOrEmpty(path) ? child.name : $"{path}/{child.name}";

                if (TryGenerateControlData(childPath, scriptSb, controls, child, nestedItemRoots, out bool stopRecursion) && stopRecursion)
                {
                    continue;
                }

                ProcessHierarchy(child, childPath, scriptSb, controls, nestedItemRoots);
            }
        }

        private static bool TryGenerateControlData(string path, StringBuilder scriptSb, List<UIControlData> controls, Transform trans, List<NestedScriptTask> nestedItemRoots, out bool stopRecursion)
        {
            stopRecursion = false;

            // 处理 UICom 开头的节点
            if (trans.name.StartsWith(fitteredPrefix))
            {
                string fieldName = GenerateUIBaseItemName(trans.name);
                scriptSb.AppendLine($"\t\t[SerializeField]");
                scriptSb.AppendLine($"\t\tprivate {uiBaseName} {fieldName};");

                controls.Add(new UIControlData
                {
                    fieldName = fieldName,
                    componentType = $"{uiBaseName}, Assembly-CSharp",
                    hierarchyPath = path
                });

                nestedItemRoots.Add(new NestedScriptTask
                {
                    root = trans,
                    baseClassName = uiBaseName,
                    rootHierarchyPath = path,
                });
                stopRecursion = true;
                return true;
            }

            // 处理标准控件 (btn_, txt_ 等)
            if (TryGenerateUIBaseItemDataByName(path, scriptSb, controls, trans, nestedItemRoots))
            {
                stopRecursion = true;
                return true;
            }

            var (varName, type) = ParseControlName(trans.name);
            if (string.IsNullOrEmpty(varName))
            {
                return false;
            }

            scriptSb.AppendLine($"\t\t[SerializeField]");
            scriptSb.AppendLine($"\t\tprivate {type.Split(",")[0]} {varName};");

            controls.Add(new UIControlData
            {
                fieldName = varName,
                componentType = type,
                hierarchyPath = path
            });

            Type controlType = Type.GetType(type);
            stopRecursion = controlType != null && typeof(UIBaseItem).IsAssignableFrom(controlType);
            if (stopRecursion)
            {
                nestedItemRoots.Add(new NestedScriptTask
                {
                    root = trans,
                    baseClassName = nameof(UIBaseItem),
                    rootHierarchyPath = path,
                });
            }

            return true;
        }


        private static string GenerateUIBaseItemName(string nodeName)
        {
            string cleanName = nodeName.Replace(fitteredPrefix, "");

            string[] parts = cleanName.Split('_');
            if (parts.Length == 0) return "item";

            StringBuilder sb = new StringBuilder(char.ToLower(parts[0][0]) + parts[0].Substring(1));
            for (int i = 1; i < parts.Length; i++)
            {
                if (!string.IsNullOrEmpty(parts[i]))
                    sb.Append(char.ToUpper(parts[i][0]) + parts[i].Substring(1));
            }
            return sb.ToString();
        }

        private static string GenerateImplicitUIBaseItemName(string nodeName)
        {
            string cleanName = nodeName.Replace(" ", string.Empty).Replace("-", string.Empty).Replace("_", string.Empty);
            if (string.IsNullOrEmpty(cleanName))
            {
                return "mItem";
            }

            return cleanName.StartsWith("m", StringComparison.Ordinal)
                ? cleanName
                : "m" + char.ToUpper(cleanName[0]) + cleanName.Substring(1);
        }

        private static bool TryGenerateUIBaseItemDataByName(string path, StringBuilder scriptSb, List<UIControlData> controls, Transform trans, List<NestedScriptTask> nestedItemRoots)
        {
            if (trans == null)
            {
                return false;
            }

            if (ParseControlName(trans.name).Item1 != null || !trans.name.EndsWith("Item", StringComparison.Ordinal))
            {
                return false;
            }

            string fieldName = GenerateImplicitUIBaseItemName(trans.name);
            scriptSb.AppendLine($"\t\t[SerializeField]");
            scriptSb.AppendLine($"\t\tprivate {typeof(UIBaseItem).FullName} {fieldName};");

            controls.Add(new UIControlData
            {
                fieldName = fieldName,
                componentType = $"{typeof(UIBaseItem).FullName}, {typeof(UIBaseItem).Assembly.GetName().Name}",
                hierarchyPath = path
            });

            nestedItemRoots.Add(new NestedScriptTask
            {
                root = trans,
                baseClassName = nameof(UIBaseItem),
                rootHierarchyPath = path,
            });
            return true;
        }

        private static (string, string) ParseControlName(string objName)
        {
            string[] parts = objName.Split('_');
            if (parts.Length < 2) return (null, null);

            string prefix = parts[0].ToLower();
            string namePart = BuildNamePart(parts, 1);
            if (string.IsNullOrEmpty(namePart))
            {
                return (null, null);
            }

            // 控件类型映射
            Dictionary<string, Type> typeMapping = new Dictionary<string, Type>
        {
            {"btn", typeof(Button)},
            {"txt", typeof(Text)},
            {"img", typeof(Image)},
            {"tmp", typeof(TMPro.TMP_Text)},
            {"trans", typeof(Transform)},
            {"go", typeof(GameObject)},
            {"input", typeof(TMPro.TMP_InputField)},
            {"slider", typeof(Slider)},
            {"toggle", typeof(Toggle)},
            {"scroll", typeof(ScrollRect)},
            {"dropdown", typeof(Dropdown)},
            {"rawimg", typeof(RawImage)},
            {"canvas", typeof(Canvas)},
            {"rect", typeof(RectTransform)},
            {"anim", typeof(Animator)},
            {"item", typeof(UIBaseItem)},
            {"mbutton", typeof(Button)},
            {"mimage", typeof(Image)},
            {"mgameobject", typeof(GameObject)},
            {"mtransform", typeof(Transform)},
            {"mrawimage", typeof(RawImage)},
            {"mtext", typeof(Text)},
            {"mitem", typeof(UIBaseItem)},
            {"muitem", typeof(UIBaseItem)},
        };

            if (!typeMapping.TryGetValue(prefix, out Type componentType))
                return (null, null);

            string varName;
            if (prefix.StartsWith("m"))
            {
                varName = $"m{namePart}";
            }
            else
            {
                string camelCaseName = $"{char.ToLower(namePart[0])}{namePart.Substring(1)}";
                varName = $"{prefix}{char.ToUpper(camelCaseName[0])}{camelCaseName.Substring(1)}";
            }

            return (varName, $"{componentType.FullName}, {componentType.Assembly.GetName().Name}");
        }

        private static string BuildNamePart(string[] parts, int startIndex)
        {
            StringBuilder builder = new StringBuilder();
            for (int i = startIndex; i < parts.Length; i++)
            {
                if (string.IsNullOrEmpty(parts[i]))
                {
                    continue;
                }

                builder.Append(char.ToUpper(parts[i][0]) + parts[i].Substring(1));
            }

            return builder.ToString();
        }


        [UnityEditor.Callbacks.DidReloadScripts]
        private static void OnScriptReload()
        {
            // 新生成的 .cs 完成编译并重载后，从这里恢复后续流程。
            TryProcessPendingBindings();
        }

        private static void TryProcessPendingBindings()
        {
            Debug.Log($"OnScriptReload");

            string configPath = Path.Combine(TEMP_PATH, BINDING_FILE);
            if (!File.Exists(configPath))
            {
                Debug.Log($"file {configPath} not found");
                pendingBindingRetryCount = 0;
                bindingRetryScheduled = false;
                return;
            }

            UIBindingBatchConfig batchConfig = JsonUtility.FromJson<UIBindingBatchConfig>(File.ReadAllText(configPath));
            if (batchConfig == null || batchConfig.bindings == null || batchConfig.bindings.Count == 0)
            {
                Debug.LogWarning($"No pending UI bindings found: {configPath}");
                return;
            }

            bool shouldRetry = false;
            List<PendingBindingEntry> pendingEntries = BuildPendingBindingEntries(batchConfig, ref shouldRetry);

            for (int bindingIndex = 0; bindingIndex < pendingEntries.Count; bindingIndex++)
            {
                PendingBindingEntry entry = pendingEntries[bindingIndex];
                UIBindingConfig config = entry.config;
                if (string.IsNullOrEmpty(entry.prefabAssetPath))
                {
                    Debug.LogError($"Missing prefab asset path for binding: {config.prefabInstanceID}");
                    continue;
                }

                GameObject prefab = PrefabUtility.LoadPrefabContents(entry.prefabAssetPath);
                if (!prefab)
                {
                    Debug.LogError($"Failed to load prefab contents: {entry.prefabAssetPath}");
                    continue;
                }

                try
                {
                    // 这里加载的是 prefab contents 副本，不是场景对象也不是 prefab 实例。
                    // 后面对组件和字段的修改都会发生在这个副本上，最后通过 SaveAsPrefabAsset 真正写回资源文件。
                    string className = string.IsNullOrEmpty(config.className) ? prefab.name : config.className;
                    System.Type componentType = Type.GetType($"{uiNamespace}.{className}, Assembly-CSharp");
                    if (componentType == null)
                    {
                        Debug.LogWarning($"未找到生成组件类型: {uiNamespace}.{className}");
                        shouldRetry = true;
                        continue;
                    }

                    Transform bindingRoot = string.IsNullOrEmpty(config.rootHierarchyPath)
                        ? prefab.transform
                        : prefab.transform.Find(config.rootHierarchyPath);
                    if (!bindingRoot)
                    {
                        Debug.LogError($"Missing UI binding root: {config.rootHierarchyPath} in {entry.prefabAssetPath}");
                        continue;
                    }

                    Component existing = bindingRoot.GetComponent(componentType);
                    if (existing && config.preserveExistingUIBaseItemComponent && typeof(UIBaseItem).IsAssignableFrom(componentType))
                    {
                        Debug.Log($"保留已有 UIBaseItem 组件: {componentType.Name}");
                    }
                    else if (existing)
                    {
                        DestroyImmediate(existing);
                    }

                    var uiComponent = existing != null && config.preserveExistingUIBaseItemComponent && typeof(UIBaseItem).IsAssignableFrom(componentType)
                        ? existing
                        : bindingRoot.gameObject.AddComponent(componentType);
                    List<GameObject> nestedUiItemNodesToDelete = new List<GameObject>();

                    foreach (var control in config.uiControls)
                    {
                        Debug.Log($"Binding: {control.fieldName} ({control.componentType}) at {control.hierarchyPath}");

                        Transform target = control.hierarchyPath == bindingRoot.name
                            ? bindingRoot
                            : bindingRoot.Find(control.hierarchyPath);

                        if (!target)
                        {
                            Debug.LogError($"Missing UI Control: {control.fieldName} {control.hierarchyPath}");
                            continue;
                        }

                        Type controlType = Type.GetType(control.componentType);
                        if (controlType == null)
                        {
                            Debug.LogWarning($"无法获取类型: {control.componentType}");
                            continue;
                        }

                        object value;
                        if (ShouldBindUiBaseItemPrefabReference(componentType, controlType))
                        {
                            value = ResolveUiBaseItemPrefabReference(target, control, out bool requiresRetry, out GameObject nestedNodeToDelete);
                            shouldRetry |= requiresRetry;
                            if (nestedNodeToDelete != null && config.deleteNestedUIBaseItemNodes)
                            {
                                nestedUiItemNodesToDelete.Add(nestedNodeToDelete);
                            }
                        }
                        else
                        {
                            value = ResolveBindingValue(target, controlType, control, out bool requiresRetry);
                            shouldRetry |= requiresRetry;
                        }

                        if (value == null)
                        {
                            continue;
                        }

                        FieldInfo field = componentType.GetField(
                            control.fieldName,
                            BindingFlags.NonPublic | BindingFlags.Instance
                        );

                        if (field != null)
                        {
                            try
                            {
                                field.SetValue(uiComponent, value);
                            }
                            catch (Exception e)
                            {
                                Debug.LogError($"设置字段失败: {control.fieldName} ({field.FieldType.Name}) -> {value.GetType().Name}\n{e}");
                            }
                        }
                        else
                        {
                            Debug.LogWarning($"字段未找到: {control.fieldName} in {componentType.Name}");
                        }
                    }

                    DeleteNestedUiItemNodes(nestedUiItemNodesToDelete);

                    EditorUtility.SetDirty(prefab);
                    // 这是 prefab 保存真正发生的地方：把上面 prefab contents 副本里的组件挂载、字段引用、节点删除全部写回到 prefab 资源文件。
                    PrefabUtility.SaveAsPrefabAsset(prefab, entry.prefabAssetPath);
                }
                finally
                {
                    // 保存结束后释放 prefab contents，避免一直占用编辑器里的临时 prefab 句柄。
                    PrefabUtility.UnloadPrefabContents(prefab);
                }
            }

            if (shouldRetry)
            {
                ScheduleBindingRetry();
                return;
            }

            pendingBindingRetryCount = 0;
            bindingRetryScheduled = false;
            File.Delete(configPath);
            // 前面每个 prefab 已经单独 SaveAsPrefabAsset 过，这里再统一 SaveAssets/Refresh，确保资源数据库状态同步到编辑器。
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        private static List<PendingBindingEntry> BuildPendingBindingEntries(UIBindingBatchConfig batchConfig, ref bool shouldRetry)
        {
            List<PendingBindingEntry> entries = new List<PendingBindingEntry>();
            for (int bindingIndex = 0; bindingIndex < batchConfig.bindings.Count; bindingIndex++)
            {
                UIBindingConfig config = batchConfig.bindings[bindingIndex];
                GameObject prefab = EditorUtility.InstanceIDToObject(config.prefabInstanceID) as GameObject;
                if (!prefab)
                {
                    Debug.LogError($"Failed to load UI Prefab Instance: {config.prefabInstanceID}");
                    continue;
                }

                string prefabAssetPath = ResolveBindingPrefabAssetPath(prefab);
                if (string.IsNullOrEmpty(prefabAssetPath))
                {
                    Debug.LogError($"Failed to resolve binding prefab target: {prefab.name}");
                    continue;
                }

                GameObject prefabSource = PrefabUtility.GetCorrespondingObjectFromSource(prefab);
                string prefabAssetName = Path.GetFileNameWithoutExtension(prefabAssetPath);
                if ((prefabSource != null && string.Equals(AssetDatabase.GetAssetPath(prefabSource), prefabAssetPath, StringComparison.Ordinal))
                    || string.Equals(prefabAssetName, config.className, StringComparison.Ordinal))
                {
                    config.rootHierarchyPath = string.Empty;
                }

                entries.Add(new PendingBindingEntry
                {
                    config = config,
                    prefabAssetPath = prefabAssetPath,
                    depth = GetHierarchyDepth(prefab.transform),
                });
            }

            entries.Sort((left, right) => right.depth.CompareTo(left.depth));
            return entries;
        }

        private static int GetHierarchyDepth(Transform target)
        {
            int depth = 0;
            Transform current = target;
            while (current.parent != null)
            {
                depth++;
                current = current.parent;
            }

            return depth;
        }

        private static string ResolveBindingPrefabAssetPath(GameObject prefab)
        {
            if (!prefab)
            {
                return null;
            }

            if (PrefabUtility.IsPartOfPrefabAsset(prefab) && !PrefabUtility.IsPartOfPrefabInstance(prefab))
            {
                return AssetDatabase.GetAssetPath(prefab);
            }

            string assetPath = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(prefab);
            if (!string.IsNullOrEmpty(assetPath))
            {
                return assetPath;
            }

            return AssetDatabase.GetAssetPath(prefab);
        }

        private static string GetScriptOutputDirectory(string baseClassName, string className)
        {
            string relativeDirectory = GetScriptOutputRelativeDirectory(baseClassName, className);
            return Path.Combine(Application.dataPath, relativeDirectory);
        }

        private static string GetScriptOutputRelativeDirectory(string baseClassName, string className)
        {
            if (string.Equals(baseClassName, nameof(UIBaseItem), StringComparison.Ordinal))
            {
                return Path.Combine(uiScriptRootFolder, uiItemFolderName);
            }

            return Path.Combine(uiScriptRootFolder, className);
        }

        private static object ResolveBindingValue(Transform target, Type controlType, UIControlData control, out bool requiresRetry)
        {
            requiresRetry = false;

            if (controlType == typeof(GameObject))
            {
                return target.gameObject;
            }

            if (typeof(UIBaseItem).IsAssignableFrom(controlType))
            {
                Type generatedItemType = Type.GetType($"{uiNamespace}.{target.name}, Assembly-CSharp");
                if (generatedItemType == null || !typeof(UIBaseItem).IsAssignableFrom(generatedItemType))
                {
                    Debug.LogWarning($"未找到 UIBaseItem 派生类型: {uiNamespace}.{target.name} ({control.hierarchyPath})");
                    requiresRetry = true;
                    return null;
                }

                object itemValue = target.GetComponent(controlType);
                if (itemValue == null)
                {
                    Debug.LogWarning($"UIBaseItem 派生组件尚未挂载: {generatedItemType.Name} ({control.hierarchyPath})");
                    requiresRetry = true;
                    return null;
                }

                return itemValue;
            }

            if (typeof(Component).IsAssignableFrom(controlType))
            {
                object componentValue = target.GetComponent(controlType);
                if (componentValue == null)
                {
                    Debug.LogWarning($"组件缺失: {control.componentType} ({control.hierarchyPath})");
                }

                return componentValue;
            }

            Debug.LogWarning($"无效的组件类型: {controlType.FullName}");
            return null;
        }

        private static bool ShouldBindUiBaseItemPrefabReference(Type ownerType, Type controlType)
        {
            return ownerType != null
                && controlType != null
                && typeof(BaseUI).IsAssignableFrom(ownerType)
                && typeof(UIBaseItem).IsAssignableFrom(controlType);
        }

        private static object ResolveUiBaseItemPrefabReference(Transform target, UIControlData control, out bool requiresRetry, out GameObject nestedNodeToDelete)
        {
            requiresRetry = false;
            nestedNodeToDelete = null;

            // BaseUI 里的 UIBaseItem 字段不再引用父 prefab 中的嵌套节点，而是改成直接引用子 prefab 资源上的派生组件。
            Type generatedItemType = Type.GetType($"{uiNamespace}.{target.name}, Assembly-CSharp");
            if (generatedItemType == null || !typeof(UIBaseItem).IsAssignableFrom(generatedItemType))
            {
                Component fallbackItem = target.GetComponent<UIBaseItem>();
                if (fallbackItem != null)
                {
                    return fallbackItem;
                }

                Debug.LogWarning($"未找到 UIBaseItem 派生类型: {uiNamespace}.{target.name} ({control.hierarchyPath})");
                requiresRetry = true;
                return null;
            }

            GameObject nestedPrefabAsset = PrefabUtility.GetCorrespondingObjectFromSource(target.gameObject);
            if (nestedPrefabAsset != null)
            {
                Component prefabItemValue = nestedPrefabAsset.GetComponent(generatedItemType);
                if (prefabItemValue != null)
                {
                    nestedNodeToDelete = target.gameObject;
                    return prefabItemValue;
                }
            }

            Component directItemValue = target.GetComponent(generatedItemType);
            if (directItemValue == null)
            {
                directItemValue = target.GetComponent<UIBaseItem>();
            }

            if (directItemValue != null)
            {
                return directItemValue;
            }

            if (nestedPrefabAsset == null)
            {
                requiresRetry = true;
                return null;
            }
            if (nestedPrefabAsset != null)
            {
                Debug.LogWarning($"未找到 UIBaseItem 对应的 prefab 资源: {control.hierarchyPath}");
                requiresRetry = true;
                return null;
            }

            Component itemValue = nestedPrefabAsset.GetComponent(generatedItemType);
            if (itemValue == null)
            {
                Debug.LogWarning($"UIBaseItem prefab 上尚未挂载派生组件: {generatedItemType.Name} ({control.hierarchyPath})");
                requiresRetry = true;
                return null;
            }

            // 只有在外部子 prefab 的派生组件已经准备好时，才允许删除父 prefab 里的嵌套节点。
            nestedNodeToDelete = target.gameObject;
            return itemValue;
        }

        private static void DeleteNestedUiItemNodes(List<GameObject> nestedUiItemNodesToDelete)
        {
            if (nestedUiItemNodesToDelete == null || nestedUiItemNodesToDelete.Count == 0)
            {
                return;
            }

            // 删除的是父 BaseUI prefab contents 中的嵌套 UIBaseItem 节点；真正写回磁盘仍然要等后面的 SaveAsPrefabAsset。
            HashSet<int> deletedInstanceIds = new HashSet<int>();
            for (int index = 0; index < nestedUiItemNodesToDelete.Count; index++)
            {
                GameObject node = nestedUiItemNodesToDelete[index];
                if (node == null)
                {
                    continue;
                }

                if (!deletedInstanceIds.Add(node.GetInstanceID()))
                {
                    continue;
                }

                DestroyImmediate(node);
            }
        }

        private static void ScheduleBindingRetry()
        {
            if (bindingRetryScheduled)
            {
                return;
            }

            if (pendingBindingRetryCount >= maxBindingRetryCount)
            {
                Debug.LogError($"UI bindings retry exceeded max attempts: {maxBindingRetryCount}");
                return;
            }

            pendingBindingRetryCount++;
            bindingRetryScheduled = true;
            EditorApplication.delayCall += RetryPendingBindings;
        }

        private static void RetryPendingBindings()
        {
            bindingRetryScheduled = false;
            TryProcessPendingBindings();
        }

    }
}
