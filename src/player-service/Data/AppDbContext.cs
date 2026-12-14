using Microsoft.EntityFrameworkCore;
using PlayerService.Models;

namespace PlayerService.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Player> Players => Set<Player>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Одна база на все сервисы, поэтому у каждого своя схема
        modelBuilder.HasDefaultSchema("player");

        var player = modelBuilder.Entity<Player>();

        player.ToTable("players");
        player.HasKey(p => p.Id);
        player.Property(p => p.Id).HasColumnName("id");
        player.Property(p => p.Nickname).HasColumnName("nickname").HasMaxLength(32).IsRequired();
        player.Property(p => p.Game).HasColumnName("game").HasMaxLength(32).IsRequired();
        player.Property(p => p.Rank).HasColumnName("rank").HasMaxLength(32);
        player.Property(p => p.Region).HasColumnName("region").HasMaxLength(16);
        player.Property(p => p.CreatedAt).HasColumnName("created_at");

        // Один ник не может дважды числиться в одной игре
        player.HasIndex(p => new { p.Game, p.Nickname }).IsUnique();
    }
}
