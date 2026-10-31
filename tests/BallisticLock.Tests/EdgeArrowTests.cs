using BallisticLock;
using Xunit;

public class EdgeArrowTests
{
    private const float W = 1920f, H = 1080f, Margin = 50f;

    [Fact]
    public void A_target_in_front_and_inside_the_screen_gets_no_arrow()
    {
        EdgePlacement p = EdgeArrow.Place(1000f, 300f, 20f, W, H, Margin);

        Assert.True(p.OnScreen);
    }

    [Fact]
    public void A_target_past_the_right_edge_gets_an_arrow_inside_the_margin_pointing_right()
    {
        EdgePlacement p = EdgeArrow.Place(2600f, 540f, 20f, W, H, Margin);

        Assert.False(p.OnScreen);
        Assert.Equal(W - Margin, p.X, 1);
        Assert.Equal(540f, p.Y, 1);
        Assert.Equal(0f, p.AngleDegrees, 1);
    }

    [Fact]
    public void A_target_behind_the_camera_points_the_opposite_way_to_its_mirrored_projection()
    {
        // Behind and to the left projects to the right of the centre; the player must turn left.
        EdgePlacement p = EdgeArrow.Place(1400f, 540f, -5f, W, H, Margin);

        Assert.False(p.OnScreen);
        Assert.Equal(Margin, p.X, 1);
        Assert.Equal(180f, System.Math.Abs(p.AngleDegrees), 1);
    }

    [Fact]
    public void A_target_straight_behind_still_gets_an_arrow_inside_the_screen()
    {
        EdgePlacement p = EdgeArrow.Place(960f, 540f, -5f, W, H, Margin);

        Assert.False(p.OnScreen);
        Assert.InRange(p.X, Margin, W - Margin);
        Assert.InRange(p.Y, Margin, H - Margin);
    }

    [Fact]
    public void A_far_diagonal_target_is_clamped_to_the_corner_and_keeps_its_direction()
    {
        EdgePlacement p = EdgeArrow.Place(1960f, 1580f, 20f, W, H, Margin); // 1000 px right, 1040 px up of the centre

        Assert.InRange(p.X, Margin, W - Margin);
        Assert.InRange(p.Y, Margin, H - Margin);
        Assert.Equal(46.1f, p.AngleDegrees, 0);
    }
}
