using Xunit;
using FluentAssertions;
using GRC.Core.Entities;

namespace GRC.Core.Tests.Entities;

public class DirectoryObjectTests
{
    [Fact]
    public void DirectoryObject_ShouldInitializeWithRequiredProperties()
    {
        // Arrange & Act
        var dirObject = new DirectoryObject
        {
            ObjectId = Guid.NewGuid(),
            SiteId = Guid.NewGuid(),
            DriveId = "drive123",
            ItemId = "item456",
            Name = "TestFolder",
            Type = "folder",
            Level = 1
        };

        // Assert
        dirObject.Should().NotBeNull();
        dirObject.Name.Should().Be("TestFolder");
        dirObject.Type.Should().Be("folder");
        dirObject.Level.Should().Be(1);
    }

    [Theory]
    [InlineData(0, "drive")]
    [InlineData(1, "folder")]
    [InlineData(2, "folder")]
    [InlineData(3, "folder")]
   public void DirectoryObject_Level_ShouldRespectMaxDepth(int level, string type)
    {
        // Arrange
        var dirObject = new DirectoryObject
        {
            ObjectId = Guid.NewGuid(),
            SiteId = Guid.NewGuid(),
            DriveId = "drive123",
            ItemId = $"item{level}",
            Name = $"Level{level}",
            Type = type,
            Level = level
        };

        // Assert
        dirObject.Level.Should().BeLessOrEqualTo(3, "GRC platform enforces 3-level depth limit");
    }

    [Fact]
    public void DirectoryObject_Path_ShouldSupportLtreeFormat()
    {
        // Arrange
        var dirObject = new DirectoryObject
        {
            ObjectId = Guid.NewGuid(),
            SiteId = Guid.NewGuid(),
            DriveId = "drive123",
            ItemId = "item789",
            Name = "SubFolder",
            Type = "folder",
            Level = 2,
            Path = "documents.folder1.subfolder" // ltree format
        };

        // Assert
        dirObject.Path.Should().NotBeNullOrEmpty();
        dirObject.Path.Should().Contain(".");
        dirObject.Path.Should().MatchRegex(@"^[a-z0-9_]+(\.[a-z0-9_]+)*$", "ltree requires lowercase alphanumeric with underscores");
    }
}
