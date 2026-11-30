using Microsoft.EntityFrameworkCore;
using Tradia.Domain.Entities;

namespace Tradia.Infrastructure.Data
{
    /// <summary>
    /// Contexte EF Core de Tradia : les tables de la base et leur configuration.
    /// </summary>
    public class TradiaDbContext : DbContext
    {
        /// <summary>Table des utilisateurs.</summary>
        public DbSet<User> Users => Set<User>();

        /// <summary>Table des mangas.</summary>
        public DbSet<Manga> Mangas => Set<Manga>();

        /// <summary>Table des tomes.</summary>
        public DbSet<Volume> Volumes => Set<Volume>();

        /// <summary>Table des pages d'origine.</summary>
        public DbSet<Page> Pages => Set<Page>();

        /// <summary>Table des traductions.</summary>
        public DbSet<Translation> Translations => Set<Translation>();

        /// <summary>Table des pages traduites.</summary>
        public DbSet<TranslatedPage> TranslatedPages => Set<TranslatedPage>();

        /// <summary>
        /// Initialise le contexte avec ses options (fournisseur et chaîne de connexion),
        /// données par l'injection de dépendances.
        /// </summary>
        /// <param name="options">Les options du contexte.</param>
        public TradiaDbContext(DbContextOptions<TradiaDbContext> options)
            : base(options)
        {
        }

        /// <inheritdoc />
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<User>(entity =>
            {
                entity.ToTable("Users");
                entity.HasKey(u => u.Id);
                entity.Property(u => u.Username).IsRequired().HasMaxLength(20);
                entity.Property(u => u.NormalizedUsername).IsRequired().HasMaxLength(20);
                entity.Property(u => u.PasswordHash).IsRequired().HasMaxLength(200);

                // L'unicité porte sur le nom normalisé : « jules » et « Jules » ne
                // peuvent pas coexister, même inscrits au même instant.
                entity.HasIndex(u => u.NormalizedUsername).IsUnique();
            });

            modelBuilder.Entity<Manga>(entity =>
            {
                entity.ToTable("Mangas");
                entity.HasKey(m => m.Id);
                entity.Property(m => m.Title).IsRequired().HasMaxLength(200);
                entity.Property(m => m.Description).HasMaxLength(2000);
                entity.Property(m => m.OriginalLanguage).IsRequired().HasMaxLength(10);
                entity.Property(m => m.CoverPath).HasMaxLength(500);

                // Sert à ranger les mangas du plus récent au plus ancien.
                entity.HasIndex(m => m.LastAddedAt);

                // Supprimer un manga supprime ses tomes, et en cascade leurs pages et traductions.
                entity.HasMany(m => m.Volumes)
                    .WithOne()
                    .HasForeignKey(v => v.MangaId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<Volume>(entity =>
            {
                entity.ToTable("Volumes");
                entity.HasKey(v => v.Id);

                // Deux tomes d'un même manga ne peuvent pas porter le même numéro.
                entity.HasIndex(v => new { v.MangaId, v.Number }).IsUnique();

                entity.HasMany(v => v.Pages)
                    .WithOne()
                    .HasForeignKey(p => p.VolumeId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasMany(v => v.Translations)
                    .WithOne()
                    .HasForeignKey(t => t.VolumeId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<Page>(entity =>
            {
                entity.ToTable("Pages");
                entity.HasKey(p => p.Id);
                entity.Property(p => p.ImagePath).IsRequired().HasMaxLength(500);
                entity.HasIndex(p => new { p.VolumeId, p.Number }).IsUnique();
            });

            modelBuilder.Entity<Translation>(entity =>
            {
                entity.ToTable("Translations");
                entity.HasKey(t => t.Id);
                entity.Property(t => t.Engine).IsRequired().HasMaxLength(50);
                entity.Property(t => t.TargetLanguage).IsRequired().HasMaxLength(10);

                entity.HasMany(t => t.Pages)
                    .WithOne()
                    .HasForeignKey(p => p.TranslationId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<TranslatedPage>(entity =>
            {
                entity.ToTable("TranslatedPages");
                entity.HasKey(p => p.Id);
                entity.Property(p => p.ImagePath).IsRequired().HasMaxLength(500);

                // Une page d'origine n'a qu'une version traduite par traduction.
                entity.HasIndex(p => new { p.TranslationId, p.PageId }).IsUnique();

                // Une page traduite disparaît aussi avec sa page d'origine. En cascade et
                // non en « Restrict » : en supprimant un manga, la base peut effacer les
                // pages avant les traductions, et un « Restrict » ferait alors échouer
                // la suppression. SQLite et PostgreSQL acceptent ces deux chemins de cascade.
                entity.HasOne<Page>()
                    .WithMany()
                    .HasForeignKey(p => p.PageId)
                    .OnDelete(DeleteBehavior.Cascade);
            });
        }
    }
}
