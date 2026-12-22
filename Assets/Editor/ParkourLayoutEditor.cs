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

    [MenuItem("Parkour/Edit Level 1")] private static void OpenFirst() => OpenLayout(1);
    [MenuItem("Parkour/Edit Level 2")] private static void OpenSecond() => OpenLayout(2);
    [MenuItem("Parkour/Edit Level 3")] private static void OpenThird() => OpenLayout(3);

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
            Debug.LogError($"Buka scene SkyscraperParkour dan cek referensi Level {level:00} di Scene Layouts.");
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


}
