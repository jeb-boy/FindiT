using FindIt.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace FindIt.Api.Data;

public class FindItDbContext(DbContextOptions<FindItDbContext> options) : DbContext(options)
{
    public DbSet<Item> Items => Set<Item>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Claim> Claims => Set<Claim>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<AppUser> Users => Set<AppUser>();
    public DbSet<ActivityLog> ActivityLogs => Set<ActivityLog>();
    public DbSet<CampusLocation> CampusLocations => Set<CampusLocation>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Item>(e =>
        {
            e.Property(x => x.Title).HasMaxLength(120).IsRequired();
            e.Property(x => x.Description).HasMaxLength(2000).IsRequired();
            e.Property(x => x.Location).HasMaxLength(160).IsRequired();
            e.Property(x => x.ReporterName).HasMaxLength(100);
            e.Property(x => x.ReporterEmail).HasMaxLength(200);
            e.Property(x => x.ContactInfo).HasMaxLength(200);
            e.Property(x => x.ImageUrl).HasMaxLength(500);
            e.Property(x => x.QrCode).HasMaxLength(64);
            e.HasIndex(x => x.Status);
            e.HasIndex(x => x.Type);
            e.HasIndex(x => x.CreatedAt);
            e.HasIndex(x => x.ReporterId);
            e.HasOne(x => x.Category).WithMany(x => x.Items)
                .HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Reporter).WithMany(x => x.ReportedItems)
                .HasForeignKey(x => x.ReporterId).OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<Category>(e =>
        {
            e.HasIndex(x => x.Name).IsUnique();
            e.Property(x => x.Name).HasMaxLength(80).IsRequired();
        });

        modelBuilder.Entity<Claim>(e =>
        {
            e.Property(x => x.ClaimantName).HasMaxLength(100);
            e.Property(x => x.ClaimantEmail).HasMaxLength(200);
            e.Property(x => x.ProofDescription).HasMaxLength(2000);
            e.HasIndex(x => x.Status);
            e.HasIndex(x => x.ItemId);
            e.HasOne(x => x.Item).WithMany(x => x.Claims)
                .HasForeignKey(x => x.ItemId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Claimant).WithMany(x => x.Claims)
                .HasForeignKey(x => x.ClaimantId).OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<AppUser>(e =>
        {
            e.HasIndex(x => x.Email).IsUnique();
            e.Property(x => x.Email).HasMaxLength(200).IsRequired();
            e.Property(x => x.FullName).HasMaxLength(120).IsRequired();
            e.Property(x => x.Role).HasMaxLength(20);
        });

        modelBuilder.Entity<Notification>(e =>
        {
            e.HasIndex(x => x.UserId);
            e.HasIndex(x => x.RecipientEmail);
            e.HasIndex(x => x.IsRead);
            e.Property(x => x.Title).HasMaxLength(200);
            e.Property(x => x.Message).HasMaxLength(1000);
            e.HasOne(x => x.User).WithMany(x => x.Notifications)
                .HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ActivityLog>(e =>
        {
            e.HasIndex(x => x.CreatedAt);
            e.HasIndex(x => x.UserId);
            e.Property(x => x.Action).HasMaxLength(80);
            e.Property(x => x.EntityType).HasMaxLength(40);
            e.Property(x => x.Details).HasMaxLength(1000);
        });

        modelBuilder.Entity<CampusLocation>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(120).IsRequired();
            e.Property(x => x.Building).HasMaxLength(80);
        });
    }
}
