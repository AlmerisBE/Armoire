namespace Armoire.Tests.Features.ModSwapper;

using Armoire.Features.LocalScanner;
using Armoire.Features.LocalScanner.Models;
using Armoire.Features.ModSwapper;
using Armoire.Features.ModSwapper.Engines;
using Armoire.Features.ModSwapper.Patchers;
using Armoire.Features.PenumbraIpc;
using Dalamud.Plugin.Services;
using NSubstitute;
using System;
using System.Collections.Generic;
using System.IO;
using Xunit;

public class ModSwapperServiceTests : IDisposable {
    private readonly string tempRootDirectory;
    private readonly string modFolderName;
    private readonly string tempModDirectory;
    private readonly IPluginLog mockLog;
    private readonly IModScannerManager mockScanner;
    private readonly IPenumbraClient mockPenumbra;
    private readonly ArmoireConfiguration mockConfiguration;

    // We instantiate the REAL JSON Engine to test the actual file manipulation logic
    private readonly JsonMutationEngine realJsonEngine;

    public ModSwapperServiceTests() {
        this.tempRootDirectory = Path.GetTempPath();
        this.modFolderName = "ArmoireTests_Swapper_" + Guid.NewGuid().ToString();
        this.tempModDirectory = Path.Combine(this.tempRootDirectory, this.modFolderName);

        Directory.CreateDirectory(this.tempModDirectory);

        this.mockLog = Substitute.For<IPluginLog>();
        this.mockScanner = Substitute.For<IModScannerManager>();
        this.mockPenumbra = Substitute.For<IPenumbraClient>();
        this.mockConfiguration = Substitute.For<ArmoireConfiguration>();

        this.mockPenumbra.GetModDirectory().Returns(this.tempRootDirectory);

        var fakeCache = new Dictionary<string, ArmoireModCacheEntry> {
            { this.modFolderName, new ArmoireModCacheEntry() }
        };
        this.mockScanner.ModCache.Returns(fakeCache);

        var mockBinaryPatcher = Substitute.For<IBinaryPatcher>();

        // Ensure the fake patcher returns a string so the JSON engine considers the file "patched"
        mockBinaryPatcher
            .PatchBinaryFile(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>())
            .Returns(callInfo => "patched_mock_file.mdl");

        this.realJsonEngine = new JsonMutationEngine(mockBinaryPatcher, this.mockLog);
    }

    public void Dispose() {
        if (Directory.Exists(this.tempModDirectory)) {
            Directory.Delete(this.tempModDirectory, true);
        }
    }

    [Fact]
    public void PerformSwap_WithOptionGroups_ReplacesPathsInAllJsonFiles() {
        // Arrange
        // Inject the REAL JsonEngine into the Swapper to test the integration
        var swapper = new ModSwapperService(this.mockScanner, this.mockLog, this.mockPenumbra, this.mockConfiguration, this.realJsonEngine);

        // 1. Create default_mod.json
        string defaultPath = Path.Combine(this.tempModDirectory, "default_mod.json");
        string defaultJson = @"{ ""Files"": { ""chara/equipment/e0123/model/c0101e0123_top.mdl"": ""custom.mdl"" } }";
        File.WriteAllText(defaultPath, defaultJson);

        // 2. Create group_001.json containing options
        string groupPath = Path.Combine(this.tempModDirectory, "group_001.json");
        string groupJson = @"{
            ""Name"": ""Colors"",
            ""Options"": [
                {
                    ""Name"": ""Red"",
                    ""Files"": { ""chara/equipment/e0123/material/v0001/mt_c0101e0123_top_a.mtrl"": ""red.mtrl"" }
                }
            ]
        }";
        File.WriteAllText(groupPath, groupJson);

        // Act
        bool result = swapper.PerformSwap(this.modFolderName, "top", "e0500");

        // Assert
        Assert.True(result);

        // Check default_mod.json
        Assert.True(File.Exists(defaultPath + ".armoire_bak"));
        string newDefault = File.ReadAllText(defaultPath);
        Assert.Contains("e0500_top.mdl", newDefault);

