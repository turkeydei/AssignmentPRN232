using CovidVisualization.API.Models;
using Microsoft.EntityFrameworkCore;

namespace CovidVisualization.API.Data;

public class CovidDbContext : DbContext
{
    public CovidDbContext(DbContextOptions<CovidDbContext> options) : base(options)
    {
    }

    public DbSet<CountryStat> CountryStats => Set<CountryStat>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<CountryStat>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.CountryName).HasMaxLength(200).IsRequired();
            entity.Property(e => e.Iso3).HasMaxLength(3);
            entity.HasIndex(e => e.CountryName).IsUnique();
        });
    }
}
