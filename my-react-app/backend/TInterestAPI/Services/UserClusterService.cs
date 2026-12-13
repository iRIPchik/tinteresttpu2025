using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using TInterestAPI.Data;

namespace TInterestAPI.Services;

public interface IUserClusterService
{
    Task<IReadOnlyList<OnboardingData.UserClusterScore>> RecalculateAsync(
        string userId,
        CancellationToken cancellationToken = default);
}

public sealed class UserClusterService : IUserClusterService
{
    private readonly AppDbContext _context;

    public UserClusterService(AppDbContext context)
    {
        _context = context;
    }

    public async Task<IReadOnlyList<OnboardingData.UserClusterScore>> RecalculateAsync(
        string userId,
        CancellationToken cancellationToken = default)
    {
        BackendMetrics.ClusterRecalculations.Inc();

        if (string.IsNullOrWhiteSpace(userId))
        {
            BackendMetrics.ClusterRecalculationFailures.Inc();
            throw new ArgumentException("User id is required.", nameof(userId));
        }

        var answers = await _context.OnboardingAnswers
            .AsNoTracking()
            .Where(answer => answer.UserId == userId)
            .Select(answer => new
            {
                answer.QuestionId,
                answer.SelectedOptionIds
            })
            .ToListAsync(cancellationToken);

        var validOptionsByQuestionId = OnboardingData.Questions
            .ToDictionary(
                question => question.Id,
                question => question.Options.Select(option => option.Id).ToHashSet());

        var invalidOptions = answers
            .Where(answer => !validOptionsByQuestionId.ContainsKey(answer.QuestionId))
            .Select(answer => $"question={answer.QuestionId}")
            .Concat(
                answers
                    .Where(answer => validOptionsByQuestionId.ContainsKey(answer.QuestionId))
                    .SelectMany(answer => (answer.SelectedOptionIds ?? Array.Empty<int>())
                        .Where(optionId => !validOptionsByQuestionId[answer.QuestionId].Contains(optionId))
                        .Select(optionId => $"question={answer.QuestionId}, option={optionId}")))
            .ToArray();

        if (invalidOptions.Length > 0)
        {
            BackendMetrics.ClusterRecalculationFailures.Inc();
            throw new InvalidOperationException(
                $"Некорректные ответы анкеты: {string.Join("; ", invalidOptions)}");
        }

        var optionIds = answers
            .SelectMany(answer => answer.SelectedOptionIds ?? Array.Empty<int>())
            .Distinct()
            .ToArray();

        var computed = OnboardingData.CalculateUserClusters(optionIds, topK: 5, threshold: 0.35);
        if (computed.Count == 0)
        {
            BackendMetrics.ClusterRecalculationFailures.Inc();
            throw new InvalidOperationException(
                "Не удалось рассчитать кластеры по сохранённым ответам.");
        }

        var computedIds = computed.Select(cluster => cluster.ClusterId).Distinct().ToArray();
        var existingIds = await _context.Clusters
            .AsNoTracking()
            .Where(cluster => computedIds.Contains(cluster.Id))
            .Select(cluster => cluster.Id)
            .ToListAsync(cancellationToken);

        var missingIds = computedIds.Except(existingIds).ToArray();
        if (missingIds.Length > 0)
        {
            BackendMetrics.ClusterRecalculationFailures.Inc();
            throw new InvalidOperationException(
                $"Кластеры справочника не заполнены. Не найдены ClusterId: {string.Join(",", missingIds)}");
        }

        IDbContextTransaction? ownedTransaction = null;
        if (_context.Database.CurrentTransaction is null)
            ownedTransaction = await _context.Database.BeginTransactionAsync(cancellationToken);

        try
        {
            // Cluster replacement is a delete-then-insert operation. Serialize
            // recalculations for the same user at the database boundary so two
            // requests cannot both observe the old set and race on the
            // UserClusters primary key. The lock is transaction-scoped and
            // therefore also composes with onboarding's outer transaction.
            await _context.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT pg_advisory_xact_lock(hashtextextended({userId}, 0))",
                cancellationToken);

            await _context.UserClusters
                .Where(cluster => cluster.UserId == userId)
                .ExecuteDeleteAsync(cancellationToken);

            var updatedAt = DateTime.UtcNow;
            _context.UserClusters.AddRange(computed.Select(cluster => new UserCluster
            {
                UserId = userId,
                ClusterId = cluster.ClusterId,
                Score = (float)cluster.Score,
                IsPrimary = cluster.IsPrimary,
                UpdatedAt = updatedAt
            }));

            await _context.SaveChangesAsync(cancellationToken);
            if (ownedTransaction is not null)
                await ownedTransaction.CommitAsync(cancellationToken);
        }
        catch
        {
            BackendMetrics.ClusterRecalculationFailures.Inc();
            if (ownedTransaction is not null)
                await ownedTransaction.RollbackAsync(cancellationToken);
            throw;
        }
        finally
        {
            if (ownedTransaction is not null)
                await ownedTransaction.DisposeAsync();
        }

        return computed;
    }
}
