namespace ScrumPulse.Infrastructure.Persistence;

using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using ScrumPulse.Application.Common.Interfaces;
using ScrumPulse.Domain.Common;
using ScrumPulse.Domain.Entities;

public class AppDbContext(DbContextOptions<AppDbContext> options, ITenantContext? tenantContext = null) : DbContext(options), IAppDbContext
{
    // Null in tests and at startup.
    private bool HasTenantContext => tenantContext != null;

    /// <summary>Not null: comparing with null would return the rows that never got a team.</summary>
    private Guid ActiveTeamId => tenantContext?.CurrentTeamId ?? Guid.Empty;

    private const string SystemAuditIdentity = "system";

    public DbSet<Team> Teams => Set<Team>();
    public DbSet<Sprint> Sprints => Set<Sprint>();
    public DbSet<TeamMember> TeamMembers => Set<TeamMember>();
    public DbSet<WorkItem> WorkItems => Set<WorkItem>();
    public DbSet<Blocker> Blockers => Set<Blocker>();
    public DbSet<DailyStandup> DailyStandups => Set<DailyStandup>();
    public DbSet<TeamLeave> TeamLeaves => Set<TeamLeave>();
    public DbSet<PublicHoliday> PublicHolidays => Set<PublicHoliday>();
    public DbSet<Monthly1on1Feedback> Monthly1on1Feedbacks => Set<Monthly1on1Feedback>();
    public DbSet<RetroCard> RetroCards => Set<RetroCard>();
    public DbSet<RetroActionItem> RetroActionItems => Set<RetroActionItem>();
    public DbSet<KudosCard> KudosCards => Set<KudosCard>();
    public DbSet<TechDebtItem> TechDebtItems => Set<TechDebtItem>();
    public DbSet<TechTalkLog> TechTalkLogs => Set<TechTalkLog>();
    public DbSet<PullRequestReviewLog> PullRequestReviewLogs => Set<PullRequestReviewLog>();
    public DbSet<BoardConnection> BoardConnections => Set<BoardConnection>();
    public DbSet<MemberSignInCode> MemberSignInCodes => Set<MemberSignInCode>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

        ApplyGlobalQueryFilters(modelBuilder);
        IndexBySquad(modelBuilder);
    }

    /// <summary>
    /// Hides deleted rows and rows of other squads. Team has no tenant filter, because joining must find a squad
    /// you are not in yet.
    /// </summary>
    private void ApplyGlobalQueryFilters(ModelBuilder modelBuilder)
    {
        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            if (!typeof(BaseEntity).IsAssignableFrom(entityType.ClrType))
            {
                continue;
            }

            var entity = Expression.Parameter(entityType.ClrType, "entity");

            Expression filter = Expression.Equal(
                Expression.Property(entity, nameof(BaseEntity.IsDeleted)),
                Expression.Constant(false));

            if (entityType.ClrType != typeof(Team))
            {
                // A property of the context, so EF reads the current squad for each query.
                var hasTenantContext = Expression.Property(
                    Expression.Constant(this),
                    nameof(HasTenantContext));

                var notHasTenantContext = Expression.Not(hasTenantContext);

                var activeTeamId = Expression.Property(
                    Expression.Constant(this),
                    nameof(ActiveTeamId));

                var tenantMatches = Expression.Equal(
                    Expression.Property(entity, nameof(BaseEntity.TeamId)),
                    Expression.Convert(activeTeamId, typeof(Guid?)));

                var tenantFilter = Expression.OrElse(notHasTenantContext, tenantMatches);

                filter = Expression.AndAlso(filter, tenantFilter);
            }

            modelBuilder.Entity(entityType.ClrType)
                .HasQueryFilter(Expression.Lambda(filter, entity));
        }
    }

    /// <summary>Every query filters by squad.</summary>
    private static void IndexBySquad(ModelBuilder modelBuilder)
    {
        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            var isFilteredBySquad = typeof(BaseEntity).IsAssignableFrom(entityType.ClrType) && entityType.ClrType != typeof(Team);
            if (isFilteredBySquad && !entityType.GetIndexes().Any(index => index.Properties[0].Name == nameof(BaseEntity.TeamId)))
            {
                modelBuilder.Entity(entityType.ClrType).HasIndex(nameof(BaseEntity.TeamId));
            }
        }
    }

    public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        StampAuditFields();
        return await base.SaveChangesAsync(cancellationToken);
    }

    // Each attempt lets at least one request through, so this many can change one row at once.
    private const int MaxSaveAttempts = 60;

    public async Task SaveWithRetryAsync<T>(T entity, Action<T> change, CancellationToken cancellationToken = default) where T : BaseEntity
    {
        for (var attempt = 1; ; attempt++)
        {
            change(entity);

            try
            {
                await SaveChangesAsync(cancellationToken);
                return;
            }
            catch (DbUpdateConcurrencyException) when (attempt < MaxSaveAttempts)
            {
                await Task.Delay(Random.Shared.Next(20), cancellationToken);
                await Entry(entity).ReloadAsync(cancellationToken);
            }
        }
    }

    public override int SaveChanges()
    {
        StampAuditFields();
        return base.SaveChanges();
    }

    private void StampAuditFields()
    {
        var now = DateTime.UtcNow;
        var currentUser = string.IsNullOrWhiteSpace(tenantContext?.CurrentUser)
            ? SystemAuditIdentity
            : tenantContext.CurrentUser;
        var activeTeamId = tenantContext?.CurrentTeamId;

        foreach (var entry in ChangeTracker.Entries<BaseEntity>())
        {
            switch (entry.State)
            {
                case EntityState.Added:
                    StampInsert(entry, now, currentUser, activeTeamId);
                    break;

                case EntityState.Modified:
                    StampUpdate(entry, now, currentUser);
                    break;
            }
        }
    }

    private static void StampInsert(
        EntityEntry<BaseEntity> entry,
        DateTime now,
        string currentUser,
        Guid? activeTeamId)
    {
        // Imported rows bring their own date.
        if (entry.Entity.CreatedAtUtc == default)
        {
            entry.Entity.CreatedAtUtc = now;
        }

        entry.Entity.IsDeleted = false;

        if (string.IsNullOrWhiteSpace(entry.Entity.CreatedBy))
        {
            entry.Entity.CreatedBy = currentUser;
        }

        entry.Entity.UpdatedBy ??= entry.Entity.CreatedBy;

        // Always the squad of the session, whatever the request says. A team belongs to no squad.
        if (activeTeamId.HasValue && entry.Entity is not Team)
        {
            entry.Entity.TeamId = activeTeamId;
        }
    }

    private static void StampUpdate(EntityEntry<BaseEntity> entry, DateTime now, string currentUser)
    {
        entry.Entity.UpdatedAtUtc = now;
        entry.Entity.UpdatedBy = currentUser;

        // Nobody changes who created a row or which squad it belongs to. Members are the exception, they can move.
        entry.Property(nameof(BaseEntity.CreatedAtUtc)).IsModified = false;
        entry.Property(nameof(BaseEntity.CreatedBy)).IsModified = false;
        if (entry.Entity is not TeamMember)
        {
            entry.Property(nameof(BaseEntity.TeamId)).IsModified = false;
        }
    }
}
