using System.Collections.Generic;
using BallisticLock;
using Xunit;

public class SpotRankingTests
{
    private readonly List<int> _order = new();

    [Fact]
    public void Aims_at_the_spot_that_takes_the_most_damage_first()
    {
        SpotRanking.Rank(100f, new List<float> { 150f, 200f }, _order);

        Assert.Equal(new[] { 1, 0 }, _order);
    }

    [Fact]
    public void Skips_spots_that_take_no_more_damage_than_the_body()
    {
        // A spot weak only to fire does nothing for a plain arrow: same damage as the body.
        SpotRanking.Rank(100f, new List<float> { 100f, 103f, 50f }, _order);

        Assert.Empty(_order);
    }

    [Fact]
    public void Nothing_to_aim_at_when_the_shot_does_no_damage_to_the_body()
    {
        SpotRanking.Rank(0f, new List<float> { 10f }, _order);

        Assert.Empty(_order);
    }
}
