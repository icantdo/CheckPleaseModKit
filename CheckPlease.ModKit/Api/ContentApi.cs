using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Il2CppCheckPlease;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;

namespace CheckPlease.ModKit
{
    /// <summary>
    /// Add new foods and upgrades at runtime. Call from <see cref="Game.Ready"/> or later.
    /// Registering an id that already exists returns the existing object (so it is safe to call twice).
    /// Ids are saved as plain strings: if a mod is removed later, its owned upgrades are ignored with a warning and nothing breaks.
    /// </summary>
    public static class ContentApi
    {
        // ---- Foods ----

        /// <summary>Creates a food and registers it in <c>GameConfig.foods</c>.</summary>
        /// <param name="unlockedByDefault">
        /// true: always on the menu. false: only appears after a recipe upgrade with an
        /// <see cref="UpgradeEffects.UnlockFood"/> effect (that upgrade is then sold in the shop), or at <paramref name="unlockStar"/> when no recipe is sold.
        /// </param>
        /// <param name="sprite">Null borrows the first existing food's sprite. See <see cref="SpriteApi"/>.</param>
        /// <param name="serveTemp">Full release only: how the dish is served (hot dishes cool down, cold ones melt).</param>
        public static FoodDefinition AddFood(
            string id, string displayName, int price, FoodType type, BaseIngredient ingredient,
            Sprite sprite = null, float cookTime = 8f, float eatTime = 10f,
            bool unlockedByDefault = true, BaseIngredient? secondIngredient = null,
            string unlockMapId = null, int unlockStar = 1, FoodTemperature? serveTemp = null)
        {
            var cfg = RequireConfig();
            var existing = cfg.GetFood(id);
            if (existing != null) { ModKitPlugin.Logger.LogWarning($"Food '{id}' already exists; returning existing."); return existing; }

            var f = Create<FoodDefinition>();
            f.name = "Food_" + id;
            f.id = id;
            f.displayName = displayName;
            f.sprite = sprite != null ? sprite : cfg.foods.Select(x => x?.sprite).FirstOrDefault(s => s != null);
            f.basePrice = price;
            f.cookTime = cookTime;
            f.eatTime = eatTime;
            f.unlockedByDefault = unlockedByDefault;
            f.unlockMapId = unlockMapId;
            f.unlockStar = unlockStar;
            f.foodType = type;
            f.baseIngredient = ingredient;
            f.hasSecondIngredient = secondIngredient.HasValue;
            if (secondIngredient.HasValue) f.secondIngredient = secondIngredient.Value;
            if (serveTemp.HasValue) f.serveTemp = serveTemp.Value;

            cfg.foods = new Il2CppReferenceArray<FoodDefinition>(cfg.foods.Concat(new[] { f }).ToArray());
            InvalidateLookups(cfg);
            ModKitPlugin.Logger.LogInfo($"Registered food '{id}'");
            return f;
        }

        // ---- Upgrades ----

