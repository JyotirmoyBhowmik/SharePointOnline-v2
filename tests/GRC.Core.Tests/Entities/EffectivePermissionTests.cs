using Xunit;
using FluentAssertions;
using GRC.Core.Entities;

namespace GRC.Core.Tests.Entities;

public class EffectivePermissionTests
{
    [Fact]
    public void EffectivePermission_ShouldTrackGrantedVia()
    {
        // Arrange & Act
        var directPermission = new EffectivePermission
        {
            Id = Guid.NewGuid(),
            SiteId = Guid.NewGuid(),
            ObjectId = Guid.NewGuid(),
            PrincipalId = Guid.NewGuid(),
            PermissionLevel = "Full Control",
            GrantedVia = "Direct",
            DetectedAt = DateTime.UtcNow
        };

        var groupPermission = new EffectivePermission
        {
            Id = Guid.NewGuid(),
            SiteId = Guid.NewGuid(),
            ObjectId = Guid.NewGuid(),
            PrincipalId = Guid.NewGuid(),
            PermissionLevel = "Read",
            GrantedVia = "AADGroup:IT-Department",
            DetectedAt = DateTime.UtcNow
        };

        // Assert
        directPermission.GrantedVia.Should().Be("Direct");
        groupPermission.GrantedVia.Should().StartWith("AADGroup:");
    }

    [Theory]
    [InlineData("Read")]
    [InlineData("Contribute")]
    [InlineData("Full Control")]
    [InlineData("Edit")]
    public void EffectivePermission_ShouldSupportStandardSharePointRoles(string permissionLevel)
    {
        // Arrange & Act
        var permission = new EffectivePermission
        {
            Id = Guid.NewGuid(),
            SiteId = Guid.NewGuid(),
            ObjectId = Guid.NewGuid(),
            PrincipalId = Guid.NewGuid(),
            PermissionLevel = permissionLevel,
            GrantedVia = "Direct",
            DetectedAt = DateTime.UtcNow
        };

        // Assert
        permission.PermissionLevel.Should().Be(permissionLevel);
    }

    [Fact]
    public void EffectivePermission_BrokenInheritance_ShouldBeFlagged()
    {
        // Arrange & Act
        var normalPermission = new EffectivePermission
        {
            Id = Guid.NewGuid(),
            SiteId = Guid.NewGuid(),
            ObjectId = Guid.NewGuid(),
            PrincipalId = Guid.NewGuid(),
            PermissionLevel = "Read",
            GrantedVia = "Direct",
            HasBrokenInheritance = false,
            DetectedAt = DateTime.UtcNow
        };

        var brokenPermission = new EffectivePermission
        {
            Id = Guid.NewGuid(),
            SiteId = Guid.NewGuid(),
            ObjectId = Guid.NewGuid(),
            PrincipalId = Guid.NewGuid(),
            PermissionLevel = "Read",
            GrantedVia = "Direct",
            HasBrokenInheritance = true,
            DetectedAt = DateTime.UtcNow
        };

        // Assert
        normalPermission.HasBrokenInheritance.Should().BeFalse();
        brokenPermission.HasBrokenInheritance.Should().BeTrue("broken inheritance is a security risk indicator");
    }
}
