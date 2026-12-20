namespace Armoire.Features.VanillaSearch;

using Armoire.Core.Localization;
using Armoire.Features.ConflictEngine.Models;
using Armoire.Features.LocalScanner;
using Armoire.Features.VanillaSearch.Models;
using Dalamud.Plugin.Services;
using Lumina.Excel.Sheets;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

public class VanillaSearchService : IVanillaSearchService {
    private readonly IDataManager dataManager;
    private readonly IModScannerManager scannerManager;
    private readonly ILocalizationService loc;

    // Caches for fast cross-referencing
    private readonly HashSet<uint> craftedItemIds = [];

    public VanillaSearchService(IDataManager dataManager, IModScannerManager scannerManager, ILocalizationService loc) {
        this.dataManager = dataManager;
        this.scannerManager = scannerManager;
        this.loc = loc;
        InitializeMetadataCaches();
    }

    private void InitializeMetadataCaches() {
        var recipeSheet = this.dataManager.GetExcelSheet<Recipe>();
        if (recipeSheet != null) {
            foreach (var recipe in recipeSheet) {
                if (recipe.ItemResult.RowId > 0) {
                    this.craftedItemIds.Add(recipe.ItemResult.RowId);
                }
            }
        }
    }

    public List<VanillaItem> GetAvailableReplacements(string slotKey, EffectiveCollectionState globalState) {
        var results = new List<VanillaItem>();
        var itemSheet = this.dataManager.GetExcelSheet<Item>();
        if (itemSheet == null) {
            return results;
        }

        var blockedModelIds = GetModifiedModelIds(slotKey, globalState);
        var seenModelIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var item in itemSheet) {
            if (item.ModelMain == 0 || string.IsNullOrEmpty(item.Name.ExtractText())) {
                continue;
            }

            var slot = item.EquipSlotCategory.Value;
            if (!MatchesSlotKey(slot, slotKey)) {
                continue;
            }

            ushort primaryId = (ushort)item.ModelMain;
            string prefix = (slot.MainHand == 1 || slot.OffHand == 1) ? "w" :
                            (slot.Ears == 1 || slot.Neck == 1 || slot.Wrists == 1 || slot.FingerR == 1 || slot.FingerL == 1) ? "a" : "e";
            string modelId = $"{prefix}{primaryId:D4}";

            if (blockedModelIds.Contains(modelId) || !seenModelIds.Add(modelId)) {
                continue;
            }

            results.Add(new VanillaItem {
                ItemId = item.RowId,
                Name = item.Name.ExtractText(), // Keep pure raw name string
                ModelId = modelId,
                IconId = item.Icon,
                ExpansionName = GetExpansionName(item.LevelEquip),
                Origin = DeduceItemOrigin(item),
                EquipLevel = item.LevelEquip,
                ItemLevel = item.LevelItem.RowId
            });
        }

        return results.OrderBy(i => i.Name).ToList();
    }

    private string DeduceItemOrigin(Item item) {
        if (this.craftedItemIds.Contains(item.RowId)) {
            return this.loc.GetString("Origin_Crafted");
        }

        if (item.IsUntradable) {
            if (item.Rarity == 3) {
                return this.loc.GetString("Origin_Raid");
            }

            if (item.Rarity == 2) {
                return this.loc.GetString("Origin_Dungeon");
            }

            return this.loc.GetString("Origin_Quest");
        }
        return this.loc.GetString("Origin_Vendor");
    }

    private HashSet<string> GetModifiedModelIds(string slotKey, EffectiveCollectionState globalState) {
        var modifiedIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var pattern = (slotKey == "wpn" || slotKey == "sub")
            ? @"chara/weapon/(w\d{4})/"
            : $@"([ewa]\d{{4}})_{Regex.Escape(slotKey)}(?:[._/]|$)";
        var regex = new Regex(pattern, RegexOptions.IgnoreCase);

        foreach (var mod in globalState.EffectiveMods.Values.Where(m => m.IsEnabled)) {
            if (!this.scannerManager.ModCache.TryGetValue(mod.Id, out var cache)) {
                continue;
            }

            ExtractModelsFromPaths(cache.ModifiedGamePaths, regex, modifiedIds);
            foreach (var group in cache.OptionGroups.Values) {
                foreach (var optionPaths in group.OptionPaths) {
                    ExtractModelsFromPaths(optionPaths, regex, modifiedIds);
                }
            }
        }
        return modifiedIds;
    }

    private void ExtractModelsFromPaths(IEnumerable<string> paths, Regex regex, HashSet<string> modifiedIds) {
        foreach (var path in paths) {
            var match = regex.Match(path);
            if (match.Success && match.Groups[1].Success) {
                modifiedIds.Add(match.Groups[1].Value);
            }
        }
    }

    private bool MatchesSlotKey(EquipSlotCategory slot, string slotKey) {
        return slotKey switch {
            "wpn" => slot.MainHand == 1,
            "sub" => slot.OffHand == 1,
            "met" => slot.Head == 1,
            "top" => slot.Body == 1,
            "glv" => slot.Gloves == 1,
            "dwn" => slot.Legs == 1,
            "sho" => slot.Feet == 1,
            "ear" => slot.Ears == 1,
            "nek" => slot.Neck == 1,
            "wrs" => slot.Wrists == 1,
            "rir" => slot.FingerR == 1,
            "ril" => slot.FingerL == 1,
            _ => false
        };
    }

    /// <summary>
    /// Approximates the expansion based on the required equip level.
    /// </summary>
    private string GetExpansionName(byte equipLevel) {
        if (equipLevel <= 50) {
            return this.loc.GetString("Exp_ARR");
        }

        if (equipLevel <= 60) {
            return this.loc.GetString("Exp_HW");
        }

        if (equipLevel <= 70) {
            return this.loc.GetString("Exp_SB");
        }

        if (equipLevel <= 80) {
            return this.loc.GetString("Exp_ShB");
        }

        if (equipLevel <= 90) {
            return this.loc.GetString("Exp_EW");
        }

        return this.loc.GetString("Exp_DT");
    }
}