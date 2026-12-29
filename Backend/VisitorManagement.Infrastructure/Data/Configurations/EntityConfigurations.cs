using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VisitorManagement.Application.Common;
using VisitorManagement.Application.Entities;

namespace VisitorManagement.Infrastructure.Data.Configurations;

public class RoleConfiguration : IEntityTypeConfiguration<Role>
{
    public void Configure(EntityTypeBuilder<Role> builder)
    {
        builder.ToTable("Roles");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Name).IsRequired().HasMaxLength(50);
        builder.HasIndex(r => r.Name).IsUnique();
        builder.HasData(
            new Role { Id = 1, Name = "Admin" },
            new Role { Id = 2, Name = "User" });
    }
}

public class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("Users");
        builder.HasKey(u => u.Id);
        builder.Property(u => u.Username).IsRequired().HasMaxLength(100);
        builder.Property(u => u.PasswordHash).IsRequired().HasMaxLength(500);
        builder.HasIndex(u => u.Username).IsUnique();
        builder.HasOne(u => u.Role).WithMany(r => r.Users).HasForeignKey(u => u.RoleId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class HostConfiguration : IEntityTypeConfiguration<Host>
{
    public void Configure(EntityTypeBuilder<Host> builder)
    {
        builder.ToTable("Hosts");
        builder.HasKey(h => h.Id);
        builder.Property(h => h.FullName).IsRequired().HasMaxLength(150);
        builder.Property(h => h.Department).IsRequired().HasMaxLength(100);
        builder.Property(h => h.Email).IsRequired().HasMaxLength(254);
        builder.HasIndex(h => h.FullName);
        builder.HasData(
            new Host { Id = 1, FullName = "Aarav Sharma", Department = "Engineering", Email = "aarav.sharma@example.com", IsActive = true },
            new Host { Id = 2, FullName = "Priya Nair", Department = "Human Resources", Email = "priya.nair@example.com", IsActive = true },
            new Host { Id = 3, FullName = "Rohan Mehta", Department = "Finance", Email = "rohan.mehta@example.com", IsActive = true },
            new Host { Id = 4, FullName = "Sneha Iyer", Department = "Sales", Email = "sneha.iyer@example.com", IsActive = true },
            new Host { Id = 5, FullName = "Vikram Singh", Department = "Operations", Email = "vikram.singh@example.com", IsActive = true },
            new Host { Id = 6, FullName = "Anita Desai", Department = "Legal", Email = "anita.desai@example.com", IsActive = true },
            new Host { Id = 7, FullName = "Karthik Rao", Department = "Engineering", Email = "karthik.rao@example.com", IsActive = true },
            new Host { Id = 8, FullName = "Meera Joshi", Department = "Marketing", Email = "meera.joshi@example.com", IsActive = true },
            new Host { Id = 9, FullName = "Sanjay Kulkarni", Department = "IT Support", Email = "sanjay.kulkarni@example.com", IsActive = true },
            new Host { Id = 10, FullName = "Divya Menon", Department = "Facilities", Email = "divya.menon@example.com", IsActive = true },
            new Host { Id = 11, FullName = "Arjun Patel", Department = "Procurement", Email = "arjun.patel@example.com", IsActive = true },
            new Host { Id = 12, FullName = "Neha Kapoor", Department = "Executive Office", Email = "neha.kapoor@example.com", IsActive = true });
    }
}

public class PurposeConfiguration : IEntityTypeConfiguration<Purpose>
{
    public void Configure(EntityTypeBuilder<Purpose> builder)
    {
        builder.ToTable("Purposes");
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Name).IsRequired().HasMaxLength(100);
        builder.HasIndex(p => p.Name).IsUnique();
        builder.HasData(
            new Purpose { Id = 1, Name = "Business Meeting", SortOrder = 1, IsActive = true },
            new Purpose { Id = 2, Name = "Interview", SortOrder = 2, IsActive = true },
            new Purpose { Id = 3, Name = "Delivery", SortOrder = 3, IsActive = true },
            new Purpose { Id = 4, Name = "Maintenance / Service", SortOrder = 4, IsActive = true },
            new Purpose { Id = 5, Name = "Training", SortOrder = 5, IsActive = true },
            new Purpose { Id = 6, Name = "Personal Visit", SortOrder = 6, IsActive = true });
    }
}

public class VisitorConfiguration : IEntityTypeConfiguration<Visitor>
{
    public void Configure(EntityTypeBuilder<Visitor> builder)
    {
        builder.ToTable("Visitors", t => t.HasCheckConstraint("CK_Visitors_Status", "[Status] IN ('Scheduled','Completed','Cancelled')"));
        builder.HasKey(v => v.Id);
        builder.Property(v => v.VisitorName).IsRequired().HasMaxLength(100);
        builder.Property(v => v.CompanyName).IsRequired().HasMaxLength(150);
        builder.Property(v => v.MobileNumber).IsRequired().HasMaxLength(20);
        builder.Property(v => v.Email).IsRequired().HasMaxLength(254);
        builder.Property(v => v.Remarks).HasMaxLength(500);
        builder.Property(v => v.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(v => v.IdempotencyKey).HasMaxLength(64);

        builder.HasOne(v => v.Host).WithMany().HasForeignKey(v => v.HostId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(v => v.Purpose).WithMany().HasForeignKey(v => v.PurposeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(v => v.CreatedBy).WithMany().HasForeignKey(v => v.CreatedByUserId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>().WithMany().HasForeignKey(v => v.UpdatedByUserId).OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(v => v.VisitDateTimeUtc);
        builder.HasIndex(v => v.VisitorName);
        builder.HasIndex(v => v.CompanyName);
        builder.HasIndex(v => v.HostId);
        builder.HasIndex(v => v.PurposeId);
        builder.HasIndex(v => v.IdempotencyKey).IsUnique();
    }
}

public class AuditEventConfiguration : IEntityTypeConfiguration<AuditEvent>
{
    public void Configure(EntityTypeBuilder<AuditEvent> builder)
    {
        builder.ToTable("AuditEvents");
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedNever();
        builder.Property(a => a.EventType).IsRequired().HasMaxLength(50);
        builder.Property(a => a.CorrelationId).IsRequired().HasMaxLength(64);
        builder.HasOne(a => a.Visitor).WithMany().HasForeignKey(a => a.VisitorId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(a => a.VisitorId);
        builder.HasIndex(a => a.CorrelationId);
    }
}

public class FeatureFlagConfiguration : IEntityTypeConfiguration<FeatureFlag>
{
    public void Configure(EntityTypeBuilder<FeatureFlag> builder)
    {
        builder.ToTable("FeatureFlags");
        builder.HasKey(f => f.Id);
        builder.Property(f => f.FeatureName).IsRequired().HasMaxLength(100);
        builder.Property(f => f.Description).IsRequired().HasMaxLength(500);
        builder.HasIndex(f => f.FeatureName).IsUnique();
        builder.HasData(new FeatureFlag
        {
            Id = 1,
            FeatureName = FeatureNames.VisitorCsvExport,
            IsEnabled = false,
            Description = "Shows the Export CSV button on the visitor list and enables GET /api/visitors/export.",
            UpdatedAtUtc = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc)
        });
    }
}