        // Check group_001.json
        Assert.True(File.Exists(groupPath + ".armoire_bak"));
        string newGroup = File.ReadAllText(groupPath);
        Assert.Contains("e0500_top", newGroup);
        Assert.DoesNotContain("e0123_top", newGroup);

        this.mockPenumbra.Received(1).ReloadMod(this.modFolderName);
    }

    [Fact]
    public void ResetMod_WithMultipleBackups_RestoresAllOriginalJsonFiles() {
        // Arrange
        var swapper = new ModSwapperService(this.mockScanner, this.mockLog, this.mockPenumbra, this.mockConfiguration, this.realJsonEngine);
        string defaultPath = Path.Combine(this.tempModDirectory, "default_mod.json");
        string groupPath = Path.Combine(this.tempModDirectory, "group_001.json");

        File.WriteAllText(defaultPath + ".armoire_bak", "ORIGINAL_DEFAULT");
        File.WriteAllText(defaultPath, "MODIFIED_DEFAULT");

        File.WriteAllText(groupPath + ".armoire_bak", "ORIGINAL_GROUP");
        File.WriteAllText(groupPath, "MODIFIED_GROUP");

        // Act
        bool result = swapper.ResetMod(this.modFolderName);

        // Assert
        Assert.True(result);

        Assert.Equal("ORIGINAL_DEFAULT", File.ReadAllText(defaultPath));
        Assert.False(File.Exists(defaultPath + ".armoire_bak"));

        Assert.Equal("ORIGINAL_GROUP", File.ReadAllText(groupPath));
        Assert.False(File.Exists(groupPath + ".armoire_bak"));

        this.mockPenumbra.Received(1).ReloadMod(this.modFolderName);
    }

    [Fact]
    public void ResetMod_WithCyclicTextureProviders_DoesNotStackOverflow() {
        // Arrange
        var swapper = new ModSwapperService(this.mockScanner, this.mockLog, this.mockPenumbra, this.mockConfiguration, this.realJsonEngine);

        this.mockConfiguration.ModifiedMods["ModA"] = new ModifiedModEntry {
            ModName = "Mod A",
            TextureProviders = new Dictionary<string, string> { { "top", "ModB" } }
        };
        this.mockConfiguration.ModifiedMods["ModB"] = new ModifiedModEntry {
            ModName = "Mod B",
            TextureProviders = new Dictionary<string, string> { { "top", "ModA" } }
        };

        // Act & Assert: must terminate cleanly without StackOverflowException
        bool result = swapper.ResetMod("ModA");
        Assert.False(result);
        Assert.False(this.mockConfiguration.ModifiedMods.ContainsKey("ModA"));
        Assert.False(this.mockConfiguration.ModifiedMods.ContainsKey("ModB"));
    }

    [Fact]
    public void PerformSwap_DoesNotBinaryPatchTextureFiles() {
        // Arrange
        var mockPatcher = Substitute.For<IBinaryPatcher>();
        mockPatcher
            .PatchBinaryFile(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>())
            .Returns("patched.mdl");

        var engine = new JsonMutationEngine(mockPatcher, this.mockLog);
        var swapper = new ModSwapperService(this.mockScanner, this.mockLog, this.mockPenumbra, this.mockConfiguration, engine);

        string defaultPath = Path.Combine(this.tempModDirectory, "default_mod.json");
        string defaultJson = @"{ ""Files"": {
            ""chara/equipment/e0123/model/c0101e0123_top.mdl"": ""custom.mdl"",
            ""chara/equipment/e0123/texture/v01_c0101e0123_top_d.tex"": ""custom_d.tex""
        } }";
        File.WriteAllText(defaultPath, defaultJson);

        // Act
        bool result = swapper.PerformSwap(this.modFolderName, "top", "e0500");

        // Assert
        Assert.True(result);
        mockPatcher.Received(1).PatchBinaryFile(this.tempModDirectory, "custom.mdl", "e0123", "e0500");
        mockPatcher.DidNotReceive().PatchBinaryFile(this.tempModDirectory, "custom_d.tex", Arg.Any<string>(), Arg.Any<string>());
    }
}