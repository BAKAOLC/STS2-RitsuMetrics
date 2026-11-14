// SPDX-License-Identifier: MPL-2.0

using Godot;
using STS2RitsuMetrics.Ui;

namespace STS2RitsuMetrics.Tests
{
    public sealed class TooltipLayoutTests
    {
        [Theory]
        [InlineData(280f, 200f, 40f)]
        [InlineData(280f, 40f, 200f)]
        [InlineData(500f, 330f, 160f)]
        public void FittingTextGetsEnoughWidthInBothColumns(float available, float label, float value)
        {
            var result = DashboardTooltipCard.TooltipColumnWidths(available, label, value);
            Assert.True(result.Left >= label);
            Assert.True(result.Right >= value);
            Assert.Equal(available, result.Left + result.Right);
        }

        [Fact]
        public void LongValueReceivesMoreRoomWithoutExceedingCardWidth()
        {
            var result = DashboardTooltipCard.TooltipColumnWidths(280f, 100f, 400f);
            Assert.True(result.Right > result.Left);
            Assert.Equal(280f, result.Left + result.Right);
        }

        [Theory]
        [InlineData(500f, 0f, 340f, 200f)]
        [InlineData(0f, 0f, 340f, 200f)]
        [InlineData(250f, 200f, 340f, 200f)]
        [InlineData(20f, 20f, 800f, 200f)]
        [InlineData(20f, 380f, 800f, 200f)]
        [InlineData(100f, 20f, 640f, 560f)]
        public void TooltipStaysOutsideEntireWindowAndInsideViewport(float x, float y, float width, float height)
        {
            var window = new Rect2(x, y, width, height);
            var viewport = new Vector2(860f, 600f);
            var bounds = DashboardTooltipCard.TooltipBounds(window, new(280f, 300f), viewport);

            Assert.True(bounds.Size is { X: > 0f, Y: > 0f });
            Assert.False(bounds.Intersects(window));
            Assert.True(new Rect2(Vector2.Zero, viewport).Encloses(bounds));
        }
    }
}
