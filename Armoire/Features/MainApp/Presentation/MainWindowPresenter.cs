namespace Armoire.Features.MainApp.Presentation;

using Armoire.Features.ConflictEngine.Models;
using Armoire.Features.DiagnosticsUI.Presentation;
using Armoire.Features.ModDetails.Presentation;
using Armoire.Features.PenumbraIpc;
using Dalamud.Plugin;
using Dalamud.Utility;
using System;
using System.Collections.Generic;
using System.Linq;

public class MainWindowPresenter : IMainWindowPresenter {
    private readonly IPenumbraStatusPresenter statusPresenter;
    private readonly IConflictListPresenter conflictPresenter;
    private readonly IModDetailsPresenter modDetailsPresenter;
    private readonly IPenumbraClient penumbraClient;
    private readonly ArmoireConfiguration configuration;
    private readonly IDalamudPluginInterface pluginInterface;

    private string cachedModDirectory = string.Empty;
    private DateTime lastModDirectoryFetchUtc = DateTime.MinValue;
    private static readonly TimeSpan ModDirectoryCacheTtl = TimeSpan.FromSeconds(5);

    public string ConnectedCharacter => this.statusPresenter.ConnectedCharacter;
    public int TotalInstalledMods => this.statusPresenter.TotalIpcMods;
    public int ConfiguredMods => this.statusPresenter.ConfiguredMods;
    public int ActiveMods => this.statusPresenter.EnabledMods;
    public string MainCollectionName => this.statusPresenter.ActiveCollections.FirstOrDefault()?.Name ?? "Défaut";

    // We base the global count on the raw unresolved conflicts list
    public int IgnoredConflictsCount => this.conflictPresenter.UnresolvedConflicts.Count;
    public int ResolvedConflictsCount => this.configuration.ModifiedMods.Count;

    public string PenumbraModDirectory {
        get {
            var now = DateTime.UtcNow;
            if (string.IsNullOrEmpty(this.cachedModDirectory) || (now - this.lastModDirectoryFetchUtc) >= ModDirectoryCacheTtl) {
                this.cachedModDirectory = this.penumbraClient.GetModDirectory();
                this.lastModDirectoryFetchUtc = now;
            }
            return this.cachedModDirectory;
        }
    }
    public string PluginVersion => this.pluginInterface.Manifest.AssemblyVersion.ToString();
    public string PluginAuthor => this.pluginInterface.Manifest.Author;

    public string HomeSearchQuery { get; set; } = string.Empty;
    public string ResolvedSearchQuery { get; set; } = string.Empty;

    // Locally filtered list for the Home tab
    public IReadOnlyList<PenumbraMod> CurrentConflicts {
        get {
            var list = this.conflictPresenter.UnresolvedConflicts;
            if (string.IsNullOrWhiteSpace(this.HomeSearchQuery)) {
                return list;
            }

            return list.Where(m =>
                m.Name.Contains(this.HomeSearchQuery, StringComparison.OrdinalIgnoreCase) ||
                m.OverwrittenBy.Any(w => w.Contains(this.HomeSearchQuery, StringComparison.OrdinalIgnoreCase))
            ).ToList();
        }
    }

    // Locally filtered list for the Resolved tab
    public IReadOnlyDictionary<string, ModifiedModEntry> ResolvedMods {
        get {
            var dict = this.configuration.ModifiedMods;
            if (string.IsNullOrWhiteSpace(this.ResolvedSearchQuery)) {
                return dict;
            }

            return dict.Where(kvp => kvp.Value.ModName.Contains(this.ResolvedSearchQuery, StringComparison.OrdinalIgnoreCase))
                       .ToDictionary(kvp => kvp.Key, kvp => kvp.Value);
        }
    }

    public MainWindowPresenter(
        IPenumbraStatusPresenter statusPresenter,
        IConflictListPresenter conflictPresenter,
        IModDetailsPresenter modDetailsPresenter,
        IPenumbraClient penumbraClient,
        ArmoireConfiguration configuration,
        IDalamudPluginInterface pluginInterface) {
        this.statusPresenter = statusPresenter;
        this.conflictPresenter = conflictPresenter;
        this.modDetailsPresenter = modDetailsPresenter;
        this.penumbraClient = penumbraClient;
        this.configuration = configuration;
        this.pluginInterface = pluginInterface;
    }

    public void OpenConflictResolution(string modId) {
        this.modDetailsPresenter.Open(modId);
    }

    public void OpenDiscord() {
        Util.OpenLink("https://discord.gg/2pgppfVmCu");
    }

    public bool IsModActivelyPatched(string modId) => this.conflictPresenter.IsModActivelyPatched(modId);
    public void ResetMod(string modId) => this.conflictPresenter.ResetMod(modId);
    public void RestoreMod(string modId, Dictionary<string, string> swaps) => this.conflictPresenter.RestoreMod(modId, swaps);
    public void EquipMod(string modId) => this.modDetailsPresenter.EquipMod(modId);
}