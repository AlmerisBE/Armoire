namespace Armoire.Features.ModSwapper;

using Armoire.Features.LocalScanner;
using Armoire.Features.ModSwapper.Engines;
using Armoire.Features.PenumbraIpc;
using Dalamud.Plugin.Services;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

public class ModSwapperService : IModSwapperService {
    private readonly IModScannerManager scannerManager;
    private readonly IPluginLog pluginLog;
    private readonly IPenumbraClient penumbraClient;
    private readonly ArmoireConfiguration configuration;
    private readonly IJsonMutationEngine jsonEngine;

    public ModSwapperService(
        IModScannerManager scannerManager,
        IPluginLog pluginLog,
        IPenumbraClient penumbraClient,
        ArmoireConfiguration configuration,
        IJsonMutationEngine jsonEngine) {

        this.scannerManager = scannerManager;
        this.pluginLog = pluginLog;
        this.penumbraClient = penumbraClient;
        this.configuration = configuration;
        this.jsonEngine = jsonEngine;
    }

    public bool PerformSwap(string modId, string slotKey, string targetModelId, string textureProviderModId = "") {
        bool mainSwap = ExecuteSingleSwap(modId, slotKey, targetModelId);
        bool texSwap = false;

        if (!string.IsNullOrWhiteSpace(textureProviderModId)) {
            this.pluginLog.Info($"[ModSwapper] Executing secondary texture inheritance swap for {textureProviderModId}");
            texSwap = ExecuteSingleSwap(textureProviderModId, slotKey, targetModelId);
        }

        if (mainSwap || texSwap) {
            if (mainSwap && this.configuration.ModifiedMods.TryGetValue(modId, out var modEntry)) {
                if (!string.IsNullOrWhiteSpace(textureProviderModId)) {
                    modEntry.TextureProviders[slotKey] = textureProviderModId;
                } else {
                    modEntry.TextureProviders.Remove(slotKey);
                }
                this.configuration.Save();
            }

            this.penumbraClient.RedrawAll();
            return true;
        }

        return false;
    }

    private bool ExecuteSingleSwap(string targetModId, string slotKey, string targetModelId) {
        string rootDir = this.penumbraClient.GetModDirectory();
        if (string.IsNullOrEmpty(rootDir)) {
            return false;
        }

        string fullModPath = Path.Combine(rootDir, targetModId);
        if (!Directory.Exists(fullModPath)) {
            return false;
        }

        try {
            this.pluginLog.Info($"[ModSwapper] Patching {targetModId} ({slotKey} -> {targetModelId})");
            var jsonFiles = Directory.GetFiles(fullModPath, "*.json", SearchOption.TopDirectoryOnly);
            bool anyFilesChanged = false;

            foreach (var configFile in jsonFiles) {
                string fileName = Path.GetFileName(configFile);
                if (fileName.Equals("meta.json", StringComparison.OrdinalIgnoreCase)) {
                    continue;
                }

                string backupPath = configFile + ".armoire_bak";
                string jsonContent = File.ReadAllText(configFile);

                // Delegate the heavy lifting to the JSON engine
                if (this.jsonEngine.MutateModConfig(jsonContent, fullModPath, slotKey, targetModelId, out string newJsonContent)) {

                    if (!File.Exists(backupPath)) {
                        File.Copy(configFile, backupPath);
                    }

                    File.WriteAllText(configFile, newJsonContent);
                    anyFilesChanged = true;
                }
            }

            if (anyFilesChanged) {
                if (!this.configuration.ModifiedMods.TryGetValue(targetModId, out var modEntry)) {
                    string modName = this.scannerManager.ModCache.TryGetValue(targetModId, out var cache)
                        ? cache.ModName : targetModId;

                    modEntry = new ModifiedModEntry { ModName = modName };
                    this.configuration.ModifiedMods[targetModId] = modEntry;
                }

                modEntry.Swaps[slotKey] = targetModelId;
                this.configuration.Save();

                this.penumbraClient.ReloadMod(targetModId);
                return true;
            }

            return false;
        } catch (Exception ex) {
            this.pluginLog.Error(ex, $"[ModSwapper] Failed to perform swap for mod {targetModId}");
            return false;
        }
    }

    public bool ResetMod(string modId) {
        var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        bool anyRestored = ResetModInternal(modId, visited);

        if (anyRestored) {
            this.penumbraClient.RedrawAll();
        }

        return anyRestored;
    }

    private bool ResetModInternal(string modId, HashSet<string> visited) {
        if (string.IsNullOrEmpty(modId) || !visited.Add(modId)) {
            return false;
        }

        string rootDir = this.penumbraClient.GetModDirectory();
        if (string.IsNullOrEmpty(rootDir)) {
            return false;
        }

        // Capture linked texture providers before removing the current mod entry
        List<string> linkedProviders = [];
        if (this.configuration.ModifiedMods.TryGetValue(modId, out var modEntry)) {
            linkedProviders = modEntry.TextureProviders.Values
                .Where(p => !string.IsNullOrEmpty(p) && !p.Equals(modId, StringComparison.OrdinalIgnoreCase))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        // --- 1. LOCAL MOD CLEANUP ---
        string fullModPath = Path.Combine(rootDir, modId);
        bool localRestored = false;

        if (!Directory.Exists(fullModPath)) {
            if (this.configuration.ModifiedMods.Remove(modId)) {
                this.configuration.Save();
            }
        } else {
            var backupFiles = Directory.GetFiles(fullModPath, "*.armoire_bak", SearchOption.TopDirectoryOnly);

            if (backupFiles.Length == 0) {
                if (this.configuration.ModifiedMods.Remove(modId)) {
                    this.configuration.Save();
                }
            } else {
                try {
                    const string backupSuffix = ".armoire_bak";
                    foreach (var backupPath in backupFiles) {
                        string originalFilePath = backupPath.EndsWith(backupSuffix, StringComparison.OrdinalIgnoreCase)
                            ? backupPath[..^backupSuffix.Length]
                            : backupPath;
                        File.Copy(backupPath, originalFilePath, overwrite: true);
                        File.Delete(backupPath);
                    }

                    // Clean up all generated patched files (models, materials, imc, etc.)
                    var patchedFiles = Directory.GetFiles(fullModPath, "*_armoire.*", SearchOption.AllDirectories);
                    foreach (var file in patchedFiles) {
                        try {
                            File.Delete(file);
                        } catch (Exception ex) {
                            this.pluginLog.Warning(ex, $"[ModSwapper] Failed to delete patched file: {file}");
                        }
                    }

                    if (this.configuration.ModifiedMods.Remove(modId)) {
                        this.configuration.Save();
                    }

                    this.penumbraClient.ReloadMod(modId);
                    localRestored = true;
                } catch (Exception ex) {
                    this.pluginLog.Error(ex, $"[ModSwapper] Failed to restore backup for mod {modId}");
                }
            }
        }

        // --- 2. CASCADING RESET FOR TEXTURE PROVIDERS ---
        // Only reset a linked provider if no other modified mod still depends on it
        foreach (var providerId in linkedProviders) {
            bool stillReferenced = this.configuration.ModifiedMods.Values
                .Any(entry => entry.TextureProviders.Values.Any(p => p.Equals(providerId, StringComparison.OrdinalIgnoreCase)));

            if (!stillReferenced) {
                this.pluginLog.Info($"[ModSwapper] Cascading reset to linked texture provider: {providerId}");
                ResetModInternal(providerId, visited);
            }
        }

        return localRestored;
    }
}