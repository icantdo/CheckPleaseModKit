using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using BepInEx;
using Il2CppCheckPlease;
using UnityEngine;

namespace CheckPlease.ModKit
{
    /// <summary>
    /// Loads data-only mods: every <c>mod.json</c> found under <c>BepInEx/plugins</c>.
    /// See docs/MODDING_JSON.md for the format. One bad entry is reported (mod name + path) and skipped; the rest still load.
    /// </summary>
    internal static class JsonModLoader
    {
        private sealed class Ctx
        {
            public string Id, Name, Dir;
            public int Errors, Warnings;
            public void Error(string path, string msg)
            {
                Errors++;
                ModKitPlugin.Logger.LogError($"[{Name}] {path}: {msg}");
            }
            /// <summary>A problem that does not stop the entry from loading (e.g. a missing image replaced by a placeholder).</summary>
            public void Warn(string path, string msg)
            {
                Warnings++;
                ModKitPlugin.Logger.LogWarning($"[{Name}] {path}: {msg}");
            }
        }

        public static void LoadAll()
        {
            string[] files;
            try { files = Directory.GetFiles(Paths.PluginPath, "mod.json", SearchOption.AllDirectories); }
            catch (Exception e) { ModKitPlugin.Logger.LogError($"Could not scan for mod.json: {e.Message}"); return; }

            foreach (var f in files.OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
            {
                try { LoadOne(f); }
                catch (Exception e) { ModKitPlugin.Logger.LogError($"Unexpected error loading {f}: {e}"); }
            }
        }

        private static void LoadOne(string file)
        {
            string dir = Path.GetDirectoryName(file);
            JsonObject root;
            try
            {
                root = JsonNode.Parse(File.ReadAllText(file), documentOptions: new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true }) as JsonObject;
                if (root == null) throw new Exception("the top level must be an object { ... }");
            }
            catch (Exception e) { ModKitPlugin.Logger.LogError($"[{dir}] mod.json is not valid JSON: {e.Message}"); return; }

            var ctx = new Ctx
            {
                Dir = dir,
                Id = Str(root, "id") ?? Path.GetFileName(dir),
            };
            ctx.Name = Str(root, "name") ?? ctx.Id;

            if (Bool(root, "enabled") == false)
            {
                ModKitPlugin.Logger.LogInfo($"[{ctx.Name}] disabled in mod.json, skipping.");
                return;
            }

            int foods = 0, upgrades = 0, stats = 0, balance = 0;

            // Order matters: balance and stats first, foods before upgrades (an upgrade may unlock a food from the same mod).
            if (root["balance"] is JsonObject bal) balance = LoadBalance(ctx, bal);
            if (root["stats"] is JsonArray st) stats = Each(ctx, "stats", st, LoadStat);
            if (root["foods"] is JsonArray fo) foods = Each(ctx, "foods", fo, LoadFood);
            if (root["upgrades"] is JsonArray up) upgrades = Each(ctx, "upgrades", up, LoadUpgrade);

            foreach (var key in root.Select(p => p.Key).Except(KnownKeys).ToList())
                ctx.Error(key, "unknown top-level key (ignored). Valid keys: " + string.Join(", ", KnownKeys));

            ModKitPlugin.Logger.LogInfo(
                $"[{ctx.Name}] loaded: {foods} food(s), {upgrades} upgrade(s), {stats} stat modifier(s), {balance} balance value(s)" +
                (ctx.Errors > 0 ? $", {ctx.Errors} problem(s) (see above)" : "") +
                (ctx.Warnings > 0 ? $", {ctx.Warnings} warning(s)" : ""));
        }

        private static readonly string[] KnownKeys = { "id", "name", "version", "author", "description", "enabled", "balance", "stats", "foods", "upgrades" };

        private static int Each(Ctx ctx, string section, JsonArray items, Action<Ctx, JsonObject, string> load)
        {
            int ok = 0;
            for (int i = 0; i < items.Count; i++)
            {
                string path = $"{section}[{i}]";
                if (!(items[i] is JsonObject o)) { ctx.Error(path, "must be an object { ... }"); continue; }
                int before = ctx.Errors;
                try { load(ctx, o, path); }
                catch (Exception e) { ctx.Error(path, e.Message); }
                if (ctx.Errors == before) ok++;
            }
            return ok;
        }

        // ---------- balance ----------

