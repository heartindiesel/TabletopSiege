using System.Collections.Generic;
using System.Reflection;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

public static class MainGameNavMeshBake
{
    private const string ScenePath = "Assets/_Game/Scenes/Main Game.unity";
    private const string MenuPath = "Tools/Tabletop Siege/Bake Main Game NavMesh";
    private const float AgentRadius = 0.019f;
    private const float VoxelSize = 0.005f;

    [MenuItem(MenuPath, true)]
    private static bool CanBake()
    {
        return !EditorApplication.isPlayingOrWillChangePlaymode &&
               EditorSceneManager.GetActiveScene().path == ScenePath;
    }

    [MenuItem(MenuPath)]
    public static void Bake()
    {
        NavMeshSurface surface = GameObject.Find("Tabletop Battlefield")?.GetComponent<NavMeshSurface>();
        if (!surface || !surface.navMeshData)
        {
            Debug.LogError("Main Game NavMesh bake requires a surface with its existing NavMesh data asset.");
            return;
        }

        // Берём геометрию и границы из AI Navigation, чтобы учесть модификаторы сцены.
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        MethodInfo collectSources = typeof(NavMeshSurface).GetMethod("CollectSources", flags);
        MethodInfo calculateBounds = typeof(NavMeshSurface).GetMethod("CalculateWorldBounds", flags);
        if (collectSources == null || calculateBounds == null)
        {
            Debug.LogError("The installed AI Navigation package changed its NavMeshSurface bake methods.");
            return;
        }

        var sources = (List<NavMeshBuildSource>)collectSources.Invoke(surface, null);
        var bounds = (Bounds)calculateBounds.Invoke(surface, new object[] { sources });
        NavMeshBuildSettings settings = surface.GetBuildSettings();
        // Inspector ограничивает минимальные размеры, нужные для маленьких фигурок.
        settings.agentRadius = AgentRadius;
        settings.overrideVoxelSize = true;
        settings.voxelSize = VoxelSize;

        NavMeshData data = surface.navMeshData;
        surface.RemoveData();
        try
        {
            if (!NavMeshBuilder.UpdateNavMeshData(data, settings, sources, bounds))
            {
                Debug.LogError("Unity could not rebuild the Main Game NavMesh.");
                return;
            }

            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssetIfDirty(data);
        }
        finally
        {
            surface.AddData();
        }
    }
}
