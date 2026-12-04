using System.IO;
using System.Linq;
using GoldenCoop.Data;
using GoldenCoop.Progression;
using UnityEditor;
using UnityEngine;

namespace GoldenCoop.EditorTools
{
    /// <summary>"Golden Coop" menu: generate data assets, build the scene, run the pacing report, manage saves.</summary>
    public static class GoldenCoopMenu
    {
        public const string DataFolder = "Assets/GameData";

        [MenuItem("Golden Coop/1. Create Default Game Data", priority = 1)]
        public static GameDatabase CreateDefaultGameData()
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameDatabase>($"{DataFolder}/GameDatabase.asset");
            if (existing != null && !EditorUtility.DisplayDialog("Golden Coop",
                    "Game data already exists. Overwrite ALL data assets with the tuned defaults?", "Overwrite", "Cancel"))
                return existing;

            var db = DefaultGameContent.Create();
            EnsureFolder(DataFolder);

            void SaveAll<T>(string sub, System.Collections.Generic.List<T> list) where T : ScriptableObject
            {
                string folder = $"{DataFolder}/{sub}";
                EnsureFolder(folder);
                foreach (var item in list) Save(item, $"{folder}/{item.name}.asset");
            }

            Save(db.balance, $"{DataFolder}/BalanceConfig.asset");
            SaveAll("Breeds", db.breeds);
            SaveAll("Cartons", db.cartons);
            SaveAll("Stages", db.stages);
            SaveAll("Upgrades", db.upgrades);
            SaveAll("PrestigeUpgrades", db.prestigeUpgrades);
            SaveAll("Estates", db.estates);
            SaveAll("AscensionPerks", db.ascensionPerks);
            SaveAll("Orders", db.orderTemplates);
            SaveAll("Shop", db.shopProducts);
            SaveAll("GemOffers", db.gemOffers);
            Save(db, $"{DataFolder}/GameDatabase.asset");

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            var saved = AssetDatabase.LoadAssetAtPath<GameDatabase>($"{DataFolder}/GameDatabase.asset");
            Selection.activeObject = saved;
            Debug.Log($"[GoldenCoop] Created default game data in {DataFolder}. Problems: {string.Join(", ", saved.Validate().DefaultIfEmpty("none"))}");
            return saved;
        }

        private static void Save(ScriptableObject obj, string path)
        {
            var old = AssetDatabase.LoadAssetAtPath<ScriptableObject>(path);
            if (old != null) AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(obj, path);
        }

        public static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        [MenuItem("Golden Coop/Run Pacing Report", priority = 20)]
        public static void RunPacingReport()
        {
            var db = AssetDatabase.LoadAssetAtPath<GameDatabase>($"{DataFolder}/GameDatabase.asset");
            if (db == null) db = DefaultGameContent.Create();
            db.BuildLookup();
            var sim = new PacingSimulator(db);
            foreach (PlayerProfile profile in System.Enum.GetValues(typeof(PlayerProfile)))
            {
                EditorUtility.DisplayProgressBar("Golden Coop", $"Simulating {profile} player...", (float)profile / 4f);
                Debug.Log(sim.Run(profile).ToString());
            }
            EditorUtility.ClearProgressBar();
        }

        [MenuItem("Golden Coop/Saves/Open Save Folder", priority = 40)]
        public static void OpenSaveFolder() => EditorUtility.RevealInFinder(Application.persistentDataPath);

        [MenuItem("Golden Coop/Saves/Delete Save (Hard Reset)", priority = 41)]
        public static void DeleteSave()
        {
            if (!EditorUtility.DisplayDialog("Golden Coop", "Delete the local save files?", "Delete", "Cancel")) return;
            foreach (var f in Directory.GetFiles(Application.persistentDataPath, "goldencoop_save*"))
                File.Delete(f);
            Debug.Log("[GoldenCoop] Save deleted.");
        }
    }
}
