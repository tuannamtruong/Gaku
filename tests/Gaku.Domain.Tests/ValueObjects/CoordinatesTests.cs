using FluentAssertions;
using Xunit;
using Gaku.Domain.ValueObjects;

namespace Gaku.Domain.Tests.ValueObjects;

public class CoordinatesTests
{
    [Fact]
    public void Constructor_ValidLatitudeAndLongitude_SetsProperties()
    {
        var coordinates = new Coordinates(48.8566, 2.3522);

        coordinates.Latitude.Should().Be(48.8566);
        coordinates.Longitude.Should().Be(2.3522);
    }

    [Theory]
    [InlineData(-91)]
    [InlineData(91)]
    public void Constructor_InvalidLatitude_ThrowsArgumentOutOfRangeException(double invalidLatitude)
    {
        var act = () => new Coordinates(invalidLatitude, 0);
        act.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("latitude");
    }

    [Theory]
    [InlineData(-181)]
    [InlineData(181)]
    public void Constructor_InvalidLongitude_ThrowsArgumentOutOfRangeException(double invalidLongitude)
    {
        var act = () => new Coordinates(0, invalidLongitude);
        act.Should().Throw<ArgumentOutOfRangeException>().WithParameterName("longitude");
    }

    [Fact]
    public void DistanceToKm_ParisToLondon_ReturnsApproximately340Km()
    {
        var paris = new Coordinates(48.8566, 2.3522);
        var london = new Coordinates(51.5074, -0.1278);

        double distanceKm = paris.DistanceToKm(london);

        distanceKm.Should().BeApproximately(340, 5);
    }

    [Fact]
    public void Equals_SameValues_ReturnsTrue()
    {
        var a = new Coordinates(46.0, 7.0);
        var b = new Coordinates(46.0, 7.0);

        a.Should().Be(b);
    }
}
