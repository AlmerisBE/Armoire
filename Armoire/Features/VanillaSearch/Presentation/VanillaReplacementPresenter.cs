namespace Armoire.Features.VanillaSearch.Presentation;

using Armoire.Features.ConflictEngine.Models;
using Armoire.Features.GlamourerIpc;
using Armoire.Features.ModSwapper;
using Armoire.Features.VanillaSearch;
using Armoire.Features.VanillaSearch.Models;
using System;
using System.Collections.Generic;
using System.Linq;

public class VanillaReplacementPresenter : IVanillaReplacementPresenter {
    private readonly IVanillaSearchService searchService;
    private readonly IModSwapperService swapperService;
    private readonly IGlamourerClient glamourerClient;

    public bool IsVisible { get; set; } = false;

    private string searchName = string.Empty;
    public string SearchName {
        get => this.searchName;
        set {
            if (this.searchName != value) {
                this.searchName = value;
                this.isFilterDirty = true;
            }
        }
    }

    private string searchExpansion = string.Empty;
    public string SearchExpansion {
        get => this.searchExpansion;
        set {
            if (this.searchExpansion != value) {
                this.searchExpansion = value;
                this.isFilterDirty = true;
            }
        }
    }

    private string searchOrigin = string.Empty;
    public string SearchOrigin {
        get => this.searchOrigin;
        set {
            if (this.searchOrigin != value) {
                this.searchOrigin = value;
                this.isFilterDirty = true;
            }
        }
    }

    private string currentSlotKey = string.Empty;
    private string currentModId = string.Empty;
    private string currentTextureProviderId = string.Empty;
    private List<VanillaItem> availableItems = new();
    private List<VanillaItem> cachedFilteredItems = new();
    private bool isFilterDirty = true;

    public IReadOnlyList<VanillaItem> FilteredItems {
        get {
            if (this.isFilterDirty) {
                this.cachedFilteredItems = this.availableItems.Where(i =>
                    (string.IsNullOrWhiteSpace(this.searchName) || i.Name.Contains(this.searchName, StringComparison.OrdinalIgnoreCase)) &&
                    (string.IsNullOrWhiteSpace(this.searchExpansion) || i.ExpansionName.Contains(this.searchExpansion, StringComparison.OrdinalIgnoreCase)) &&
                    (string.IsNullOrWhiteSpace(this.searchOrigin) || i.Origin.Contains(this.searchOrigin, StringComparison.OrdinalIgnoreCase))
                ).ToList();
                this.isFilterDirty = false;
            }
            return this.cachedFilteredItems;
        }
    }

    public VanillaReplacementPresenter(
        IVanillaSearchService searchService,
        IModSwapperService swapperService,
        IGlamourerClient glamourerClient) {
        this.searchService = searchService;
        this.swapperService = swapperService;
        this.glamourerClient = glamourerClient;
    }

    public void Open(string slotKey, string modId, EffectiveCollectionState globalState, string textureProviderId = "") {
        this.currentSlotKey = slotKey;
        this.currentModId = modId;
        this.currentTextureProviderId = textureProviderId;

        // Reset all filters when opening the window
        this.SearchName = string.Empty;
        this.SearchExpansion = string.Empty;
        this.SearchOrigin = string.Empty;

        // Fetch eligible items immediately on open
        this.availableItems = this.searchService.GetAvailableReplacements(slotKey, globalState);
        this.isFilterDirty = true;
        this.IsVisible = true;
    }

    public void SelectReplacement(string targetModelId) {
        // Trigger the dual-strike swap logic
        bool success = this.swapperService.PerformSwap(
            this.currentModId,
            this.currentSlotKey,
            targetModelId,
            this.currentTextureProviderId
        );

        if (success) {
            this.IsVisible = false;
        }
    }

    public void EquipItemInGame(uint itemId) {
        this.glamourerClient.EquipItem(itemId, this.currentSlotKey);
    }
}