        private static int LoadBalance(Ctx ctx, JsonObject bal)
        {
            int n = 0;
            foreach (var p in bal.ToList())
            {
                string path = "balance." + p.Key;
                try
                {
                    var kind = Kind(p.Value);
                    if (kind == JsonValueKind.Object)
                    {
                        var scale = Num((JsonObject)p.Value, "scale");
                        if (scale == null) { ctx.Error(path, "object form must be { \"scale\": number }"); continue; }
                        BalanceApi.Scale(p.Key, (float)scale.Value);
                    }
                    else if (kind == JsonValueKind.True || kind == JsonValueKind.False) BalanceApi.Set(p.Key, kind == JsonValueKind.True);
                    else if (kind == JsonValueKind.Number) BalanceApi.Set(p.Key, Element(p.Value).GetDouble());
                    else { ctx.Error(path, "value must be a number, true/false, or { \"scale\": number }"); continue; }
                    n++;
                }
                catch (ArgumentException)
                {
                    ctx.Error(path, $"no such balance setting. Check spelling; see the list logged at startup (BalanceApi.Names).");
                }
                catch (Exception e) { ctx.Error(path, e.Message); }
            }
            return n;
        }

        // ---------- stats ----------

        private static void LoadStat(Ctx ctx, JsonObject o, string path)
        {
            var stat = ParseEnum<StatId>(ctx, o, "stat", path, required: true);
            float add = Float(o, "add") ?? 0f;
            float mult = Float(o, "mult") ?? 1f;
            // one modifier per (mod, stat); a second entry for the same stat replaces the first
            StatApi.SetModifier(ctx.Id, stat, add, mult);
        }

        // ---------- foods ----------

        private static void LoadFood(Ctx ctx, JsonObject o, string path)
        {
            string id = Req(ctx, o, "id", path);
            string name = Req(ctx, o, "name", path);
            int price = Int(o, "price") ?? throw new Exception($"{path}.price is required (a whole number)");
            var type = ParseEnum<FoodType>(ctx, o, "type", path, required: true);
            var ing = ParseEnum<BaseIngredient>(ctx, o, "ingredient", path, required: true);
            BaseIngredient? second = o["secondIngredient"] != null ? ParseEnum<BaseIngredient>(ctx, o, "secondIngredient", path, required: true) : (BaseIngredient?)null;

            var reference = Game.Config.foods.Select(f => f?.sprite).FirstOrDefault(s => s != null);
            Sprite sprite = LoadSprite(ctx, o, "sprite", path, reference);

            ContentApi.AddFood(
                id, name, price, type, ing, sprite,
                cookTime: Float(o, "cookTime") ?? 8f,
                eatTime: Float(o, "eatTime") ?? 10f,
                unlockedByDefault: Bool(o, "unlockedByDefault") ?? true,
                secondIngredient: second,
                unlockMapId: Str(o, "unlockMapId"),
                unlockStar: Int(o, "unlockStar") ?? 1,
                serveTemp: o["serveTemp"] != null ? ParseEnum<FoodTemperature>(ctx, o, "serveTemp", path, required: true) : (FoodTemperature?)null);
        }

        // ---------- upgrades ----------

        private static void LoadUpgrade(Ctx ctx, JsonObject o, string path)
        {
            string id = Req(ctx, o, "id", path);
            string name = Req(ctx, o, "name", path);
            int cost = Int(o, "cost") ?? throw new Exception($"{path}.cost is required (a whole number)");
            var category = ParseEnum<UpgradeCategory>(ctx, o, "category", path, required: true);

            string mapId = Str(o, "map");
            if (mapId != null && Game.Config.GetMap(mapId) == null)
                throw new Exception($"{path}.map: no map with id '{mapId}'. Valid: {string.Join(", ", Game.Config.maps.Where(m => m != null).Select(m => m.mapId))}");

            var effects = new List<UpgradeEffect>();
            if (o["effects"] is JsonArray arr)
                for (int i = 0; i < arr.Count; i++)
                {
                    string ep = $"{path}.effects[{i}]";
                    try
                    {
                        if (!(arr[i] is JsonObject eo)) throw new Exception("must be an object { ... }");
                        effects.Add(ParseEffect(ctx, eo, ep));
                    }
                    catch (Exception e) { ctx.Error(ep, e.Message); }
                }

            var reference = Game.Config.characterUpgrades.Select(u => u?.icon).FirstOrDefault(s => s != null);
            Sprite icon = LoadSprite(ctx, o, "icon", path, reference);

            ContentApi.AddUpgrade(
                mapId, id, name, Str(o, "description") ?? "", cost, category, effects, icon,
                requiredStars: Int(o, "requiredStars") ?? 1,
                prerequisiteId: Str(o, "prerequisite"));
        }

