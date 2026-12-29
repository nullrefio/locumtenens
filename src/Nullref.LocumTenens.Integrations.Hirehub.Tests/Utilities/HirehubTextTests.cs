namespace Nullref.LocumTenens.Integrations.Hirehub.Tests.Utilities;

public class HirehubTextTests
{
    [Fact]
    public void Clip_ValueLongerThanMax_EndsWithEllipsisAtMax()
    {
        // Arrange
        var value = new string('a', 50);

        // Act
        var clipped = HirehubText.Clip(value, 10);

        // Assert
        Assert.Equal(10, clipped!.Length);
        Assert.EndsWith("…", clipped);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Clip_BlankValue_ReturnsNull(string? value)
        => Assert.Null(HirehubText.Clip(value, 10));

    [Fact]
    public void Clip_ValueWithinMax_ReturnsTrimmedValue()
        => Assert.Equal("hello", HirehubText.Clip("  hello ", 10));

    [Fact]
    public void PlainText_Markup_IsStrippedAndParagraphsKept()
    {
        // Act
        var text = HirehubText.PlainText("<p>First&nbsp;line &amp; more</p><p>Second</p>line<br/>three");

        // Assert
        Assert.Equal("First line & more\nSecond\nline\nthree", text);
    }

    [Fact]
    public void ToUtc_UnspecifiedKind_IsTreatedAsUtc()
    {
        // Arrange
        var value = new DateTime(2026, 9, 30, 12, 0, 0, DateTimeKind.Unspecified);

        // Act
        var utc = HirehubText.ToUtc(value);

        // Assert
        Assert.Equal(TimeSpan.Zero, utc.Offset);
        Assert.Equal(12, utc.Hour);
    }

    [Fact]
    public void ExternalId_IsTheRowId_AndWithinHirehubsAllowedCharacters()
    {
        // Arrange
        var id = Guid.NewGuid();

        // Act
        var external = HirehubExternalId.For(id);

        // Assert
        Assert.Equal(id.ToString(), external);
        Assert.Matches("^[A-Za-z0-9._:-]{1,100}$", external);
    }
}
