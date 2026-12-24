using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace LazyDude.EditorTools
{
    /// <summary>
    /// Looks through prefabs, data assets and scenes for what would only be noticed while playing: lost scripts, broken
    /// references, empty required fields, and everything that a <see cref="ValidationRule"/> or <see cref="IValidated"/>
    /// knows. From the command line: <c>-executeMethod LazyDude.EditorTools.DataValidation.RunFromCommandLine</c>.
    /// </summary>
    [NoAutoStaticsCleanup]
    public static class DataValidation
    {
        static readonly Dictionary<Type, bool> hasRequired = new Dictionary<Type, bool>();
        static ValidationRule[] rules;

        static ValidationRule[] Rules => rules ??= TypeCache.GetTypesDerivedFrom<ValidationRule>().Where(t => !t.IsAbstract).Select(t => (ValidationRule)Activator.CreateInstance(t)).ToArray();

        /// <summary>The prefabs and data assets of the project itself; those of packages belong to their authors.</summary>
        public static List<string> Assets() => AssetDatabase.FindAssets("t:Prefab t:ScriptableObject", new[] { "Assets" }).Select(AssetDatabase.GUIDToAssetPath).Distinct().OrderBy(p => p, StringComparer.Ordinal).ToList();

        /// <summary>Checks one asset file with everything in it.</summary>
        public static List<ValidationProblem> CheckAsset(string path)
        {
            var problems = new List<ValidationProblem>();
            if (AssetDatabase.LoadMainAssetAtPath(path) is GameObject prefab) CheckHierarchy(prefab, path, problems);
            else
                foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(path))
                {
                    if (!asset) Report(problems, path, "", null, "An object in this file has lost its script.");
                    else if (asset is ScriptableObject) CheckObject(asset, path, AssetDatabase.IsMainAsset(asset) ? "" : asset.name, problems);
                }
            return problems;
        }

        /// <summary>Checks a loaded scene.</summary>
        public static List<ValidationProblem> CheckScene(Scene scene)
        {
            var problems = new List<ValidationProblem>();
            foreach (var root in scene.GetRootGameObjects()) CheckHierarchy(root, scene.path == "" ? "Untitled scene" : scene.path, problems);
            return problems;
        }

        /// <summary>Checks everything a build would use: all assets, then every scene of the build. Exits with 1 when something is wrong.</summary>
        public static void RunFromCommandLine()
        {
            var problems = Assets().SelectMany(CheckAsset).ToList();
            foreach (var scene in EditorBuildSettings.scenes.Where(s => s.enabled)) problems.AddRange(CheckScene(EditorSceneManager.OpenScene(scene.path)));
            foreach (var problem in problems) Debug.LogError("Data Validation: " + problem);
            Debug.Log($"Data Validation: {problems.Count} problems.");
            if (Application.isBatchMode) EditorApplication.Exit(problems.Count > 0 ? 1 : 0);
        }

        static void CheckHierarchy(GameObject root, string path, List<ValidationProblem> problems)
        {
            foreach (var part in root.GetComponentsInChildren<Transform>(true))
            {
                var holder = part.gameObject;
                string place = PlaceOf(part, root.transform);
                int lost = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(holder);
                if (lost > 0) Report(problems, path, place, holder, lost == 1 ? "A component has lost its script. Restore the script or remove the component." : $"{lost} components have lost their scripts. Restore the scripts or remove the components.");
                if (PrefabUtility.IsPrefabAssetMissing(holder)) Report(problems, path, place, holder, "The prefab it comes from is gone. Restore it, or delete this object.");
                foreach (var component in holder.GetComponents<Component>())
                    if (component && !(component is Transform)) CheckObject(component, path, $"{place} ({component.GetType().Name})", problems);
            }
        }

        static string PlaceOf(Transform part, Transform root)
            => part == root ? root.name : (part.parent == root ? "" : PlaceOf(part.parent, root) + "/") + part.name;

        static void CheckObject(Object target, string path, string place, List<ValidationProblem> problems)
        {
            void Add(string text) => Report(problems, path, place, target, text);
            try
            {
                if (target is IValidated own) { var found = new List<string>(); own.Validate(found); found.ForEach(Add); }
                foreach (var rule in Rules) foreach (string problem in rule.Check(target)) Add(problem);
                if (target is MonoBehaviour || target is ScriptableObject)
                {
                    foreach (string field in EmptyRequired(target, "", 0)) Add($"{field} is empty, but it is required.");
                    if (SerializationUtility.HasManagedReferencesWithMissingTypes(target))
                        foreach (var missing in SerializationUtility.GetManagedReferencesWithMissingTypes(target)) Add($"The class {missing.className} is gone. Restore it, or choose another one.");
                }
                using var data = new SerializedObject(target);
                CheckFields(data.GetIterator(), Add);
            }
            // The mistake of one rule must not hide what the others find.
            catch (Exception mistake) { Add($"The check itself failed: {mistake.Message}"); Debug.LogException(mistake, target); }
        }

        static void CheckFields(SerializedProperty field, Action<string> add)
        {
            for (bool inside = true; field.NextVisible(inside);)
            {
                inside = field.propertyType == SerializedPropertyType.Generic || field.propertyType == SerializedPropertyType.ManagedReference;
                if (field.propertyType == SerializedPropertyType.ObjectReference && !field.objectReferenceValue && field.objectReferenceEntityIdValue != default)
                    add($"{Readable(field.propertyPath)} refers to something that is gone. Choose it again, or empty the field.");
                foreach (var rule in Rules) if (rule.Check(field) is { } problem) add($"{Readable(field.propertyPath)}: {problem}");
            }
        }

        static void Report(List<ValidationProblem> problems, string path, string place, Object target, string text)
            => problems.Add(new ValidationProblem { Path = path, Place = place, Target = target, Text = text });

        /// <summary>"hitSounds.Array.data[2].clip" as "Hit Sounds 3, Clip".</summary>
        static string Readable(string path) => string.Join(", ", System.Text.RegularExpressions.Regex.Replace(path, @"\.Array\.data\[(\d+)\]", m => " " + (int.Parse(m.Groups[1].Value) + 1)).Split('.').Select(ObjectNames.NicifyVariableName));

        #region Required fields
        static IEnumerable<string> EmptyRequired(object holder, string path, int depth)
        {
            if (holder == null || depth > 6 || !MayHoldRequired(holder.GetType(), new HashSet<Type>())) yield break;
            foreach (var field in Fields(holder.GetType()))
            {
                object value = field.GetValue(holder);
                string name = path + ObjectNames.NicifyVariableName(field.Name);
                if (field.IsDefined(typeof(RequiredAttribute)) && IsEmpty(value)) { yield return name; continue; }
                if (value is Object || value is string || value == null || field.FieldType.IsPrimitive) continue;
                if (value is IList list)
                {
                    for (int i = 0; i < list.Count; i++)
                    {
                        if (list[i] is null || list[i] is Object || list[i] is string || list[i].GetType().IsPrimitive) break;
                        foreach (string found in EmptyRequired(list[i], $"{name} {i + 1}, ", depth + 1)) yield return found;
                    }
                }
                else foreach (string found in EmptyRequired(value, name + ", ", depth + 1)) yield return found;
            }
        }

        static bool IsEmpty(object value) => value is Object reference ? !reference : value == null || value is string text && text == "" || value is ICollection { Count: 0 };

        static IEnumerable<FieldInfo> Fields(Type type)
        {
            for (; type != null && type != typeof(MonoBehaviour) && type != typeof(ScriptableObject) && type != typeof(object); type = type.BaseType)
                foreach (var field in type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                    if (!field.IsNotSerialized && (field.IsPublic || field.IsDefined(typeof(SerializeField)) || field.IsDefined(typeof(SerializeReference)))) yield return field;
        }

        // Most types hold none; asking the type first keeps large assets fast.
        static bool MayHoldRequired(Type type, HashSet<Type> above)
        {
            if (type == null || type.IsPrimitive || type.IsEnum || type == typeof(string)) return false;
            if (hasRequired.TryGetValue(type, out bool known)) return known;
            if (type.Namespace is { } space && (space == "UnityEngine" || space.StartsWith("UnityEngine.") || space.StartsWith("System"))) return hasRequired[type] = false;
            if (!above.Add(type)) return false;
            bool found = false;
            foreach (var field in Fields(type))
            {
                var inner = field.FieldType.IsArray ? field.FieldType.GetElementType() : field.FieldType.IsGenericType ? field.FieldType.GetGenericArguments()[0] : field.FieldType;
                found |= field.IsDefined(typeof(RequiredAttribute)) || field.IsDefined(typeof(SerializeReference)) || !typeof(Object).IsAssignableFrom(inner) && MayHoldRequired(inner, above);
            }
            above.Remove(type);
            if (above.Count == 0 || found) hasRequired[type] = found;
            return found;
        }
        #endregion
    }
}
