using System.Reflection;
using System.Runtime.InteropServices;
using OneDriveFolderRestore.Core;

namespace OneDriveFolderRestore.Tests.Unit;

public class HardeningTests
{
    [Fact]
    public void Native_libraries_are_loaded_only_from_System32()
    {
        var attribute = typeof(RestoreService).Assembly.GetCustomAttribute<DefaultDllImportSearchPathsAttribute>();
        Assert.NotNull(attribute);
        Assert.Equal(DllImportSearchPath.System32, attribute.Paths);
    }
}
