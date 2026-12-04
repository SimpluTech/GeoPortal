using GeoPortal.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace GeoPortal.Infrastructure.Data;

public class GeoPortalDbContext : DbContext
{
    public GeoPortalDbContext(DbContextOptions<GeoPortalDbContext> options)
        : base(options)
    {
    }

    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Project> Projects => Set<Project>();
    public DbSet<UploadedFile> UploadedFiles => Set<UploadedFile>();
    public DbSet<ConversionJob> ConversionJobs => Set<ConversionJob>();
    public DbSet<Licence> Licences => Set<Licence>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.HasPostgresExtension("postgis");

        modelBuilder.Entity<Customer>()
            .HasMany(c => c.Projects)
            .WithOne(p => p.Customer)
            .HasForeignKey(p => p.CustomerId);

        modelBuilder.Entity<Customer>()
            .HasMany(c => c.Licences)
            .WithOne(l => l.Customer)
            .HasForeignKey(l => l.CustomerId);

        modelBuilder.Entity<Project>()
            .HasMany(p => p.UploadedFiles)
            .WithOne(f => f.Project)
            .HasForeignKey(f => f.ProjectId);

        modelBuilder.Entity<UploadedFile>()
            .HasMany(f => f.ConversionJobs)
            .WithOne(j => j.UploadedFile)
            .HasForeignKey(j => j.UploadedFileId);
    }
}