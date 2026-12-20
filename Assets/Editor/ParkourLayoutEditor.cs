using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static class ParkourLayoutEditor
{
    [InitializeOnLoadMethod]
    private static void WatchHierarchySelection()
    {
        Selection.selectionChanged -= ShowSelectedLevel;
        Selection.selectionChanged += ShowSelectedLevel;
    }

    private static void ShowSelectedLevel()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || Selection.activeGameObject == null
            || PrefabStageUtility.GetCurrentPrefabStage() != null) return;

        var target = Selection.activeGameObject;
        var scene = target.scene;
        if (scene.path != "Assets/Scenes/SkyscraperParkour.unity") return;

        var selected = target.GetComponentInParent<ParkourLayout>(true);
        if (selected != null)
        {
            ParkourLevel controller = null;
            foreach (var root in scene.GetRootGameObjects())
                if (root.TryGetComponent(out controller)) break;
            if (controller == null) return;
            for (int index = 1; index <= ParkourLevelCatalog.MaxLevel; index++)
            {
                if (controller.GetSceneLayout(index) != selected) continue;
                SetVisibleLevel(controller, selected);
                return;
            }
        }
    }

    private const string LayoutFolder = "Assets/Resources/ParkourLayouts";
    private const string MaterialsFolder = "Assets/ParkourLayoutAssets";

    [MenuItem("Parkour/Buat prefab level yang belum ada")]
    public static void GenerateMissingLayouts()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Keluar dari Play Mode sebelum membuat prefab level.");

        Scene sourceScene = SceneManager.GetActiveScene();
        ParkourLevel source = null;
        foreach (var root in sourceScene.GetRootGameObjects())
        {
            if (root.TryGetComponent(out source)) break;
        }
        if (source == null)
            throw new InvalidOperationException("Buka scene SkyscraperParkour untuk membuat prefab level.");

        EnsureFolder("Assets", "Resources");
        EnsureFolder("Assets/Resources", "ParkourLayouts");
        EnsureFolder("Assets", "ParkourLayoutAssets");

        var stage = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        try
        {
            SceneManager.SetActiveScene(stage);
            for (int level = 1; level <= ParkourLevelCatalog.MaxLevel; level++)
                BakeMissingLevel(source, level);
            AssetDatabase.SaveAssets();
        }
        finally
        {
            SceneManager.SetActiveScene(sourceScene);
            EditorSceneManager.CloseScene(stage, true);
        }
    }

    [MenuItem("Parkour/Edit Level 1")] private static void OpenFirst() => OpenLayout(1);
    [MenuItem("Parkour/Edit Level 2")] private static void OpenSecond() => OpenLayout(2);
    [MenuItem("Parkour/Edit Level 3")] private static void OpenThird() => OpenLayout(3);
    [MenuItem("Parkour/Edit Level 4")] private static void OpenFourth() => OpenLayout(4);
    [MenuItem("Parkour/Edit Level 5")] private static void OpenFifth() => OpenLayout(5);

    private static void OpenLayout(int level)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (PrefabStageUtility.GetCurrentPrefabStage() != null) StageUtility.GoToMainStage();

        var scene = SceneManager.GetActiveScene();
        ParkourLevel controller = null;
        foreach (var root in scene.GetRootGameObjects())
            if (root.TryGetComponent(out controller)) break;

        var selected = controller != null ? controller.GetSceneLayout(level) : null;
        if (selected == null)
        {
            string path = LayoutPath(level);
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) != null) PrefabStageUtility.OpenPrefab(path);
            else Debug.LogError("Buka scene SkyscraperParkour untuk memilih level.");
            return;
        }

        SetVisibleLevel(controller, selected);
        Selection.activeGameObject = selected.gameObject;
        EditorGUIUtility.PingObject(selected.gameObject);
    }

    private static void SetVisibleLevel(ParkourLevel controller, ParkourLayout selected)
    {
        for (int index = 1; index <= ParkourLevelCatalog.MaxLevel; index++)
        {
            var layout = controller.GetSceneLayout(index);
            if (layout == null || layout.gameObject.activeSelf == (layout == selected)) continue;
            Undo.RecordObject(layout.gameObject, "Pilih level untuk diedit");
            layout.gameObject.SetActive(layout == selected);
            if (PrefabUtility.IsPartOfPrefabInstance(layout.gameObject))
                PrefabUtility.RecordPrefabInstancePropertyModifications(layout.gameObject);
        }
        SceneView.RepaintAll();
    }

    private static void BakeMissingLevel(ParkourLevel source, int level)
    {
        string path = LayoutPath(level);
        if (AssetDatabase.LoadAssetAtPath<GameObject>(path) != null) return;

        string levelFolder = EnsureFolder(MaterialsFolder, $"Level{level:00}");
        var builder = Object.Instantiate(source);
        GameObject root = builder.gameObject;
        root.name = $"Level {level:00} - {ParkourLevelCatalog.GetTheme(level).Title}";
        try
        {
            int index = 0;
            builder.BakeEnvironment(level, asset =>
            {
                string extension = asset is Material ? ".mat" : ".asset";
                string assetPath = AssetDatabase.GenerateUniqueAssetPath($"{levelFolder}/Visual-{++index:00}{extension}");
                AssetDatabase.CreateAsset(asset, assetPath);
            });
            Object.DestroyImmediate(builder);
            if (PrefabUtility.SaveAsPrefabAsset(root, path) == null)
                throw new InvalidOperationException($"Unity gagal menyimpan {path}.");
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    private static string LayoutPath(int level) => $"{LayoutFolder}/Level{level:00}.prefab";

    private static string EnsureFolder(string parent, string name)
    {
        string path = $"{parent}/{name}";
        if (!AssetDatabase.IsValidFolder(path)) AssetDatabase.CreateFolder(parent, name);
        return path;
    }
}
