namespace Armoire.Tests.Features.DiagnosticsUI;

using Armoire.Features.ConflictEngine;
using Armoire.Features.ConflictEngine.Models;
using Armoire.Features.DiagnosticsUI.Presentation;
using Armoire.Features.ModDetails.Presentation;
using Armoire.Features.ModSwapper;
using Armoire.Features.PenumbraIpc;
using NSubstitute;
using System;
using System.IO;
using Xunit;

public class ConflictListPresenterTests : IDisposable {
    private readonly string tempDir;
    private readonly IPenumbraClient mockPenumbra;
    private readonly IPenumbraSyncManager mockSync;
    private readonly IModSwapperService mockSwapper;
    private readonly IModDetailsPresenter mockDetails;
    private readonly ArmoireConfiguration config;

    public ConflictListPresenterTests() {
        this.tempDir = Path.Combine(Path.GetTempPath(), "ArmoireTests_ConflictPresenter_" + Guid.NewGuid());
        Directory.CreateDirectory(this.tempDir);

        this.mockPenumbra = Substitute.For<IPenumbraClient>();
        this.mockPenumbra.GetModDirectory().Returns(this.tempDir);
        this.mockSync = Substitute.For<IPenumbraSyncManager>();
        this.mockSwapper = Substitute.For<IModSwapperService>();
        this.mockDetails = Substitute.For<IModDetailsPresenter>();
        this.config = new ArmoireConfiguration();
    }

    public void Dispose() {
        if (Directory.Exists(this.tempDir)) {
            Directory.Delete(this.tempDir, true);
        }
    }

    [Fact]
    public void IsModActivelyPatched_CachesResultUntilInvalidated() {
        // Arrange
        string modDir = Path.Combine(this.tempDir, "ModA");
        Directory.CreateDirectory(modDir);
        File.WriteAllText(Path.Combine(modDir, "default_mod.json.armoire_bak"), "{}");

        using var presenter = new ConflictListPresenter(this.config, this.mockSwapper, this.mockPenumbra, this.mockDetails, this.mockSync);

        // Act: call multiple times (simulating multiple ImGui frames)
        bool first = presenter.IsModActivelyPatched("ModA");
        bool second = presenter.IsModActivelyPatched("ModA");

        // Assert: Penumbra IPC was only queried once
        Assert.True(first);
        Assert.True(second);
        this.mockPenumbra.Received(1).GetModDirectory();

        // Invalidate via ResetMod and remove backup file
        File.Delete(Path.Combine(modDir, "default_mod.json.armoire_bak"));
        presenter.ResetMod("ModA");

        Assert.False(presenter.IsModActivelyPatched("ModA"));
    }
}
