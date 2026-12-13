using CodeSmellAuditor.Core;
using Xunit;

namespace CodeSmellAuditor.Tests;

public class StorageLayoutTests
{
    [Fact]
    public void ResolveArchitectureRulesPath_AppendsArchitectureFolder()
    {
        string resolved = StorageLayout.ArchitectureRulesPath(@"D:\Storage\Rules");

        Assert.Equal(Path.Combine(@"D:\Storage\Rules", "Architecture"), resolved);
    }

    [Fact]
    public void ResolveStackRulesPath_AppendsStacksFolderAndName()
    {
        string resolved = StorageLayout.StackRulesPath(@"D:\Storage\Rules", "Unity");

        Assert.Equal(Path.Combine(@"D:\Storage\Rules", "Stacks", "Unity"), resolved);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void ResolveStackRulesPath_RejectsEmptyName(string stackName)
    {
        Assert.Throws<ArgumentException>(() =>
            StorageLayout.StackRulesPath(@"D:\Storage\Rules", stackName));
    }

    [Theory]
    [InlineData("../Unity")]
    [InlineData("Unity/Extra")]
    [InlineData(@"Unity\Extra")]
    public void ResolveStackRulesPath_RejectsPathTraversal(string stackName)
    {
        Assert.Throws<ArgumentException>(() =>
            StorageLayout.StackRulesPath(@"D:\Storage\Rules", stackName));
    }
}
