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

        modelBuilder.Entity<ConversionJob>(job =>
        {
            job.Property(value => value.Kind).HasDefaultValue(GeoPortal.Domain.Enums.ConversionJobKind.SyntheticManifest);
            job.Property(value => value.AttemptCount).HasDefaultValue(0);
            job.Property(value => value.FailureCode).HasMaxLength(64);
            job.ToTable(table =>
            {
                // M4.2: genuine jobs may be queued, leased and failed, but never completed or given output.
                table.HasCheckConstraint("CK_ConversionJobs_Kind",
                    """
                    "Kind" = 0 OR ("Kind" = 1 AND "SourceFormat" = 'geojson' AND "TargetFormat" = 'dxf'
                        AND "Status" IN (1, 2, 4) AND "OutputFilePath" IS NULL)
                    """);
                table.HasCheckConstraint("CK_ConversionJobs_AttemptCount",
                    """ "AttemptCount" >= 0 """);
                table.HasCheckConstraint("CK_ConversionJobs_LeasePair",
                    """("LeaseToken" IS NULL) = ("LeaseExpiresAt" IS NULL)""");
                table.HasCheckConstraint("CK_ConversionJobs_FailureCode",
                    """ "FailureCode" ~ '^[a-z][a-z0-9_]{0,63}$' """);
            });
        });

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