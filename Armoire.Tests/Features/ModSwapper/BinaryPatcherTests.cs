namespace Armoire.Tests.Features.ModSwapper;

using Armoire.Features.ModSwapper.Patchers;
using Dalamud.Plugin.Services;
using NSubstitute;
using System;
using System.IO;
using System.Text;
using Xunit;

public class BinaryPatcherTests : IDisposable {
    private readonly string tempDir;
    private readonly IPluginLog mockLog;

    public BinaryPatcherTests() {
        this.tempDir = Path.Combine(Path.GetTempPath(), "ArmoireTests_BinaryPatcher_" + Guid.NewGuid());
        Directory.CreateDirectory(this.tempDir);
        this.mockLog = Substitute.For<IPluginLog>();
    }

    public void Dispose() {
        if (Directory.Exists(this.tempDir)) {
            Directory.Delete(this.tempDir, true);
        }
    }

    [Fact]
    public void PatchBinaryFile_WithMismatchedLengths_ReturnsOriginalWithoutWriting() {
        // Arrange
        var patcher = new BinaryPatcher(this.mockLog);
        string relPath = "test.mdl";
        File.WriteAllBytes(Path.Combine(this.tempDir, relPath), Encoding.ASCII.GetBytes("header_e0123_footer"));

        // Act
        string result = patcher.PatchBinaryFile(this.tempDir, relPath, "e0123", "e012345");

        // Assert
        Assert.Equal(relPath, result);
        Assert.Single(Directory.GetFiles(this.tempDir));
    }

    [Fact]
    public void PatchBinaryFile_ReplacesOnlyFinalExtensionAndModelId() {
        // Arrange
        var patcher = new BinaryPatcher(this.mockLog);
        string subDir = Path.Combine(this.tempDir, "my.mdl.folder");
        Directory.CreateDirectory(subDir);
        string relPath = Path.Combine("my.mdl.folder", "mesh.mdl");
        File.WriteAllBytes(Path.Combine(this.tempDir, relPath), Encoding.ASCII.GetBytes("abc_e0123_xyz"));

        // Act
        string result = patcher.PatchBinaryFile(this.tempDir, relPath, "e0123", "e0500");

        // Assert
        Assert.Equal(Path.Combine("my.mdl.folder", "mesh_e0500_armoire.mdl"), result);
        string patchedContent = Encoding.ASCII.GetString(File.ReadAllBytes(Path.Combine(this.tempDir, result)));
        Assert.Equal("abc_e0500_xyz", patchedContent);
    }
}
