using Microsoft.EntityFrameworkCore;
using LobbyService.Models;

namespace LobbyService.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Lobby> Lobbies => Set<Lobby>();
    public DbSet<Application> Applications => Set<Application>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Своя схема в общей базе: чужие таблицы сервис не читает
        modelBuilder.HasDefaultSchema("lobby");

        var lobby = modelBuilder.Entity<Lobby>();
        lobby.ToTable("lobbies");
        lobby.HasKey(l => l.Id);
        lobby.Property(l => l.Id).HasColumnName("id");
        lobby.Property(l => l.OwnerId).HasColumnName("owner_id");
        lobby.Property(l => l.Game).HasColumnName("game").HasMaxLength(32).IsRequired();
        lobby.Property(l => l.Mode).HasColumnName("mode").HasMaxLength(32);
        lobby.Property(l => l.Region).HasColumnName("region").HasMaxLength(16);
        lobby.Property(l => l.MinRank).HasColumnName("min_rank").HasMaxLength(32);
        lobby.Property(l => l.SlotsTotal).HasColumnName("slots_total");
        lobby.Property(l => l.Status).HasColumnName("status").HasMaxLength(16);
        lobby.Property(l => l.CreatedAt).HasColumnName("created_at");
        lobby.HasIndex(l => new { l.Game, l.Status });

        var application = modelBuilder.Entity<Application>();
        application.ToTable("applications");
        application.HasKey(a => a.Id);
        application.Property(a => a.Id).HasColumnName("id");
        application.Property(a => a.LobbyId).HasColumnName("lobby_id");
        application.Property(a => a.PlayerId).HasColumnName("player_id");
        application.Property(a => a.Message).HasColumnName("message").HasMaxLength(200);
        application.Property(a => a.Status).HasColumnName("status").HasMaxLength(16);
        application.Property(a => a.CreatedAt).HasColumnName("created_at");

        // Один игрок подаёт в лобби только одну заявку
        application.HasIndex(a => new { a.LobbyId, a.PlayerId }).IsUnique();

        application.HasOne<Lobby>()
            .WithMany()
            .HasForeignKey(a => a.LobbyId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