        /// <summary>
        /// Creates an upgrade and adds it to a map's shop list.
        /// <see cref="UpgradeCategory.KitchenAndFood"/> upgrades are sold on the chef, other categories on the waiter.
        /// The shop shows at most two buttons per character at a time.
        /// </summary>
        /// <param name="mapId">Map to sell on, or null for every map.</param>
        public static UpgradeDefinition AddUpgrade(
            string mapId, string id, string displayName, string description, int cost,
            UpgradeCategory category, IEnumerable<UpgradeEffect> effects, Sprite icon = null,
            int requiredStars = 1, string prerequisiteId = null)
        {
            var cfg = RequireConfig();
            var existing = cfg.GetUpgrade(id);
            if (existing != null) { ModKitPlugin.Logger.LogWarning($"Upgrade '{id}' already exists; returning existing."); return existing; }

            var u = Create<UpgradeDefinition>();
            u.name = "Upg_" + id;
            u.upgradeId = id;
            u.displayName = displayName;
            u.description = description;
            u.icon = icon != null ? icon : FindAnyUpgradeIcon(cfg);
            u.category = category;
            u.cost = cost;
            u.requiredStars = requiredStars;
            u.prerequisiteId = prerequisiteId;
            u.effects = new Il2CppSystem.Collections.Generic.List<UpgradeEffect>();
            foreach (var e in effects ?? Enumerable.Empty<UpgradeEffect>()) u.effects.Add(e);

            int added = 0;
            foreach (var map in cfg.maps)
            {
                if (map == null || (mapId != null && map.mapId != mapId)) continue;
                map.upgrades.Add(u);
                added++;
            }
            if (added == 0) ModKitPlugin.Logger.LogWarning($"Upgrade '{id}' was not added to any map (mapId='{mapId}').");

            InvalidateLookups(cfg);
            // Re-apply owned upgrades: a purchase from an earlier session may only now resolve to a definition.
            UpgradeManager.Instance?.ApplyAllPurchased();
            ModKitPlugin.Logger.LogInfo($"Registered upgrade '{id}' on {added} map(s)");
            return u;
        }

        private static T Create<T>() where T : ScriptableObject
        {
            var o = ScriptableObject.CreateInstance(Il2CppType.Of<T>()).Cast<T>();
            o.hideFlags |= HideFlags.DontUnloadUnusedAsset;
            return o;
        }

        private static Sprite FindAnyUpgradeIcon(GameConfig cfg)
        {
            foreach (var x in cfg.characterUpgrades)
                if (x != null && x.icon != null) return x.icon;
            foreach (var m in cfg.maps)
            {
                if (m == null) continue;
                foreach (var x in Il2CppList.Items(m.upgrades))
                    if (x != null && x.icon != null) return x.icon;
            }
            return null;
        }

        // GameConfig builds its id -> definition dictionaries once and never refreshes them.
        private static void InvalidateLookups(GameConfig cfg)
        {
            cfg.foodById = null;
            cfg.upgradeById = null;
            cfg.mapById = null;
        }

        private static GameConfig RequireConfig() =>
            Game.Config ?? throw new InvalidOperationException("Game is not ready yet (use Game.Ready).");
    }

    /// <summary>Shortcuts for building <see cref="UpgradeEffect"/> lists.</summary>
    public static class UpgradeEffects
    {
        /// <summary>final stat = (base + add) * mult, combined with other upgrades.</summary>
        public static UpgradeEffect Stat(StatId stat, float add = 0f, float mult = 1f) =>
            new UpgradeEffect { type = UpgradeEffectType.ModifyStat, stat = stat, addValue = add, multValue = mult };

        /// <summary>Makes a food orderable. The shop shows this upgrade as the food's recipe.</summary>
        public static UpgradeEffect UnlockFood(FoodDefinition food) =>
            new UpgradeEffect { type = UpgradeEffectType.UnlockFood, food = food };

        /// <summary>Turns on a map object (a MapToggleObject id in the map prefab).</summary>
        public static UpgradeEffect EnableMapObject(string toggleId) =>
            new UpgradeEffect { type = UpgradeEffectType.EnableMapObject, mapObjectId = toggleId };
    }

    /// <summary>Helpers for the game's IL2CPP lists, which do not support LINQ or foreach directly.</summary>
    public static class Il2CppList
    {
        /// <summary>Enumerates an <c>Il2CppSystem.Collections.Generic.List</c> (null-safe).</summary>
        public static IEnumerable<T> Items<T>(Il2CppSystem.Collections.Generic.List<T> list)
        {
            if (list == null) yield break;
            for (int i = 0; i < list.Count; i++) yield return list[i];
        }

        /// <summary>Copies an <c>Il2CppSystem.Collections.Generic.List</c> into a regular <see cref="List{T}"/>.</summary>
        public static List<T> ToManaged<T>(Il2CppSystem.Collections.Generic.List<T> list) => Items(list).ToList();
    }

