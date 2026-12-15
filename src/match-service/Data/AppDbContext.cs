using Microsoft.EntityFrameworkCore;
using MatchService.Models;

namespace MatchService.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Match> Matches => Set<Match>();
    public DbSet<Participant> Participants => Set<Participant>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Своя схема в общей базе
        modelBuilder.HasDefaultSchema("match");

        var match = modelBuilder.Entity<Match>();
        match.ToTable("matches");
        match.HasKey(m => m.Id);
        match.Property(m => m.Id).HasColumnName("id");
        match.Property(m => m.LobbyId).HasColumnName("lobby_id");
        match.Property(m => m.Game).HasColumnName("game").HasMaxLength(32).IsRequired();
        match.Property(m => m.Score).HasColumnName("score").HasMaxLength(16);
        match.Property(m => m.WinnerTeam).HasColumnName("winner_team").HasMaxLength(1);
        match.Property(m => m.PlayedAt).HasColumnName("played_at");
        match.HasIndex(m => m.LobbyId);

        var participant = modelBuilder.Entity<Participant>();
        participant.ToTable("participants");
        participant.HasKey(p => p.Id);
        participant.Property(p => p.Id).HasColumnName("id");
        participant.Property(p => p.MatchId).HasColumnName("match_id");
        participant.Property(p => p.PlayerId).HasColumnName("player_id");
        participant.Property(p => p.Team).HasColumnName("team").HasMaxLength(1);
        participant.HasIndex(p => new { p.MatchId, p.PlayerId }).IsUnique();

        match.HasMany(m => m.Participants)
            .WithOne()
            .HasForeignKey(p => p.MatchId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
