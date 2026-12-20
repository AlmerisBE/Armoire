namespace Armoire.Tests.Features.VanillaSearch;

using Armoire.Features.ConflictEngine.Models;
using Armoire.Features.GlamourerIpc;
using Armoire.Features.ModSwapper;
using Armoire.Features.VanillaSearch;
using Armoire.Features.VanillaSearch.Models;
using Armoire.Features.VanillaSearch.Presentation;
using NSubstitute;
using System.Collections.Generic;
using Xunit;

public class VanillaReplacementPresenterTests {
    [Fact]
    public void FilteredItems_CachesResultAndRecomputesWhenQueryChanges() {
        // Arrange
        var mockSearch = Substitute.For<IVanillaSearchService>();
        var mockSwapper = Substitute.For<IModSwapperService>();
        var mockGlamourer = Substitute.For<IGlamourerClient>();

        mockSearch.GetAvailableReplacements("top", Arg.Any<EffectiveCollectionState>()).Returns(new List<VanillaItem> {
            new() { ItemId = 1, Name = "Hempen Camise", ModelId = "e0001", ExpansionName = "A Realm Reborn", Origin = "Vendor" },
            new() { ItemId = 2, Name = "Neo Kingdom Coat", ModelId = "e0900", ExpansionName = "Dawntrail", Origin = "Raid" }
        });

        var presenter = new VanillaReplacementPresenter(mockSearch, mockSwapper, mockGlamourer);
        presenter.Open("top", "ModA", new EffectiveCollectionState());

        // Act: repeated reads without filter change return the exact same cached list instance
        var firstRead = presenter.FilteredItems;
        var secondRead = presenter.FilteredItems;

        Assert.Same(firstRead, secondRead);
        Assert.Equal(2, firstRead.Count);

        // Changing SearchName invalidates the cache
        presenter.SearchName = "Neo";
        var filtered = presenter.FilteredItems;

        Assert.Single(filtered);
        Assert.Equal("Neo Kingdom Coat", filtered[0].Name);
    }
}
