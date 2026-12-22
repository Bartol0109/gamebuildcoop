using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// Guests that were copied out of their prefab (the beach, tackle and tech sellers, the menu crowd) keep the bones
/// they had when they were copied. When GuestBuilder gives a body a new bone (DorsalFin), their renderer no longer
/// matches the mesh and Unity draws nothing. This adds the missing bones from the guest prefab with the same body,
/// in place, so every other edit on those prefabs and scenes stays. Does nothing once everything matches.
public static partial class PlayerSceneBuilder
{
    const string RigScenesChecked = "GuestRigRepair.ScenesChecked";

    [MenuItem("Tools/Repair Copied Guest Rigs")]
    public static void RepairCopiedGuestRigsMenu()
    {
        SessionState.SetBool(RigScenesChecked, false);
        RepairCopiedGuestRigs();
    }

    public static void RepairCopiedGuestRigs()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;

        // body mesh -> renderer of the guest prefab that owns it
        var templates = new Dictionary<Mesh, SkinnedMeshRenderer>();
        foreach (var path in AssetDatabase.FindAssets("t:Prefab", new[] { GuestPrefabs }).Select(AssetDatabase.GUIDToAssetPath))
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var smr = prefab ? prefab.GetComponentInChildren<SkinnedMeshRenderer>(true) : null;
            if (smr && smr.sharedMesh && smr.bones.Length == smr.sharedMesh.bindposes.Length) templates[smr.sharedMesh] = smr;
        }
        if (templates.Count == 0) return;

        var fixedIn = new List<string>();

        foreach (var path in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Resources", "Assets/Prefabs" }).Select(AssetDatabase.GUIDToAssetPath))
        {
            if (path.StartsWith(GuestPrefabs + "/")) continue;
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (!asset || !NeedsRigRepair(asset, templates)) continue;
            var contents = PrefabUtility.LoadPrefabContents(path);
            try
            {
                int n = RepairRigs(contents, templates);
                if (n > 0) { PrefabUtility.SaveAsPrefabAsset(contents, path); fixedIn.Add($"{path} ({n})"); }
            }
            finally { PrefabUtility.UnloadPrefabContents(contents); }
        }

        // open scenes every time, closed ones once per editor session (opening them costs)
        bool scanClosed = !SessionState.GetBool(RigScenesChecked, false);
        SessionState.SetBool(RigScenesChecked, true);
        var bodyGuids = templates.Keys.Select(k => AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(k))).Where(g => !string.IsNullOrEmpty(g)).ToArray();
        foreach (var path in AssetDatabase.FindAssets("t:Scene", new[] { "Assets/Scenes" }).Select(AssetDatabase.GUIDToAssetPath))
        {
            var scene = SceneManager.GetSceneByPath(path);
            bool wasOpen = scene.IsValid() && scene.isLoaded;
            if (!wasOpen)
            {
                if (!scanClosed) continue;
                string text = File.ReadAllText(path);
                if (!bodyGuids.Any(text.Contains)) continue;
                scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            }
            bool wasDirty = scene.isDirty;
            int n = scene.GetRootGameObjects().Sum(r => RepairRigs(r, templates));
            if (n > 0)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                if (!wasDirty) EditorSceneManager.SaveScene(scene);   // never save someone's unsaved work behind their back
                fixedIn.Add($"{path} ({n})");
            }
            if (!wasOpen) EditorSceneManager.CloseScene(scene, true);
        }

        if (fixedIn.Count > 0)
        {
            AssetDatabase.SaveAssets();
            Debug.Log("REPORT GuestRigRepair: gave copied guests their missing bones in " + string.Join(", ", fixedIn));
        }
    }

    static bool NeedsRigRepair(GameObject root, Dictionary<Mesh, SkinnedMeshRenderer> templates) =>
        root.GetComponentsInChildren<SkinnedMeshRenderer>(true).Any(s => s.sharedMesh && templates.ContainsKey(s.sharedMesh) && s.bones.Length != s.sharedMesh.bindposes.Length);

    /// Returns how many renderers it fixed.
    static int RepairRigs(GameObject root, Dictionary<Mesh, SkinnedMeshRenderer> templates)
    {
        int count = 0;
        foreach (var smr in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (!smr.sharedMesh || !templates.TryGetValue(smr.sharedMesh, out var template)) continue;
            if (smr.bones.Length == smr.sharedMesh.bindposes.Length) continue;

            var guest = smr.GetComponentInParent<Guest>(true);
            var templateGuest = template.GetComponentInParent<Guest>(true);
            Transform rig = guest ? guest.transform : smr.transform.parent, templateRig = templateGuest ? templateGuest.transform : template.transform.parent;
            if (!rig || !templateRig) continue;

            var bones = new Transform[template.bones.Length];
            bool ok = true;
            for (int i = 0; i < bones.Length; i++)
            {
                var tb = template.bones[i];
                string bonePath = tb ? AnimationUtility.CalculateTransformPath(tb, templateRig) : null;
                if (bonePath == null) { ok = false; break; }
                var b = rig.Find(bonePath);
                if (!b)
                {
                    string parentPath = AnimationUtility.CalculateTransformPath(tb.parent, templateRig);
                    var parent = tb.parent == templateRig ? rig : rig.Find(parentPath);
                    if (!parent) { ok = false; break; }
                    b = new GameObject(tb.name).transform;
                    b.SetParent(parent, false);
                    b.SetSiblingIndex(Mathf.Min(tb.GetSiblingIndex(), parent.childCount - 1));
                    b.localPosition = tb.localPosition;
                    b.localRotation = tb.localRotation;
                    b.localScale = tb.localScale;
                    b.gameObject.layer = parent.gameObject.layer;
                }
                bones[i] = b;
            }
            if (!ok) { Debug.LogWarning($"GuestRigRepair: could not match the bones of {smr.name} in {root.name}"); continue; }

            smr.bones = bones;
            if (guest && templateGuest && templateGuest.dorsalFin && !guest.dorsalFin)
                guest.dorsalFin = rig.Find(AnimationUtility.CalculateTransformPath(templateGuest.dorsalFin, templateRig));
            EditorUtility.SetDirty(smr);
            if (guest) EditorUtility.SetDirty(guest);
            count++;
        }
        return count;
    }
}

[InitializeOnLoad]
static class GuestRigRepairOnLoad
{
    static GuestRigRepairOnLoad() => EditorApplication.delayCall += Run;

    /// Waits until Unity is done importing and compiling, then repairs once. Independent of GuestCastSync.
    static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (EditorApplication.isCompiling || EditorApplication.isUpdating) { EditorApplication.delayCall += Run; return; }
        PlayerSceneBuilder.RepairCopiedGuestRigs();
    }
}
