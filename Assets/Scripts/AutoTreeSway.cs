using UnityEngine;
using UnityEngine.SceneManagement;
 
/// <summary>Adds TreeSway to every tree, each time a scene loads (from the main menu, after a retry, or straight from the editor).</summary>
public static class AutoTreeSway
{
    static readonly string[] keywords = { "tree", "pine" };
 
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Begin()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded; // never listen twice
        SceneManager.sceneLoaded += OnSceneLoaded;
    }
 
    static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Apply();
 
    static void Apply()
    {
        foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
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
        string n = objectName.ToLowerInvariant();
        if (n.Contains("forest") || n.Contains("trees")) return false;
        foreach (string k in keywords)
            if (n.Contains(k)) return true;
        return false;
    }
}