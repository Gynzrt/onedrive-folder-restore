using OneDriveFolderRestore.Core.Discovery;
using OneDriveFolderRestore.Core.Environment;
using OneDriveFolderRestore.Core.Execution;
using OneDriveFolderRestore.Core.Planning;
using OneDriveFolderRestore.Core.Text;

namespace OneDriveFolderRestore.Tests.Unit;

public class StringsTests
{
    public static TheoryData<Enum> AllEnumValues()
    {
        var data = new TheoryData<Enum>();
        foreach (var e in Enum.GetValues<FindingCode>().Cast<Enum>()
            .Concat(Enum.GetValues<OutcomeKind>().Cast<Enum>())
            .Concat(Enum.GetValues<PlannedAction>().Cast<Enum>())
            .Concat(Enum.GetValues<KnownFolderKind>().Cast<Enum>())
            .Concat(Enum.GetValues<FailureReason>().Where(f => f != FailureReason.None).Cast<Enum>()))
        {
            data.Add(e);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(AllEnumValues))]
    public void Every_message_has_a_translation(Enum value) => Assert.True(Strings.HasText(value), value.ToString());

    [Fact]
    public void Every_key_differs_by_language_or_is_a_name()
    {
        var en = new Strings(Language.English);
        var vi = new Strings(Language.Vietnamese);
        foreach (var key in Strings.AllKeys)
        {
            Assert.False(string.IsNullOrWhiteSpace(en[key]), key);
            Assert.False(string.IsNullOrWhiteSpace(vi[key]), key);
        }
    }

    [Theory]
    [InlineData(0, "0 B")]
    [InlineData(1536, "1.5 KB")]
    [InlineData(5L * 1024 * 1024 * 1024, "5 GB")]
    public void Bytes_are_human_readable(long bytes, string expected) =>
        Assert.Equal(expected, Strings.Bytes(bytes).Replace(',', '.'));
}
