using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEngine;

namespace ProjectTest.Gameplay
{
    [Serializable]
    public sealed class CoastFloorPlan
    {
        public string id, title, area;
        public float x, y, z, yaw, width, depth, door;
        public float[] walls; // x1, z1, x2, z2 pairs for the offline plan view.
        public Vector3 ToWorld(float u, float v) =>
            new Vector3(x, y, z) + Quaternion.Euler(0, yaw, 0) * new Vector3(u, 0, v);
    }

    [Serializable]
    public sealed class CoastBoxPoint
    {
        public string id, building, model, table;
        public float x, z, yaw;
        public bool embedded;
    }

    [Serializable]
    public sealed class CoastBuildExclusion
    {
        public float x, z, yaw, width, depth;
        [NonSerialized] private float c, s;
        public void Cache() { c = Mathf.Cos(yaw * Mathf.Deg2Rad); s = Mathf.Sin(yaw * Mathf.Deg2Rad); }
        public bool Contains(Vector3 point)
        {
            float dx = point.x - x, dz = point.z - z;
            return Mathf.Abs(dx*c - dz*s) <= width*.5f && Mathf.Abs(dx*s + dz*c) <= depth*.5f;
        }
    }

    [Serializable]
    public sealed class CoastLootLayout
    {
        public int version;
        public string map;
        public string[] models;
        public CoastFloorPlan[] buildings;
        public CoastBoxPoint[] containers;
        public CoastTableData[] tables;
        public CoastBuildExclusion[] restricted;

        private static bool GoodKey(string key) => !string.IsNullOrEmpty(key) &&
            Regex.IsMatch(key, @"^[A-Za-z0-9_-]{1,96}$");
        private static bool Finite(float a) => !float.IsNaN(a) && !float.IsInfinity(a);

        public void Validate()
        {
            if (version != 1 || map != "ProjectTest_Coast" || buildings == null || buildings.Length == 0 ||
                containers == null || tables == null || tables.Length == 0 || models == null ||
                restricted == null || restricted.Length == 0)
                throw new InvalidDataException("Неверная версия или структура CoastLoot.json");
            var available = new HashSet<string>();
            foreach (var model in models)
                if (!GoodKey(model) || !available.Add(model)) throw new InvalidDataException("Модель " + model);
            var floors = new Dictionary<string, CoastFloorPlan>();
            foreach (var b in buildings)
            {
                if (b == null || !GoodKey(b.id) || !Finite(b.x) || !Finite(b.y) || !Finite(b.z) ||
                    !Finite(b.yaw) || !Finite(b.width) || !Finite(b.depth) || b.width <= 0 || b.depth <= 0)
                    throw new InvalidDataException("Ошибка плана здания " + b?.id);
                floors.Add(b.id, b);
            }
            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var t in tables)
            {
                if (t == null || !GoodKey(t.id) || !ids.Add(t.id) || string.IsNullOrWhiteSpace(t.title) ||
                    t.entries == null) throw new InvalidDataException("Ошибка таблицы " + t?.id);
                foreach (var e in t.entries)
                    if (e == null || ItemCatalog.Get(e.item) == null || !Finite(e.chance) || e.chance < 0 ||
                        e.chance > 100 || e.min < 1 || e.max < e.min || e.max > 9999 ||
                        (int)e.rarity < 0 || (int)e.rarity > 3)
                        throw new InvalidDataException("Ошибка строки " + t.id + " / " + e?.item);
            }
            var unique = new HashSet<string>();
            foreach (var p in containers)
                if (p == null || !GoodKey(p.id) || !unique.Add(p.id) || !GoodKey(p.building) ||
                    !floors.TryGetValue(p.building, out var b) || !ids.Contains(p.table) ||
                    !available.Contains(p.model) || !Finite(p.x) || !Finite(p.z) || !Finite(p.yaw) ||
                    Mathf.Abs(p.x) > b.width*.5f || Mathf.Abs(p.z) > b.depth*.5f)
                    throw new InvalidDataException("Ошибка точки " + p?.id);
            foreach (var r in restricted)
                if (r == null || !Finite(r.x) || !Finite(r.z) || !Finite(r.yaw) || !Finite(r.width) ||
                    !Finite(r.depth) || r.width <= 0 || r.depth <= 0)
                    throw new InvalidDataException("Ошибка зоны запрета строительства");
        }
    }

    public sealed class CoastLootCatalog : ScriptableObject
    {
        public string sourceHash;
        public GameObject[] prefabs;
        public CoastLootTable[] tables;

        public void ApplyTables(CoastLootLayout layout)
        {
            layout.tables = Array.ConvertAll(tables, t => t.data);
            layout.Validate();
        }
    }
}
