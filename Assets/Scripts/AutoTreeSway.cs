using UnityEngine;
using UnityEngine.SceneManagement;
 
/// <summary>Adds TreeSway to every tree, each time a scene loads (from the main menu, after a retry, or straight from the editor).</summary>
public static class AutoTreeSway
{
 
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Begin()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded; // never listen twice
        SceneManager.sceneLoaded += OnSceneLoaded;
    }
 
    static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Apply();
 
    static void Apply()
    {
        foreach (Renderer r in Object.FindObjectsByType<Renderer>())
        {
            Transform t = FindTreeRoot(r.transform);
            if (t != null && t.GetComponent<TreeSway>() == null)
                t.gameObject.AddComponent<TreeSway>();
        }
    }
 
    // Walk up to the highest object that still looks like a tree
    static Transform FindTreeRoot(Transform t)
    {
        Transform found = null;
        for (; t != null; t = t.parent)
            if (IsTree(t.name)) found = t;
        return found;
    }
 
    static bool IsTree(string objectName)
    {
        // Match the project's tree prefab names. Substring checks also sway streets and spine bones.
        const System.StringComparison match = System.StringComparison.OrdinalIgnoreCase;
        return objectName.Equals("Tree", match)
            || objectName.StartsWith("Tree (", match)
            || objectName.StartsWith("tree_pine", match)
            || objectName.StartsWith("Pine_", match)
            || objectName.StartsWith("DeadTree_", match);
    }
}
