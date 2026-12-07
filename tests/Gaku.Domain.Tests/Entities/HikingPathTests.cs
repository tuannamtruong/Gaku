using FluentAssertions;
using Xunit;
using Gaku.Domain.Entities;
using Gaku.Domain.Enums;
using Gaku.Domain.ValueObjects;

namespace Gaku.Domain.Tests.Entities;

public class HikingPathTests
{
    private static readonly IReadOnlyList<Coordinates> TwoPoints = [new(46.60, 8.00), new(46.61, 8.01)];

    [Theory]
    [InlineData("strolling", DifficultyLevel.Easy)]
    [InlineData("hiking", DifficultyLevel.Easy)]
    [InlineData("mountain_hiking", DifficultyLevel.Moderate)]
    [InlineData("demanding_mountain_hiking", DifficultyLevel.Hard)]
    [InlineData("alpine_hiking", DifficultyLevel.Expert)]
    [InlineData("demanding_alpine_hiking", DifficultyLevel.Expert)]
    [InlineData("difficult_alpine_hiking", DifficultyLevel.Expert)]
    [InlineData(" Mountain_Hiking ", DifficultyLevel.Moderate)]
    public void DifficultyFromSacScale_KnownGrade_ReturnsLevel(string sacScale, DifficultyLevel expected) =>
        HikingPath.DifficultyFromSacScale(sacScale).Should().Be(expected);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("T3")]
    [InlineData("yes")]
    public void DifficultyFromSacScale_MissingOrUnknown_ReturnsNull(string? sacScale) =>
        HikingPath.DifficultyFromSacScale(sacScale).Should().BeNull();

    [Fact]
    public void Create_ValidData_DerivesDifficultyFromSacScale()
    {
        var path = HikingPath.Create("alps", 42, "Eiger Trail", "gravel", "demanding_mountain_hiking", TwoPoints);

        path.Region.Should().Be("alps");
        path.OsmId.Should().Be(42);
        path.Path.Should().HaveCount(2);
        path.Difficulty.Should().Be(DifficultyLevel.Hard);
    }

    [Fact]
    public void Create_OnePoint_ThrowsArgumentException()
    {
        var act = () => HikingPath.Create("alps", 42, null, null, null, [new Coordinates(46.6, 8.0)]);

        act.Should().Throw<ArgumentException>().WithParameterName("path");
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void Create_EmptyOrWhitespaceRegion_ThrowsArgumentException(string region)
    {
        var act = () => HikingPath.Create(region, 42, null, null, null, TwoPoints);

        act.Should().Throw<ArgumentException>();
    }
}
