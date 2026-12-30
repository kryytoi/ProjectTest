using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace ProjectTest.Gameplay.Editor
{
    public static class CoastLootSetup
    {
        private const string Root = "Assets/Resources/CoastLoot";
        private const string Source = Root + "/CoastLoot.json";
        private const string Catalog = Root + "/Catalog.asset";
        private const string Menu = "Tools/Project Test/Coast Loot/";

        [MenuItem(Menu + "Sync JSON and prefabs")]
        public static void Generate()
        {
            AssetDatabase.ImportAsset(Source, ImportAssetOptions.ForceSynchronousImport);
            var raw = AssetDatabase.LoadAssetAtPath<TextAsset>(Source).text;
            var layout = Parse(raw, out var models);
            var catalog = Asset<CoastLootCatalog>(Catalog);
            string hash = Hash128.Compute(raw).ToString();
            bool refresh = catalog.sourceHash != hash;
            if (!AssetDatabase.IsValidFolder(Root + "/Tables")) AssetDatabase.CreateFolder(Root, "Tables");
            catalog.prefabs = models;
            catalog.tables = Array.ConvertAll(layout.tables, row =>
            {
                var table = Asset<CoastLootTable>(Root + "/Tables/Table_" + row.id + ".asset");
                if (refresh || table.data == null || string.IsNullOrEmpty(table.data.id))
                {
                    table.data = row;
                    EditorUtility.SetDirty(table);
                }
                return table;
            });
            catalog.sourceHash = hash;
            catalog.ApplyTables(layout);
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            Debug.Log($"Coast Loot · {models.Length} models, {layout.tables.Length} tables, " +
                $"{layout.buildings.Length} locations, {layout.containers.Length} containers.");
        }

        private static T Asset<T>(string path) where T : ScriptableObject
        {
            var value = AssetDatabase.LoadAssetAtPath<T>(path);
            if (value) return value;
            value = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(value, path);
            return value;
        }

        private static CoastLootLayout Parse(string raw, out GameObject[] models)
        {
            var layout = JsonUtility.FromJson<CoastLootLayout>(raw);
            if (layout == null) throw new InvalidDataException("Пустой JSON");
            layout.Validate();
            models = Array.ConvertAll(layout.models, key =>
            {
                var model = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Loot/Loot_" + key + ".prefab");
                if (!model || !model.GetComponent<BoxCollider>())
                    throw new InvalidDataException("Не найден префаб с BoxCollider · " + key);
                return model;
            });
            return layout;
        }

        [MenuItem(Menu + "Import JSON…")]
        public static void Import()
        {
            string file = EditorUtility.OpenFilePanel("Coast Loot", "", "json");
            if (string.IsNullOrEmpty(file)) return;
            var input = File.ReadAllText(file);
            Parse(input, out _);
            // Preserve any table edits made in the Inspector before replacing the packaged layout.
            if (File.Exists(Source))
            {
                var old = JsonUtility.FromJson<CoastLootLayout>(File.ReadAllText(Source));
                var catalog = AssetDatabase.LoadAssetAtPath<CoastLootCatalog>(Catalog);
                if (catalog) catalog.ApplyTables(old);
                Directory.CreateDirectory("Tools/LootEditor/Backups");
                File.WriteAllText("Tools/LootEditor/Backups/" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmssfff") +
                    ".json", JsonUtility.ToJson(old, true), new UTF8Encoding(false));
                if (catalog) { catalog.sourceHash = ""; EditorUtility.SetDirty(catalog); }
            }
            File.WriteAllText(Source, input, new UTF8Encoding(false));
            Generate();
        }

        [MenuItem(Menu + "Export JSON…")]
        public static void Export()
        {
            string file = EditorUtility.SaveFilePanel("Coast Loot", "", "CoastLoot", "json");
            if (string.IsNullOrEmpty(file)) return;
            Generate();
            var layout = JsonUtility.FromJson<CoastLootLayout>(File.ReadAllText(Source));
            AssetDatabase.LoadAssetAtPath<CoastLootCatalog>(Catalog).ApplyTables(layout);
            File.WriteAllText(file, JsonUtility.ToJson(layout, true), new UTF8Encoding(false));
        }
    }
}