    /// <summary>Loading sprites for custom content.</summary>
    public static class SpriteApi
    {
        /// <summary>
        /// Draws a filled square with a darker border. If <paramref name="sizeLike"/> is given the sprite gets the same
        /// pixel size and pixels-per-unit, so it appears in the game at the same world size. Handy as a placeholder.
        /// </summary>
        public static Sprite Square(Color color, Sprite sizeLike = null)
        {
            int w = sizeLike != null ? Mathf.Max(16, (int)sizeLike.rect.width) : 128;
            int h = sizeLike != null ? Mathf.Max(16, (int)sizeLike.rect.height) : 128;
            float ppu = sizeLike != null ? sizeLike.pixelsPerUnit : 100f;
            int side = Mathf.Min(w, h);
            int x0 = (w - side) / 2 + side / 8, x1 = (w + side) / 2 - side / 8;
            int y0 = (h - side) / 2 + side / 8, y1 = (h + side) / 2 - side / 8;
            int border = Mathf.Max(2, side / 24);
            var border32 = (Color32)Color.Lerp(color, Color.black, 0.45f);
            var fill32 = (Color32)color;
            var pixels = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    if (x < x0 || x >= x1 || y < y0 || y >= y1) continue; // transparent
                    bool edge = x < x0 + border || x >= x1 - border || y < y0 + border || y >= y1 - border;
                    pixels[y * w + x] = edge ? border32 : fill32;
                }
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = "ModKit_Square" };
            tex.SetPixels32(new Il2CppStructArray<Color32>(pixels));
            tex.Apply();
            tex.hideFlags |= HideFlags.DontUnloadUnusedAsset;
            var s = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), ppu);
            s.hideFlags |= HideFlags.DontUnloadUnusedAsset;
            return s;
        }

        // The interop wrapper ImageConversion.LoadImage(Texture2D, byte[]) goes through Il2CppSystem.ReadOnlySpan<byte>.GetPinnableReference,
        // which does not exist in this game's mscorlib (MissingMethodException). Call the engine function underneath it directly.
        private static unsafe bool LoadImage(Texture2D tex, byte[] data)
        {
            if (data == null || data.Length == 0) return false;
            IntPtr native = UnityEngine.Object.MarshalledUnityObject.MarshalNotNull(tex);
            if (native == IntPtr.Zero) throw new InvalidOperationException("texture has no native object");
            fixed (byte* p = data)
            {
                var span = new UnityEngine.Bindings.ManagedSpanWrapper(p, data.Length);
                return ImageConversion.LoadImage_Injected(native, ref span, false);
            }
        }

        /// <summary>Loads a PNG file as a sprite (centered pivot). Returns null and logs if the file is missing or invalid.</summary>
        public static Sprite FromPng(string path, float pixelsPerUnit = 100f, Sprite fitTo = null)
        {
            try
            {
                if (!File.Exists(path)) { ModKitPlugin.Logger.LogWarning($"Sprite file not found: {path}"); return null; }
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = Path.GetFileNameWithoutExtension(path) };
                if (!LoadImage(tex, File.ReadAllBytes(path)))
                { ModKitPlugin.Logger.LogWarning($"Not a valid image: {path}"); return null; }
                tex.filterMode = FilterMode.Bilinear;
                tex.hideFlags |= HideFlags.DontUnloadUnusedAsset;
                if (fitTo != null) pixelsPerUnit = Mathf.Max(tex.width, tex.height) / (Mathf.Max(fitTo.rect.width, fitTo.rect.height) / fitTo.pixelsPerUnit); // same world size as fitTo
                var s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), pixelsPerUnit);
                s.hideFlags |= HideFlags.DontUnloadUnusedAsset;
                return s;
            }
            catch (Exception e)
            {
                ModKitPlugin.Logger.LogError($"Failed to load sprite '{path}': {e}");
                return null;
            }
        }
    }
}
