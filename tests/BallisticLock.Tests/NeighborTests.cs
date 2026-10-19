using System.Collections.Generic;
using BallisticLock;
using Xunit;

public class NeighborTests
{
    // Current target 20 m ahead of the camera, straight in front.
    private static readonly Candidate Current = new(0f, 0f, 1f, 20f);

    [Fact]
    public void Switches_to_the_creature_beside_the_target_not_a_far_one_that_looks_adjacent_on_screen()
    {
        var candidates = new List<Candidate>
        {
            new(3f, 30f, 1f, 55f),  // only 3° to the right on screen, but 36 m behind and away
            new(9f, 3f, 1f, 19f),   // 3 m to the right of the target
        };

        Assert.Equal(1, Neighbor.Pick(Current, candidates, 1, 15f));
    }

    [Fact]
    public void Ignores_creatures_outside_the_switch_radius()
    {
        var candidates = new List<Candidate> { new(20f, 25f, 1f, 30f) }; // 27 m from the target

        Assert.Equal(-1, Neighbor.Pick(Current, candidates, 1, 15f));
    }

    [Fact]
    public void Goes_left_with_dir_minus_one()
    {
        var candidates = new List<Candidate>
        {
            new(8f, 3f, 1f, 20f),   // right
            new(-8f, -3f, 1f, 20f), // left
        };

        Assert.Equal(1, Neighbor.Pick(Current, candidates, -1, 15f));
    }

    [Fact]
    public void Wraps_to_the_far_end_of_the_same_group_when_nothing_is_on_that_side()
    {
        var candidates = new List<Candidate>
        {
            new(-5f, -2f, 1f, 20f),  // left, near
            new(-12f, -5f, 1f, 20f), // left, far end of the group
            new(-40f, -30f, 1f, 30f), // left, but outside the group
        };

        Assert.Equal(1, Neighbor.Pick(Current, candidates, 1, 15f));
    }
}
