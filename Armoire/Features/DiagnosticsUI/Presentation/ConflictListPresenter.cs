namespace Armoire.Features.DiagnosticsUI.Presentation;

using Armoire.Features.ConflictEngine;
using Armoire.Features.ConflictEngine.Models;
using Armoire.Features.ModDetails.Presentation;
using Armoire.Features.ModSwapper;
using Armoire.Features.PenumbraIpc;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

public class ConflictListPresenter : IConflictListPresenter, IDisposable {
    private readonly ArmoireConfiguration config;
    private readonly IModSwapperService swapperService;
    private readonly IPenumbraClient penumbraClient;
    private readonly IModDetailsPresenter modDetailsPresenter;
    private readonly IPenumbraSyncManager syncManager;

    public bool IsVisible { get; set; } = false;
    public string SearchQuery { get; set; } = string.Empty;

    private List<PenumbraMod> currentConflicts = new();
    private readonly Dictionary<string, bool> patchedStateCache = new(StringComparer.OrdinalIgnoreCase);
    private string cachedModDirectory = string.Empty;

    public IReadOnlyDictionary<string, ModifiedModEntry> FilteredModifiedMods {
        get {
            if (this.config.ModifiedMods.Count == 0) {
                return new Dictionary<string, ModifiedModEntry>();
            }

            return this.config.ModifiedMods
                .Where(kvp => string.IsNullOrWhiteSpace(this.SearchQuery) ||
                              kvp.Value.ModName.Contains(this.SearchQuery, StringComparison.OrdinalIgnoreCase))
                .ToDictionary(kvp => kvp.Key, kvp => kvp.Value);
        }
    }

    public IReadOnlyList<PenumbraMod> UnresolvedConflicts =>
        this.currentConflicts.Where(m => !this.config.ModifiedMods.ContainsKey(m.Id)).ToList();

    public IReadOnlyList<PenumbraMod> FilteredConflicts {
        get {
            return this.UnresolvedConflicts
                .Where(m => string.IsNullOrWhiteSpace(this.SearchQuery) ||
                            m.Name.Contains(this.SearchQuery, StringComparison.OrdinalIgnoreCase) ||
                            m.OverwrittenBy.Any(winner => winner.Contains(this.SearchQuery, StringComparison.OrdinalIgnoreCase)))
                .ToList();
        }
    }

    public ConflictListPresenter(
        ArmoireConfiguration config,
        IModSwapperService swapperService,
        IPenumbraClient penumbraClient,
        IModDetailsPresenter modDetailsPresenter,
        IPenumbraSyncManager syncManager) {
        this.config = config;
        this.swapperService = swapperService;
        this.penumbraClient = penumbraClient;
        this.modDetailsPresenter = modDetailsPresenter;
        this.syncManager = syncManager;

        // Automatically ingest live conflict data whenever Penumbra syncs
        this.syncManager.OnStatusUpdated += HandleStatusUpdated;
    }

    private void HandleStatusUpdated(PenumbraStatusResult? result) {
        this.patchedStateCache.Clear();
        this.cachedModDirectory = string.Empty;

        if (result != null) {
            UpdateLiveConflicts(result.ConflictingMods);
        } else {
            UpdateLiveConflicts(new List<PenumbraMod>());
        }
    }

    public void Open() {
        this.IsVisible = true;
        this.SearchQuery = string.Empty;
    }

    public void UpdateLiveConflicts(List<PenumbraMod> liveConflicts) {
        this.currentConflicts = liveConflicts ?? new List<PenumbraMod>();
    }

    public void OpenModDetails(string modId) {
        this.modDetailsPresenter.Open(modId);
    }

    public bool IsModActivelyPatched(string modId) {
        if (this.patchedStateCache.TryGetValue(modId, out bool cachedResult)) {
            return cachedResult;
        }

        if (string.IsNullOrEmpty(this.cachedModDirectory)) {
            this.cachedModDirectory = this.penumbraClient.GetModDirectory();
        }

        if (string.IsNullOrEmpty(this.cachedModDirectory)) {
            return false;
        }

        string fullModPath = Path.Combine(this.cachedModDirectory, modId);
        bool isPatched = Directory.Exists(fullModPath) &&
                         Directory.GetFiles(fullModPath, "*.armoire_bak", SearchOption.TopDirectoryOnly).Length > 0;

        this.patchedStateCache[modId] = isPatched;
        return isPatched;
    }

    public void ResetMod(string modId) {
        this.swapperService.ResetMod(modId);
        this.patchedStateCache.Clear();
    }

    public void RestoreMod(string modId, Dictionary<string, string> swaps) {
        foreach (var swapInfo in swaps) {
            // We pass an empty string for the texture provider fallback during a simple restore
            this.swapperService.PerformSwap(modId, swapInfo.Key, swapInfo.Value, string.Empty);
        }
        this.patchedStateCache.Remove(modId);
    }

    public void Dispose() {
        this.syncManager.OnStatusUpdated -= HandleStatusUpdated;
    }
}