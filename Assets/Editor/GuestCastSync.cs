using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// Automatically builds any newly added Guest_*.fbx models into prefabs/palette and registers them
/// as inactive children of GuestRoom in the open scene without disturbing any other scene edits.
[InitializeOnLoad]
public static partial class PlayerSceneBuilder
{
    static PlayerSceneBuilder()
    {
        EditorApplication.delayCall += AutoSyncGuestsIfNeeded;
    }

    static void AutoSyncGuestsIfNeeded()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
            return;

        var fbxGuestNames = AssetDatabase.FindAssets("t:Model", new[] { GuestModels })
            .Select(AssetDatabase.GUIDToAssetPath)
            .Where(p => p.EndsWith(".fbx"))
            .Select(Path.GetFileNameWithoutExtension)
            .Where(n => n.StartsWith("Guest_"))
            .OrderBy(n => n)
            .ToArray();
        if (fbxGuestNames.Length == 0) return;

        bool missingPrefab = fbxGuestNames.Any(n => !File.Exists($"{GuestPrefabs}/{n}.prefab") || !File.Exists($"{GuestModels}/Bodies/{n}.asset"));
        var room = Object.FindAnyObjectByType<GuestRoom>();
        bool missingInScene = false;
        if (room)
        {
            var existing = new HashSet<string>(room.GetComponentsInChildren<Guest>(true).Select(g => g.name));
            missingInScene = fbxGuestNames.Any(n => !existing.Contains(n.Replace("Guest_", "")));
        }

        bool missingDorsalFin = false;
        if (!missingPrefab)
        {
            var sampleFbx = AssetDatabase.LoadAssetAtPath<GameObject>($"{GuestModels}/{fbxGuestNames[0]}.fbx");
            var samplePrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{GuestPrefabs}/{fbxGuestNames[0]}.prefab");
            if (sampleFbx && sampleFbx.transform.Find("DorsalFin") && samplePrefab)
            {
                var g = samplePrefab.GetComponent<Guest>();
                if (g && !g.dorsalFin) missingDorsalFin = true;
            }
        }

        if (missingPrefab || missingInScene || missingDorsalFin)
            SyncNewGuestsIntoScene();

        RepairCopiedGuestRigs();
    }

    [MenuItem("Tools/Sync New Guests Into Scene")]
    public static void SyncNewGuestsIntoScene()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;

        var built = BuildGuests();
        AssetDatabase.SaveAssets();

        var room = Object.FindAnyObjectByType<GuestRoom>();
        if (!room)
        {
            Debug.Log($"REPORT GuestCastSync: built {built.Count} guest prefabs (no GuestRoom in active scene).");
            return;
        }

        var existing = new HashSet<string>(room.GetComponentsInChildren<Guest>(true).Select(g => g.name));
        Vector3 spawnPos = room.roadEnds != null && room.roadEnds.Length > 0 ? room.roadEnds[0] : Vector3.zero;
        int added = 0;

        foreach (var (name, prefab) in built.OrderBy(kv => kv.Key))
        {
            if (!name.StartsWith("Guest_")) continue;
            string shortName = name.Replace("Guest_", "");
            if (existing.Contains(shortName)) continue;

            var g = (GameObject)PrefabUtility.InstantiatePrefab(prefab, room.transform);
            g.name = shortName;
            g.transform.position = spawnPos;
            g.SetActive(false);
            existing.Add(shortName);
            added++;
        }

        if (added > 0)
        {
            EditorSceneManager.MarkSceneDirty(room.gameObject.scene);
            EditorSceneManager.SaveScene(room.gameObject.scene);
        }

        Debug.Log($"REPORT GuestCastSync: synced {added} new guest(s) into GuestRoom (total guest variations: {existing.Count}).");
    }
}
