using Microsoft.EntityFrameworkCore;
using GRC.Core.Entities;

namespace GRC.Infrastructure.Data;

/// <summary>
/// Entity Framework Core database context for the GRC platform
/// Implements schema separation: inventory, rbac, audit, jobs
/// </summary>
public class GrcDbContext : DbContext
{
    public GrcDbContext(DbContextOptions<GrcDbContext> options) : base(options)
    {
    }

    // Inventory schema
    public DbSet<Site> Sites => Set<Site>();
    public DbSet<DirectoryObject> DirectoryObjects => Set<DirectoryObject>();

    // RBAC schema
    public DbSet<Principal> Principals => Set<Principal>();
    public DbSet<EffectivePermission> EffectivePermissions => Set<EffectivePermission>();
    public DbSet<InheritanceViolation> InheritanceViolations => Set<InheritanceViolation>();

    // Audit schema
    public DbSet<ActivityLog> ActivityLogs => Set<ActivityLog>();
    public DbSet<IngestionCursor> IngestionCursors => Set<IngestionCursor>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Configure Inventory schema
        modelBuilder.Entity<Site>(entity =>
        {
            entity.ToTable("Sites", "inventory");
            entity.HasKey(e => e.SiteId);
            entity.Property(e => e.Url).IsRequired().HasMaxLength(500);
            entity.HasIndex(e => e.Url).IsUnique();
            entity.HasIndex(e => e.LastScannedAt);
        });

        modelBuilder.Entity<DirectoryObject>(entity =>
        {
            entity.ToTable("DirectoryObjects", "inventory");
            entity.HasKey(e => e.ObjectId);
            entity.Property(e => e.DriveId).IsRequired().HasMaxLength(100);
            entity.Property(e => e.ItemId).IsRequired().HasMaxLength(100);
            entity.Property(e => e.Name).IsRequired().HasMaxLength(500);
            entity.Property(e => e.Type).IsRequired().HasMaxLength(50);
            
            // Configure ltree column (PostgreSQL specific)
            entity.Property(e => e.Path).HasColumnType("ltree");
            
            entity.HasIndex(e => e.Path).HasMethod("gist"); // GiST index for ltree
            entity.HasIndex(e => e.Level);
            entity.HasIndex(e => new { e.SiteId, e.DriveId });

            entity.HasOne(e => e.Site)
                .WithMany(s => s.DirectoryObjects)
                .HasForeignKey(e => e.SiteId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // Configure RBAC schema
        modelBuilder.Entity<Principal>(entity =>
        {
            entity.ToTable("Principals", "rbac");
            entity.HasKey(e => e.PrincipalId);
            entity.Property(e => e.Type).IsRequired().HasMaxLength(50);
            entity.HasIndex(e => e.Email);
        });

        modelBuilder.Entity<EffectivePermission>(entity =>
        {
            entity.ToTable("EffectivePermissions", "rbac");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.PermissionLevel).IsRequired().HasMaxLength(100);
            entity.Property(e => e.GrantedVia).IsRequired().HasMaxLength(500);

            entity.HasIndex(e => e.ObjectId);
            entity.HasIndex(e => e.PrincipalId);
            entity.HasIndex(e => new { e.SiteId, e.PrincipalId });

            entity.HasOne(e => e.DirectoryObject)
                .WithMany(d => d.Permissions)
                .HasForeignKey(e => e.ObjectId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(e => e.Principal)
                .WithMany()
                .HasForeignKey(e => e.PrincipalId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<InheritanceViolation>(entity =>
        {
            entity.ToTable("InheritanceViolations", "rbac");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.ViolationType).IsRequired().HasMaxLength(100);
            entity.Property(e => e.Severity).IsRequired().HasMaxLength(20);
            entity.Property(e => e.DetailsJson).HasColumnType("jsonb");

            entity.HasIndex(e => e.ObjectId);
            entity.HasIndex(e => e.Severity);
            entity.HasIndex(e => e.DetectedAt);
            entity.HasIndex(e => e.ResolvedAt);
        });

        // Configure Audit schema
        modelBuilder.Entity<ActivityLog>(entity =>
        {
            entity.ToTable("ActivityLogs", "audit");
            entity.HasKey(e => e.LogId);
            entity.Property(e => e.Operation).IsRequired().HasMaxLength(100);
            entity.Property(e => e.RawDataJson).HasColumnType("jsonb");

            entity.HasIndex(e => e.EventTime);
            entity.HasIndex(e => e.Operation);
            entity.HasIndex(e => e.UserEmail);
            entity.HasIndex(e => e.SiteUrl);
            
            // GIN index for JSONB column (created via migration)
            // entity.HasIndex(e => e.RawDataJson).HasMethod("gin");
        });

        modelBuilder.Entity<IngestionCursor>(entity =>
        {
            entity.ToTable("IngestionCursors", "audit");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.ContentType).IsRequired().HasMaxLength(100);
            entity.HasIndex(e => e.ContentType).IsUnique();
        });
    }
}
