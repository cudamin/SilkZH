using SSMP.Game.Client.Entity.Component;
using Xunit;

namespace SSMP.Tests;

public class ChildPlacesTests {
    [Fact]
    public void The_first_places_are_sent() => Assert.True(ChildPlaces.Moved(null, [0f, 2f]));

    [Fact]
    public void A_child_moved_past_the_step_is_sent() => Assert.True(ChildPlaces.Moved([0f, 2f], [0f, 0.88f]));

    [Fact]
    public void A_child_still_is_not_sent() => Assert.False(ChildPlaces.Moved([1f, 0f], [1.005f, 0f]));

    [Fact]
    public void Another_number_of_children_is_sent() => Assert.True(ChildPlaces.Moved([1f, 0f], [1f, 0f, 2f, 2f]));
    [Fact]
    public void A_part_gone_twice_is_not_sent_again() =>
        Assert.False(ChildPlaces.Moved([float.NaN, 1f], [float.NaN, 1f]));

    [Fact]
    public void A_part_gone_since_is_sent() => Assert.True(ChildPlaces.Moved([0f, 1f], [float.NaN, 1f]));

    [Theory]
    [InlineData("Translate")]
    [InlineData("TranslateRandom")]
    [InlineData("AnimatePositionBy")]
    [InlineData("AnimateYPositionTo")]
    [InlineData("AnimateRotationToV2")]
    [InlineData("SetPosition2d")]
    [InlineData("SetPositionTemp")]
    [InlineData("RandomlyFlipScale")]
    [InlineData("FlipScale")]
    [InlineData("AnimateScaleTo")]
    [InlineData("FaceObjectV3")]
    [InlineData("FaceAngle")]
    public void A_mover_moves_what_it_names(string type) => Assert.True(ChildPlaces.MovesItsTarget(type));

    [Theory]
    [InlineData("GetPosition2d")]
    [InlineData("GetScale")]
    [InlineData("CheckFacingTarget")]
    [InlineData("GetFacing")]
    [InlineData("SetVelocityByScale")]
    [InlineData("AccelerateToXByScale")]
    [InlineData("SendEventByScale")]
    [InlineData("SetGravity2dScaleV2")]
    [InlineData("ActivateGameObject")]
    [InlineData("Tk2dPlayAnimation")]
    public void A_read_a_push_or_another_kind_moves_nothing(string type) => Assert.False(ChildPlaces.MovesItsTarget(type));
}