        private static UpgradeEffect ParseEffect(Ctx ctx, JsonObject o, string path)
        {
            string type = Req(ctx, o, "type", path);
            switch (type.ToLowerInvariant())
            {
                case "stat":
                    return UpgradeEffects.Stat(
                        ParseEnum<StatId>(ctx, o, "stat", path, required: true),
                        Float(o, "add") ?? 0f, Float(o, "mult") ?? 1f);
                case "unlockfood":
                    string foodId = Req(ctx, o, "food", path);
                    var food = Game.Config.GetFood(foodId)
                        ?? throw new Exception($"{path}.food: no food with id '{foodId}' (define it in \"foods\" or use a game food id)");
                    return UpgradeEffects.UnlockFood(food);
                case "enablemapobject":
                    return UpgradeEffects.EnableMapObject(Req(ctx, o, "object", path));
                default:
                    throw new Exception($"{path}.type: unknown effect '{type}'. Valid: Stat, UnlockFood, EnableMapObject");
            }
        }

        // ---------- helpers ----------

        private static JsonElement Element(JsonNode n) =>
            n is JsonValue v && v.TryGetValue(out JsonElement e) ? e : JsonSerializer.SerializeToElement(n);

        private static JsonValueKind Kind(JsonNode n) =>
            n == null ? JsonValueKind.Null : n is JsonObject ? JsonValueKind.Object : n is JsonArray ? JsonValueKind.Array : Element(n).ValueKind;

        private static string Str(JsonObject o, string key)
        {
            var n = o[key];
            var k = Kind(n);
            if (k == JsonValueKind.Null) return null;
            if (k != JsonValueKind.String) throw new Exception($"\"{key}\" must be text in quotes");
            return Element(n).GetString();
        }

        private static double? Num(JsonObject o, string key)
        {
            var n = o[key];
            var k = Kind(n);
            if (k == JsonValueKind.Null) return null;
            if (k != JsonValueKind.Number) throw new Exception($"\"{key}\" must be a number");
            return Element(n).GetDouble();
        }

        private static float? Float(JsonObject o, string key) => (float?)Num(o, key);

        private static int? Int(JsonObject o, string key)
        {
            var d = Num(o, key);
            if (d == null) return null;
            if (d.Value != Math.Floor(d.Value)) throw new Exception($"\"{key}\" must be a whole number");
            return (int)d.Value;
        }

        private static bool? Bool(JsonObject o, string key)
        {
            var k = Kind(o[key]);
            if (k == JsonValueKind.Null) return null;
            if (k != JsonValueKind.True && k != JsonValueKind.False) throw new Exception($"\"{key}\" must be true or false");
            return k == JsonValueKind.True;
        }

        private static string Req(Ctx ctx, JsonObject o, string key, string path)
        {
            var v = Str(o, key);
            if (string.IsNullOrWhiteSpace(v)) throw new Exception($"{path}.{key} is required");
            return v;
        }

        private static T ParseEnum<T>(Ctx ctx, JsonObject o, string key, string path, bool required) where T : struct
        {
            string s = Str(o, key);
            if (s == null)
            {
                if (required) throw new Exception($"{path}.{key} is required. Valid: {string.Join(", ", Enum.GetNames(typeof(T)))}");
                return default;
            }
            if (Enum.TryParse(s, ignoreCase: true, out T result) && Enum.IsDefined(typeof(T), result)) return result;
            throw new Exception($"{path}.{key}: '{s}' is not valid. Valid: {string.Join(", ", Enum.GetNames(typeof(T)))}");
        }

        /// <summary>Loads a PNG named by the JSON field relative to the mod folder. Falls back to a borrowed game sprite (null) on any problem.</summary>
        private static Sprite LoadSprite(Ctx ctx, JsonObject o, string key, string path, Sprite fitTo)
        {
            string file = Str(o, key);
            if (string.IsNullOrWhiteSpace(file)) return null;
            string full = Path.GetFullPath(Path.Combine(ctx.Dir, file));
            if (!full.StartsWith(Path.GetFullPath(ctx.Dir), StringComparison.OrdinalIgnoreCase))
            {
                ctx.Error($"{path}.{key}", "image path must stay inside the mod folder");
                return null;
            }
            var s = SpriteApi.FromPng(full, 100f, fitTo);
            if (s == null) ctx.Warn($"{path}.{key}", $"could not load image '{file}' (using a placeholder instead)");
            return s;
        }
    }
}
