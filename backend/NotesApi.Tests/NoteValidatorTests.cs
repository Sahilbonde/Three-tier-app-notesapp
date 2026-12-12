using Xunit;

public class NoteValidatorTests
{
    [Fact]
    public void ValidNote_ReturnsTrue()
        => Assert.True(NoteValidator.IsValid(new Note { Title = "Hello", Content = "World" }, out _));

    [Fact]
    public void EmptyTitle_ReturnsFalse()
        => Assert.False(NoteValidator.IsValid(new Note { Title = "  " }, out _));

    [Fact]
    public void LongTitle_ReturnsFalse()
        => Assert.False(NoteValidator.IsValid(new Note { Title = new string('a', 101) }, out _));

    [Fact]
    public void LongContent_ReturnsFalse()
        => Assert.False(NoteValidator.IsValid(new Note { Title = "ok", Content = new string('a', 2001) }, out _));

    [Fact]
    public void NullNote_ReturnsFalse()
        => Assert.False(NoteValidator.IsValid(null, out _));
}
